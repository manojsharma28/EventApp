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
                await channel.ConnectAsync();

                if (channel.State == ConnectivityState.Ready)
                {
                    Random rand = new Random();

                    // Get all values of the enum
                    Array values = System.Enum.GetValues(typeof(Severity));

                    // Pick a random index
                    Severity randomSeverity = (Severity)values.GetValue(rand.Next(values.Length));

                    var generatedMessage = new SyslogMessage
                    {
                        Severity = randomSeverity,
                        Timestamp = Timestamp.FromDateTime(DateTime.UtcNow),
                        Text = $"Syslog event from EventProcessorServer",
                        Hostname = Environment.MachineName + "_UPDATE1",
                        ApplicationName = "EventProcessorServer",
                        ProcessId = Environment.ProcessId.ToString(),
                        MessageId = $"syslogId"
                    };

                    generatorCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    var callOptions = new CallOptions(deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: generatorCts.Token);
                    await client.AddNewMessageAsync(generatedMessage, callOptions);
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
