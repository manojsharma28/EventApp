using EventProcessorServer;

var url = args.Length > 0 ? args[0] : "http://localhost:5001";
await GrpcSampleServer.RunAsync(url);
