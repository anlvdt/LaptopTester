using System;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Service để điều phối navigation giữa QuickTestWizard và các màn hình test
/// Khi wizard cần test, nó sẽ navigate đến màn hình test tương ứng
/// Khi test xong, màn hình test sẽ gọi callback để quay về wizard với kết quả
/// </summary>
public interface IQuickTestNavigationService
{
    /// <summary>
    /// Đang trong chế độ Quick Test hay không
    /// </summary>
    bool IsInQuickTestMode { get; }
    
    /// <summary>
    /// Loại test hiện tại đang chờ kết quả
    /// </summary>
    QuickTestType? CurrentTestType { get; }
    
    /// <summary>
    /// Bắt đầu quick test mode - gọi từ QuickTestWizard
    /// </summary>
    void StartQuickTestMode();
    
    /// <summary>
    /// Kết thúc quick test mode
    /// </summary>
    void EndQuickTestMode();
    
    /// <summary>
    /// Yêu cầu navigate đến màn hình test - gọi từ QuickTestWizard
    /// </summary>
    void RequestNavigateToTest(QuickTestType testType, Action<QuickTestResult> onComplete);
    
    /// <summary>
    /// Báo cáo kết quả test - gọi từ các màn hình test (Keyboard, Touchpad, Speaker, Camera)
    /// </summary>
    void ReportTestResult(QuickTestResult result);
    
    /// <summary>
    /// Event khi cần navigate đến test screen
    /// MainViewModel sẽ subscribe để thực hiện navigation
    /// </summary>
    event EventHandler<QuickTestNavigationEventArgs>? NavigateToTestRequested;
    
    /// <summary>
    /// Event khi cần quay về QuickTest wizard
    /// </summary>
    event EventHandler? NavigateBackToWizardRequested;
}

public enum QuickTestType
{
    Display,
    Keyboard,
    Touchpad,
    Speaker,
    Camera
}

public class QuickTestResult
{
    public QuickTestType TestType { get; set; }
    public bool Passed { get; set; }
    public bool Skipped { get; set; }
    public string? Message { get; set; }
    public int? Score { get; set; } // Optional score 0-100
}

public class QuickTestNavigationEventArgs : EventArgs
{
    public QuickTestType TestType { get; set; }
    public string PageName { get; set; } = "";
}

public class QuickTestNavigationService : IQuickTestNavigationService
{
    private Action<QuickTestResult>? _currentCallback;
    
    public bool IsInQuickTestMode { get; private set; }
    public QuickTestType? CurrentTestType { get; private set; }
    
    public event EventHandler<QuickTestNavigationEventArgs>? NavigateToTestRequested;
    public event EventHandler? NavigateBackToWizardRequested;
    
    public void StartQuickTestMode()
    {
        IsInQuickTestMode = true;
    }
    
    public void EndQuickTestMode()
    {
        IsInQuickTestMode = false;
        CurrentTestType = null;
        _currentCallback = null;
    }
    
    public void RequestNavigateToTest(QuickTestType testType, Action<QuickTestResult> onComplete)
    {
        if (!IsInQuickTestMode) return;
        
        CurrentTestType = testType;
        _currentCallback = onComplete;
        
        var pageName = testType switch
        {
            QuickTestType.Display => "Display",
            QuickTestType.Keyboard => "Keyboard",
            QuickTestType.Touchpad => "Touchpad",
            QuickTestType.Speaker => "Speaker",
            QuickTestType.Camera => "Camera",
            _ => ""
        };
        
        NavigateToTestRequested?.Invoke(this, new QuickTestNavigationEventArgs
        {
            TestType = testType,
            PageName = pageName
        });
    }
    
    public void ReportTestResult(QuickTestResult result)
    {
        if (!IsInQuickTestMode || CurrentTestType == null) return;
        
        var callback = _currentCallback;
        CurrentTestType = null;
        _currentCallback = null;
        
        // Invoke callback trước
        callback?.Invoke(result);
        
        // Sau đó navigate về wizard
        NavigateBackToWizardRequested?.Invoke(this, EventArgs.Empty);
    }
}
