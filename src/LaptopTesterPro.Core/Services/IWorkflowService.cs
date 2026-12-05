using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Event args khi một test hoàn thành trong workflow
/// </summary>
public class TestCompletedEventArgs : EventArgs
{
    public string TestId { get; }
    public WorkflowStepStatus Status { get; }
    public string Details { get; }
    public int StepIndex { get; }
    public int TotalSteps { get; }

    public TestCompletedEventArgs(string testId, WorkflowStepStatus status, string details, int stepIndex, int totalSteps)
    {
        TestId = testId;
        Status = status;
        Details = details;
        StepIndex = stepIndex;
        TotalSteps = totalSteps;
    }
}

/// <summary>
/// Event args khi workflow hoàn thành
/// </summary>
public class WorkflowCompletedEventArgs : EventArgs
{
    public WorkflowProgress Progress { get; }
    public int PassedCount { get; }
    public int FailedCount { get; }
    public int WarningCount { get; }
    public int SkippedCount { get; }

    public WorkflowCompletedEventArgs(WorkflowProgress progress)
    {
        Progress = progress;
        PassedCount = progress.PassedSteps;
        FailedCount = progress.FailedSteps;
        WarningCount = progress.WarningSteps;
        SkippedCount = progress.SkippedSteps;
    }
}

/// <summary>
/// Service quản lý workflow kiểm tra
/// </summary>
public interface IWorkflowService
{
    /// <summary>
    /// Workflow đang hoạt động (null nếu không có)
    /// </summary>
    WorkflowProgress? CurrentProgress { get; }
    
    /// <summary>
    /// Kiểm tra có workflow đang hoạt động không
    /// </summary>
    bool HasActiveWorkflow { get; }
    
    /// <summary>
    /// Lấy định nghĩa workflow theo type
    /// </summary>
    WorkflowDefinition GetWorkflow(WorkflowType type);
    
    /// <summary>
    /// Lấy tất cả workflows
    /// </summary>
    IEnumerable<WorkflowDefinition> GetAllWorkflows();
    
    /// <summary>
    /// Bắt đầu một workflow mới
    /// </summary>
    WorkflowProgress StartWorkflow(WorkflowType type);
    
    /// <summary>
    /// Cập nhật trạng thái của một test
    /// </summary>
    void UpdateTestStatus(string testId, WorkflowStepStatus status, string details);
    
    /// <summary>
    /// Bỏ qua test hiện tại
    /// </summary>
    void SkipCurrentTest();
    
    /// <summary>
    /// Hủy workflow hiện tại
    /// </summary>
    void CancelWorkflow();
    
    /// <summary>
    /// Khôi phục workflow từ state đã lưu
    /// </summary>
    bool RestoreWorkflow();
    
    /// <summary>
    /// Lưu state workflow hiện tại
    /// </summary>
    void SaveWorkflowState();
    
    /// <summary>
    /// Event khi một test hoàn thành
    /// </summary>
    event EventHandler<TestCompletedEventArgs>? TestCompleted;
    
    /// <summary>
    /// Event khi workflow hoàn thành
    /// </summary>
    event EventHandler<WorkflowCompletedEventArgs>? WorkflowCompleted;
    
    /// <summary>
    /// Event khi workflow bị hủy
    /// </summary>
    event EventHandler? WorkflowCancelled;
}
