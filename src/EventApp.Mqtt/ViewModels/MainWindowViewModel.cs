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
using EventApp.Models;
using MQTTnet;
using MQTTnet.Client;

namespace EventApp.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private readonly List<EventItem> allEvents = new();
        private IMqttClient? client;
        private MqttClientOptions? options;
        private string broker = "localhost";
        private string port = "1883";
        private string topic = "events/#";
        private string status = "Disconnected";
        private IBrush statusBrush = Brushes.Gray;
        private string severityFilter = "All";

        public ObservableCollection<EventItem> Events { get; } = new();
        public ObservableCollection<string> SeverityFilters { get; } = new() { "All", "Critical", "High", "Warning", "Info" };
        public string Broker { get => broker; set => SetProperty(ref broker, value); }
        public string Port { get => port; set => SetProperty(ref port, value); }
        public string Topic { get => topic; set => SetProperty(ref topic, value); }
        public string Status { get => status; set => SetProperty(ref status, value); }
        public IBrush StatusBrush { get => statusBrush; set => SetProperty(ref statusBrush, value); }
        public string SeverityFilter { get => severityFilter; set { if (SetProperty(ref severityFilter, value)) Refresh(); } }
        public IAsyncRelayCommand ConnectCommand { get; }
        public IRelayCommand ClearCommand { get; }

        public MainWindowViewModel()
        {
            ConnectCommand = new AsyncRelayCommand(ConnectAsync);
            ClearCommand = new RelayCommand(() => { allEvents.Clear(); Refresh(); });
        }

        private async Task ConnectAsync()
        {
            try
            {
                var brokerPort = int.TryParse(Port, out var parsedPort) ? parsedPort : 1883;
                options = new MqttClientOptionsBuilder().WithClientId($"EventAppMqtt_{Guid.NewGuid():N}").WithTcpServer(Broker, brokerPort).Build();
                client ??= new MqttFactory().CreateMqttClient();
                if (client.IsConnected) return;

                client.ConnectedAsync += async _ =>
                {
                    await client.SubscribeAsync(new MqttTopicFilterBuilder().WithTopic(Topic).Build());
                    Dispatcher.UIThread.Post(() => { Status = "Connected (MQTT)"; StatusBrush = Brushes.Green; });
                };
                client.DisconnectedAsync += _ => { Dispatcher.UIThread.Post(() => { Status = "Disconnected"; StatusBrush = Brushes.Red; }); return Task.CompletedTask; };
                client.ApplicationMessageReceivedAsync += e =>
                {
                    var raw = e.ApplicationMessage.Payload == null ? string.Empty : Encoding.UTF8.GetString(e.ApplicationMessage.Payload);
                    Dispatcher.UIThread.Post(() => AddEvent(Parse(e.ApplicationMessage.Topic ?? string.Empty, raw)));
                    return Task.CompletedTask;
                };
                await client.ConnectAsync(options);
            }
            catch (Exception ex)
            {
                Status = "Connection failed"; StatusBrush = Brushes.Red;
                AddEvent(new EventItem { Topic = "mqtt/error", Title = "MQTT connection failed", Description = ex.Message, Payload = ex.Message, Severity = "Critical", Timestamp = DateTime.Now });
            }
        }

        private EventItem Parse(string topic, string payload)
        {
            var item = new EventItem { Topic = topic, Payload = payload, Title = payload, Source = topic, Timestamp = DateTime.Now };
            try
            {
                var value = JsonSerializer.Deserialize<MqttPayload>(payload, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (value is not null) { item.Id = value.Id; item.Severity = value.Severity; item.Title = value.Title; item.Date = value.Date; item.Source = value.Source; item.Description = value.Description; }
            }
            catch (JsonException) { }
            return item;
        }

        private void AddEvent(EventItem item) { allEvents.Insert(0, item); if (allEvents.Count > 500) allEvents.RemoveAt(allEvents.Count - 1); Refresh(); }
        private void Refresh() { Events.Clear(); foreach (var item in severityFilter == "All" ? allEvents : allEvents.Where(e => e.Severity.Equals(severityFilter, StringComparison.OrdinalIgnoreCase))) Events.Add(item); }
        private sealed record MqttPayload(int Id, string Severity, string Title, string Date, string Source, string Description);
    }
}
