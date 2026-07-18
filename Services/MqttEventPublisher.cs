using System;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MQTTnet;
using MQTTnet.Client;

namespace EventApp.Services
{
    public class MqttEventPublisher
    {
        private readonly IMqttClient mqttClient;
        private readonly string brokerAddress;
        private readonly int brokerPort;

        public MqttEventPublisher(string brokerAddress = "localhost", int brokerPort = 1883)
        {
            this.brokerAddress = brokerAddress;
            this.brokerPort = brokerPort;
            this.mqttClient = new MqttFactory().CreateMqttClient();
        }

        /// <summary>
        /// Publish an event message to MQTT broker
        /// </summary>
        public async Task PublishEventAsync(string topic, int id, string severity, string title, 
            string date, string source, string description)
        {
            try
            {
                if (!mqttClient.IsConnected)
                {
                    var options = new MqttClientOptionsBuilder()
                        .WithTcpServer(brokerAddress, brokerPort)
                        .Build();

                    await mqttClient.ConnectAsync(options);
                }

                var payload = new
                {
                    Id = id,
                    Severity = severity,
                    Title = title,
                    Date = date,
                    Source = source,
                    Description = description
                };

                var json = JsonSerializer.Serialize(payload);
                var message = new MqttApplicationMessageBuilder()
                    .WithTopic(topic)
                    .WithPayload(Encoding.UTF8.GetBytes(json))
                    .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
                    .Build();

                await mqttClient.PublishAsync(message);
                Console.WriteLine($"[Publisher] Event published to {topic}: {title}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Publisher] Failed to publish event: {ex.Message}");
                throw;
            }
        }

        public async Task DisconnectAsync()
        {
            if (mqttClient?.IsConnected == true)
            {
                await mqttClient.DisconnectAsync();
            }
        }
    }

    // Usage example class
    public class PublisherExamples
    {
        public static async Task SendTestEventsAsync()
        {
            var publisher = new MqttEventPublisher("localhost", 1883);

            try
            {
                // Send multiple test events
                var events = new[]
                {
                    ("events/app", 1, "Info", "Application Started", "Database connection initialized"),
                    ("events/database", 2, "Critical", "Database Error", "Connection timeout - unable to reach database server"),
                    ("events/security", 3, "High", "Authentication Failed", "Invalid credentials from IP 192.168.1.100"),
                    ("events/app", 4, "Warning", "Low Memory", "Application memory usage exceeds 80% threshold"),
                    ("events/api", 5, "Info", "API Request", "Successfully processed user request")
                };

                foreach (var (topic, id, severity, title, description) in events)
                {
                    await publisher.PublishEventAsync(
                        topic: topic,
                        id: id,
                        severity: severity,
                        title: title,
                        date: DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        source: topic.Split('/')[1],
                        description: description
                    );

                    await Task.Delay(500); // Small delay between messages
                }

                Console.WriteLine("All test events published successfully!");
            }
            finally
            {
                await publisher.DisconnectAsync();
            }
        }
    }
}
