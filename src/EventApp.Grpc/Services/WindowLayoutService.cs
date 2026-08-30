using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace EventApp.Grpc.Services
{
    public class WindowLayoutSettings
    {
        public double Left { get; set; } = 100;
        public double Top { get; set; } = 100;
        public double Width { get; set; } = 1100;
        public double Height { get; set; } = 650;
        public Dictionary<string, double> ColumnWidths { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static class WindowLayoutService
    {
        private static string GetSettingsPath()
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EventApp.Grpc");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "window-layout.json");
        }

        public static WindowLayoutSettings Load()
        {
            var settings = new WindowLayoutSettings();
            var path = GetSettingsPath();

            try
            {
                if (!File.Exists(path))
                {
                    return settings;
                }

                var json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return settings;
                }

                var loaded = JsonSerializer.Deserialize<WindowLayoutSettings>(json);
                if (loaded != null)
                {
                    return loaded;
                }
            }
            catch
            {
                // Ignore invalid/corrupt layout files and fall back to defaults.
            }

            return settings;
        }

        public static void Save(WindowLayoutSettings settings)
        {
            var path = GetSettingsPath();
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
    }
}
