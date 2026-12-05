namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Helper to open URLs safely when app runs as administrator.
/// Using explorer.exe bypasses the security boundary between elevated/non-elevated processes.
/// </summary>
public static class UrlHelper
{
    public static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = url,
                UseShellExecute = false
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[UrlHelper.OpenUrl] explorer.exe failed: {ex.Message}");
            // Fallback
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex2)
            {
                System.Diagnostics.Debug.WriteLine($"[UrlHelper.OpenUrl] UseShellExecute fallback failed: {ex2.Message}");
                // Copy URL to clipboard for user convenience
                try { System.Windows.Clipboard.SetText(url); }
                catch (Exception clipEx) { System.Diagnostics.Debug.WriteLine($"[UrlHelper.OpenUrl] Clipboard copy failed: {clipEx.Message}"); }
                Views.CustomDialog.Show(
                    "Cannot open link",
                    $"URL has been copied to clipboard:\n\n{url}",
                    Views.DialogType.Warning);
            }
        }
    }
}
