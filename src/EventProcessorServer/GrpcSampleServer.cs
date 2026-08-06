using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EventApp.Protos;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Syslog;

namespace EventProcessorServer
{
    public class SyslogServiceImpl : SyslogService.SyslogServiceBase
    {
        private static readonly object SubscriberLock = new object();
        private static readonly List<IServerStreamWriter<SyslogMessage>> Subscribers = new();
        private static Task? generatorTask;
        private static CancellationTokenSource? generatorCts;
        private static int eventId;

        public override async Task GetSyslog(SyslogFilter request, IServerStreamWriter<SyslogMessage> responseStream, ServerCallContext context)
        {
            Console.WriteLine("[Server] Client subscribed to syslog stream");
            AddSubscriber(responseStream);
            StartGenerator();

            try
            {
                await Task.Delay(Timeout.Infinite, context.CancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Expected when client disconnects.
            }
            finally
            {
                RemoveSubscriber(responseStream);
                Console.WriteLine("[Server] Client disconnected from syslog stream");
            }
        }

        public override Task<Empty> AddNewMessage(SyslogMessage request, ServerCallContext context)
        {
            Console.WriteLine($"[Server] Received syslog message: {request.Text}");
            Broadcast(request);
            return Task.FromResult(new Empty());
        }

        private static void AddSubscriber(IServerStreamWriter<SyslogMessage> subscriber)
        {
            lock (SubscriberLock)
            {
                Subscribers.Add(subscriber);
            }
        }

        private static void RemoveSubscriber(IServerStreamWriter<SyslogMessage> subscriber)
        {
            lock (SubscriberLock)
            {
                Subscribers.Remove(subscriber);
            }
        }

        private static void Broadcast(SyslogMessage message)
        {
            List<IServerStreamWriter<SyslogMessage>> subscribersCopy;
            lock (SubscriberLock)
            {
                subscribersCopy = Subscribers.ToList();
            }

            foreach (var subscriber in subscribersCopy)
            {
                _ = SendMessageToSubscriberAsync(subscriber, message);
            }
        }

        private static async Task SendMessageToSubscriberAsync(IServerStreamWriter<SyslogMessage> subscriber, SyslogMessage message)
        {
            try
            {
                await subscriber.WriteAsync(message);
            }
            catch
            {
                RemoveSubscriber(subscriber);
            }
        }

        private static void StartGenerator()
        {
            if (generatorTask != null)
            {
                return;
            }

            generatorCts = new CancellationTokenSource();
            generatorTask = Task.Run(async () =>
            {
                try
                {
                    while (!generatorCts.Token.IsCancellationRequested)
                    {
                        await Task.Delay(2000, generatorCts.Token);
                        var generatedMessage = new SyslogMessage
                        {
                            Identity = Interlocked.Increment(ref eventId),
                            Severity = Severity.Informational,
                            Timestamp = Timestamp.FromDateTime(DateTime.UtcNow),
                            Text = $"Syslog event #{eventId} from EventProcessorServer",
                            Hostname = Environment.MachineName,
                            ApplicationName = "EventProcessorServer",
                            ProcessId = Environment.ProcessId.ToString(),
                            MessageId = $"syslog-{eventId}"
                        };

                        Broadcast(generatedMessage);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Generator stopped.
                }
            }, generatorCts.Token);
        }
    }

    public class EventServiceImpl : EventService.EventServiceBase
    {
        public override async Task Subscribe(SubscribeRequest request, IServerStreamWriter<EventApp.Protos.EventMessage> responseStream, ServerCallContext context)
        {
            Console.WriteLine($"[Server] Client subscribed to topic: {request.Topic}");

            try
            {
                int eventId = 0;
                string[] severities = { "Info", "Warning", "Critical", "High", "Low" };
                string[] sources = { "Database", "API", "Cache", "Queue", "Service" };
                string[] titles = { "Data Synchronized", "Connection Established", "Operation Completed", "Error Occurred", "Resource Available" };

                while (!context.CancellationToken.IsCancellationRequested)
                {
                    eventId++;
                    var severity = severities[eventId % severities.Length];
                    var source = sources[eventId % sources.Length];
                    var title = titles[eventId % titles.Length];

                    var message = new EventApp.Protos.EventMessage
                    {
                        Id = eventId,
                        Severity = severity,
                        Title = $"{title} #{eventId}",
                        Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        Source = source,
                        Description = $"Event {eventId} from gRPC server - {source} service",
                        Topic = request.Topic,
                        Payload = $"{{\"timestamp\": \"{DateTime.UtcNow:O}\", \"count\": {eventId}}}"
                    };

                    await responseStream.WriteAsync(message);
                    Console.WriteLine($"[Server] Sent event {eventId}: {title} ({severity})");
                    await Task.Delay(2000, context.CancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine($"[Server] Client disconnected from topic: {request.Topic}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Server] Error: {ex.Message}");
            }
        }
    }

    public class GrpcSampleServer
    {
        public static async Task RunAsync(string url = "http://localhost:5001")
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                throw new ArgumentException("Invalid gRPC endpoint.", nameof(url));
            }

            var server = new Grpc.Core.Server
            {
                Services =
                {
                    EventService.BindService(new EventServiceImpl()),
                    SyslogService.BindService(new SyslogServiceImpl())
                },
                Ports = { new ServerPort(uri.Host, uri.Port, ServerCredentials.Insecure) }
            };

            server.Start();
            Console.WriteLine($"gRPC server is running at {url}");
            Console.WriteLine("Press Enter to stop the server.");
            Console.ReadLine();
            await server.ShutdownAsync();
        }
    }
}
