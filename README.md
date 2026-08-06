# EventApp

EventApp is a small Avalonia-based sample solution that demonstrates different ways of sending and processing event data.

## What’s included

The repository contains several related projects:

- EventApp.Mqtt: an Avalonia desktop app that publishes events over MQTT.
- EventApp.Grpc: an Avalonia desktop app that communicates with gRPC-based services.
- EventSender.Grpc: a desktop client for sending gRPC-based events.
- EventProcessorServer: a lightweight server used to receive and process event traffic.
- SharedContracts: shared protobuf definitions used by the gRPC components.

## Technologies

- .NET 8
- Avalonia UI
- gRPC
- MQTTnet
- CommunityToolkit.Mvvm

## Prerequisites

Install the .NET 8 SDK before running the projects.

## Running the projects

From the repository root, you can run each app with dotnet:

```bash
dotnet run --project src/EventApp.Mqtt
```

```bash
dotnet run --project src/EventApp.Grpc
```

```bash
dotnet run --project src/EventSender.Grpc
```

```bash
dotnet run --project src/EventProcessorServer
```

## Notes

- The gRPC projects rely on protobuf definitions from the SharedContracts folder.
- Some samples may require a running server or broker before the UI can send events successfully.
- The solution is intended as a demonstration and reference project rather than a production-ready application.
