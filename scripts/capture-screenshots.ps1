param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath,

    [string]$OutputDir = "screenshots",

    [int]$Width = 1360,

    [int]$Height = 840
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "Executable not found: $ExePath"
}

$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

$csharpSource = @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

public static class ScreenCaptureHelper
{
    private const int SW_RESTORE = 9;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOP = IntPtr.Zero;
    private const uint PW_RENDERFULLCONTENT = 0x00000002;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const int CDS_UPDATEREGISTRY = 0x00000001;
    private const int DISP_CHANGE_SUCCESSFUL = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct DEVMODE
    {
        private const int CCHDEVICENAME = 32;
        private const int CCHFORMNAME = 32;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHDEVICENAME)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHFORMNAME)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern int ChangeDisplaySettings(ref DEVMODE lpDevMode, int dwFlags);

    public static string TrySetBestDisplayMode(int minW, int minH)
    {
        try { SetProcessDPIAware(); } catch { }

        DEVMODE current = new DEVMODE();
        current.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref current))
        {
            Console.WriteLine(string.Format("Current display mode: {0}x{1} @ {2}Hz ({3}bpp)",
                current.dmPelsWidth, current.dmPelsHeight, current.dmDisplayFrequency, current.dmBitsPerPel));
        }

        var preferred = new[]
        {
            new[] { 1440, 900 },
            new[] { 1600, 900 },
            new[] { 1920, 1080 },
            new[] { 1366, 768 },
            new[] { 1280, 800 }
        };

        var available = new List<DEVMODE>();
        var seen = new HashSet<string>();
        int idx = 0;
        while (true)
        {
            DEVMODE mode = new DEVMODE();
            mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            if (!EnumDisplaySettings(null, idx, ref mode))
                break;
            string key = mode.dmPelsWidth + "x" + mode.dmPelsHeight + "x" + mode.dmBitsPerPel;
            if (!seen.Contains(key))
            {
                seen.Add(key);
                Console.WriteLine("  Available mode: " + key);
            }
            available.Add(mode);
            idx++;
        }

        if (current.dmPelsWidth >= minW && current.dmPelsHeight >= minH)
        {
            return current.dmPelsWidth + "x" + current.dmPelsHeight;
        }

        foreach (var target in preferred)
        {
            int tw = target[0];
            int th = target[1];
            if (tw < minW || th < minH) continue;

            foreach (var m in available)
            {
                if (m.dmPelsWidth == tw && m.dmPelsHeight == th && m.dmBitsPerPel >= 24)
                {
                    DEVMODE candidate = m;
                    int res = ChangeDisplaySettings(ref candidate, CDS_UPDATEREGISTRY);
                    if (res == DISP_CHANGE_SUCCESSFUL)
                    {
                        Console.WriteLine(string.Format("Changed display mode to {0}x{1}", tw, th));
                        return tw + "x" + th;
                    }
                    else
                    {
                        Console.WriteLine(string.Format("ChangeDisplaySettings({0}x{1}) returned {2}", tw, th, res));
                    }
                }
            }
        }

        return current.dmPelsWidth + "x" + current.dmPelsHeight;
    }

    public static void RestoreAndResize(IntPtr hWnd, int x, int y, int w, int h)
    {
        ShowWindow(hWnd, SW_RESTORE);
        SetForegroundWindow(hWnd);
        SetWindowPos(hWnd, HWND_TOP, x, y, w, h, SWP_SHOWWINDOW);
    }

    public static void MoveCursor(int x, int y)
    {
        SetCursorPos(x, y);
    }

    public static void ClickPoint(int x, int y)
    {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(60);
        mouse_event(MOUSEEVENTF_LEFTDOWN, x, y, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(50);
        mouse_event(MOUSEEVENTF_LEFTUP, x, y, 0, UIntPtr.Zero);
    }

    public static AutomationElement FindByAutomationId(AutomationElement root, string id)
    {
        if (root == null || string.IsNullOrEmpty(id)) return null;
        return root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id));
    }

    public static bool ClickAutomationId(AutomationElement root, string id)
    {
        var el = FindByAutomationId(root, id);
        if (el == null) return false;

        Rect rect = el.Current.BoundingRectangle;
        if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
            return false;

        int cx = (int)Math.Round(rect.Left + rect.Width / 2.0);
        int cy = (int)Math.Round(rect.Top + rect.Height / 2.0);
        ClickPoint(cx, cy);
        System.Threading.Thread.Sleep(60);
        MoveCursor(2, 2);
        return true;
    }

    private static int CountUniqueSampleColors(Bitmap bmp)
    {
        var colors = new HashSet<int>();
        int stepX = Math.Max(1, bmp.Width / 24);
        int stepY = Math.Max(1, bmp.Height / 24);
        for (int y = 4; y < bmp.Height - 4; y += stepY)
        {
            for (int x = 4; x < bmp.Width - 4; x += stepX)
            {
                colors.Add(bmp.GetPixel(x, y).ToArgb());
            }
        }
        return colors.Count;
    }

    public static void CaptureWindowPng(IntPtr hWnd, string path)
    {
        RECT rect;
        if (!GetWindowRect(hWnd, out rect))
            throw new InvalidOperationException("GetWindowRect failed.");

        int w = rect.Right - rect.Left;
        int h = rect.Bottom - rect.Top;
        if (w <= 0 || h <= 0)
            throw new InvalidOperationException(string.Format("Invalid window dimensions: {0}x{1}", w, h));

        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            bool captured = false;
            using (var g = Graphics.FromImage(bmp))
            {
                IntPtr hdc = g.GetHdc();
                try
                {
                    captured = PrintWindow(hWnd, hdc, PW_RENDERFULLCONTENT);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }
            }

            int uniqueColors = captured ? CountUniqueSampleColors(bmp) : 0;
            string method = "PrintWindow";
            if (!captured || uniqueColors <= 2)
            {
                method = "CopyFromScreen";
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new System.Drawing.Size(w, h), CopyPixelOperation.SourceCopy);
                }
                uniqueColors = CountUniqueSampleColors(bmp);
            }

            bmp.Save(path, ImageFormat.Png);
            Console.WriteLine(string.Format("Saved {0} ({1}x{2}, method={3}, sampleColors={4})",
                path, w, h, method, uniqueColors));
        }
    }
}
"@

Add-Type -TypeDefinition $csharpSource -ReferencedAssemblies @(
    "System.Drawing",
    "UIAutomationClient",
    "UIAutomationTypes",
    "WindowsBase"
)

function Write-AppSettings {
    param([Parameter(Mandatory = $true)][string]$Theme)

    $repoRoot = Split-Path -Parent $PSScriptRoot
    $versionFile = Join-Path $repoRoot "VERSION"
    $currentVersion = "3.9.3"
    if (Test-Path -LiteralPath $versionFile) {
        $rawVersion = (Get-Content -LiteralPath $versionFile -Raw).Trim()
        if (-not [string]::IsNullOrWhiteSpace($rawVersion)) {
            $currentVersion = $rawVersion
        }
    }

    $appDataDir = Join-Path $env:LOCALAPPDATA "LaptopTesterPro"
    New-Item -ItemType Directory -Path $appDataDir -Force | Out-Null
    $settingsPath = Join-Path $appDataDir "settings.json"

    $payload = [ordered]@{
        Theme                       = $Theme
        Language                    = "en"
        ShowOnboarding              = $false
        LastSeenVersion             = $currentVersion
        ShowPageUsageHints          = $false
        EnableAnonymousUsageMetrics = $false
        MaskSensitiveData           = $true
    } | ConvertTo-Json -Depth 3

    [System.IO.File]::WriteAllText($settingsPath, $payload, [System.Text.UTF8Encoding]::new($false))
    Write-Host "Wrote $settingsPath (Theme=$Theme, Language=en, Version=$currentVersion)"
}

function Start-AppAndWaitReady {
    $proc = Start-Process -FilePath $ExePath -ArgumentList "--force-start" -PassThru
    $deadline = (Get-Date).AddSeconds(35)
    $hwnd = [IntPtr]::Zero
    $root = $null

    while ((Get-Date) -lt $deadline) {
        if ($proc.HasExited) {
            throw "Application exited unexpectedly with code $($proc.ExitCode)"
        }
        $proc.Refresh()
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) {
            $hwnd = $proc.MainWindowHandle
            try {
                $candidate = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
                if ($null -ne $candidate) {
                    $homeBtn = [ScreenCaptureHelper]::FindByAutomationId($candidate, "MainNavHome")
                    if ($null -ne $homeBtn) {
                        $root = $candidate
                        break
                    }
                }
            }
            catch {
                # UIA tree may still be initializing
            }
        }
        Start-Sleep -Milliseconds 300
    }

    if ($hwnd -eq [IntPtr]::Zero -or $null -eq $root) {
        try { $proc.Kill() } catch {}
        throw "Timed out waiting for MainWindow UIA tree."
    }

    [ScreenCaptureHelper]::RestoreAndResize($hwnd, 20, 20, $Width, $Height)
    [ScreenCaptureHelper]::MoveCursor(2, 2)
    Start-Sleep -Milliseconds 5000

    return @{
        Process = $proc
        Hwnd    = $hwnd
        Root    = $root
    }
}

function Stop-AppCleanly {
    param($Proc)
    if ($null -eq $Proc) { return }
    try {
        if (-not $Proc.HasExited) {
            [void]$Proc.CloseMainWindow()
            if (-not $Proc.WaitForExit(3500)) {
                $Proc.Kill()
                $Proc.WaitForExit(3000) | Out-Null
            }
        }
    }
    catch {
        try { Stop-Process -Id $Proc.Id -Force -ErrorAction SilentlyContinue } catch {}
    }
    Start-Sleep -Milliseconds 700
}

function Navigate-AndCapture {
    param(
        $Session,
        [string]$AutomationId,
        [string]$FileName,
        [int]$DelayMs = 2500
    )

    if (-not [string]::IsNullOrEmpty($AutomationId)) {
        $ok = [ScreenCaptureHelper]::ClickAutomationId($Session.Root, $AutomationId)
        if (-not $ok) {
            throw "Could not find or click AutomationId '$AutomationId' before capturing $FileName"
        }
        Start-Sleep -Milliseconds $DelayMs
    }

    $dest = Join-Path $OutputDir $FileName
    [ScreenCaptureHelper]::CaptureWindowPng($Session.Hwnd, $dest)
}

$activeMode = [ScreenCaptureHelper]::TrySetBestDisplayMode($Width + 40, $Height + 40)
Write-Host "Active display mode: $activeMode"

$expectedFiles = @(
    "dashboard-dark.png",
    "workflows.png",
    "hardware-hub.png",
    "device-hub.png",
    "report.png",
    "settings.png",
    "command-palette.png",
    "dashboard-light.png"
)

# Pass 1: Dark Theme captures
Write-AppSettings -Theme "Dark"
$session = $null
try {
    $session = Start-AppAndWaitReady
    Navigate-AndCapture -Session $session -AutomationId "" -FileName "dashboard-dark.png" -DelayMs 0
    Navigate-AndCapture -Session $session -AutomationId "MainNavWorkflow" -FileName "workflows.png" -DelayMs 2200
    Navigate-AndCapture -Session $session -AutomationId "MainNavHardware" -FileName "hardware-hub.png" -DelayMs 2200
    Navigate-AndCapture -Session $session -AutomationId "MainNavDevices" -FileName "device-hub.png" -DelayMs 2200
    Navigate-AndCapture -Session $session -AutomationId "MainNavReport" -FileName "report.png" -DelayMs 2800
    Navigate-AndCapture -Session $session -AutomationId "ShellSettings" -FileName "settings.png" -DelayMs 2000
    [void][ScreenCaptureHelper]::ClickAutomationId($session.Root, "MainNavHome")
    Start-Sleep -Milliseconds 1500
    Navigate-AndCapture -Session $session -AutomationId "ShellCommandPalette" -FileName "command-palette.png" -DelayMs 1000
}
finally {
    if ($null -ne $session) {
        Stop-AppCleanly -Proc $session.Process
    }
}

# Pass 2: Light Theme capture
Write-AppSettings -Theme "Light"
$session = $null
try {
    $session = Start-AppAndWaitReady
    Navigate-AndCapture -Session $session -AutomationId "" -FileName "dashboard-light.png" -DelayMs 0
}
finally {
    if ($null -ne $session) {
        Stop-AppCleanly -Proc $session.Process
    }
}

# Validate outputs
$missingOrSmall = @()
foreach ($file in $expectedFiles) {
    $full = Join-Path $OutputDir $file
    if (-not (Test-Path -LiteralPath $full)) {
        $missingOrSmall += "$file (missing)"
        continue
    }
    $len = (Get-Item -LiteralPath $full).Length
    Write-Host ("Verified {0}: {1} bytes" -f $file, $len)
    if ($len -lt 15360) {
        $missingOrSmall += "$file (too small: $len bytes)"
    }
}

if ($missingOrSmall.Count -gt 0) {
    throw ("Screenshot validation failed: " + ($missingOrSmall -join ", "))
}

Write-Host "All $($expectedFiles.Count) screenshots captured cleanly."
