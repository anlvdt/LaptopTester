namespace LaptopTesterPro.Core.Models;

/// <summary>
/// Loại workflow kiểm tra
/// </summary>
public enum WorkflowType
{
    /// <summary>Quy trình kiểm tra khi mua laptop cũ</summary>
    UsedLaptopBuying,
    
    /// <summary>Quy trình kiểm tra định kỳ/bảo trì</summary>
    PeriodicMaintenance,
    
    /// <summary>Quy trình kiểm tra đầy đủ tất cả hạng mục</summary>
    FullTest
}

/// <summary>
/// Trạng thái của một bước test trong workflow
/// </summary>
public enum WorkflowStepStatus
{
    Pending,
    InProgress,
    Passed,
    Failed,
    Warning,
    Skipped,
    Error
}

/// <summary>
/// Định nghĩa một bước trong workflow
/// </summary>
public record WorkflowStep(
    int Order,
    string TestId,
    string TestName,
    string Description,
    bool IsRequired,
    string NavigationTarget
)
{
    public override string ToString() => $"{Order}. {TestName}";
}

/// <summary>
/// Định nghĩa một workflow hoàn chỉnh
/// </summary>
public record WorkflowDefinition(
    WorkflowType Type,
    string Name,
    string Description,
    string Icon,
    List<WorkflowStep> Steps,
    TimeSpan EstimatedDuration
)
{
    public int TotalSteps => Steps.Count;
    public int RequiredSteps => Steps.Count(s => s.IsRequired);

    public override string ToString() => Name;
}

/// <summary>
/// Kết quả của một bước test
/// </summary>
public record WorkflowStepResult(
    string TestId,
    WorkflowStepStatus Status,
    string Details,
    DateTime CompletedAt
);

/// <summary>
/// Tiến độ của một workflow đang thực hiện
/// </summary>
public class WorkflowProgress
{
    public WorkflowType Type { get; }
    public WorkflowDefinition Definition { get; }
    public DateTime StartedAt { get; }
    public DateTime? CompletedAt { get; private set; }
    public int CurrentStepIndex { get; private set; }
    public List<WorkflowStepResult> Results { get; } = new();
    
    public WorkflowProgress(WorkflowDefinition definition)
    {
        Type = definition.Type;
        Definition = definition;
        StartedAt = DateTime.Now;
        CurrentStepIndex = 0;
    }
    
    // For deserialization
    public WorkflowProgress(
        WorkflowType type,
        WorkflowDefinition definition,
        DateTime startedAt,
        DateTime? completedAt,
        int currentStepIndex,
        List<WorkflowStepResult> results)
    {
        Type = type;
        Definition = definition;
        StartedAt = startedAt;
        CompletedAt = completedAt;
        CurrentStepIndex = currentStepIndex;
        Results = results;
    }
    
    public int TotalSteps => Definition.TotalSteps;
    public int CompletedSteps => Results.Count(r => r.Status is WorkflowStepStatus.Passed or WorkflowStepStatus.Failed or WorkflowStepStatus.Warning);
    public int SkippedSteps => Results.Count(r => r.Status == WorkflowStepStatus.Skipped);
    public int PassedSteps => Results.Count(r => r.Status == WorkflowStepStatus.Passed);
    public int FailedSteps => Results.Count(r => r.Status == WorkflowStepStatus.Failed);
    public int WarningSteps => Results.Count(r => r.Status == WorkflowStepStatus.Warning);
    
    public double ProgressPercent => TotalSteps > 0 
        ? (CompletedSteps + SkippedSteps) * 100.0 / TotalSteps 
        : 0;
    
    public bool IsComplete => CompletedSteps + SkippedSteps >= TotalSteps;
    
    public WorkflowStep? CurrentStep => CurrentStepIndex < Definition.Steps.Count 
        ? Definition.Steps[CurrentStepIndex] 
        : null;
    
    public TimeSpan ElapsedTime => (CompletedAt ?? DateTime.Now) - StartedAt;
    
    public TimeSpan EstimatedTimeRemaining
    {
        get
        {
            if (IsComplete) return TimeSpan.Zero;
            var remainingSteps = TotalSteps - (CompletedSteps + SkippedSteps);
            var avgTimePerStep = Definition.EstimatedDuration / TotalSteps;
            return avgTimePerStep * remainingSteps;
        }
    }
    
    public void UpdateStepResult(string testId, WorkflowStepStatus status, string details)
    {
        // Remove existing result for this test if any
        Results.RemoveAll(r => r.TestId == testId);
        
        // Add new result
        Results.Add(new WorkflowStepResult(testId, status, details, DateTime.Now));
        
        // Move to next step if current step matches
        if (CurrentStep?.TestId == testId && status != WorkflowStepStatus.InProgress)
        {
            MoveToNextStep();
        }
        
        // Check if workflow is complete
        if (IsComplete && CompletedAt == null)
        {
            CompletedAt = DateTime.Now;
        }
    }
    
    public void SkipCurrentStep()
    {
        if (CurrentStep != null)
        {
            UpdateStepResult(CurrentStep.TestId, WorkflowStepStatus.Skipped, "workflow.skippedbyuser");
        }
    }
    
    public void MoveToNextStep()
    {
        if (CurrentStepIndex < Definition.Steps.Count - 1)
        {
            CurrentStepIndex++;
        }
    }
    
    public WorkflowStepResult? GetResultForStep(string testId)
    {
        return Results.FirstOrDefault(r => r.TestId == testId);
    }
    
    public WorkflowStepStatus GetStepStatus(string testId)
    {
        var result = GetResultForStep(testId);
        if (result != null) return result.Status;
        
        var step = Definition.Steps.FirstOrDefault(s => s.TestId == testId);
        if (step != null && CurrentStep?.TestId == testId)
            return WorkflowStepStatus.InProgress;
        
        return WorkflowStepStatus.Pending;
    }
}
