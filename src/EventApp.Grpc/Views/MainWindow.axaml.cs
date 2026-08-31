using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using EventApp.Grpc.Services;
using EventApp.Grpc.ViewModels;

namespace EventApp.Grpc.Views
{
    public partial class MainWindow : Window
    {
        private readonly WindowLayoutSettings _layoutSettings;

        public MainWindow()
        {
            InitializeComponent();
            _layoutSettings = WindowLayoutService.Load();

            Width = _layoutSettings.Width;
            Height = _layoutSettings.Height;
            Position = new PixelPoint((int)_layoutSettings.Left, (int)_layoutSettings.Top);

            this.Opened += OnOpened;
            this.Closed += OnClosed;
            this.SizeChanged += OnSizeChanged;
        }

        private void OnOpened(object? sender, EventArgs e)
        {
            UpdateHeaderLayout();

            if (DataContext is MainWindowViewModel viewModel)
            {
                var tableView = this.FindControl<TableView>("EventsTableView");
                if (tableView != null)
                {
                    RestoreColumnWidths(tableView);
                }
            }
        }

        private void OnSizeChanged(object? sender, SizeChangedEventArgs e)
        {
            UpdateHeaderLayout();
        }

        private void UpdateHeaderLayout()
        {
            var endpointTopicPanel = this.FindControl<StackPanel>("EndpointTopicPanel");
            if (endpointTopicPanel is not null)
            {
                endpointTopicPanel.IsVisible = WindowState == WindowState.Maximized;
            }
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            _layoutSettings.Left = Position.X;
            _layoutSettings.Top = Position.Y;
            _layoutSettings.Width = Width;
            _layoutSettings.Height = Height;

            var tableView = this.FindControl<TableView>("EventsTableView");
            if (tableView != null)
            {
                _layoutSettings.ColumnWidths = GetColumnWidths(tableView);
            }

            WindowLayoutService.Save(_layoutSettings);
        }

        private static Dictionary<string, double> GetColumnWidths(TableView tableView)
        {
            var widths = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in tableView.Columns)
            {
                if (column.Header is string header && !string.IsNullOrWhiteSpace(header))
                {
                    widths[header] = column.Width.Value;
                }
            }
            return widths;
        }

        private void RestoreColumnWidths(TableView tableView)
        {
            if (_layoutSettings.ColumnWidths == null || _layoutSettings.ColumnWidths.Count == 0)
            {
                return;
            }

            foreach (var column in tableView.Columns)
            {
                if (column.Header is string header &&
                    _layoutSettings.ColumnWidths.TryGetValue(header, out var savedWidth) &&
                    savedWidth > 0)
                {
                    column.Width = new GridLength(savedWidth);
                }
            }
        }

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