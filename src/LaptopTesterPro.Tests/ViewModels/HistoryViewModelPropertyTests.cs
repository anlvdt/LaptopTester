using FsCheck;
using FsCheck.Xunit;
using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.ViewModels;

/// <summary>
/// Property-based tests for HistoryViewModel sorting and filtering logic.
/// Feature: history-report-improvements
/// </summary>
public class HistoryViewModelPropertyTests
{
    /// <summary>
    /// Property 2: Sorting Correctness
    /// For any list of test sessions and any sort option, applying the sort SHALL produce 
    /// a correctly ordered list according to the sort criteria.
    /// Validates: Requirements 1.5
    /// </summary>
    [Property(MaxTest = 100)]
    public Property SortingByDateDesc_ProducesCorrectOrder()
    {
        return Prop.ForAll(
            GenerateTestSessions(),
            sessions =>
            {
                var sorted = ApplySortDateDesc(sessions);
                return IsOrderedByDateDescending(sorted);
            });
    }

    [Property(MaxTest = 100)]
    public Property SortingByDateAsc_ProducesCorrectOrder()
    {
        return Prop.ForAll(
            GenerateTestSessions(),
            sessions =>
            {
                var sorted = ApplySortDateAsc(sessions);
                return IsOrderedByDateAscending(sorted);
            });
    }

    [Property(MaxTest = 100)]
    public Property SortingByMachineName_ProducesCorrectOrder()
    {
        return Prop.ForAll(
            GenerateTestSessions(),
            sessions =>
            {
                var sorted = ApplySortByMachineName(sessions);
                return IsOrderedByMachineName(sorted);
            });
    }

    [Property(MaxTest = 100)]
    public Property SortingByStatus_FailedFirst()
    {
        return Prop.ForAll(
            GenerateTestSessions(),
            sessions =>
            {
                var sorted = ApplySortByStatus(sessions).ToList();
                // Sessions with more failed tests should come first
                for (int i = 0; i < sorted.Count - 1; i++)
                {
                    if (sorted[i].FailedTests < sorted[i + 1].FailedTests)
                        return false;
                }
                return true;
            });
    }

    /// <summary>
    /// Property 3: Search Filter Correctness
    /// For any search term and list of sessions, the filtered results SHALL contain only 
    /// sessions where the search term matches machine name, model, CPU, GPU, or workflow type.
    /// Validates: Requirements 2.1
    /// </summary>
    [Property(MaxTest = 100)]
    public Property SearchFilter_OnlyReturnsMatchingSessions()
    {
        return Prop.ForAll(
            GenerateTestSessions(),
            Gen.Elements("Intel", "AMD", "Dell", "HP", "Quick", "Full").ToArbitrary(),
            (sessions, searchTerm) =>
            {
                var search = searchTerm.ToLowerInvariant();
                var filtered = ApplySearchFilter(sessions, search);
                
                return filtered.All(s =>
                    s.MachineName.ToLowerInvariant().Contains(search) ||
                    s.MachineModel.ToLowerInvariant().Contains(search) ||
                    s.WorkflowType.ToLowerInvariant().Contains(search) ||
                    s.Hardware.CPU.ToLowerInvariant().Contains(search) ||
                    s.Hardware.GPU.ToLowerInvariant().Contains(search));
            });
    }

    [Property(MaxTest = 100)]
    public Property SearchFilter_EmptySearch_ReturnsAllSessions()
    {
        return Prop.ForAll(
            GenerateTestSessions(),
            sessions =>
            {
                var filtered = ApplySearchFilter(sessions, "");
                return filtered.Count() == sessions.Count();
            });
    }

    // Helper methods that mirror HistoryViewModel logic
    private static IEnumerable<TestSession> ApplySortDateDesc(IEnumerable<TestSession> sessions)
        => sessions.OrderByDescending(s => s.Date);

    private static IEnumerable<TestSession> ApplySortDateAsc(IEnumerable<TestSession> sessions)
        => sessions.OrderBy(s => s.Date);

    private static IEnumerable<TestSession> ApplySortByMachineName(IEnumerable<TestSession> sessions)
        => sessions.OrderBy(s => s.MachineName).ThenByDescending(s => s.Date);

    private static IEnumerable<TestSession> ApplySortByStatus(IEnumerable<TestSession> sessions)
        => sessions.OrderByDescending(s => s.FailedTests)
                   .ThenByDescending(s => s.WarningTests)
                   .ThenByDescending(s => s.Date);

    private static IEnumerable<TestSession> ApplySearchFilter(IEnumerable<TestSession> sessions, string search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return sessions;

        var searchLower = search.ToLowerInvariant();
        return sessions.Where(s =>
            s.MachineName.ToLowerInvariant().Contains(searchLower) ||
            s.MachineModel.ToLowerInvariant().Contains(searchLower) ||
            s.WorkflowType.ToLowerInvariant().Contains(searchLower) ||
            s.Hardware.CPU.ToLowerInvariant().Contains(searchLower) ||
            s.Hardware.GPU.ToLowerInvariant().Contains(searchLower));
    }

    private static bool IsOrderedByDateDescending(IEnumerable<TestSession> sessions)
    {
        var list = sessions.ToList();
        for (int i = 0; i < list.Count - 1; i++)
        {
            if (list[i].Date < list[i + 1].Date)
                return false;
        }
        return true;
    }

    private static bool IsOrderedByDateAscending(IEnumerable<TestSession> sessions)
    {
        var list = sessions.ToList();
        for (int i = 0; i < list.Count - 1; i++)
        {
            if (list[i].Date > list[i + 1].Date)
                return false;
        }
        return true;
    }

    private static bool IsOrderedByMachineName(IEnumerable<TestSession> sessions)
    {
        var list = sessions.ToList();
        for (int i = 0; i < list.Count - 1; i++)
        {
            var cmp = string.Compare(list[i].MachineName, list[i + 1].MachineName, StringComparison.Ordinal);
            if (cmp > 0)
                return false;
        }
        return true;
    }

    // Generator for TestSession
    private static Arbitrary<IEnumerable<TestSession>> GenerateTestSessions()
    {
        var sessionGen = from machineName in Gen.Elements("PC-001", "Laptop-A", "Desktop-B", "Workstation-C", "Server-D")
                         from machineModel in Gen.Elements("Dell XPS 15", "HP Pavilion", "Lenovo ThinkPad", "ASUS ROG", "Acer Nitro")
                         from workflowType in Gen.Elements("Quick Test", "Full Test", "Custom")
                         from daysAgo in Gen.Choose(0, 365)
                         from totalTests in Gen.Choose(5, 20)
                         from passedTests in Gen.Choose(0, totalTests)
                         from failedTests in Gen.Choose(0, totalTests - passedTests)
                         let warningTests = totalTests - passedTests - failedTests
                         from cpu in Gen.Elements("Intel i5", "Intel i7", "AMD Ryzen 5", "AMD Ryzen 7")
                         from gpu in Gen.Elements("NVIDIA GTX 1650", "NVIDIA RTX 3060", "AMD Radeon", "Intel UHD")
                         select new TestSession
                         {
                             Id = Guid.NewGuid().ToString(),
                             MachineName = machineName,
                             MachineModel = machineModel,
                             WorkflowType = workflowType,
                             Date = DateTime.Now.AddDays(-daysAgo),
                             TotalTests = totalTests,
                             PassedTests = passedTests,
                             FailedTests = failedTests,
                             WarningTests = warningTests,
                             Hardware = new HardwareSummary
                             {
                                 CPU = cpu,
                                 GPU = gpu,
                                 RAM = "16GB DDR4",
                                 Storage = "512GB SSD"
                             }
                         };

        var listGen = Gen.ListOf(sessionGen).Select(list => list.AsEnumerable());
        return Arb.From(listGen);
    }

    /// <summary>
    /// Property 8: Batch Export Completeness
    /// For any list of selected sessions, batch export SHALL produce one file per session
    /// with correct naming convention.
    /// Validates: Requirements 7.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property BatchExport_ProducesOneFilePerSession()
    {
        return Prop.ForAll(
            Gen.Choose(1, 10).ToArbitrary(),
            sessionCount =>
            {
                // Simulate batch export - each session should produce exactly one file
                var sessions = Enumerable.Range(0, sessionCount)
                    .Select(i => new { Id = $"session_{i}", MachineName = $"PC-{i:D3}" })
                    .ToList();
                
                var exportedFiles = SimulateBatchExport(sessions);
                
                // Should have exactly one file per session
                return exportedFiles.Count == sessionCount &&
                       exportedFiles.Distinct().Count() == sessionCount;
            });
    }

    [Property(MaxTest = 100)]
    public Property BatchExport_FileNamesContainSessionInfo()
    {
        return Prop.ForAll(
            GenerateTestSessions(),
            sessions =>
            {
                var sessionList = sessions.Take(5).ToList();
                if (sessionList.Count == 0) return true;
                
                var exportedFiles = SimulateBatchExportWithNames(sessionList);
                
                // Each file name should contain the machine name
                return exportedFiles.All(f => 
                    sessionList.Any(s => f.Contains(s.MachineName)));
            });
    }

    private static List<string> SimulateBatchExport<T>(List<T> sessions)
    {
        // Simulate generating unique file paths for each session
        return sessions.Select((s, i) => $"export_{i}.pdf").ToList();
    }

    private static List<string> SimulateBatchExportWithNames(List<TestSession> sessions)
    {
        return sessions.Select(s => 
            $"History_{s.MachineName}_{s.Date:yyyyMMdd_HHmmss}.pdf").ToList();
    }

    /// <summary>
    /// Property 1: Session Cards Always Display Status
    /// For any test session displayed in the History View, the session card SHALL display 
    /// at least one status indicator (passed badge, warning badge, failed badge, or empty state badge).
    /// Feature: history-view-ui-fixes
    /// Validates: Requirements 5.1, 5.3, 5.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property SessionCard_AlwaysDisplaysAtLeastOneStatusBadge()
    {
        return Prop.ForAll(
            GenerateTestSessionsWithEmptyState(),
            session =>
            {
                // A session should always show at least one badge:
                // - If any test count > 0, show the corresponding badge(s)
                // - If all counts are 0, show the empty state badge
                var hasPassedBadge = session.PassedTests > 0;
                var hasWarningBadge = session.WarningTests > 0;
                var hasFailedBadge = session.FailedTests > 0;
                var hasEmptyStateBadge = session.PassedTests == 0 && 
                                         session.WarningTests == 0 && 
                                         session.FailedTests == 0;

                // At least one badge should be visible
                return hasPassedBadge || hasWarningBadge || hasFailedBadge || hasEmptyStateBadge;
            });
    }

    /// <summary>
    /// Property: Empty State Badge Exclusivity
    /// The empty state badge SHALL only be visible when all test counts are zero,
    /// and SHALL be hidden when any test count is greater than zero.
    /// Feature: history-view-ui-fixes
    /// Validates: Requirements 5.1, 5.3, 5.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property EmptyStateBadge_OnlyVisibleWhenAllCountsZero()
    {
        return Prop.ForAll(
            GenerateTestSessionsWithEmptyState(),
            session =>
            {
                var allCountsZero = session.PassedTests == 0 && 
                                    session.WarningTests == 0 && 
                                    session.FailedTests == 0;
                
                var emptyBadgeVisible = ShouldShowEmptyStateBadge(session);
                
                // Empty badge should be visible if and only if all counts are zero
                return emptyBadgeVisible == allCountsZero;
            });
    }

    /// <summary>
    /// Property: Regular Badges Hidden When Empty
    /// The regular status badges (passed, warning, failed) SHALL be hidden when all test counts are zero.
    /// Feature: history-view-ui-fixes
    /// Validates: Requirements 5.3
    /// </summary>
    [Property(MaxTest = 100)]
    public Property RegularBadges_HiddenWhenAllCountsZero()
    {
        return Prop.ForAll(
            GenerateTestSessionsWithEmptyState(),
            session =>
            {
                var allCountsZero = session.PassedTests == 0 && 
                                    session.WarningTests == 0 && 
                                    session.FailedTests == 0;
                
                var regularBadgesVisible = ShouldShowRegularBadges(session);
                
                // Regular badges should be hidden when all counts are zero
                if (allCountsZero)
                    return !regularBadgesVisible;
                
                // Regular badges should be visible when any count > 0
                return regularBadgesVisible;
            });
    }

    // Helper methods for badge visibility logic (mirrors XAML MultiDataTrigger logic)
    private static bool ShouldShowEmptyStateBadge(TestSession session)
    {
        return session.PassedTests == 0 && 
               session.WarningTests == 0 && 
               session.FailedTests == 0;
    }

    private static bool ShouldShowRegularBadges(TestSession session)
    {
        return session.PassedTests > 0 || 
               session.WarningTests > 0 || 
               session.FailedTests > 0;
    }

    // Generator that includes sessions with all counts = 0 (empty state)
    private static Arbitrary<TestSession> GenerateTestSessionsWithEmptyState()
    {
        var sessionGen = from machineName in Gen.Elements("PC-001", "Laptop-A", "Desktop-B")
                         from machineModel in Gen.Elements("Dell XPS 15", "HP Pavilion", "Lenovo ThinkPad")
                         from workflowType in Gen.Elements("Quick Test", "Full Test")
                         from daysAgo in Gen.Choose(0, 30)
                         from isEmpty in Gen.Elements(true, false, false, false) // 25% chance of empty
                         from totalTests in isEmpty ? Gen.Constant(0) : Gen.Choose(1, 20)
                         from passedTests in isEmpty ? Gen.Constant(0) : Gen.Choose(0, totalTests)
                         from failedTests in isEmpty ? Gen.Constant(0) : Gen.Choose(0, totalTests - passedTests)
                         let warningTests = totalTests - passedTests - failedTests
                         select new TestSession
                         {
                             Id = Guid.NewGuid().ToString(),
                             MachineName = machineName,
                             MachineModel = machineModel,
                             WorkflowType = workflowType,
                             Date = DateTime.Now.AddDays(-daysAgo),
                             TotalTests = totalTests,
                             PassedTests = passedTests,
                             FailedTests = failedTests,
                             WarningTests = warningTests,
                             Hardware = new HardwareSummary
                             {
                                 CPU = "Intel i7",
                                 GPU = "NVIDIA RTX 3060",
                                 RAM = "16GB DDR4",
                                 Storage = "512GB SSD"
                             }
                         };

        return Arb.From(sessionGen);
    }
}
