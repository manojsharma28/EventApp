using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EventApp.Grpc.Models;
using EventApp.Grpc.Services;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace EventApp.Grpc.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private readonly List<EventItem> allEvents = new();
        private readonly object _lockAllEvents = new();
        private string connectionStatusText = "Disconnected";
        private IBrush connectionBrush = Brushes.Gray;
        private string mqttBroker = "localhost";
        private string mqttPort = "1883";
        private string mqttTopic = "events/#";
        private string grpcEndpoint = "http://localhost:50600";
       // private string selectedSeverityFilter = "All";
        public Severity selectedSeverityFilter { get; set; }
        private SyslogGrpcClient? syslogGrpcClient;
        private CancellationTokenSource _cts;
        private System.Threading.CancellationTokenSource? syslogCts;
        private bool _isMonitoring;
        private const int PageSize = 50;
        private readonly SemaphoreSlim _pageLoadLock = new(1, 1);
        private bool _hasMoreEvents = true;

        public ObservableCollection<EventItem> Events { get; } = new();
        public ObservableCollection<Severity> SeverityFilters { get; }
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

        //public string SeverityFilters
        //{
        //    get => selectedSeverityFilter;
        //    set => SetProperty(ref selectedSeverityFilter, value);
        //}

        public IAsyncRelayCommand ConnectCommand { get; }
        public IAsyncRelayCommand TestGrpcConnectionCommand { get; }
        public IAsyncRelayCommand ConnectSyslogCommand { get; }
        public IAsyncRelayCommand SendSyslogEventCommand { get; }
        public IAsyncRelayCommand RefreshLatestRecordsCommand { get; }
        public IRelayCommand DeleteSelectedCommand { get; }

        public MainWindowViewModel()
        {
            //ConnectSyslogCommand = new AsyncRelayCommand(ConnectSyslogAsync);
            //SendSyslogEventCommand = new AsyncRelayCommand(SendSyslogEventAsync);
            //_ = ConnectAsync();
            //DeleteSelectedCommand = new RelayCommand(DeleteSelectedEvents);
            SeverityFilters = new ObservableCollection<Severity>(
            System.Enum.GetValues(typeof(Severity)).Cast<Severity>()
        );

            SelectedSeverityFilter = Severity.All; // default selection
            syslogGrpcClient = new SyslogGrpcClient(GrpcEndpoint);
            _cts = new CancellationTokenSource();
            RefreshLatestRecordsCommand = new AsyncRelayCommand(RefreshLatestRecordsAsync);
            StartConnectionMonitoring(_cts.Token);
            StartSyslogMonitoring();
        }

        private Task _syslogTask;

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
            allEvents.Insert(0, item);
            if (allEvents.Count > 500)
            {
                allEvents.RemoveAt(allEvents.Count - 1);
            }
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
                    return;
                }

                AddEvents(latestEvents);

                if (latestEvents.Any())
                {
                    syslogGrpcClient.SetLastCapturedEventId(latestEvents.Max(item => (long)item.Id));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Refresh latest records error: {ex.Message}");
            }
        }

        private void RefreshFilteredEvents()
        {
            var filtered = selectedSeverityFilter == Severity.All
                ? allEvents.ToList()
                : allEvents.Where(x =>  x.Severity == selectedSeverityFilter).ToList();

            Dispatcher.UIThread.Post(() =>
            {
                Events.Clear();
                foreach (var item in filtered)
                {
                    Events.Add(item);
                }
            });
        }
       // private void Refresh() { Events.Clear(); foreach (var item in severityFilter == "All" ? allEvents : allEvents.Where(e => e.Severity.Equals(severityFilter, StringComparison.OrdinalIgnoreCase))) Events.Add(item); }

        private async void StartConnectionMonitoring(CancellationToken token)
        {
            _isMonitoring = true;

            while (_isMonitoring && !token.IsCancellationRequested)
            {
                try
                {
                    // 1. Proactively force the channel to check its connection with a 10s timeout
                    await syslogGrpcClient.channel.ConnectAsync(token).WaitAsync(TimeSpan.FromSeconds(10), token);

                    // 2. Fetch the state and immediately update your Avalonia UI properties
                    ConnectivityState state = syslogGrpcClient.channel.State;
                    syslogGrpcClient.connectivityState = state;
                    UpdateUiStatus(state);
                    await Task.Delay(3000, token);

                    // 3. FIXED: Instead of blocking forever waiting for a state transition, 
                    // use a short, safe timeout. If the state doesn't change in 3 seconds, 
                    // the exception is caught, and the loop reruns ConnectAsync to re-verify.
                    //  await syslogGrpcClient.channel.WaitForStateChangedAsync(state, token).WaitAsync(TimeSpan.FromSeconds(3), token);
                }
                catch (TimeoutException)
                {
                    // This is expected! It means the state didn't change in 3 seconds.
                    // We break out of the inner block so the loop can ping the server again.
                    Dispatcher.UIThread.Post(() =>
                    {
                        // Execute your UI assignment block smoothly
                        UpdateUiStatus(syslogGrpcClient.channel.State);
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