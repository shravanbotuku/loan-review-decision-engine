using System.Collections.Concurrent;
using System.Text;

namespace DecisionEngine;

// A tiny Prometheus text exporter, so the service needs no extra package.
// Counters live in memory and start again at 0 when the pod restarts, which Prometheus handles.
public class Metrics
{
    private readonly ConcurrentDictionary<string, long> _requests = new();
    private readonly ConcurrentDictionary<string, long> _scores = new();

    public void CountRequest(string method, string path, int status) =>
        _requests.AddOrUpdate($"method=\"{method}\",path=\"{path}\",status=\"{status}\"", 1, (_, n) => n + 1);

    public void CountScore(string recommendation) =>
        _scores.AddOrUpdate($"recommendation=\"{recommendation}\"", 1, (_, n) => n + 1);

    public string Render()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# HELP http_requests_total HTTP requests handled.");
        sb.AppendLine("# TYPE http_requests_total counter");
        foreach (var (labels, n) in _requests.OrderBy(x => x.Key))
            sb.AppendLine($"http_requests_total{{{labels}}} {n}");
        sb.AppendLine("# HELP decisions_total Scores returned, by recommendation.");
        sb.AppendLine("# TYPE decisions_total counter");
        foreach (var (labels, n) in _scores.OrderBy(x => x.Key))
            sb.AppendLine($"decisions_total{{{labels}}} {n}");
        return sb.ToString();
    }
}
