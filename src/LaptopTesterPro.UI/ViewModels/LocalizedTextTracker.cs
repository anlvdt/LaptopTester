using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.ViewModels;

/// <summary>
/// Re-localizes text a singleton view model built in code (P2-04).
/// Each tracked property remembers how to rebuild its value from the VM's own state;
/// on <see cref="ILocalizationService.LanguageChanged"/> every builder runs again on the UI thread.
/// Assigning a property through <see cref="Set"/> replaces its builder, so a later plain value
/// never gets overwritten by an older one.
/// </summary>
internal sealed class LocalizedTextTracker : IDisposable
{
    private readonly ILocalizationService? _localization;
    private readonly Func<bool>? _isBusy;
    private readonly Action? _afterRelocalize;
    private readonly Dictionary<string, (Func<string> Build, Action<string> Assign)> _slots = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private bool _disposed;

    /// <param name="isBusy">While true (e.g. a test is running), skip the refresh: the next update will localize.</param>
    /// <param name="afterRelocalize">Extra re-projection to run after tracked properties (lists, assessments).</param>
    public LocalizedTextTracker(ILocalizationService? localization, Func<bool>? isBusy = null, Action? afterRelocalize = null)
    {
        _localization = localization;
        _isBusy = isBusy;
        _afterRelocalize = afterRelocalize;
        if (_localization != null)
            _localization.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>Assign <paramref name="assign"/> from <paramref name="build"/> now and on every language change.</summary>
    public void Set(string property, Func<string> build, Action<string> assign)
    {
        lock (_gate) _slots[property] = (build, assign);
        assign(build());
    }

    /// <summary>Stop rebuilding a property (it now holds language-neutral data).</summary>
    public void Forget(string property)
    {
        lock (_gate) _slots.Remove(property);
    }

    /// <summary>Rebuild every tracked property now (also used by tests).</summary>
    public void Relocalize()
    {
        if (_disposed || _isBusy?.Invoke() == true) return;
        (Func<string> Build, Action<string> Assign)[] slots;
        lock (_gate) slots = _slots.Values.ToArray();
        foreach (var (build, assign) in slots)
        {
            try { assign(build()); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[LocalizedTextTracker] {ex.Message}"); }
        }
        try { _afterRelocalize?.Invoke(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[LocalizedTextTracker] {ex.Message}"); }
    }

    private void OnLanguageChanged()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess()) Relocalize();
        else if (!dispatcher.HasShutdownStarted) dispatcher.BeginInvoke(Relocalize);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_localization != null)
            _localization.LanguageChanged -= OnLanguageChanged;
        lock (_gate) _slots.Clear();
    }
}
