using System;
using System.Globalization;
using Avalonia.Media;

namespace EventApp.Grpc.Models
{

    // Changed 'Severity' from 'internal' to 'public' to fix accessibility issue
    public enum Severity
    {
        Emergency = 0,      ///< System is unusable.
        Alert = 1,         ///< Action must be taken immediately.
        Critical = 2,       ///< Critical condition.
        Error = 3,          ///< Error condition.
        Warning = 4,        ///< Warning condition.
        Notice = 5,         ///< Normal but significant condition.
        Informational = 6,  ///< Informational message.
        Debug = 7  ,         ///< Debug message.
        All = 15           ///< Debug message.
    }
    public class EventItem
    {
        public DateTime Timestamp { get; set; }
        public string Topic { get; set; } = string.Empty;
        public string Payload { get; set; } = string.Empty;

        public int Id { get; set; }
        public Severity Severity { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime Date { get; set; }// = DateTime.Now;
        public string Source { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        public string DisplayDate => Timestamp.Date == DateTime.Today ? "Today" : Timestamp.ToString("d", CultureInfo.CurrentCulture);
        public string DisplayTime => Timestamp.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

        // New property for selection
        public bool IsSelected { get; set; }
        public IBrush RowBackground => Severity switch
        {
            Severity.Critical => Brushes.IndianRed,
            Severity.Alert => Brushes.OrangeRed,
            Severity.Warning => Brushes.Goldenrod,
            Severity.Informational => Brushes.LightBlue,
            Severity.Debug => Brushes.LightGreen,
            _ => Brushes.LightGray,
        };

        public IBrush Foreground => Severity == Severity.Critical ? Brushes.White : Brushes.Black;

        public override string ToString() => $"[{Timestamp:HH:mm:ss}] {Severity} - {Title}";
    }
}
