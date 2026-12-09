using LaptopTesterPro.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Helper to open HTTP(S) URLs safely when app runs as administrator.
/// Using explorer.exe bypasses the security boundary between elevated/non-elevated processes.
/// </summary>
public static class UrlHelper
{
    public static bool TryValidateHttpUrl(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url))
            return false;

        var trimmed = url.Trim();
        if (trimmed.Any(char.IsControl))
            return false;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out uri))
            return false;

        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    public static void OpenUrl(string url)
    {
        if (!TryValidateHttpUrl(url, out var uri) || uri == null)
        {
            Log.Warning("[UrlHelper] Blocked non-HTTP(S) URL: {Url}", url);
            return;
        }

        var safeUrl = uri.AbsoluteUri;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                UseShellExecute = false
            };
            psi.ArgumentList.Add(safeUrl);
            System.Diagnostics.Process.Start(psi);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[UrlHelper.OpenUrl] explorer.exe failed: {ex.Message}");
            // Fallback
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = safeUrl,
                    UseShellExecute = true
                });
            }
            catch (Exception ex2)
            {
                System.Diagnostics.Debug.WriteLine($"[UrlHelper.OpenUrl] UseShellExecute fallback failed: {ex2.Message}");
                // Copy URL to clipboard for user convenience
                try { System.Windows.Clipboard.SetText(safeUrl); }
                catch (Exception clipEx) { System.Diagnostics.Debug.WriteLine($"[UrlHelper.OpenUrl] Clipboard copy failed: {clipEx.Message}"); }

                var title = ResolveLocalized("UrlHelper.OpenErrorTitle", "Cannot open link");
                var messageFormat = ResolveLocalized(
                    "UrlHelper.CopiedToClipboard",
                    "URL has been copied to clipboard:\n\n{0}");

                Views.CustomDialog.Show(
                    title,
                    string.Format(messageFormat, safeUrl),
                    Views.DialogType.Warning);
            }
        }
    }

    private static string ResolveLocalized(string key, string fallback)
    {
        try
        {
            var loc = App.Services?.GetService<ILocalizationService>();
            if (loc != null)
            {
                var value = loc.Get(key);
                if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, key, StringComparison.Ordinal))
                    return value;
            }

            if (System.Windows.Application.Current?.TryFindResource(key) is string res &&
                !string.IsNullOrWhiteSpace(res))
            {
                return res;
            }
        }
        catch
        {
            // Fall back cleanly in headless/test contexts
        }

        return fallback;
    }
}
