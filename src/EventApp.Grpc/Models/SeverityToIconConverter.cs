using Avalonia.Data.Converters;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventApp.Grpc.Models
{
    using Avalonia.Media.Imaging;
    using Avalonia.Platform;

    public class SeverityToIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Severity severity)
            {
                string uri = severity switch
                {
                    Severity.Critical => "avares://EventApp.Grpc/Assets/critical.png",
                    Severity.Warning => "avares://EventApp.Grpc/Assets/warning.png",
                    Severity.Emergency => "avares://EventApp.Grpc/Assets/warning.png",
                    Severity.Informational => "avares://EventApp.Grpc/Assets/info.png",
                    _ => "avares://EventApp.Grpc/Assets/default.png"
                };

                // Use AssetLoader to open embedded resource
                var stream = AssetLoader.Open(new Uri(uri));
                return new Bitmap(stream);
            }

            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

}
