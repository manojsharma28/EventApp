using Avalonia.Controls;
using EventApp.Grpc.ViewModels;

namespace EventApp.Grpc.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow() => InitializeComponent();

        private async void OnTableScrollChanged(object? sender, ScrollChangedEventArgs e)
        {
            if (e.Source is ScrollViewer scrollViewer &&
                scrollViewer.Offset.Y >= scrollViewer.Extent.Height - scrollViewer.Viewport.Height - 200 &&
                DataContext is MainWindowViewModel viewModel)
            {
                await viewModel.LoadOlderEventsAsync();
            }
        }
    }
}