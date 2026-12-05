namespace LaptopTesterPro.Tests.Helpers;

/// <summary>
/// Helper for retrying flaky async operations with exponential backoff.
/// Use for integration tests that depend on network calls.
/// </summary>
public static class RetryHelper
{
    /// <summary>
    /// Retry an async operation with exponential backoff.
    /// </summary>
    public static async Task<T> WithRetryAsync<T>(
        Func<Task<T>> operation,
        int maxRetries = 3,
        int initialDelayMs = 500,
        double backoffMultiplier = 2.0)
    {
        Exception? lastException = null;
        var delay = initialDelayMs;

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (Exception ex)
            {
                lastException = ex;
                
                if (attempt < maxRetries)
                {
                    await Task.Delay(delay);
                    delay = (int)(delay * backoffMultiplier);
                }
            }
        }

        throw new AggregateException(
            $"Operation failed after {maxRetries} retries", 
            lastException!);
    }

    /// <summary>
    /// Retry an async operation that returns a result with a success check.
    /// </summary>
    public static async Task<T> WithRetryAsync<T>(
        Func<Task<T>> operation,
        Func<T, bool> isSuccess,
        int maxRetries = 3,
        int initialDelayMs = 500)
    {
        var delay = initialDelayMs;
        T? lastResult = default;

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                lastResult = await operation();
                
                if (isSuccess(lastResult))
                    return lastResult;
                
                if (attempt < maxRetries)
                {
                    await Task.Delay(delay);
                    delay *= 2;
                }
            }
            catch (Exception)
            {
                if (attempt == maxRetries)
                    throw;
                    
                await Task.Delay(delay);
                delay *= 2;
            }
        }

        return lastResult!;
    }
}
