using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EventApp.Grpc.Models;
using EventApp.Grpc.Services;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace EventApp.Grpc.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private readonly List<EventItem> allEvents = new();
        private readonly IConfiguration configuration;
        private string connectionStatusText = "Disconnected";
        private IBrush connectionBrush = Brushes.Gray;
        private string grpcEndpoint = "http://localhost:50600";
        private string grpcTopic = "events/#";
        private string searchText = string.Empty;
        private string sortMode = "Newest";
        private string lastRefreshText = "Never";
       // private string selectedSeverityFilter = "All";
        public Severity selectedSeverityFilter { get; set; }
        private SyslogGrpcClient? syslogGrpcClient;
        private CancellationTokenSource _cts;
        private bool _isMonitoring;
        private const int PageSize = 50;
        private readonly SemaphoreSlim _pageLoadLock = new(1, 1);
        private bool _hasMoreEvents = true;

        public ObservableCollection<EventItem> Events { get; } = new();
        public ObservableCollection<Severity> SeverityFilters { get; }
        public ObservableCollection<string> SortModes { get; } = new() { "Newest", "Oldest", "Severity", "Source" };
       // public ObservableCollection<string> SeverityFilters { get; } = ["All", "Critical", "High", "Warning", "Informational"];

        private string status = "Disconnected";
        private IBrush statusBrush = Brushes.Gray;
        public string ConnectionStatusText
        {
            get => connectionStatusText;
            set => SetProperty(ref connectionStatusText, value);
        }
        public string Status { get => status; set => SetProperty(ref status, value); }
        public IBrush StatusBrush { get => statusBrush; set => SetProperty(ref statusBrush, value); }
        public IBrush ConnectionBrush
        {
            get => connectionBrush;
            set => SetProperty(ref connectionBrush, value);
        }

    
        public Severity SelectedSeverityFilter
        {
            get => selectedSeverityFilter;
            set
            {
                selectedSeverityFilter = value;
               // if (SetProperty(ref selectedSeverityFilter, value))
                //{
                    RefreshFilteredEvents();
                 
                //}
            }
        }

        public string GrpcEndpoint
        {
            get => grpcEndpoint;
            set => SetProperty(ref grpcEndpoint, value);
        }

        public string GrpcTopic
        {
            get => grpcTopic;
            set => SetProperty(ref grpcTopic, value);
        }

        public string SearchText
        {
            get => searchText;
            set
            {
                if (SetProperty(ref searchText, value))
                {
                    RefreshFilteredEvents();
                }
            }
        }

        public string SortMode
        {
            get => sortMode;
            set
            {
                if (SetProperty(ref sortMode, value))
                {
                    RefreshFilteredEvents();
                }
            }
        }

        public string LastRefreshText
        {
            get => lastRefreshText;
            set => SetProperty(ref lastRefreshText, value);
        }

        private async Task SetTransientStatusMessageAsync(string message, int delayMilliseconds = 3000)
        {
            LastRefreshText = message;
            await Task.Delay(delayMilliseconds);

            if (string.Equals(LastRefreshText, message, StringComparison.Ordinal))
            {
                LastRefreshText = "Ready";
            }
        }

        //public string SeverityFilters
        //{
        //    get => selectedSeverityFilter;
        //    set => SetProperty(ref selectedSeverityFilter, value);
        //}

        public IAsyncRelayCommand ConnectCommand { get; } = null!;
        public IAsyncRelayCommand TestGrpcConnectionCommand { get; } = null!;
        public IAsyncRelayCommand ConnectSyslogCommand { get; } = null!;
        public IAsyncRelayCommand SendSyslogEventCommand { get; } = null!;
        public IAsyncRelayCommand RefreshLatestRecordsCommand { get; } = null!;
        public IRelayCommand DeleteSelectedCommand { get; } = null!;
        public IRelayCommand ClearSearchCommand { get; } = null!;
        public IAsyncRelayCommand ExportCsvCommand { get; } = null!;

        public MainWindowViewModel()
        {
            configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .Build();

            grpcEndpoint = configuration["GrpcEndpoint"] ?? grpcEndpoint;
            grpcTopic = configuration["GrpcTopic"] ?? grpcTopic;

            //ConnectSyslogCommand = new AsyncRelayCommand(ConnectSyslogAsync);
            //SendSyslogEventCommand = new AsyncRelayCommand(SendSyslogEventAsync);
            //_ = ConnectAsync();
            //DeleteSelectedCommand = new RelayCommand(DeleteSelectedEvents);
            SeverityFilters = new ObservableCollection<Severity>(
            System.Enum.GetValues(typeof(Severity)).Cast<Severity>()
        );

            SelectedSeverityFilter = Severity.All; // default selection
            SortMode = "Newest";
            syslogGrpcClient = new SyslogGrpcClient(GrpcEndpoint);
            _cts = new CancellationTokenSource();
            ConnectCommand = new AsyncRelayCommand(() => Task.CompletedTask);
            TestGrpcConnectionCommand = new AsyncRelayCommand(() => Task.CompletedTask);
            ConnectSyslogCommand = new AsyncRelayCommand(() => Task.CompletedTask);
            SendSyslogEventCommand = new AsyncRelayCommand(() => Task.CompletedTask);
            RefreshLatestRecordsCommand = new AsyncRelayCommand(RefreshLatestRecordsAsync);
            ClearSearchCommand = new RelayCommand(() => { SearchText = string.Empty; });
            ExportCsvCommand = new AsyncRelayCommand(ExportCsvAsync);
            DeleteSelectedCommand = new RelayCommand(() => { });
            StartConnectionMonitoring(_cts.Token);
            StartSyslogMonitoring();
        }

        private Task? _syslogTask;

        private void StartSyslogMonitoring()
        {
            _syslogTask = Task.Run(async () =>
            {
                try
                {
                    while (!_cts.IsCancellationRequested)
                    {
                        if (syslogGrpcClient?.connectivityState == ConnectivityState.Ready)
                        {
                            if (allEvents.Count == 0)
                            {
                                var initialEvents = await syslogGrpcClient.LoadLatestSyslogsAsync(PageSize, _cts.Token);
                                AddEvents(initialEvents);
                                if (initialEvents.Count > 0)
                                {
                                    syslogGrpcClient.SetLastCapturedEventId(initialEvents.Max(item => (long)item.Id));
                                }
                            }

                            // 1. Await the gRPC call to get your new log items
                            try
                            {
                                await syslogGrpcClient.StartReceivingSyslogsAsync(e => AddEvent(e), _cts.Token);
                            }
                            catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
                            {
                                // Stream was cancelled; reconnect on the next loop iteration.
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"Syslog monitoring error: {ex.Message}");
                            }

                            //if (newEvents != null)
                            //{
                            //    // 2. Safely lock the list and add the elements on the background thread
                            //    lock (_lockAllEvents)
                            //    {
                            //        allEvents.AddRange(newEvents);
                            //    }

                            //    // 3. (Optional) Dispatch to UI thread ONLY if you need to update a UI element
                            //    Dispatcher.UIThread.Post(() =>
                            //    {
                            //        // Example: Update total count or refresh your UI layout if not data-bound
                            //        //this.TotalCountText.Text = $"Total logs: {allEvents.Count}";
                            //    });
                            //}
                        }
                      

                        // 4. Sleep for 3 seconds before polling again
                        await Task.Delay(2000, _cts.Token);
                    }
                    
                }
                catch (OperationCanceledException)
                {
                    // Graceful exit on cancellation token trigger
                }
            });
        }

        private void AddEvent(EventItem item)
        {
            var existingIndex = allEvents.FindIndex(existing => existing.Id == item.Id);
            if (existingIndex >= 0)
            {
                allEvents[existingIndex] = item;
            }
            else
            {
                allEvents.Insert(0, item);
                if (allEvents.Count > 500)
                {
                    allEvents.RemoveAt(allEvents.Count - 1);
                }
            }

            LastRefreshText = $"{DateTime.Now:HH:mm:ss} - live update ({item.Id})";
            RefreshFilteredEvents();
        }

        private void AddEvents(IEnumerable<EventItem> items)
        {
            foreach (var item in items)
            {
                var existingIndex = allEvents.FindIndex(existing => existing.Id == item.Id);
                if (existingIndex >= 0)
                {
                    allEvents[existingIndex] = item;
                }
                else
                {
                    allEvents.Add(item);
                }
            }

            allEvents.Sort((left, right) => right.Id.CompareTo(left.Id));
            if (items.Any())
            {
                LastRefreshText = $"{DateTime.Now:HH:mm:ss} - synced {items.Count()} records";
            }
            RefreshFilteredEvents();
        }

        public async Task LoadOlderEventsAsync()
        {
            if (!_hasMoreEvents || syslogGrpcClient == null || allEvents.Count == 0 || !await _pageLoadLock.WaitAsync(0))
            {
                return;
            }

            try
            {
                var oldestId = allEvents.Min(item => (long)item.Id);
                var olderEvents = await syslogGrpcClient.LoadSyslogsBeforeAsync(oldestId, PageSize, _cts.Token);
                AddEvents(olderEvents);
                _hasMoreEvents = olderEvents.Count == PageSize && olderEvents.Any(item => item.Id > 0);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _pageLoadLock.Release();
            }
        }
        private async Task RefreshLatestRecordsAsync()
        {
            if (syslogGrpcClient == null)
            {
                return;
            }

            try
            {
                var requestedPageSize = Math.Max(PageSize, allEvents.Count > 0 ? allEvents.Count : PageSize);
                var latestEvents = await syslogGrpcClient.LoadLatestSyslogsAsync(requestedPageSize, _cts.Token);
                if (latestEvents.Count == 0)
                {
                    LastRefreshText = $"{DateTime.Now:HH:mm:ss} - no new records";
                    return;
                }

                AddEvents(latestEvents);

                if (latestEvents.Any())
                {
                    syslogGrpcClient.SetLastCapturedEventId(latestEvents.Max(item => (long)item.Id));
                }

                _ = SetTransientStatusMessageAsync($"{DateTime.Now:HH:mm:ss} - refreshed {latestEvents.Count} records");
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                LastRefreshText = $"{DateTime.Now:HH:mm:ss} - refresh failed";
                Console.WriteLine($"Refresh latest records error: {ex.Message}");
            }
        }

        private async Task ExportCsvAsync()
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop || desktop.MainWindow is null)
            {
                return;
            }

            var suggestedFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"eventapp-grpc-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            var file = await desktop.MainWindow.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export EventApp gRPC log",
                SuggestedFileName = $"eventapp-grpc-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
                SuggestedStartLocation = await desktop.MainWindow.StorageProvider.TryGetFolderFromPathAsync(Environment.GetFolderPath(Environment.SpecialFolder.Desktop)),
                DefaultExtension = "csv",
                ShowOverwritePrompt = true
            });

            if (file is null)
            {
                LastRefreshText = $"{DateTime.Now:HH:mm:ss} - export cancelled";
                return;
            }

            var filePath = file.Path.LocalPath;
            var rows = Events.Select(item =>
                $"{item.Id},{item.Timestamp:O},{item.Severity},{item.Title},{item.Source},{item.Description}");

            var csv = "Id,Timestamp,Severity,Title,Source,Description" + Environment.NewLine +
                      string.Join(Environment.NewLine, rows);

            await File.WriteAllTextAsync(filePath, csv);
            _ = SetTransientStatusMessageAsync($"{DateTime.Now:HH:mm:ss} - exported {Events.Count} records to {filePath}");
        }

        private void RefreshFilteredEvents()
        {
            var query = SearchText?.Trim();
            var filtered = allEvents.AsEnumerable();

            if (selectedSeverityFilter != Severity.All)
            {
                filtered = filtered.Where(x => x.Severity == selectedSeverityFilter);
            }

            if (!string.IsNullOrWhiteSpace(query))
            {
                filtered = filtered.Where(item =>
                    (item.Title ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (item.Source ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (item.Description ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = SortMode switch
            {
                "Oldest" => filtered.OrderBy(x => x.Id).ToList(),
                "Severity" => filtered.OrderByDescending(x => (int)x.Severity).ThenByDescending(x => x.Id).ToList(),
                "Source" => filtered.OrderBy(x => x.Source).ThenByDescending(x => x.Id).ToList(),
                _ => filtered.OrderByDescending(x => x.Id).ToList(),
            };

            Dispatcher.UIThread.Post(() =>
            {
                Events.Clear();
                foreach (var item in ordered)
                {
                    Events.Add(item);
                }
            });
        }
       // private void Refresh() { Events.Clear(); foreach (var item in severityFilter == "All" ? allEvents : allEvents.Where(e => e.Severity.Equals(severityFilter, StringComparison.OrdinalIgnoreCase))) Events.Add(item); }

        private async void StartConnectionMonitoring(CancellationToken token)
        {
            _isMonitoring = true;
            var client = syslogGrpcClient ?? throw new InvalidOperationException("Syslog client is not initialized.");

            while (_isMonitoring && !token.IsCancellationRequested)
            {
                try
                {
                    // 1. Proactively force the channel to check its connection with a 10s timeout
                    await client.channel.ConnectAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);

                    // 2. Fetch the state and immediately update your Avalonia UI properties
                    ConnectivityState state = client.channel.State;
                    client.connectivityState = state;
                    UpdateUiStatus(state);
                    await Task.Delay(3000, token);

                    // 3. FIXED: Instead of blocking forever waiting for a state transition, 
                    // use a short, safe timeout. If the state doesn't change in 3 seconds, 
                    // the exception is caught, and the loop reruns ConnectAsync to re-verify.
                    //  await client.channel.WaitForStateChangedAsync(state, token).WaitAsync(TimeSpan.FromSeconds(3), token);
                }
                catch (TimeoutException)
                {
                    // This is expected! It means the state didn't change in 3 seconds.
                    // We break out of the inner block so the loop can ping the server again.
                    Dispatcher.UIThread.Post(() =>
                    {
                        // Execute your UI assignment block smoothly
                        if (syslogGrpcClient != null)
                        {
                            UpdateUiStatus(syslogGrpcClient.channel.State);
                        }
                    });
                  
                }
                catch (OperationCanceledException)
                {
                    // Handles token cancellation gracefully when closing the app
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    // Handles underlying network sockets failing or missing routes
                    UpdateUiStatus(ConnectivityState.TransientFailure);

                    try
                    {
                        // Wait a few seconds before trying to reconnect to avoid spamming the CPU
                        await Task.Delay(3000, token);
                    }
                    catch (TaskCanceledException) { break; }
                }
            }
        }



        private void UpdateUiStatus(ConnectivityState state)
        {

                switch (state)
                {
                    case ConnectivityState.Ready:
                    ConnectionBrush = Brushes.Green;
                    ConnectionStatusText = "Connected";
                        break;

                    case ConnectivityState.Connecting:
                        ConnectionBrush = Brushes.Orange;
                        ConnectionStatusText = "Connecting...";
                        break;

                    case ConnectivityState.TransientFailure:
                        ConnectionBrush = Brushes.Red;
                        ConnectionStatusText = "Connection Failed";
                        break;

                    case ConnectivityState.Shutdown:
                        ConnectionBrush = Brushes.DarkRed;
                        ConnectionStatusText = "Disconnected";
                        break;

                    default:
                        ConnectionBrush = Brushes.Gray;
                        ConnectionStatusText = "Idle";
                        break;
                }

            Dispatcher.UIThread.Post(() =>
            {
                // Execute your UI assignment block smoothly
                { Status = ConnectionStatusText; StatusBrush = ConnectionBrush; }
            });

        }
    }
      
    
}