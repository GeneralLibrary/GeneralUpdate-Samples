using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Extension.Common.DTOs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ServerSample;

internal sealed class UpgradeHub(Protocol protocol) : Hub
{
    public override Task OnConnectedAsync() =>
        Clients.Caller.SendAsync("ReceiveMessage", JsonSerializer.Serialize(protocol.Push()), Context.ConnectionAborted);
}

public sealed class SampleServer : IAsyncDisposable
{
    private WebApplication? _app;
    private readonly ConcurrentDictionary<int, ReportRequest> _reports = new();
    public IReadOnlyDictionary<int, ReportRequest> Reports => _reports;
    public string? Address => _app?.Urls.Single();
    public event Action<string>? Log;
    public event Action<ReportRequest>? Reported;

    public async Task StartAsync(DemoAssets assets, CancellationToken token = default)
    {
        if (_app != null) throw new InvalidOperationException(nameof(StartAsync));
        _reports.Clear();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddSignalR();
        var protocol = new Protocol(assets);
        builder.Services.AddSingleton(protocol);
        var app = builder.Build();
        var interruptions = new ConcurrentDictionary<int, byte>();
        app.Use(async (ctx, next) =>
        {
            try { await next(); }
            catch (Exception error)
            {
                Log?.Invoke(error.Message);
                throw;
            }
            finally
            {
                Log?.Invoke($"{ctx.Request.Method} {ctx.Request.Path}{ctx.Request.QueryString} {ctx.Request.Headers.Range} → {ctx.Response.StatusCode}");
            }
        });

        IResult Verify(VerificationRequest request, HttpRequest http)
        {
            Log?.Invoke(JsonSerializer.Serialize(request));
            // The desktop demos request the in-place role so Core never exits the Avalonia process.
            var inPlace = http.Query.ContainsKey("inPlace");
            var newer = Version.TryParse(request.Version ?? "0.0", out var version)
                && version < Version.Parse(assets.V2.Version);
            var role = inPlace ? AppType.Upgrade : AppType.Client;
            VersionEntry[] body = newer && (request.AppType ?? (int)AppType.Client) == (int)role
                ? [protocol.Entry(request, http.Query.ContainsKey("interrupt"))] : [];
            return Results.Ok(new { code = 200, body });
        }

        IResult Report(ReportRequest request)
        {
            _reports[request.RecordId] = request;
            Log?.Invoke(JsonSerializer.Serialize(request));
            Reported?.Invoke(request);
            return Results.Ok(new { code = 200, body = true });
        }

        foreach (var prefix in new[] { "/Update", "/Upgrade" })
        {
            app.MapPost(prefix + "/Verification", Verify);
            app.MapPost(prefix + "/Report", Report);
        }

        // Drivelution names a download after the last URL segment, so driver files spell theirs out.
        var packages = new[] { assets.V1, assets.V2, assets.Patch, assets.PluginV1, assets.PluginV2, assets.DriverV1, assets.DriverV2 }
            .Concat(assets.Native.Values);
        app.MapGet("/File/Download/{hash}/{name?}", async (string hash, HttpContext context) =>
        {
            var package = packages.FirstOrDefault(p => p.Hash.Equals(hash, StringComparison.OrdinalIgnoreCase));
            if (package == null) return Results.NotFound();
            if (int.TryParse(context.Request.Query["interrupt"], out var id) &&
                !context.Request.Headers.ContainsKey("Range") && interruptions.TryAdd(id, 0))
            {
                // Leave a real partial file. The library's retry policy will reopen it and send Range.
                context.Response.ContentLength = package.Size;
                await context.Response.SendFileAsync(package.Path, 0, package.Size / 2, context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted);
                await Task.Delay(150, context.RequestAborted);
                context.Abort();
                return Results.Empty;
            }
            return Download(package);
        });
        app.MapGet("/oss/versions.json", () => Results.File(assets.ManifestPath, "application/json"));
        app.MapHub<UpgradeHub>("/UpgradeHub");
        app.MapMethods("/Extension/Query", ["GET", "POST"], async (HttpRequest request, CancellationToken ct) =>
        {
            var query = request.ContentLength > 0 || request.Headers.ContainsKey("Transfer-Encoding")
                ? await request.ReadFromJsonAsync<ExtensionQueryDTO>(ct) : null;
            // The library sends a JSON body even on GET; also accept ordinary query-string clients.
            query ??= new()
            {
                Id = request.Query["id"].FirstOrDefault(),
                Name = request.Query["name"].FirstOrDefault(),
                Version = request.Query["version"].FirstOrDefault(),
                PageNumber = int.TryParse(request.Query["pageNumber"], out var page) ? page : 1,
                PageSize = int.TryParse(request.Query["pageSize"], out var size) ? size : 10
            };
            var package = query.Version == assets.PluginV1.Version ? assets.PluginV1 : assets.PluginV2;
            var match = (string.IsNullOrEmpty(query.Id) || query.Id == DemoAssets.PluginId)
                && (string.IsNullOrEmpty(query.Version) || query.Version == package.Version)
                && (string.IsNullOrEmpty(query.Name) || DemoAssets.PluginId.Contains(query.Name, StringComparison.OrdinalIgnoreCase));
            var body = new PagedResultDTO<ExtensionDTO>
            {
                PageNumber = Math.Max(query.PageNumber, 1), PageSize = Math.Max(query.PageSize, 1),
                TotalCount = match ? 1 : 0, TotalPages = match ? 1 : 0,
                Items = match && query.PageNumber <= 1 ? [protocol.Extension(package)] : []
            };
            return Results.Ok(new HttpResponseDTO<PagedResultDTO<ExtensionDTO>> { Code = "200", Body = body });
        });
        app.MapGet("/Extension/Download/{id}", (string id) => id switch
        {
            DemoAssets.PluginId or DemoAssets.PluginId + "@2.0.0" => Download(assets.PluginV2),
            DemoAssets.PluginId + "@1.0.0" => Download(assets.PluginV1),
            _ => Results.NotFound()
        });
        try
        {
            await app.StartAsync(token);
            protocol.Address = app.Urls.Single();
            await assets.WriteManifestAsync(protocol.Address, token);
            _app = app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private static IResult Download(Package package) =>
        Results.File(package.Path, "application/octet-stream", Path.GetFileName(package.Path), enableRangeProcessing: true);

    public async ValueTask DisposeAsync()
    {
        if (_app == null) return;
        var app = _app;
        _app = null;
        try { await app.StopAsync(TimeSpan.FromSeconds(5)); }
        finally { await app.DisposeAsync(); }
    }
}
