using System.Text.Json;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Implementation của IWorkflowService
/// </summary>
public class WorkflowService : IWorkflowService
{
    private const string StateFileName = "workflow_state.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _stateFilePath;
    private readonly object _stateLock = new();
    private WorkflowProgress? _currentProgress;

    public WorkflowProgress? CurrentProgress => _currentProgress;
    public bool HasActiveWorkflow => _currentProgress != null && !_currentProgress.IsComplete;

    public event EventHandler<TestCompletedEventArgs>? TestCompleted;
    public event EventHandler<WorkflowCompletedEventArgs>? WorkflowCompleted;
    public event EventHandler? WorkflowCancelled;

    public WorkflowService(IAppDataPathResolver? pathResolver = null)
    {
        var resolver = pathResolver ?? AppDataPathResolver.Current;
        var appDataPath = resolver.GetWritableDataDirectory();
        if (!string.IsNullOrEmpty(appDataPath) && AppDataPathResolver.TryCreateDirectory(appDataPath))
            _stateFilePath = Path.Combine(appDataPath, StateFileName);
        else
            _stateFilePath = string.Empty;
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
        WorkflowProgress progress;
        lock (_stateLock)
        {
            _currentProgress = new WorkflowProgress(definition);
            progress = _currentProgress;
            SaveWorkflowStateLocked();
        }
        return progress;
    }

    public void UpdateTestStatus(string testId, WorkflowStepStatus status, string details)
    {
        TestCompletedEventArgs? stepArgs = null;
        WorkflowCompletedEventArgs? completedArgs = null;

        lock (_stateLock)
        {
            if (_currentProgress == null) return;

            _currentProgress.UpdateStepResult(testId, status, details);
            stepArgs = new TestCompletedEventArgs(
                testId,
                status,
                details,
                _currentProgress.CurrentStepIndex,
                _currentProgress.TotalSteps
            );

            if (_currentProgress.IsComplete)
            {
                completedArgs = new WorkflowCompletedEventArgs(_currentProgress);
                ClearWorkflowStateLocked();
            }
            else
            {
                SaveWorkflowStateLocked();
            }
        }

        TestCompleted?.Invoke(this, stepArgs);
        if (completedArgs != null)
            WorkflowCompleted?.Invoke(this, completedArgs);
    }

    public void SkipCurrentTest()
    {
        TestCompletedEventArgs? stepArgs = null;
        WorkflowCompletedEventArgs? completedArgs = null;

        lock (_stateLock)
        {
            if (_currentProgress?.CurrentStep == null) return;

            var testId = _currentProgress.CurrentStep.TestId;
            _currentProgress.SkipCurrentStep();

            stepArgs = new TestCompletedEventArgs(
                testId,
                WorkflowStepStatus.Skipped,
                "Skipped", // Will be localized in UI layer
                _currentProgress.CurrentStepIndex,
                _currentProgress.TotalSteps
            );

            if (_currentProgress.IsComplete)
            {
                completedArgs = new WorkflowCompletedEventArgs(_currentProgress);
                ClearWorkflowStateLocked();
            }
            else
            {
                SaveWorkflowStateLocked();
            }
        }

        TestCompleted?.Invoke(this, stepArgs);
        if (completedArgs != null)
            WorkflowCompleted?.Invoke(this, completedArgs);
    }

    public void CancelWorkflow()
    {
        lock (_stateLock)
        {
            _currentProgress = null;
            ClearWorkflowStateLocked();
        }
        WorkflowCancelled?.Invoke(this, EventArgs.Empty);
    }

    public bool RestoreWorkflow()
    {
        lock (_stateLock)
        {
            try
            {
                if (string.IsNullOrEmpty(_stateFilePath) || !File.Exists(_stateFilePath)) return false;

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
    }

    public void SaveWorkflowState()
    {
        lock (_stateLock)
        {
            SaveWorkflowStateLocked();
        }
    }

    private void SaveWorkflowStateLocked()
    {
        if (_currentProgress == null || string.IsNullOrEmpty(_stateFilePath)) return;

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

            var dir = Path.GetDirectoryName(_stateFilePath);
            if (!string.IsNullOrEmpty(dir))
                AppDataPathResolver.TryCreateDirectory(dir);

            var json = JsonSerializer.Serialize(state, JsonOptions);
            var tempPath = _stateFilePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _stateFilePath, overwrite: true);
        }
        catch
        {
            // Ignore save errors
        }
    }

    private void ClearWorkflowStateLocked()
    {
        if (string.IsNullOrEmpty(_stateFilePath)) return;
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
