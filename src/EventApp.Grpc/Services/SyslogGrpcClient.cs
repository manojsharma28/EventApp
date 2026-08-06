using EventApp.Grpc.Models;
using Grpc.Core;
using Grpc.Net.Client;
using Syslog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static Microsoft.IO.RecyclableMemoryStreamManager;

namespace EventApp.Grpc.Services
{
    public class SyslogGrpcClient : IDisposable
    {
        public readonly GrpcChannel channel;
        private readonly SyslogService.SyslogServiceClient client;
        private readonly CancellationTokenSource cts = new CancellationTokenSource();
        private Task? subscriptionTask;
        private readonly object subscriptionLock = new object();
        private bool disposed;
        private readonly string endpoint = "https://localhost:500600";
        public ConnectivityState connectivityState;

        private long lastEventId = 0; // Track the last event ID received
        private long currentEventId = 0; // Track the current event ID being processed;

        public SyslogGrpcClient(string grpcendPoint)
        {
            channel = GrpcChannel.ForAddress(grpcendPoint ?? endpoint);
            client =  new SyslogService.SyslogServiceClient(channel);

        }



        public async Task GetLastEvent()
        {
            try
            {
                var request = new SyslogFilter { };
                CallOptions callOptions = new CallOptions(deadline: DateTime.UtcNow.AddSeconds(5));
                var lastEvent = client.GetLastEvent( new Google.Protobuf.WellKnownTypes.Empty { }, callOptions);
              // return lastEvent.Identity;
              currentEventId = lastEvent.Identity;

            }
            catch (Exception)
            {

                throw;
            }
        }


        private readonly object _lockAllEvents = new object();
        // 1. Signature changed to Task. It runs continuously until cancelled.
        public async Task StartReceivingSyslogsAsync(Action<EventItem> oEvent, CancellationToken cancellationToken)
        {

          
                await GetLastEvent();
              //  currentEventId = lastEventId;
          
            if(currentEventId == lastEventId)
            {
                return; // No new events to process, exit early.
            }

            var request = new SyslogFilter { Offset= (ulong)lastEventId, Count= (uint)(currentEventId -lastEventId) };
           // List<EventItem> allEvents = new List<EventItem>();
           lastEventId = currentEventId;

            try
            {
                // 2. Open the streaming connection
                using var streamingCall = client.GetSyslog(request, cancellationToken: cancellationToken);
                Console.WriteLine("gRPC Syslog stream established. Waiting for logs...");

                // 3. This loop stays open and processes logs instantly as they arrive
                await foreach (SyslogMessage log in streamingCall.ResponseStream.ReadAllAsync(cancellationToken))
                {
                    var eventItem = MapSyslogMessageToEventItem(log);

                    // 4. Safely thread-lock and add to your background collection instantly
                    lock (_lockAllEvents)
                    {
                        oEvent?.Invoke(eventItem);
                        //oEvent(eventItem);
                      //  allEvents.Add(eventItem);
                    }

                    // 5. Optional: If using an ObservableCollection for an Avalonia UI List, 
                    // dispatch it to the main thread like this instead of the lock block:
                    /*
                    Dispatcher.UIThread.Post(() => {
                        allEvents.Add(eventItem);
                    });
                    */
                }
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
            {
                Console.WriteLine("Syslog stream reading was cancelled gracefully.");
            }
            catch (RpcException ex)
            {
                Console.WriteLine($"gRPC error while streaming logs: {ex.Status.Detail} (Code: {ex.StatusCode})");
                throw; // Throw to trigger your connection monitoring retry logic
            }
            catch (Exception ex)
            {
                Console.WriteLine($"General error consuming syslog stream: {ex.Message}");
                throw;
            }
        }



        public EventItem MapSyslogMessageToEventItem(SyslogMessage log)
        {
            // Implement your logic to handle the incoming syslog message.
            // For example, you could log it to the console, store it in a database, or update a UI component.
            EventItem eventItem = new EventItem
            {
                Timestamp = log.Timestamp.ToDateTime(),
                Severity = log.Severity.ToString(),
                 Source = log.ApplicationName,
                Description = log.Text,
                Title = log.Hostname
            };

            Console.WriteLine($"[{log.Timestamp}] {log.Severity} - {log.ApplicationName}: {log.Text}");
            return eventItem;

            
        }

        public async Task ConnectAndSubscribeAsync(Func<SyslogMessage, Task> onMessageReceived)
        {
            //lock (subscriptionLock)
            //{
            //    if (subscriptionTask != null && !subscriptionTask.IsCompleted)
            //    {
            //        throw new InvalidOperationException("Already subscribed.");
            //    }
            //    subscriptionTask = SubscribeAsync(onMessageReceived, cts.Token);
            //}
            //await subscriptionTask;
        }

        //private async Task? SubscribeAsync(Func<SyslogMessage, Task> onMessageReceived, CancellationToken token)
        //{
        //    _ = client.GetSyslog(new SyslogFilter(), cancellationToken: token).ResponseStream.MoveNext(token);
        //}

        public void Dispose()
        {
            channel.Dispose();
        }
    }
}
