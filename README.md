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

## EventApp.Grpc

`EventApp.Grpc` is an Avalonia desktop client for browsing and monitoring syslog events exposed by the gRPC `SyslogService`. It connects to the configured endpoint, loads recent records, and continues receiving new records while the application is open.

### Implemented features

- Connects to a configurable gRPC endpoint and continuously monitors channel connectivity.
- Displays connection states including connecting, connected, connection failed, disconnected, and idle.
- Loads the latest 50 records when the gRPC channel becomes ready.
- Receives new records from the server using the `GetLastEvent` and streaming `GetSyslog` RPCs.
- Tracks the last received event ID to avoid duplicate live events.
- Refreshes the latest records on demand with the refresh button.
- Loads older records automatically when the event table is scrolled near the bottom, in pages of 50.
- Keeps a client-side working set of up to 500 events.
- Filters events by all supported severities: `All`, `Emergency`, `Alert`, `Critical`, `Error`, `Warning`, `Notice`, `Informational`, and `Debug`.
- Searches title, source, and description case-insensitively.
- Sorts by newest, oldest, severity, or source.
- Shows event ID, severity, title, date, time, source, and description in a tabular view.
- Uses severity-specific icons and row colors for quick visual scanning.
- Exports the currently displayed, filtered event list to a CSV file through the native save dialog.
- Restores the window position, size, and table column widths between launches.

### Configuration

The default configuration is in [`src/EventApp.Grpc/appsettings.json`](src/EventApp.Grpc/appsettings.json):

```json
{
	"GrpcEndpoint": "http://localhost:50600",
	"GrpcTopic": "events/#"
}
```

`GrpcEndpoint` is used to create the gRPC channel. The endpoint can also be edited in the application header. `GrpcTopic` is retained as a configurable field for the broader EventApp sample, but the current syslog client uses the `SyslogService` API and does not apply topic filtering.

The client expects the server to expose the syslog contract from [`src/SharedContracts/protos/syslogservice.proto`](src/SharedContracts/protos/syslogservice.proto). The main calls used by this application are:

- `GetLastEvent` to discover the newest event ID.
- `GetSyslog` to retrieve a bounded range and to stream events incrementally.

### Event mapping

Incoming `SyslogMessage` values are mapped to the table model as follows:

| Syslog field | EventApp.Grpc field |
| --- | --- |
| `identity` | `Id` |
| `timestamp` | `Timestamp` |
| `severity` | `Severity` |
| `hostname` | `Title` |
| `application_name` | `Source` |
| `text` | `Description` |

### Running EventApp.Grpc

Start the server first, then run the client from the repository root:

```bash
dotnet run --project src/EventProcessorServer
dotnet run --project src/EventApp.Grpc
```

The sample server must be listening at the configured endpoint before events can be loaded. The default endpoint is `http://localhost:50600`.

### Local layout persistence

On shutdown, the client saves window layout settings to:

```text
%LOCALAPPDATA%\EventApp.Grpc\window-layout.json
```

The saved settings include window position, window dimensions, and event-table column widths. Invalid or missing layout files are ignored and replaced with the default layout.

### Current scope

The `Connect`, test connection, connect syslog, send event, and delete commands are present in the view-model API but are currently placeholders. The client connects and starts monitoring automatically through its background tasks. Sending events is handled by the separate `EventSender.Grpc` sample.

## Notes

- The gRPC projects rely on protobuf definitions from the SharedContracts folder.
- Some samples may require a running server or broker before the UI can send events successfully.
- The solution is intended as a demonstration and reference project rather than a production-ready application.
