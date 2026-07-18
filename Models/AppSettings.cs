using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EventApp.Models
{
    public enum TransportMode
    {
        Mqtt,
        Grpc
    }

    public class AppSettings
    {
        public TransportMode TransportMode { get; set; } = TransportMode.Mqtt;
        public string MqttBroker { get; set; } = "localhost";
        public string MqttPort { get; set; } = "1883";
        public string MqttTopic { get; set; } = "events/#";
        public string GrpcEndpoint { get; set; } = "http://localhost:5001";

        public static AppSettings Load()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            try
            {
                var json = File.ReadAllText(path);
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                options.Converters.Add(new JsonStringEnumConverter());

                return JsonSerializer.Deserialize<AppSettings>(json, options) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }
    }
}
