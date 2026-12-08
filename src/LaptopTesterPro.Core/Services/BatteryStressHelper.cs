namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Manages CPU and memory stress threads for battery drain testing.
/// Extracted from BatteryTestService to improve separation of concerns.
/// </summary>
public class BatteryStressHelper
{
    private readonly List<Thread> _stressThreads = new();
    private readonly object _threadsLock = new();
    private volatile bool _isRunning;

    /// <summary>
    /// Indicates whether stress threads are currently running.
    /// </summary>
    public bool IsRunning => _isRunning;

    /// <summary>
    /// Start CPU stress threads on all cores with a target load percentage.
    /// Uses busy/sleep cycle ratio to achieve the desired CPU load.
    /// </summary>
    public void StartCpuStress(int loadPercent, CancellationToken ct)
    {
        if (ct.IsCancellationRequested) return;
        _isRunning = true;
        var coreCount = Environment.ProcessorCount;
        var targetLoad = Math.Clamp(loadPercent, 10, 100);
        const int CycleMs = 100; // 100ms cycle for smooth load control
        var busyMs = CycleMs * targetLoad / 100;
        var sleepMs = CycleMs - busyMs;

        for (int i = 0; i < coreCount; i++)
        {
            var thread = new Thread(() =>
            {
                try { Thread.BeginThreadAffinity(); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryStressHelper] BeginThreadAffinity failed: {ex.Message}"); }

                try
                {
                    while (_isRunning && !ct.IsCancellationRequested)
                    {
                        // Busy phase: spin for busyMs
                        var busyEnd = Environment.TickCount64 + busyMs;
                        while (Environment.TickCount64 < busyEnd && _isRunning && !ct.IsCancellationRequested)
                        {
                            var result = 0.0;
                            for (int j = 0; j < 10000; j++)
                            {
                                result += Math.Sqrt(j) * Math.Sin(j);
                            }
                        }

                        // Sleep phase: yield CPU for sleepMs (wake promptly on cancellation)
                        if (sleepMs > 0 && _isRunning && !ct.IsCancellationRequested)
                        {
                            try { ct.WaitHandle.WaitOne(sleepMs); }
                            catch (ObjectDisposedException) { break; }
                        }
                    }
                }
                finally
                {
                    try { Thread.EndThreadAffinity(); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryStressHelper] EndThreadAffinity failed: {ex.Message}"); }
                }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal
            };
            thread.Start();
            lock (_threadsLock)
            {
                _stressThreads.Add(thread);
            }
        }
    }

    /// <summary>
    /// Start memory stress: allocates ~25% of available RAM (max 4GB) and performs random access.
    /// </summary>
    public void StartMemoryStress(CancellationToken ct)
    {
        if (ct.IsCancellationRequested) return;
        _isRunning = true;
        var thread = new Thread(() =>
        {
            var random = new Random();
            var buffers = new List<byte[]>();

            try
            {
                // Adaptive allocation: 25% of available RAM, capped at 4GB
                long availableBytes;
                try
                {
                    using var pc = new System.Diagnostics.PerformanceCounter("Memory", "Available MBytes");
                    availableBytes = (long)(pc.NextValue() * 1024 * 1024);
                }
                catch
                {
                    availableBytes = 2L * 1024 * 1024 * 1024; // Fallback: 2GB
                }

                var targetBytes = Math.Min(availableBytes / 4, 4L * 1024 * 1024 * 1024);
                var chunkSize = 50 * 1024 * 1024; // 50MB chunks
                var chunkCount = (int)Math.Max(2, targetBytes / chunkSize);

                for (int i = 0; i < chunkCount && _isRunning && !ct.IsCancellationRequested; i++)
                {
                    try
                    {
                        var buffer = new byte[chunkSize];
                        random.NextBytes(buffer);
                        buffers.Add(buffer);
                    }
                    catch (OutOfMemoryException) { break; }
                }

                while (_isRunning && !ct.IsCancellationRequested)
                {
                    foreach (var buffer in buffers)
                    {
                        if (!_isRunning || ct.IsCancellationRequested) break;
                        for (int i = 0; i < 5000; i++)
                        {
                            var idx = random.Next(buffer.Length);
                            buffer[idx] = (byte)(buffer[idx] + 1);
                        }
                    }
                    if (!_isRunning || ct.IsCancellationRequested) break;
                    try { ct.WaitHandle.WaitOne(50); }
                    catch (ObjectDisposedException) { break; }
                }
            }
            finally
            {
                buffers.Clear();
            }
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal
        };
        thread.Start();
        lock (_threadsLock)
        {
            _stressThreads.Add(thread);
        }
    }

    /// <summary>
    /// Stop all stress threads and wait for them to terminate.
    /// </summary>
    public void StopAll()
    {
        _isRunning = false;

        List<Thread> threads;
        lock (_threadsLock)
        {
            threads = new List<Thread>(_stressThreads);
            _stressThreads.Clear();
        }

        foreach (var thread in threads)
        {
            try { thread.Join(1000); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[BatteryStressHelper] Thread.Join failed: {ex.Message}"); }
        }
    }
}
