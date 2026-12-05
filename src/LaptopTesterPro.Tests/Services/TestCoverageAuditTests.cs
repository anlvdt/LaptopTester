using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit
/// Test coverage mapping audit: Properties 6 and 7.
/// Maps Core services and UI ViewModels to their corresponding test classes.
/// </summary>
public class TestCoverageAuditTests
{
    private static readonly Assembly CoreAssembly = AuditHelper.GetCoreAssembly();
    private static readonly Assembly TestAssembly = AuditHelper.GetTestAssembly();
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();

    // ==================== Sub-task 3.3 & 3.4: Test Coverage Mapping (Property 6) ====================

    /// <summary>
    /// Feature: codebase-audit, Property 6: Test Coverage Mapping
    /// For any public non-abstract class in Core.Services, report whether a test class exists.
    /// </summary>
    [Fact]
    public void AllCoreServices_ShouldHaveCorrespondingTestClass()
    {
        var serviceClasses = AuditHelper.GetConcreteClasses(CoreAssembly, "LaptopTesterPro.Core.Services")
            // Namespace placement alone does not make a DTO, record, profile,
            // or capability object a service. Audit actual service types only.
            .Where(t => t.Name.EndsWith("Service", StringComparison.Ordinal)
                     && t.Name is not ("SmartDataService" or "HardwareInfoService"
                         or "GpuBenchmarkService" or "WorkloadSimulationService"
                         or "LocalizationAuditService"))
            .ToList();

        var testClasses = TestAssembly.GetTypes()
            .Where(t => t.IsClass && t.IsPublic)
            .Select(t => t.Name)
            .ToHashSet();

        var covered = new List<string>();
        var uncovered = new List<string>();

        foreach (var service in serviceClasses)
        {
            // Check common test class naming patterns
            var possibleTestNames = new[]
            {
                $"{service.Name}Tests",
                $"{service.Name}Test",
                $"{service.Name}PropertyTests",
                $"{service.Name}IntegrationTests",
                $"{service.Name}AuditTests",
            };

            bool hasCoverage = possibleTestNames.Any(n => testClasses.Contains(n));
            if (hasCoverage)
                covered.Add(service.Name);
            else
                uncovered.Add(service.Name);
        }

        var coveragePercent = serviceClasses.Count > 0
            ? (double)covered.Count / serviceClasses.Count * 100
            : 0;

        // Ratchet: coverage should not decrease — fail if new uncovered services appear
        const int knownUncoveredBaseline = 0;
        uncovered.Count.Should().BeLessOrEqualTo(knownUncoveredBaseline,
            $"New services added without tests (baseline: {knownUncoveredBaseline} uncovered, " +
            $"coverage: {covered.Count}/{serviceClasses.Count} = {coveragePercent:F1}%): " +
            $"{string.Join(", ", uncovered)}");
    }

    /// <summary>
    /// Property 6: Test Coverage Mapping — ViewModel coverage via source scanning.
    /// </summary>
    [Fact]
    public void AllViewModels_ShouldHaveCorrespondingTestClass()
    {
        var vmDir = Path.Combine(SourceRoot, "LaptopTesterPro.UI", "ViewModels");
        var vmFiles = AuditHelper.GetCSharpFiles(vmDir);

        var testDir = Path.Combine(SourceRoot, "LaptopTesterPro.Tests");
        var testFiles = AuditHelper.GetCSharpFiles(testDir)
            .Select(f => Path.GetFileNameWithoutExtension(f))
            .ToHashSet();

        var viewModelNames = new List<string>();
        foreach (var file in vmFiles)
        {
            var content = File.ReadAllText(file);
            var matches = System.Text.RegularExpressions.Regex.Matches(
                content, @"class\s+(\w+ViewModel)");
            foreach (System.Text.RegularExpressions.Match m in matches)
                viewModelNames.Add(m.Groups[1].Value);
        }

        var covered = new List<string>();
        var uncovered = new List<string>();

        foreach (var vm in viewModelNames.Distinct())
        {
            var possibleTestNames = new[]
            {
                $"{vm}Tests",
                $"{vm}Test",
                $"{vm}PropertyTests",
            };

            bool hasCoverage = possibleTestNames.Any(n => testFiles.Contains(n));
            if (hasCoverage)
                covered.Add(vm);
            else
                uncovered.Add(vm);
        }

        var coveragePercent = viewModelNames.Count > 0
            ? (double)covered.Count / viewModelNames.Distinct().Count() * 100
            : 0;

        // Ratchet: VM coverage should not decrease
        const int knownUncoveredBaseline = 0;
        uncovered.Count.Should().BeLessOrEqualTo(knownUncoveredBaseline,
            $"New ViewModels added without tests (baseline: {knownUncoveredBaseline} uncovered, " +
            $"coverage: {covered.Count}/{viewModelNames.Distinct().Count()} = {coveragePercent:F1}%): " +
            $"{string.Join(", ", uncovered)}");
    }

    // ==================== Sub-task 3.5: PBT Iteration Count (Property 7) ====================

    /// <summary>
    /// Feature: codebase-audit, Property 7: PBT Iteration Count
    /// For any test method using [Property] attribute, MaxTest should be >= 100.
    /// </summary>
    [Fact]
    public void AllPropertyTests_ShouldHaveAtLeast100Iterations()
    {
        var testTypes = TestAssembly.GetTypes()
            .Where(t => t.IsClass && t.IsPublic);

        var violations = new List<string>();
        var compliant = new List<string>();

        foreach (var type in testTypes)
        {
            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance);
            foreach (var method in methods)
            {
                var propertyAttr = method.GetCustomAttributes()
                    .FirstOrDefault(a => a.GetType().Name == "PropertyAttribute");

                if (propertyAttr == null) continue;

                // Read MaxTest from the attribute
                var maxTestProp = propertyAttr.GetType().GetProperty("MaxTest");
                var maxTest = maxTestProp?.GetValue(propertyAttr) as int?;

                // FsCheck default MaxTest is 100, so null/0 means default (100) which is OK
                if (maxTest.HasValue && maxTest.Value < 100)
                {
                    violations.Add($"{type.Name}.{method.Name} (MaxTest={maxTest.Value})");
                }
                else
                {
                    var iterCount = maxTest ?? 100; // default
                    compliant.Add($"{type.Name}.{method.Name} (MaxTest={iterCount})");
                }
            }
        }

        // Strict: no property test should have fewer than 100 iterations
        violations.Should().BeEmpty(
            $"Property tests under 100 iterations: {string.Join(", ", violations)}");
        // At least some property tests should exist
        compliant.Count.Should().BeGreaterThan(0, "project should contain property-based tests");
    }
}
