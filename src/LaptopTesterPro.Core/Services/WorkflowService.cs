using System.Text.Json;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Implementation của IWorkflowService
/// </summary>
public class WorkflowService : IWorkflowService
{
    private const string StateFileName = "workflow_state.json";
    private readonly string _stateFilePath;
    private WorkflowProgress? _currentProgress;

    public WorkflowProgress? CurrentProgress => _currentProgress;
    public bool HasActiveWorkflow => _currentProgress != null && !_currentProgress.IsComplete;

    public event EventHandler<TestCompletedEventArgs>? TestCompleted;
    public event EventHandler<WorkflowCompletedEventArgs>? WorkflowCompleted;
    public event EventHandler? WorkflowCancelled;

    public WorkflowService()
    {
        var appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LaptopTesterPro"
        );
        Directory.CreateDirectory(appDataPath);
        _stateFilePath = Path.Combine(appDataPath, StateFileName);
    }

    public WorkflowDefinition GetWorkflow(WorkflowType type)
    {
        return WorkflowDefinitions.GetByType(type);
    }

    public IEnumerable<WorkflowDefinition> GetAllWorkflows()
    {
        return WorkflowDefinitions.GetAll();
    }

    public WorkflowProgress StartWorkflow(WorkflowType type)
    {
        var definition = GetWorkflow(type);
        _currentProgress = new WorkflowProgress(definition);
        SaveWorkflowState();
        return _currentProgress;
    }

    public void UpdateTestStatus(string testId, WorkflowStepStatus status, string details)
    {
        if (_currentProgress == null) return;

        _currentProgress.UpdateStepResult(testId, status, details);
        
        // Fire test completed event
        TestCompleted?.Invoke(this, new TestCompletedEventArgs(
            testId,
            status,
            details,
            _currentProgress.CurrentStepIndex,
            _currentProgress.TotalSteps
        ));

        // Check if workflow is complete
        if (_currentProgress.IsComplete)
        {
            WorkflowCompleted?.Invoke(this, new WorkflowCompletedEventArgs(_currentProgress));
            // Save state async to avoid blocking
            Task.Run(() => ClearWorkflowState());
        }
        else
        {
            // Save state async to avoid blocking
            Task.Run(() => SaveWorkflowState());
        }
    }

    public void SkipCurrentTest()
    {
        if (_currentProgress?.CurrentStep == null) return;

        var testId = _currentProgress.CurrentStep.TestId;
        _currentProgress.SkipCurrentStep();
        
        TestCompleted?.Invoke(this, new TestCompletedEventArgs(
            testId,
            WorkflowStepStatus.Skipped,
            "Skipped", // Will be localized in UI layer
            _currentProgress.CurrentStepIndex,
            _currentProgress.TotalSteps
        ));

        if (_currentProgress.IsComplete)
        {
            WorkflowCompleted?.Invoke(this, new WorkflowCompletedEventArgs(_currentProgress));
            Task.Run(() => ClearWorkflowState());
        }
        else
        {
            Task.Run(() => SaveWorkflowState());
        }
    }

    public void CancelWorkflow()
    {
        _currentProgress = null;
        ClearWorkflowState();
        WorkflowCancelled?.Invoke(this, EventArgs.Empty);
    }

    public bool RestoreWorkflow()
    {
        try
        {
            if (!File.Exists(_stateFilePath)) return false;

            var json = File.ReadAllText(_stateFilePath);
            var state = JsonSerializer.Deserialize<WorkflowStateDto>(json);
            
            if (state == null) return false;

            var definition = GetWorkflow(state.Type);
            _currentProgress = new WorkflowProgress(
                state.Type,
                definition,
                state.StartedAt,
                state.CompletedAt,
                state.CurrentStepIndex,
                state.Results.Select(r => new WorkflowStepResult(
                    r.TestId,
                    r.Status,
                    r.Details,
                    r.CompletedAt
                )).ToList()
            );

            return true;
        }
        catch
        {
            return false;
        }
    }

    public void SaveWorkflowState()
    {
        if (_currentProgress == null) return;

        try
        {
            var state = new WorkflowStateDto
            {
                Type = _currentProgress.Type,
                StartedAt = _currentProgress.StartedAt,
                CompletedAt = _currentProgress.CompletedAt,
                CurrentStepIndex = _currentProgress.CurrentStepIndex,
                Results = _currentProgress.Results.Select(r => new WorkflowStepResultDto
                {
                    TestId = r.TestId,
                    Status = r.Status,
                    Details = r.Details,
                    CompletedAt = r.CompletedAt
                }).ToList()
            };

            var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_stateFilePath, json);
        }
        catch
        {
            // Ignore save errors
        }
    }

    private void ClearWorkflowState()
    {
        try
        {
            if (File.Exists(_stateFilePath))
            {
                File.Delete(_stateFilePath);
            }
        }
        catch
        {
            // Ignore delete errors
        }
    }

    // DTOs for serialization
    private class WorkflowStateDto
    {
        public WorkflowType Type { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public int CurrentStepIndex { get; set; }
        public List<WorkflowStepResultDto> Results { get; set; } = new();
    }

    private class WorkflowStepResultDto
    {
        public string TestId { get; set; } = "";
        public WorkflowStepStatus Status { get; set; }
        public string Details { get; set; } = "";
        public DateTime CompletedAt { get; set; }
    }
}
