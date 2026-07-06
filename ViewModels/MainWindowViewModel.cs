using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MQTTnet;
using MQTTnet.Client;
using EventApp.Models;
using MdfLibrary;

namespace EventApp.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private readonly List<EventItem> allEvents = new();
        private string connectionStatusText = "Disconnected";
        private IBrush connectionBrush = Brushes.Gray;
        private string mqttBroker = "localhost";
        private string mqttPort = "1883";
        private string mqttTopic = "events/#";
        private string selectedSeverityFilter = "All";

        private IMqttClient? client;
        private MqttClientOptions? clientOptions;
        private bool mqttHandlersAttached;
        protected void mdfRead()
        {
            var mdfReader = new MdfReader("data.mf4");
        }
        public ObservableCollection<EventItem> Events { get; } = new();
        public ObservableCollection<string> SeverityFilters { get; } = new() { "All", "Critical", "High", "Warning", "Info" };

        public string ConnectionStatusText
        {
            get => connectionStatusText;
            set => SetProperty(ref connectionStatusText, value);
        }

        public IBrush ConnectionBrush
        {
            get => connectionBrush;
            set => SetProperty(ref connectionBrush, value);
        }

        public string MqttBroker
        {
            get => mqttBroker;
            set => SetProperty(ref mqttBroker, value);
        }

        public string MqttPort
        {
            get => mqttPort;
            set => SetProperty(ref mqttPort, value);
        }

        public string MqttTopic
        {
            get => mqttTopic;
            set => SetProperty(ref mqttTopic, value);
        }

        public string SelectedSeverityFilter
        {
            get => selectedSeverityFilter;
            set
            {
                if (SetProperty(ref selectedSeverityFilter, value))
                {
                    RefreshFilteredEvents();
                }
            }
        }

        public IAsyncRelayCommand ConnectCommand { get; }
        public IRelayCommand DeleteSelectedCommand { get; }

        public MainWindowViewModel()
        {
            ConnectCommand = new AsyncRelayCommand(ConnectAsync);
            _ = ConnectAsync();
            DeleteSelectedCommand = new RelayCommand(DeleteSelectedEvents);
        }
        private void DeleteSelectedEvents()
        {
            // Remove selected events
            var selectedEvents = Events.Where(e => e.IsSelected).ToList();
            foreach (var ev in selectedEvents)
            {
                Events.Remove(ev);
            }
        }

        private async Task ConnectAsync()
        {
            try
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ConnectionStatusText = "Connecting...";
                    ConnectionBrush = Brushes.Yellow;
                });

                var port = 1883;
                if (!int.TryParse(MqttPort, out port))
                {
                    port = 1883;
                }

                clientOptions = new MqttClientOptionsBuilder()
                    .WithClientId("EventAppClient_" + Guid.NewGuid().ToString("N").Substring(0, 6))
                    .WithTcpServer(MqttBroker, port)
                    .Build();

                client ??= new MqttFactory().CreateMqttClient();
                if (client.IsConnected)
                {
                    return;
                }

                if (!mqttHandlersAttached)
                {
                    client.ConnectedAsync += async e =>
                    {
                        Dispatcher.UIThread.Post(() =>
                        {
                            ConnectionStatusText = "Connected";
                            ConnectionBrush = Brushes.Green;
                        });

                        await client.SubscribeAsync(new MqttTopicFilterBuilder().WithTopic(MqttTopic).Build());
                    };

                    client.DisconnectedAsync += async e =>
                    {
                        Dispatcher.UIThread.Post(() =>
                        {
                            ConnectionStatusText = "Disconnected";
                            ConnectionBrush = Brushes.Red;
                        });

                        await Task.Delay(TimeSpan.FromSeconds(5));
                        if (clientOptions is not null)
                        {
                            try
                            {
                                await client.ConnectAsync(clientOptions, System.Threading.CancellationToken.None);
                            }
                            catch (Exception ex)
                            {
                                var err = new EventItem { Timestamp = DateTime.Now, Topic = "mqtt/error", Payload = $"Reconnection failed: {ex.Message}" };
                                Dispatcher.UIThread.Post(() => AddEvent(err));
                            }
                        }
                    };

                    client.ApplicationMessageReceivedAsync += e =>
                    {
                        var topic = e.ApplicationMessage.Topic ?? string.Empty;
                        var payload = e.ApplicationMessage.Payload == null ? string.Empty : Encoding.UTF8.GetString(e.ApplicationMessage.Payload);
                        var ev = CreateEventItem(topic, payload);
                        Dispatcher.UIThread.Post(() => AddEvent(ev));
                        return Task.CompletedTask;
                    };

                    mqttHandlersAttached = true;
                }

                await client.ConnectAsync(clientOptions, System.Threading.CancellationToken.None);
            }
            catch (Exception ex)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ConnectionStatusText = "Disconnected";
                    ConnectionBrush = Brushes.Red;
                    AddEvent(new EventItem { Timestamp = DateTime.Now, Topic = "mqtt/error", Payload = ex.Message, Title = "Connection error" });
                });
            }
        }

        private void AddEvent(EventItem item)
        {
            allEvents.Insert(0, item);
            if (allEvents.Count > 500)
            {
                allEvents.RemoveAt(allEvents.Count - 1);
            }
            RefreshFilteredEvents();
        }

        private void RefreshFilteredEvents()
        {
            var filtered = selectedSeverityFilter == "All"
                ? allEvents
                : allEvents.Where(x => string.Equals(x.Severity, selectedSeverityFilter, StringComparison.OrdinalIgnoreCase)).ToList();

            Events.Clear();
            foreach (var item in filtered)
            {
                Events.Add(item);
            }
        }

        private EventItem CreateEventItem(string topic, string payload)
        {
            var item = new EventItem
            {
                Timestamp = DateTime.Now,
                Topic = topic,
                Payload = payload,
                Title = payload,
                Source = topic
            };

            try
            {
                var parsed = JsonSerializer.Deserialize<MqttEventPayload>(payload, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (parsed is not null)
                {
                    item.Id = parsed.Id;
                    item.Severity = parsed.Severity;
                    item.Title = parsed.Title;
                    item.Date = parsed.Date;
                    item.Source = parsed.Source;
                    item.Description = parsed.Description;
                }
            }
            catch
            {
                // ignore malformed JSON and display raw payload
            }

            return item;
        }

        private record MqttEventPayload(int Id, string Severity, string Title, string Date, string Source, string Description);
    }
}