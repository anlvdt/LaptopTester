# Design Document: Quick Test Evaluation

## Overview

Thiết kế hệ thống đánh giá riêng cho Quick Test Wizard với logic tính điểm độc lập, chức năng xuất báo cáo nhanh, và đảm bảo tính nhất quán với các màn hình khác (Report, History).

## Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                    Quick Test Wizard                             │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────────────────┐  │
│  │ 9 Test Steps│──│Score Engine │──│ Quick Report Generator  │  │
│  └─────────────┘  └─────────────┘  └─────────────────────────┘  │
└─────────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────────┐
│                    TestResultsStore                              │
│  ┌─────────────────┐  ┌─────────────────┐                       │
│  │ QuickTest Source│  │ Other Sources   │                       │
│  │ (tagged results)│  │ (Workflow, etc) │                       │
│  └─────────────────┘  └─────────────────┘                       │
└─────────────────────────────────────────────────────────────────┘
                           │
              ┌────────────┴────────────┐
              ▼                         ▼
┌─────────────────────┐    ┌─────────────────────┐
│    Report Page      │    │    History Page     │
│ (filter by source)  │    │ (show source type)  │
└─────────────────────┘    └─────────────────────┘
```

## Components and Interfaces

### 1. QuickTestScoreEngine

Tính điểm riêng cho Quick Test, không phụ thuộc vào các test khác.

```csharp
public class QuickTestScoreEngine
{
    // Point values for each test
    private static readonly Dictionary<string, int> TestPoints = new()
    {
        ["Hardware"] = 15,
        ["Storage"] = 15,
        ["Battery"] = 15,
        ["Display"] = 15,
        ["Keyboard"] = 10,
        ["Touchpad"] = 10,
        ["Speaker"] = 8,
        ["Microphone"] = 6,
        ["Camera"] = 6
    };
    
    public QuickTestScore Calculate(Dictionary<string, string> testStatuses);
    public string GetVerdict(int score);
    public List<ScoreDeduction> GetDeductions(Dictionary<string, string> testStatuses);
}

public class QuickTestScore
{
    public int TotalScore { get; set; }
    public string Verdict { get; set; }
    public string VerdictColor { get; set; }
    public List<ScoreDeduction> Deductions { get; set; }
}

public class ScoreDeduction
{
    public string TestName { get; set; }
    public string Status { get; set; }
    public int PointsDeducted { get; set; }
    public string Reason { get; set; }
}
```

### 2. QuickReportGenerator

Tạo báo cáo nhanh chỉ từ kết quả Quick Test.

```csharp
public interface IQuickReportGenerator
{
    Task<string> GeneratePdfAsync(QuickTestSession session);
    Task<string> GenerateHtmlAsync(QuickTestSession session);
}

public class QuickTestSession
{
    public DateTime Date { get; set; }
    public string MachineName { get; set; }
    public string MachineModel { get; set; }
    public HardwareSummary Hardware { get; set; }
    public List<QuickTestResult> Results { get; set; }
    public int Score { get; set; }
    public string Verdict { get; set; }
}
```

### 3. TestResultsStore Enhancement

Thêm source tagging để phân biệt nguồn kết quả.

```csharp
public enum TestSource
{
    QuickTest,
    Workflow,
    Manual
}

public class TestResultEntry
{
    public string TestName { get; set; }
    public TestStatus Status { get; set; }
    public string Details { get; set; }
    public TestSource Source { get; set; }
    public DateTime Timestamp { get; set; }
}
```

## Data Models

### QuickTestResult

```csharp
public class QuickTestResult
{
    public string TestName { get; set; }
    public string Status { get; set; }  // Passed, Warning, Failed, Skipped
    public string Details { get; set; }
    public int MaxPoints { get; set; }
    public int EarnedPoints { get; set; }
}
```

### Verdict Mapping

| Score Range | Verdict | Color |
|-------------|---------|-------|
| 100 | Máy rất tốt | #10B981 (Green) |
| 80-99 | Máy tốt - Đáng mua | #10B981 (Green) |
| 50-79 | Cần cân nhắc | #F59E0B (Amber) |
| 0-49 | Không nên mua | #EF4444 (Red) |

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system.*

### Property 1: Score Calculation Correctness

*For any* combination of 9 test statuses (Passed, Warning, Failed, Skipped), the calculated score SHALL equal the sum of earned points where:
- Passed = full points for that test
- Warning = 50% of points for that test
- Failed/Skipped = 0 points

**Validates: Requirements 1.1**

### Property 2: Verdict Mapping Correctness

*For any* score value from 0 to 100, the verdict SHALL match exactly one of the defined ranges:
- score == 100 → "Máy rất tốt"
- 80 <= score < 100 → "Máy tốt - Đáng mua"
- 50 <= score < 80 → "Cần cân nhắc"
- score < 50 → "Không nên mua"

**Validates: Requirements 1.2, 1.3, 1.4, 1.5**

### Property 3: Report Content Isolation

*For any* Quick Report export, the report SHALL contain ONLY results from the current Quick Test session (9 tests) and SHALL NOT include results from other test sources (Workflow, Manual).

**Validates: Requirements 2.2, 2.3, 5.3**

### Property 4: Deduction Transparency

*For any* test with status Warning or Failed, the score deduction SHALL be calculated correctly:
- Warning: deduction = 50% of test's max points
- Failed: deduction = 100% of test's max points

**Validates: Requirements 4.2, 4.3, 4.4**

### Property 5: Source Tagging Correctness

*For any* Quick Test result saved to TestResultsStore, the result SHALL have source tag "QuickTest" and SHALL be retrievable by filtering on that source.

**Validates: Requirements 5.1, 5.3**

### Property 6: Running Score Consistency

*For any* step N in Quick Test (1-9), the running score after step N SHALL equal the sum of earned points from steps 1 to N.

**Validates: Requirements 4.1**

## Error Handling

1. **Missing Test Results**: If a test is skipped, treat as 0 points but don't show as error
2. **Export Failure**: Show error message and allow retry
3. **Storage Failure**: Log error but don't block UI

## Testing Strategy

### Unit Tests
- Test score calculation with various combinations
- Test verdict mapping at boundary values (49, 50, 79, 80, 99, 100)
- Test deduction calculation for each test type

### Property-Based Tests
- Property 1: Score calculation consistency
- Property 2: Verdict mapping correctness

### Integration Tests
- Test export PDF/HTML with real data
- Test History page displays Quick Test sessions correctly
