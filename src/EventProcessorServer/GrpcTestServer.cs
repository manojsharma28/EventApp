// This is a simple gRPC server implementation for testing
// To run this as a standalone server, you'll need to:
// 1. Create a new Console App (.NET 8.0)
// 2. Add Grpc.AspNetCore package
// 3. Copy this file and the Protos folder
// 4. Run: dotnet run

// For now, use this simplified version for quick testing:

using System;
using System.Threading.Tasks;
using EventApp.Protos;
using Grpc.Core;

namespace EventApp.Server
{
    public class EventServiceImpl : EventService.EventServiceBase
    {
        public override async Task Subscribe(SubscribeRequest request, IServerStreamWriter<EventMessage> responseStream, ServerCallContext context)
        {
            Console.WriteLine($"[Server] Client subscribed to topic: {request.Topic}");

            try
            {
                // Send 5 test events
                for (int i = 1; i <= 5; i++)
                {
                    if (context.CancellationToken.IsCancellationRequested)
                        break;

                    var message = new EventMessage
                    {
                        Id = i,
                        Severity = i % 2 == 0 ? "High" : "Info",
                        Title = $"Test Event {i}",
                        Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        Source = "GrpcTestServer",
                        Description = $"Sample test message #{i} from gRPC server",
                        Topic = request.Topic,
                        Payload = $"{{\"data\": \"test_{i}\", \"timestamp\": \"{DateTime.UtcNow:O}\"}}"
                    };

                    await responseStream.WriteAsync(message);
                    Console.WriteLine($"[Server] Sent event {i}");
                    await Task.Delay(1000); // 1 second between events
                }

                Console.WriteLine("[Server] Stream completed");
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("[Server] Client cancelled subscription");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Server] Error: {ex.Message}");
                throw;
            }
        }
    }

    // NOTE: This class is for reference. To run a real gRPC server, use GrpcAspNetCoreServer instead
    public class GrpcTestServerRunner
    {
        public static string GetServerInstructions()
        {
            return @"
=== gRPC Test Server Instructions ===

To test the gRPC connection, you have two options:

OPTION 1: Using grpcurl (Recommended for testing)
-------------------------------------------------
1. Install grpcurl: https://github.com/fullstorydev/grpcurl
2. Download and run a test gRPC server or use a mock service

OPTION 2: Create a dedicated gRPC server project
-------------------------------------------------
1. Create new Console App (.NET 8):
   dotnet new console -n GrpcServer
   
2. Add packages:
   cd GrpcServer
   dotnet add package Grpc.AspNetCore
   dotnet add package Google.Protobuf
   dotnet add package Grpc.Tools
   
3. Copy the Protos folder from EventApp to GrpcServer

4. Create Program.cs:
   var builder = WebApplication.CreateBuilder(args);
   builder.Services.AddGrpc();
   var app = builder.Build();
   app.MapGrpcService<EventServiceImpl>();
   app.Run(""http://localhost:5001"");

5. Copy EventServiceImpl class from this file

6. Run: dotnet run

OPTION 3: Use TestGrpcConnectionCommand
---------------------------------------
In the EventApp UI, click 'Test gRPC' button to test connection.
It will attempt to connect and receive one message.
";
        }
    }
}
