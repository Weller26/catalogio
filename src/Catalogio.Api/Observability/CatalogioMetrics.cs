using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Catalogio.Api.Observability;

public sealed class CatalogioMetrics
{
    private static readonly double[] LatencyBounds = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5];
    private readonly Lock requestLock = new();
    private readonly Dictionary<(string Method, string Route, int Status), RequestSeries> requests = [];
    private long loginSuccesses;
    private long loginFailures;
    private long registrations;
    private long createdItems;
    private EntityCounts? entityCounts;

    public void RecordRequest(string method, string route, int status, double seconds)
    {
        lock (requestLock)
        {
            var key = (method, route, status);
            if (!requests.TryGetValue(key, out var series))
            {
                requests[key] = series = new RequestSeries();
            }

            series.Count++;
            series.Seconds += seconds;
            var bucket = Array.FindIndex(LatencyBounds, upperBound => seconds <= upperBound);
            if (bucket >= 0)
            {
                series.Buckets[bucket]++;
            }
        }
    }

    public void RecordLogin(bool success)
    {
        Interlocked.Increment(ref (success ? ref loginSuccesses : ref loginFailures));
    }

    public void RecordRegistration() => Interlocked.Increment(ref registrations);

    public void RecordItemCreated() => Interlocked.Increment(ref createdItems);

    public void SetEntityCounts(EntityCounts? counts) => Volatile.Write(ref entityCounts, counts);

    public string Collect()
    {
        var output = new StringBuilder();
        var histogram = new StringBuilder();
        var invariant = CultureInfo.InvariantCulture;
        output.Append("# TYPE http_requests_total counter\n");
        histogram.Append("# TYPE http_requests_duration_seconds histogram\n");
        lock (requestLock)
        {
            foreach (var (key, series) in requests)
            {
                var route = key.Route.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
                var labels = string.Create(invariant, $"method=\"{key.Method}\",path=\"{route}\",status=\"{key.Status}\"");
                output.Append(invariant, $"http_requests_total{{{labels}}} {series.Count}\n");
                long cumulative = 0;
                for (var bucket = 0; bucket < LatencyBounds.Length; bucket++)
                {
                    cumulative += series.Buckets[bucket];
                    histogram.Append(invariant,
                        $"http_requests_duration_seconds_bucket{{{labels},le=\"{LatencyBounds[bucket]}\"}} {cumulative}\n");
                }

                histogram.Append(invariant, $"http_requests_duration_seconds_bucket{{{labels},le=\"+Inf\"}} {series.Count}\n");
                histogram.Append(invariant, $"http_requests_duration_seconds_sum{{{labels}}} {series.Seconds}\n");
                histogram.Append(invariant, $"http_requests_duration_seconds_count{{{labels}}} {series.Count}\n");
            }
        }

        output.Append(histogram);
        output.Append("# TYPE auth_attempts_total counter\n");
        output.Append(invariant, $"auth_attempts_total{{status=\"success\"}} {Interlocked.Read(ref loginSuccesses)}\n");
        output.Append(invariant, $"auth_attempts_total{{status=\"failure\"}} {Interlocked.Read(ref loginFailures)}\n");
        output.Append("# TYPE users_registered_total counter\n");
        output.Append(invariant, $"users_registered_total {Interlocked.Read(ref registrations)}\n");
        output.Append("# TYPE items_created_total counter\n");
        output.Append(invariant, $"items_created_total {Interlocked.Read(ref createdItems)}\n");
        if (Volatile.Read(ref entityCounts) is { } counts)
        {
            output.Append("# TYPE entities_current gauge\n");
            output.Append(invariant, $"entities_current{{type=\"item\"}} {counts.Items}\n");
            output.Append(invariant, $"entities_current{{type=\"item-status\"}} {counts.Statuses}\n");
            output.Append(invariant, $"entities_current{{type=\"item-type\"}} {counts.Types}\n");
        }

        using var process = Process.GetCurrentProcess();
        output.Append("# TYPE process_resident_memory_bytes gauge\n");
        output.Append(invariant, $"process_resident_memory_bytes {process.WorkingSet64}\n");
        output.Append("# TYPE process_cpu_seconds_total counter\n");
        output.Append(invariant, $"process_cpu_seconds_total {process.TotalProcessorTime.TotalSeconds}\n");
        output.Append("# TYPE dotnet_managed_memory_bytes gauge\n");
        output.Append(invariant, $"dotnet_managed_memory_bytes {GC.GetTotalMemory(forceFullCollection: false)}\n");
        output.Append("# TYPE dotnet_gc_collections_total counter\n");
        for (var generation = 0; generation <= GC.MaxGeneration; generation++)
        {
            output.Append(invariant, $"dotnet_gc_collections_total{{generation=\"{generation}\"}} {GC.CollectionCount(generation)}\n");
        }

        output.Append("# TYPE dotnet_threadpool_threads gauge\n");
        output.Append(invariant, $"dotnet_threadpool_threads {ThreadPool.ThreadCount}\n");
        output.Append("# TYPE dotnet_threadpool_queue_length gauge\n");
        output.Append(invariant, $"dotnet_threadpool_queue_length {ThreadPool.PendingWorkItemCount}\n");
        return output.ToString();
    }

    private sealed class RequestSeries
    {
        public long Count { get; set; }
        public double Seconds { get; set; }
        public long[] Buckets { get; } = new long[LatencyBounds.Length];
    }
}
