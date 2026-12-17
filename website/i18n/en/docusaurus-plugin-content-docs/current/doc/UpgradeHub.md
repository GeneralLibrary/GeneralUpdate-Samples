---
sidebar_position: 7
---

# UpgradeHub

## Component Overview

**UpgradeHubService** is a SignalR-based real-time version push service built into `GeneralUpdate.Core`. The server pushes version update notifications proactively to connected clients through the `UpgradeHub`, while clients subscribe and receive messages via `UpgradeHubService`. Both peer-to-peer (one-to-one) and broadcast (one-to-many) push modes are supported.

:::tip UpgradeHub and Core
`UpgradeHubService` is an **optional feature** of `GeneralUpdate.Core` — regular updates work fine without it. Its value: when the server has an urgent release, it can **push** a notification proactively to online clients, so the update triggers immediately instead of waiting for the next polling cycle — ideal for emergency bug fixes and staged rollouts.
:::

**Namespace:** `GeneralUpdate.Core.Hubs`
**Assembly:** `GeneralUpdate.Core.dll`

```csharp
public class UpgradeHubService : IUpgradeHubService
```

---

## Key Features

### 1. Real-Time Push

- Built on a SignalR persistent connection — the server pushes proactively, no client polling required
- Peer-to-peer push (targeted by appkey)
- Broadcast push (notifies all online clients at once)

### 2. Automatic Reconnection

- Built-in randomized backoff retry policy (`RandomRetryPolicy`)
- Automatically attempts to reconnect after a disconnect, keeping the connection stable

### 3. Full Lifecycle Management

- Connection establishment (`StartAsync`)
- Graceful stop (`StopAsync`)
- Resource disposal (`DisposeAsync`)

### 4. Multiple Event Subscriptions

- Receive version push messages (`AddListenerReceive`)
- Online / offline status notifications (`AddListenerOnline`)
- Successful reconnection notifications (`AddListenerReconnected`)
- Connection closed notifications (`AddListenerClosed`)

---

## Quick Start

### Installation

`UpgradeHubService` ships inside `GeneralUpdate.Core` — no separate install needed:

```bash
dotnet add package GeneralUpdate.Core
```

### Initialization and Usage

The following example shows how to receive server-pushed version update messages in a client application:

```csharp
using GeneralUpdate.Core.Hubs;

// Create an UpgradeHubService instance
// url    — SignalR hub subscription address
// token  — ID4 authentication token (optional)
// appkey — unique client identifier (a GUID is recommended); the server uses it for targeted pushes
var hub = new UpgradeHubService(
    "http://localhost:5000/UpgradeHub",
    token: null,
    appkey: "dfeb5833-975e-4afb-88f1-6278ee9aeff6");

// Subscribe to server-pushed version update messages
// message is the JSON string pushed by the server (usually a serialized Packet object)
hub.AddListenerReceive((message) =>
{
    Console.WriteLine($"Update push received: {message}");
});

// Subscribe to online / offline status notifications
hub.AddListenerOnline((info) =>
{
    Console.WriteLine($"Online status: {info}");
});

// Subscribe to successful reconnection notifications
hub.AddListenerReconnected((connectionId) =>
{
    Console.WriteLine($"Reconnected, connectionId={connectionId}");
    return Task.CompletedTask;
});

// Subscribe to connection closed notifications
hub.AddListenerClosed((exception) =>
{
    if (exception is not null)
        Console.WriteLine($"Connection closed abnormally: {exception.Message}");
    else
        Console.WriteLine("Connection closed normally");
    return Task.CompletedTask;
});

// Establish the SignalR connection
await hub.StartAsync();

Console.WriteLine("Connected, waiting for server pushes...");
Console.ReadLine();

// Stop the connection (call when the app goes to the background; reconnection capability is retained)
await hub.StopAsync();

// Release resources (the instance cannot be reused afterwards)
await hub.DisposeAsync();
```

### Using in a DI Project (Prism example)

```csharp
// Register the service
protected override void RegisterTypes(IContainerRegistry containerRegistry)
{
    containerRegistry.Register<IUpgradeHubService, UpgradeHubService>();
}

// Use it in a ViewModel
public MainWindowViewModel(IUpgradeHubService hubService)
{
    hubService.AddListenerReceive((message) =>
    {
        Console.WriteLine($"Push received: {message}");
    });
    _ = hubService.StartAsync();
}
```

---

## Core API Reference

### Constructor

```csharp
public UpgradeHubService(string url, string? token = null, string? appkey = null)
```

**Parameters:**

| Parameter | Type      | Description                                                                  |
| --------- | --------- | ---------------------------------------------------------------------------- |
| `url`     | `string`  | SignalR hub subscription address, e.g. `http://127.0.0.1/UpgradeHub`         |
| `token`   | `string?` | ID4 authentication token string (optional)                                    |
| `appkey`  | `string?` | Unique client identifier; a GUID is recommended. Used by the server for targeted pushes (optional) |

---

### Methods

#### AddListenerReceive

Subscribes to server-pushed version update messages.

```csharp
public void AddListenerReceive(Action<string> receiveMessageCallback)
```

**Parameters:**

- `receiveMessageCallback` — callback invoked when a message arrives; the `string` is the message content (recommended: a JSON-formatted `Packet` object)

---

#### AddListenerOnline

Subscribes to online / offline status change notifications.

```csharp
public void AddListenerOnline(Action<string> onlineMessageCallback)
```

**Parameters:**

- `onlineMessageCallback` — callback invoked on status changes; the `string` describes the status

---

#### AddListenerReconnected

Subscribes to successful reconnection notifications.

```csharp
public void AddListenerReconnected(Func<string?, Task>? reconnectedCallback)
```

**Parameters:**

- `reconnectedCallback` — async callback invoked after a successful reconnection; `string?` is the new connectionId (may be null)

---

#### AddListenerClosed

Subscribes to connection closed notifications.

```csharp
public void AddListenerClosed(Func<Exception?, Task> closeCallback)
```

**Parameters:**

- `closeCallback` — async callback invoked when the connection closes; `Exception?` is the reason (null on a normal close)

---

#### StartAsync

Establishes the SignalR connection and starts subscribing to push notifications.

```csharp
public Task StartAsync()
```

---

#### StopAsync

Gracefully stops the connection. Messages currently being processed are allowed to finish; no new messages are accepted. Suitable when the app enters the background or pauses — call `StartAsync` again afterwards to resume.

```csharp
public Task StopAsync()
```

---

#### DisposeAsync

Fully releases the hub instance and all its resources. The instance cannot be reused afterwards.

```csharp
public Task DisposeAsync()
```

---

## Practical Examples

### Example 1: Basic Push Subscription

```csharp
using GeneralUpdate.Core.Hubs;

var hub = new UpgradeHubService("http://localhost:5000/UpgradeHub",
    appkey: Guid.NewGuid().ToString());

hub.AddListenerReceive((message) =>
{
    Console.WriteLine($"[Update push] {message}");
});

await hub.StartAsync();
```

### Example 2: Full Lifecycle Management

```csharp
using GeneralUpdate.Core.Hubs;

var hub = new UpgradeHubService(
    "http://localhost:5000/UpgradeHub",
    token: null,
    appkey: "dfeb5833-975e-4afb-88f1-6278ee9aeff6");

hub.AddListenerReceive(msg => Console.WriteLine($"Push: {msg}"));
hub.AddListenerOnline(info => Console.WriteLine($"Online status: {info}"));
hub.AddListenerReconnected(id => { Console.WriteLine($"Reconnected: {id}"); return Task.CompletedTask; });
hub.AddListenerClosed(ex => { Console.WriteLine(ex != null ? $"Error: {ex.Message}" : "Closed"); return Task.CompletedTask; });

try
{
    await hub.StartAsync();
    Console.ReadLine(); // wait for user input
}
finally
{
    await hub.StopAsync();
    await hub.DisposeAsync();
}
```

### Example 3: Combined with GeneralUpdateBootstrap

In real projects, `UpgradeHubService` is typically used together with `GeneralUpdateBootstrap`. The client performs the regular version check and download through `GeneralUpdateBootstrap`, while `UpgradeHubService` receives the server's real-time push notifications so the update can trigger immediately without waiting for the next polling cycle.

```csharp
using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.Hubs;

// 1. Start the SignalR push listener
var hub = new UpgradeHubService("http://localhost:5000/UpgradeHub",
    appkey: "dfeb5833-975e-4afb-88f1-6278ee9aeff6");
hub.AddListenerReceive(msg => Console.WriteLine($"Real-time push: {msg}"));
await hub.StartAsync();

// 2. Regular update flow
var request = new UpdateRequest
{
    UpdateUrl = "http://127.0.0.1:5000/Upgrade/Verification",
    ReportUrl = "http://127.0.0.1:5000/Upgrade/Report",
    UpdateAppName = "UpgradeSample.exe",
    MainAppName = "ClientSample.exe",
    ClientVersion = "1.0.0.0",
    UpgradeClientVersion = "1.0.0.0",
    InstallPath = AppDomain.CurrentDomain.BaseDirectory,
    ProductId = "2d974e2a-31e6-4887-9bb1-b4689e98c77a",
    AppSecretKey = "dfeb5833-975e-4afb-88f1-6278ee9aeff6"
};

await new GeneralUpdateBootstrap()
    .SetConfig(request)
    .AddListenerException((_, e) => Console.WriteLine(e.Exception))
    .LaunchAsync();
```

---

## Notes

### ⚠️ Important

1. **Server configuration**
   - The server needs `Microsoft.AspNetCore.SignalR` installed and the `UpgradeHub` registered
   - In `Program.cs`: `app.MapHub<UpgradeHub>("/UpgradeHub");`

2. **appkey uniqueness**
   - `appkey` is used by the server for targeted pushes — every client instance should use a unique value
   - A fixed GUID is recommended (keep it consistent with `UpdateRequest.AppSecretKey`)

3. **StopAsync vs DisposeAsync**
   - `StopAsync`: pauses the connection; call `StartAsync` again afterwards to resume
   - `DisposeAsync`: releases everything; the instance cannot be reused

4. **Message format**
   - The message format received in `AddListenerReceive` is decided by the server; a JSON string (a serialized `Packet` object) is recommended

### 💡 Best Practices

- Call `StartAsync` at application startup; call `StopAsync` + `DisposeAsync` at shutdown
- Manage the `UpgradeHubService` instance lifetime via dependency injection
- Log inside the `AddListenerClosed` callback to make connection issues easier to diagnose

---

## Supported Platforms

| Product        | Version               |
| -------------- | --------------------- |
| .NET           | 5, 6, 7, 8, 9, 10     |
| .NET Framework | 4.6.1                 |
| .NET Standard  | 2.0                   |
| .NET Core      | 2.0                   |
| ASP.NET        | Any                   |

---

## Related Resources

- **Sample code:** [View the GitHub sample](https://github.com/GeneralLibrary/GeneralUpdate-Samples/blob/main/src/Hub/Samples/PushSample.cs)
- **Main repository:** [GeneralUpdate project](https://github.com/GeneralLibrary/GeneralUpdate)
- **Related component:** [GeneralUpdate.Core](./GeneralUpdate.Core)
