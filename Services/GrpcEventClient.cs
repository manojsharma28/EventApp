using System;
using System.Threading;
using System.Threading.Tasks;
using EventApp.Models;
using EventApp.Protos;
using Grpc.Net.Client;

namespace EventApp.Services
{
    public class GrpcEventClient : IDisposable
    {
        private readonly GrpcChannel channel;
        private readonly EventService.EventServiceClient client;

        public GrpcEventClient(string endpoint)
        {
            channel = GrpcChannel.ForAddress(endpoint);
            client = new EventService.EventServiceClient(channel);
        }

        public async Task SubscribeAsync(string topic, Func<EventItem, Task> onEvent, CancellationToken cancellationToken)
        {
            try
            {
                using var call = client.Subscribe(new SubscribeRequest { Topic = topic }, cancellationToken: cancellationToken);
                while (await call.ResponseStream.MoveNext(cancellationToken))
                {
                    var message = call.ResponseStream.Current;
                    var item = new EventItem
                    {
                        Id = message.Id,
                        Severity = message.Severity,
                        Title = message.Title,
                        Date = message.Date,
                        Source = message.Source,
                        Description = message.Description,
                        Topic = message.Topic,
                        Payload = message.Payload,
                        Timestamp = DateTime.Now
                    };

                    await onEvent(item);
                }
            }
            catch (OperationCanceledException)
            {
                // Expected when the app disconnects.
            }
            catch (Exception)
            {
                throw;
            }
        }

        public void Dispose()
        {
            channel.Dispose();
        }
    }
}
