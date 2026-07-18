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
using EventApp.Services;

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
        private string grpcEndpoint = "http://localhost:50600";
        private string selectedSeverityFilter = "All";
        private TransportMode transportMode = TransportMode.Mqtt;

        private IMqttClient? client;
        private MqttClientOptions? clientOptions;
        private bool mqttHandlersAttached;
        private GrpcEventClient? grpcClient;
        private System.Threading.CancellationTokenSource? grpcCts;

        public ObservableCollection<EventItem> Events { get; } = new();
        public ObservableCollection<string> SeverityFilters { get; } = new() { "All", "Critical", "High", "Warning", "Info" };
        public ObservableCollection<TransportMode> TransportModes { get; } = new() { TransportMode.Mqtt, TransportMode.Grpc };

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

        public TransportMode TransportMode
        {
            get => transportMode;
            set => SetProperty(ref transportMode, value);
        }

        public string GrpcEndpoint
        {
            get => grpcEndpoint;
            set => SetProperty(ref grpcEndpoint, value);
        }

        public IAsyncRelayCommand ConnectCommand { get; }
        public IAsyncRelayCommand TestGrpcConnectionCommand { get; }
        public IRelayCommand DeleteSelectedCommand { get; }

        public MainWindowViewModel()
        {
            var settings = AppSettings.Load();
            mqttBroker = settings.MqttBroker;
            mqttPort = settings.MqttPort;
            mqttTopic = settings.MqttTopic;
            grpcEndpoint = settings.GrpcEndpoint;
            transportMode = settings.TransportMode;

            ConnectCommand = new AsyncRelayCommand(ConnectAsync);
            TestGrpcConnectionCommand = new AsyncRelayCommand(TestGrpcConnectionAsync);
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

        private async Task TestGrpcConnectionAsync()
        {
            try
            {
                AddEvent(new EventItem
                {
                    Timestamp = DateTime.Now,
                    Topic = "grpc/test",
                    Payload = $"Testing connection to {GrpcEndpoint}...",
                    Title = "gRPC Test Started",
                    Severity = "Info",
                    Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Source = "test",
                    Description = "Attempting to connect and receive one test event"
                });

                var testClient = new GrpcEventClient(GrpcEndpoint);
                var testCts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
                var messageReceived = false;

                try
                {
                    await testClient.SubscribeAsync(MqttTopic, async item =>
                    {
                        messageReceived = true;
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            AddEvent(new EventItem
                            {
                                Timestamp = DateTime.Now,
                                Topic = "grpc/test",
                                Payload = $"Successfully received: {item.Title}",
                                Title = "gRPC Connection Test: SUCCESS",
                                Severity = "Info",
                                Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                                Source = "test",
                                Description = $"Message from {item.Source}: {item.Description}"
                            });
                        });
                        testCts.Cancel();
                    }, testCts.Token);
                }
                catch (OperationCanceledException) when (messageReceived)
                {
                    // Expected - we got our message
                }
                catch (OperationCanceledException)
                {
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        AddEvent(new EventItem
                        {
                            Timestamp = DateTime.Now,
                            Topic = "grpc/test",
                            Payload = $"Connection timeout - server may not be running",
                            Title = "gRPC Connection Test: TIMEOUT",
                            Severity = "Warning",
                            Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                            Source = "test",
                            Description = $"No messages received within 10 seconds from {GrpcEndpoint}"
                        });
                    });
                }
                finally
                {
                    testClient.Dispose();
                    testCts.Dispose();
                }
            }
            catch (Exception ex)
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    AddEvent(new EventItem
                    {
                        Timestamp = DateTime.Now,
                        Topic = "grpc/test",
                        Payload = ex.Message,
                        Title = "gRPC Connection Test: FAILED",
                        Severity = "Critical",
                        Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        Source = "test",
                        Description = $"Error: {ex.Message}"
                    });
                });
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

                if (TransportMode == TransportMode.Grpc)
                {
                    grpcCts?.Cancel();
                    grpcCts = new System.Threading.CancellationTokenSource();
                    grpcClient?.Dispose();
                    grpcClient = new GrpcEventClient(GrpcEndpoint);

                    _ = Task.Run(async () =>
                    {
                        bool isConnected = false;
                        while (!grpcCts.Token.IsCancellationRequested)
                        {
                            try
                            {
                                if (!isConnected)
                                {
                                    await Dispatcher.UIThread.InvokeAsync(() =>
                                    {
                                        ConnectionStatusText = "Connected (gRPC)";
                                        ConnectionBrush = Brushes.Green;
                                    });
                                    isConnected = true;
                                }

                                await grpcClient.SubscribeAsync(MqttTopic, async item =>
                                {
                                    await Dispatcher.UIThread.InvokeAsync(() => AddEvent(item));
                                }, grpcCts.Token);

                                // If stream ends normally, wait before reconnecting
                                if (!grpcCts.Token.IsCancellationRequested)
                                {
                                    await Task.Delay(2000, grpcCts.Token);
                                    isConnected = false;
                                }
                            }
                            catch (OperationCanceledException)
                            {
                                // Connection was cancelled by user
                                break;
                            }
                            catch (Exception _)
                            {
                                isConnected = false;
                                await Dispatcher.UIThread.InvokeAsync(() =>
                                {
                                    ConnectionStatusText = "Reconnecting...";
                                    ConnectionBrush = Brushes.Yellow;
                                });

                                // Wait before attempting to reconnect
                                try
                                {
                                    await Task.Delay(3000, grpcCts.Token);
                                }
                                catch (OperationCanceledException)
                                {
                                    break;
                                }
                            }
                        }

                        if (isConnected)
                        {
                            await Dispatcher.UIThread.InvokeAsync(() =>
                            {
                                ConnectionStatusText = "Disconnected";
                                ConnectionBrush = Brushes.Red;
                            });
                        }
                    });

                    Dispatcher.UIThread.Post(() =>
                    {
                        AddEvent(new EventItem
                        {
                            Timestamp = DateTime.Now,
                            Topic = "grpc/config",
                            Payload = $"Listening on {GrpcEndpoint}",
                            Title = "gRPC mode enabled",
                            Severity = "Info",
                            Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                            Source = "config",
                            Description = "The app is configured to use gRPC transport."
                        });
                    });
                    return;
                }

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