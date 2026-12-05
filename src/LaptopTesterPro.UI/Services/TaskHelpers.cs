using Serilog;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Fire-and-forget with logging — avoids unobserved task exceptions from ctor loads.
/// </summary>
public static class TaskHelpers
{
    public static void SafeFireAndForget(Task task, string context)
    {
        _ = task.ContinueWith(t =>
        {
            if (t.IsFaulted)
                Log.Warning(t.Exception?.GetBaseException(), "[FAF] {Context} failed", context);
        }, TaskContinuationOptions.OnlyOnFaulted);
    }

    public static void SafeFireAndForget(Func<Task> work, string context)
    {
        try
        {
            SafeFireAndForget(work(), context);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[FAF] {Context} threw synchronously", context);
        }
    }
}
