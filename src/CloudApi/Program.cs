using System.Security.Cryptography;
using System.Text;
using Dapper;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHealthChecks();
var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthChecks("/health");

app.MapPost("/api/v1/device-events", async (HttpRequest request, DeviceEventDto evt, IConfiguration config) =>
{
    var expectedKey = config["INGEST_API_KEY"];
    var suppliedKey = request.Headers["X-Agent-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(expectedKey) || !FixedTimeEquals(expectedKey, suppliedKey ?? ""))
        return Results.Unauthorized();

    if (evt.BranchId == Guid.Empty || evt.DeviceCode.Length is < 1 or > 100 || evt.EmployeeCode.Length is < 1 or > 100)
        return Results.BadRequest(new { error = "Invalid branch, device, or employee identifier." });

    var cs = config.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs))
        return Results.Problem("Database connection is not configured.", statusCode: 500);

    await using var db = new NpgsqlConnection(cs);
    const string sql = @"
INSERT INTO device_logs
(branch_id, device_code, employee_code, event_time_utc, verification_method, event_type, vendor_event_id, raw_payload)
VALUES
(@BranchId, @DeviceCode, @EmployeeCode, @EventTimeUtc, @VerificationMethod, @EventType, @VendorEventId, CAST(@RawPayload AS jsonb))
ON CONFLICT (branch_id, device_code, vendor_event_id) DO NOTHING;";

    await db.ExecuteAsync(sql, new
    {
        evt.BranchId,
        evt.DeviceCode,
        evt.EmployeeCode,
        EventTimeUtc = evt.EventTimeUtc.ToUniversalTime(),
        evt.VerificationMethod,
        evt.EventType,
        evt.VendorEventId,
        RawPayload = evt.RawPayload ?? "{}"
    });

    await db.ExecuteAsync(@"UPDATE devices SET last_seen_at = now()
                            WHERE branch_id = @BranchId AND device_code = @DeviceCode;",
        new { evt.BranchId, evt.DeviceCode });

    return Results.Accepted();
});

app.MapGet("/api/v1/dashboard", async (HttpRequest request, IConfiguration config) =>
{
    var expectedKey = config["ADMIN_API_KEY"];
    var suppliedKey = request.Headers["X-Admin-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(expectedKey) || !FixedTimeEquals(expectedKey, suppliedKey ?? ""))
        return Results.Unauthorized();

    var cs = config.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs))
        return Results.Problem("Database connection is not configured.", statusCode: 500);

    await using var db = new NpgsqlConnection(cs);
    var summary = await db.QuerySingleAsync(@"
        SELECT
          (SELECT count(*) FROM branches WHERE is_active = true) AS active_branches,
          (SELECT count(*) FROM devices WHERE is_active = true) AS total_devices,
          (SELECT count(*) FROM devices WHERE is_active = true AND last_seen_at >= now() - interval '5 minutes') AS online_devices,
          (SELECT count(*) FROM employees WHERE is_active = true) AS active_employees,
          (SELECT count(*) FROM device_logs WHERE event_time_utc >= date_trunc('day', now())) AS today_events;");

    var branches = await db.QueryAsync(@"
        SELECT b.id, b.code, b.name, b.is_active,
               count(DISTINCT d.id) AS devices,
               count(DISTINCT d.id) FILTER (WHERE d.last_seen_at >= now() - interval '5 minutes') AS online_devices,
               count(DISTINCT l.id) FILTER (WHERE l.event_time_utc >= date_trunc('day', now())) AS today_events
        FROM branches b
        LEFT JOIN devices d ON d.branch_id = b.id AND d.is_active = true
        LEFT JOIN device_logs l ON l.branch_id = b.id AND l.event_time_utc >= date_trunc('day', now())
        GROUP BY b.id ORDER BY b.name;");

    var devices = await db.QueryAsync(@"
        SELECT d.device_code, d.vendor, d.model, d.integration_type, d.is_active,
               (d.last_seen_at >= now() - interval '5 minutes') AS is_online,
               d.last_seen_at, b.name AS branch_name
        FROM devices d JOIN branches b ON b.id = d.branch_id
        ORDER BY b.name, d.device_code;");

    var recentEvents = await db.QueryAsync(@"
        SELECT l.employee_code, COALESCE(e.full_name, l.employee_code) AS employee_name,
               l.device_code, b.name AS branch_name, l.event_time_utc,
               l.verification_method, l.event_type
        FROM device_logs l
        LEFT JOIN employees e ON e.employee_code = l.employee_code
        JOIN branches b ON b.id = l.branch_id
        ORDER BY l.event_time_utc DESC LIMIT 25;");

    return Results.Ok(new { summary, branches, devices, recentEvents });
});

app.Run();

static bool FixedTimeEquals(string a, string b)
{
    var aa = SHA256.HashData(Encoding.UTF8.GetBytes(a));
    var bb = SHA256.HashData(Encoding.UTF8.GetBytes(b));
    return CryptographicOperations.FixedTimeEquals(aa, bb);
}

record DeviceEventDto(
    Guid BranchId,
    string DeviceCode,
    string EmployeeCode,
    DateTime EventTimeUtc,
    string VerificationMethod,
    string EventType,
    string VendorEventId,
    string? RawPayload);
