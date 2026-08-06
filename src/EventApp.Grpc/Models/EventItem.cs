using System;
using Avalonia.Media;

namespace EventApp.Grpc.Models
{
    public class EventItem
    {
        public DateTime Timestamp { get; set; }
        public string Topic { get; set; } = string.Empty;
        public string Payload { get; set; } = string.Empty;

        public int Id { get; set; }
        public string Severity { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        // New property for selection
        public bool IsSelected { get; set; }
        public IBrush RowBackground => Severity?.ToLowerInvariant() switch
        {
            "critical" => Brushes.IndianRed,
            "high" => Brushes.OrangeRed,
            "warning" => Brushes.Goldenrod,
            "info" => Brushes.LightBlue,
            "informational" => Brushes.LightGreen,
            _ => Brushes.LightGray,
        };

        public IBrush Foreground => Severity?.ToLowerInvariant() == "critical" ? Brushes.White : Brushes.Black;

        public override string ToString() => $"[{Timestamp:HH:mm:ss}] {Severity} - {Title}";
    }
}
