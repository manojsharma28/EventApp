using System;
using Avalonia;

namespace EventApp
{
    internal sealed class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            //if (args.Length > 0 && string.Equals(args[0], "--grpc-server", StringComparison.OrdinalIgnoreCase))
            //{
            //    _ = GrpcSampleServer.RunAsync();
            //    Console.WriteLine("gRPC sample server started. Press Enter to exit.");
            //    Console.ReadLine();
            //    return;
            //}

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }

        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
#if DEBUG
                .WithDeveloperTools()
#endif
                .WithInterFont()
                .LogToTrace();
    }
}
