using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading.Tasks;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// WMI access with operation timeout, fail-soft property reads, and short TTL cache.
/// Cache keeps dashboard / checkout / battery scans from re-hitting the same query within a few seconds
/// while still staying "up to date" for shop workflows (default 8s).
/// </summary>
public class WindowsWmiService : IWmiService
{
    /// <summary>Max wait per WMI query (wall clock). Hung providers abort after this.</summary>
    public static TimeSpan QueryTimeout { get; set; } = TimeSpan.FromSeconds(12);

    /// <summary>Shared result TTL. 0 disables cache. Typical shop refresh: 5–15s.</summary>
    public static TimeSpan CacheTtl { get; set; } = TimeSpan.FromSeconds(8);

    private static readonly ConcurrentDictionary<string, CacheEntry> Cache = new(StringComparer.OrdinalIgnoreCase);

    private sealed class CacheEntry
    {
        public required List<Dictionary<string, object?>> Results { get; init; }
        public required DateTime UtcExpires { get; init; }
    }

    public Task<List<Dictionary<string, object?>>> QueryAsync(string query) =>
        QueryAsync(query, @"root\CIMV2");

    public async Task<List<Dictionary<string, object?>>> QueryAsync(string query, string scope)
    {
        var cacheKey = $"{scope}||{query}";
        if (CacheTtl > TimeSpan.Zero &&
            Cache.TryGetValue(cacheKey, out var hit) &&
            hit.UtcExpires > DateTime.UtcNow)
        {
            // Return shallow copy of list so callers can't mutate the cache
            return hit.Results.Select(d => new Dictionary<string, object?>(d, StringComparer.OrdinalIgnoreCase)).ToList();
        }

        var results = await Task.Run(() => ExecuteQuery(query, scope)).ConfigureAwait(false);

        if (CacheTtl > TimeSpan.Zero)
        {
            Cache[cacheKey] = new CacheEntry
            {
                Results = results,
                UtcExpires = DateTime.UtcNow.Add(CacheTtl)
            };
            // Opportunistic prune of a few expired entries
            if (Cache.Count > 64)
                PruneExpired();
        }

        return results.Select(d => new Dictionary<string, object?>(d, StringComparer.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>Drop all cached WMI rows (force fresh read on next query).</summary>
    public static void InvalidateCache() => Cache.Clear();

    /// <summary>Invalidate entries whose query text contains <paramref name="fragment"/>.</summary>
    public static void InvalidateCacheContaining(string fragment)
    {
        if (string.IsNullOrEmpty(fragment)) return;
        foreach (var key in Cache.Keys)
        {
            if (key.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                Cache.TryRemove(key, out _);
        }
    }

    private static void PruneExpired()
    {
        var now = DateTime.UtcNow;
        foreach (var kv in Cache)
        {
            if (kv.Value.UtcExpires <= now)
                Cache.TryRemove(kv.Key, out _);
        }
    }

    private static List<Dictionary<string, object?>> ExecuteQuery(string query, string scope)
    {
        var results = new List<Dictionary<string, object?>>();

        if (!System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
                System.Runtime.InteropServices.OSPlatform.Windows))
            return results;

        try
        {
            var options = new System.Management.EnumerationOptions
            {
                ReturnImmediately = true,
                Rewindable = false,
                Timeout = QueryTimeout,
                DirectRead = true
            };

            using var searcher = new ManagementObjectSearcher(
                new ManagementScope(scope),
                new ObjectQuery(query),
                options);
            using var collection = searcher.Get();

            foreach (var item in collection)
            {
                if (item is not ManagementObject obj)
                    continue;

                try
                {
                    var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in obj.Properties)
                    {
                        try
                        {
                            dict[prop.Name] = prop.Value;
                        }
                        catch (Exception propEx)
                        {
                            Debug.WriteLine(
                                $"[WindowsWmiService] Property '{prop.Name}' failed: {propEx.Message}");
                        }
                    }
                    results.Add(dict);
                }
                finally
                {
                    obj.Dispose();
                }
            }
        }
        catch (ManagementException mex)
        {
            Debug.WriteLine($"[WindowsWmiService] ManagementException ({scope}): {mex.Message}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[WindowsWmiService] Query failed ({scope}): {ex.Message}");
        }

        return results;
    }
}
