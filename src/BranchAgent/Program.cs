using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHttpClient<CloudForwarder>();
builder.Services.AddHostedService<AgentWorker>();
var host = builder.Build();
await host.RunAsync();

sealed class AgentWorker(ILogger<AgentWorker> logger, CloudForwarder forwarder) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Branch Agent started. Branch={BranchId}", Environment.GetEnvironmentVariable("BRANCH_ID"));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // TODO: poll each configured local device through its vendor adapter.
                // Persist fetched events to a local durable queue before forwarding.
                // Send queued events and remove them only after the cloud confirms receipt.
                await forwarder.SendHeartbeatAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Agent cycle failed; will retry.");
            }
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }
}

sealed class CloudForwarder(IHttpClientFactory clients)
{
    public async Task SendHeartbeatAsync(CancellationToken ct)
    {
        var baseUrl = Environment.GetEnvironmentVariable("CLOUD_API_URL");
        if (string.IsNullOrWhiteSpace(baseUrl)) return;
        var client = clients.CreateClient();
        client.BaseAddress = new Uri(baseUrl);
        // A dedicated authenticated heartbeat endpoint will be added in the next iteration.
        await Task.CompletedTask;
    }

    public async Task SendEventAsync(DeviceEvent evt, CancellationToken ct)
    {
        var baseUrl = Environment.GetEnvironmentVariable("CLOUD_API_URL") ?? throw new InvalidOperationException("CLOUD_API_URL is missing");
        var key = Environment.GetEnvironmentVariable("AGENT_API_KEY") ?? throw new InvalidOperationException("AGENT_API_KEY is missing");
        var client = clients.CreateClient();
        client.BaseAddress = new Uri(baseUrl);
        client.DefaultRequestHeaders.Remove("X-Agent-Key");
        client.DefaultRequestHeaders.Add("X-Agent-Key", key);
        using var response = await client.PostAsJsonAsync("/api/v1/device-events", evt, ct);
        response.EnsureSuccessStatusCode();
    }
}

sealed record DeviceEvent(Guid BranchId, string DeviceCode, string EmployeeCode, DateTime EventTimeUtc,
    string VerificationMethod, string EventType, string VendorEventId, string? RawPayload);
