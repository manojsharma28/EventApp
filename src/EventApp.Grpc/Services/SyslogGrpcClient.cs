using EventApp.Grpc.Models;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;
using Syslog;
using System;
using System.Collections.Generic;
using System.Linq;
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
        private readonly string endpoint = "http://localhost:50600";
        public ConnectivityState connectivityState;
        private long lastCapturedEventId = 0;

        public SyslogGrpcClient(string grpcendPoint)
        {
            channel = GrpcChannel.ForAddress(grpcendPoint ?? endpoint);
            client = new SyslogService.SyslogServiceClient(channel);
        }

        public async Task EnsureConnectedAsync(CancellationToken cancellationToken)
        {
            if (channel.State == ConnectivityState.Ready)
            {
                return;
            }

            await channel.ConnectAsync(cancellationToken);
        }

        public async Task StartReceivingSyslogsAsync(Action<EventItem> oEvent, CancellationToken cancellationToken)
        {
            await EnsureConnectedAsync(cancellationToken);

            try
            {
                var latestEvent = await client.GetLastEventAsync(new Empty(), cancellationToken: cancellationToken);
                if (latestEvent == null || latestEvent.Identity <= lastCapturedEventId)
                {
                    return;
                }

                var request = new SyslogFilter
                {
                    FromId = lastCapturedEventId +1,
                    
                    Count = (uint)(latestEvent.Identity - lastCapturedEventId)
                };

                using var streamingCall = client.GetSyslog(request, cancellationToken: cancellationToken);
                Console.WriteLine("gRPC Syslog stream established. Waiting for logs...");

                await foreach (SyslogMessage log in streamingCall.ResponseStream.ReadAllAsync(cancellationToken))
                {
                    var eventItem = MapSyslogMessageToEventItem(log);
                    oEvent?.Invoke(eventItem);
                    lastCapturedEventId = log.Identity;
                }
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
            {
                Console.WriteLine("Syslog stream reading was cancelled gracefully.");
            }
            catch (RpcException ex)
            {
                Console.WriteLine($"gRPC error while streaming logs: {ex.Status.Detail} (Code: {ex.StatusCode})");
                throw;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"General error consuming syslog stream: {ex.Message}");
                throw;
            }
        }

        public void SetLastCapturedEventId(long eventId) => lastCapturedEventId = Math.Max(lastCapturedEventId, eventId);

        public Task<IReadOnlyList<EventItem>> LoadLatestSyslogsAsync(int pageSize, CancellationToken cancellationToken)
        {
            return LoadSyslogsAsync(0, pageSize, cancellationToken);
        }

        public Task<IReadOnlyList<EventItem>> LoadSyslogsBeforeAsync(long beforeId, int pageSize, CancellationToken cancellationToken)
        {
            var fromId = Math.Max(1, beforeId - pageSize);
            return LoadSyslogsAsync(fromId, (int)Math.Max(0, beforeId - fromId), cancellationToken);
        }

        private async Task<IReadOnlyList<EventItem>> LoadSyslogsAsync(long fromId, int pageSize, CancellationToken cancellationToken)
        {
            await EnsureConnectedAsync(cancellationToken);

            var latestEvent = await client.GetLastEventAsync(new Empty(), cancellationToken: cancellationToken);
            if (latestEvent == null || latestEvent.Identity < 1 || pageSize <= 0)
            {
                return Array.Empty<EventItem>();
            }

            var firstId = fromId > 0 ? fromId : Math.Max(1, latestEvent.Identity - pageSize + 1);
            var count = (uint)Math.Min(pageSize, latestEvent.Identity - firstId + 1);
            if (count == 0)
            {
                return Array.Empty<EventItem>();
            }

            var request = new SyslogFilter { FromId = firstId, Count = count };
            var events = new List<EventItem>((int)count);
            using var streamingCall = client.GetSyslog(request, cancellationToken: cancellationToken);
            await foreach (var log in streamingCall.ResponseStream.ReadAllAsync(cancellationToken))
            {
                events.Add(MapSyslogMessageToEventItem(log));
            }

            return events.OrderByDescending(item => item.Id).ToList();
        }



        public EventItem MapSyslogMessageToEventItem(SyslogMessage log)
        {
            // Implement your logic to handle the incoming syslog message.
            // For example, you could log it to the console, store it in a database, or update a UI component.
            EventItem eventItem = new EventItem
            {
                Id = (int)log.Identity,
                Timestamp = log.Timestamp.ToDateTime(),
                Severity = (Models.Severity)log.Severity,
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
