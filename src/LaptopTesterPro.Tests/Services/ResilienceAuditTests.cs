using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit, Property 8: CancellationToken Propagation
/// For any public async method in Core services that performs monitoring or long-running
/// operations, the method signature should accept a CancellationToken parameter.
/// </summary>
public class ResilienceAuditTests
{
    private static readonly Assembly CoreAssembly = AuditHelper.GetCoreAssembly();

    // Services known to perform long-running or monitoring operations
    private static readonly string[] LongRunningServiceNames =
    {
        "TemperatureService",
        "BatteryTestService",
        "KeyboardTestService",
        "StressTestService",
        "CameraTestService",
        "SpeakerTestService",
        "MicrophoneTestService",
        "DisplayTestService",
        "StorageTestService",
        "BenchmarkService",
    };

    /// <summary>
    /// Feature: codebase-audit, Property 8: CancellationToken Propagation
    /// Scan async methods in long-running Core services for CancellationToken parameter.
    /// </summary>
    [Fact]
    public void LongRunningAsyncMethods_ShouldAcceptCancellationToken()
    {
        var serviceTypes = AuditHelper.GetConcreteClasses(CoreAssembly, "LaptopTesterPro.Core.Services")
            .Where(t => LongRunningServiceNames.Contains(t.Name))
            .ToList();

        var violations = new List<string>();
        var compliant = new List<string>();

        foreach (var type in serviceTypes)
        {
            var asyncMethods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.ReturnType.Name.StartsWith("Task")
                         && !m.IsSpecialName); // skip property getters

            foreach (var method in asyncMethods)
            {
                var hasCt = method.GetParameters()
                    .Any(p => p.ParameterType == typeof(CancellationToken));

                var sig = $"{type.Name}.{method.Name}";
                if (hasCt)
                    compliant.Add(sig);
                else
                    violations.Add(sig);
            }
        }

        // Ratchet: prevent new long-running async methods without CancellationToken
        const int knownMissingCtBaseline = 0;
        violations.Count.Should().BeLessOrEqualTo(knownMissingCtBaseline,
            $"New async methods without CancellationToken in long-running services " +
            $"(baseline: {knownMissingCtBaseline}): {string.Join(", ", violations)}");
    }

    /// <summary>
    /// Informational: list all async methods across ALL Core services and their CT status.
    /// </summary>
    [Fact]
    public void AuditInfo_AllAsyncMethodsCancellationTokenStatus()
    {
        var allServices = AuditHelper.GetConcreteClasses(CoreAssembly, "LaptopTesterPro.Core.Services");
        var withCt = 0;
        var withoutCt = 0;

        foreach (var type in allServices)
        {
            var asyncMethods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.ReturnType.Name.StartsWith("Task") && !m.IsSpecialName);

            foreach (var method in asyncMethods)
            {
                var hasCt = method.GetParameters()
                    .Any(p => p.ParameterType == typeof(CancellationToken));
                if (hasCt) withCt++; else withoutCt++;
            }
        }

        // Verify the counts are reasonable — at least some methods should have CT
        withCt.Should().BeGreaterThan(0, "at least some async methods should accept CancellationToken");
        // Total async methods should be stable — major changes need review
        (withCt + withoutCt).Should().BeGreaterThan(0, "Core services should contain async methods");
    }
}
