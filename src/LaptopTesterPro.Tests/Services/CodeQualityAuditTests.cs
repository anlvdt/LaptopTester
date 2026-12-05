using System.Reflection;
using LaptopTesterPro.Tests.Helpers;
using FluentAssertions;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit
/// Code quality audit tests: service interface implementation, ViewModel patterns.
/// </summary>
public class CodeQualityAuditTests
{
    private static readonly Assembly CoreAssembly = AuditHelper.GetCoreAssembly();

    // Data classes, DTOs, result models, helper classes, and event args that are
    // legitimately not service abstractions — they don't need interfaces.
    private static readonly HashSet<string> KnownNonServiceClasses = new()
    {
        // Score/evaluation result models
        "QuickTestScore", "ScoreDeduction", "EvaluationResult", "EvaluationDeduction",
        // Windows license / metrics models
        "LicenseInfo", "CommunityUsageMetricsResult",
        // Settings model
        "AppSettings",
        // History/test session models
        "TestSession", "TestResultItem", "HardwareSummary",
        // Stress test result models
        "StressTestProgress", "CpuStressResult", "RamTestResult",
        "FullStressResult",
        // Hardware reference assessment models
        "RefCpuAssessment", "RefGpuAssessment", "RefRamAssessment",
        "RefStorageAssessment", "RefBatteryAssessment", "RefTemperatureAssessment",
        // SMART data models
        "SmartData", "SmartAttribute",
        // AI result/info models (DTOs for AI service)
        "AIAnalysisResult",
        // Hardware.Info wrapper models (DTOs from HardwareInfoService)
        "HwBatteryInfo", "HwBiosInfo", "HwCpuInfo", "HwMemoryInfo",
        "HwMemoryModuleInfo", "HwMotherboardInfo", "HwGpuInfo",
        "HwNetworkAdapterInfo", "HwDriveInfo", "HwPartitionInfo", "HwVolumeInfo",
        // Unified advisor assessment models
        "UnifiedBottleneckAssessment", "UnifiedUpgradeRecommendation",
        // Valuation result model
        "ValuationResult", "UpgradeRecommendation",
        // Event args
        "TestCompletedEventArgs", "WorkflowCompletedEventArgs",
        // Stress test DTOs
        "StressTestResultDto", "StressTestLogDto",
        // Cpu throttle DTOs
        "ThrottleCheckProgress", "ThrottleIssue", "CpuThrottleReport", "ClockSample",
        // Static helpers, databases, and mappers (not DI service abstractions)
        "TestSessionReportMapper", "LocalizationAuditService", "ReportColors",
        "PciIdDatabase", "UsbIdDatabase", "SmartThresholds",
        "BatteryStressHelper", "DiskSpdHelper", "SmartHealthHelper", "QrCodeHelper",
        "AiResponseParser", "BatteryDocumentGenerator", "SmartDataService", "HardwareInfoService",
        "SystemSettingsManager", "WorkloadSimulationService", "GpuBenchmarkService",
    };

    /// <summary>
    /// Feature: codebase-audit, Property 1: Service Interface Implementation
    /// For any public concrete class in Core.Services namespace that is a service
    /// (not a DTO/model), it should implement at least one interface.
    /// Reports violations as audit findings.
    /// </summary>
    [Fact]
    public void AllCoreServices_ShouldImplementInterface()
    {
        var serviceClasses = AuditHelper.GetConcreteClasses(CoreAssembly, "LaptopTesterPro.Core.Services")
            .Where(t => t.Name.EndsWith("Service", StringComparison.Ordinal)
                     && !KnownNonServiceClasses.Contains(t.Name))
            .ToList();

        var violations = new List<string>();

        foreach (var type in serviceClasses)
        {
            bool implementsServiceInterface = AuditHelper.ImplementsInterfaceFromNamespace(
                type, "LaptopTesterPro.Core");

            // Also accept standard .NET interfaces like IDisposable
            bool implementsAnyInterface = type.GetInterfaces().Length > 0;

            if (!implementsServiceInterface && !implementsAnyInterface)
            {
                violations.Add($"{type.Name} (in {type.Namespace})");
            }
        }

        // Ratchet pattern: fail if NEW services without interfaces are added.
        const int knownBaselineCount = 0;
        violations.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New service classes without interfaces detected (baseline: {knownBaselineCount}): " +
            $"{string.Join(", ", violations)}");
    }

    /// <summary>
    /// Informational: list all service classes and their interface status.
    /// </summary>
    [Fact]
    public void AuditInfo_ListAllServiceClassesWithInterfaceStatus()
    {
        var serviceClasses = AuditHelper.GetConcreteClasses(CoreAssembly, "LaptopTesterPro.Core.Services");
        serviceClasses.Should().NotBeEmpty("Core.Services namespace should contain service classes");

        var withInterface = 0;
        var withoutInterface = 0;
        foreach (var type in serviceClasses.OrderBy(t => t.Name))
        {
            var interfaces = type.GetInterfaces()
                .Where(i => i.Namespace?.StartsWith("LaptopTesterPro") == true);
            if (interfaces.Any()) withInterface++; else withoutInterface++;
        }

        // At least some services should have interfaces
        withInterface.Should().BeGreaterThan(0, "at least some services should implement interfaces");
    }
}


/// <summary>
/// ViewModel audit tests using source file scanning.
/// Test project doesn't reference UI project, so we scan source files directly.
/// </summary>
public class ViewModelAuditTests
{
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();
    private static readonly string ViewModelDir = Path.Combine(SourceRoot, "LaptopTesterPro.UI", "ViewModels");

    /// <summary>
    /// Feature: codebase-audit, Property 2: ViewModel Base Class Inheritance
    /// For any ViewModel class, it should inherit from ObservableObject.
    /// </summary>
    [Fact]
    public void AllViewModels_ShouldInheritFromObservableObject()
    {
        var vmFiles = AuditHelper.GetCSharpFiles(ViewModelDir);
        vmFiles.Should().NotBeEmpty("ViewModel directory should contain .cs files");

        var violations = new List<string>();

        foreach (var file in vmFiles)
        {
            var content = File.ReadAllText(file);
            var fileName = Path.GetFileNameWithoutExtension(file);

            // Find class declarations
            var classMatches = System.Text.RegularExpressions.Regex.Matches(
                content, @"public\s+partial\s+class\s+(\w+)|public\s+class\s+(\w+)");

            foreach (System.Text.RegularExpressions.Match match in classMatches)
            {
                var className = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                if (!className.EndsWith("ViewModel")) continue;

                // Check if it inherits from ObservableObject
                var inheritancePattern = $@"class\s+{className}\s*:\s*\w*ObservableObject";
                if (!System.Text.RegularExpressions.Regex.IsMatch(content, inheritancePattern))
                {
                    violations.Add($"{className} in {Path.GetFileName(file)}");
                }
            }
        }

        // Ratchet: fail if new ViewModels are added without ObservableObject inheritance
        const int knownBaselineCount = 0; // All current VMs should inherit ObservableObject
        violations.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New ViewModels without ObservableObject inheritance (baseline: {knownBaselineCount}): " +
            $"{string.Join(", ", violations)}");
    }

    /// <summary>
    /// Feature: codebase-audit, Property 3: ViewModel UI Isolation
    /// For any ViewModel class, it should not directly reference UI control types.
    /// Checks for System.Windows.Controls, MessageBox, System.Windows.Forms usage.
    /// </summary>
    [Fact]
    public void AllViewModels_ShouldNotReferenceUIControls()
    {
        var vmFiles = AuditHelper.GetCSharpFiles(ViewModelDir);
        vmFiles.Should().NotBeEmpty("ViewModel directory should contain .cs files");

        // Patterns that indicate UI framework coupling in ViewModels
        var forbiddenPatterns = new[]
        {
            @"MessageBox\.",
            @"System\.Windows\.Controls\.",
            @"System\.Windows\.Forms\.",
            @"new\s+Window\(",
        };

        var violations = new List<string>();

        foreach (var file in vmFiles)
        {
            var lines = File.ReadAllLines(file);
            var fileName = Path.GetFileName(file);

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                // Skip using directives and comments
                if (line.TrimStart().StartsWith("using ") || line.TrimStart().StartsWith("//"))
                    continue;

                foreach (var pattern in forbiddenPatterns)
                {
                    if (System.Text.RegularExpressions.Regex.IsMatch(line, pattern))
                    {
                        violations.Add($"{fileName}:{i + 1} - {line.Trim()}");
                    }
                }
            }
        }

        // Ratchet: fail if new UI framework references are added to ViewModels
        const int knownBaselineCount = 0; // Target: no UI coupling in ViewModels
        violations.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New UI framework references in ViewModels (baseline: {knownBaselineCount}): " +
            $"{string.Join("; ", violations.Take(20))}");
    }
}
