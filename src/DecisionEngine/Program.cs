using System.Diagnostics;
using DecisionEngine;

var builder = WebApplication.CreateBuilder(args);

// One JSON object per log line on stdout. IncludeScopes adds the request id to every line.
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o => o.IncludeScopes = true);

// Our own request line replaces the framework's several lines per request.
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

builder.Services.AddSingleton<Metrics>();

var app = builder.Build();
var metrics = app.Services.GetRequiredService<Metrics>();
var log = app.Logger;

// Paths we serve. Anything else is counted as "other", so a scanner cannot create endless labels.
var knownPaths = new HashSet<string> { "/healthz", "/readyz", "/metrics", "/v1/score" };

// Request id, request log line and request counter, for every request.
app.Use(async (ctx, next) =>
{
    var requestId = ctx.Request.Headers["X-Request-Id"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 64)
        requestId = Guid.NewGuid().ToString();
    ctx.Response.Headers["X-Request-Id"] = requestId;

    var path = ctx.Request.Path.Value ?? "";
    var label = knownPaths.Contains(path) ? path : "other";
    var timer = Stopwatch.StartNew();

    using (log.BeginScope(new Dictionary<string, object> { ["requestId"] = requestId }))
    {
        await next();
        // Only the path is logged: never the body, so no application data reaches the logs.
        log.LogInformation("{method} {path} {status} {durationMs}ms",
            ctx.Request.Method, label, ctx.Response.StatusCode, timer.ElapsedMilliseconds);
    }
    metrics.CountRequest(ctx.Request.Method, label, ctx.Response.StatusCode);
});

// Liveness: the process answers. Readiness: same, because this service calls nothing else.
app.MapGet("/healthz", () => Results.Text("ok"));
app.MapGet("/readyz", () => Results.Text("ok"));
app.MapGet("/metrics", () => Results.Text(metrics.Render(), "text/plain; version=0.0.4"));

app.MapPost("/v1/score", (ScoreRequest request) =>
{
    var error = Scoring.Validate(request);
    if (error is not null)
        return Results.BadRequest(new { error });

    var response = Scoring.Score(request);
    metrics.CountScore(response.Recommendation);
    return Results.Ok(response);
});

app.Run();
