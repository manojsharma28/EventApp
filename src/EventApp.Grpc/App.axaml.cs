using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using EventApp.Grpc.ViewModels;
using EventApp.Grpc.Services;
using EventApp.Grpc.Views;

namespace EventApp.Grpc
{
    public partial class App : Application
    {
        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = new MainWindow { DataContext = new MainWindowViewModel() };
            base.OnFrameworkInitializationCompleted();
        }
    }
}
