using CommunityToolkit.Mvvm.Input;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Logging;
using Syslog;
using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace EventSender.Grpc.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        public string Greeting { get; } = "Welcome to Avalonia!";

        private string _message = string.Empty;
        private string _response = string.Empty;
        private string grpcEndpoint = "http://localhost:50600";
        public readonly GrpcChannel channel;
        private readonly SyslogService.SyslogServiceClient client;
        private readonly CancellationTokenSource cts = new CancellationTokenSource();
        private static CancellationTokenSource? generatorCts;
        public IAsyncRelayCommand SendEventCommand { get; }
       public MainWindowViewModel()
        {
            
            channel = GrpcChannel.ForAddress(grpcEndpoint);
            client = new SyslogService.SyslogServiceClient(channel);

            channel.ConnectAsync().Wait();
            SendEventCommand = new AsyncRelayCommand(SendEventAsync);
        }

        private async Task SendEventAsync()
        {
            try
            {
                if (channel.State == ConnectivityState.Ready)
                {
                    var generatedMessage = new SyslogMessage
                    {
                       // Identity = Interlocked.Increment(ref eventId),
                        Severity = Severity.Informational,
                        Timestamp = Timestamp.FromDateTime(DateTime.UtcNow),
                        Text = $"Syslog event from EventProcessorServer",
                        Hostname = Environment.MachineName +"_UPDATE1",
                        ApplicationName = "EventProcessorServer",
                        ProcessId = Environment.ProcessId.ToString(),
                        MessageId = $"syslogId"
                    };
                    generatorCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    CallOptions callOptions = new CallOptions(cancellationToken: generatorCts.Token);
                    await Task.Run(async () =>
                    {
                        await client.AddNewMessageAsync(generatedMessage, callOptions);
                    });
                }
                else
                {
                    await channel.ConnectAsync();
                }
            }
            catch(Exception ex)
            {

            }
            finally
            {
                // Forces WPF/MAUI to re-enable the button
                SendEventCommand.NotifyCanExecuteChanged();
            }
        }
    }
}
