using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Architecture tests using ArchUnitNET to enforce layer boundaries as code.
/// These replace regex-based source scanning with proper static analysis.
/// </summary>
public class ArchitectureTests
{
    // Load architecture from Core assembly
    private static readonly Architecture Architecture =
        new ArchLoader()
            .LoadAssembly(typeof(LaptopTesterPro.Core.Services.IHardwareService).Assembly)
            .Build();

    // Define layers — exclude pure data classes that happen to be in Services namespace
    // HardwareSummary, ScoreDeduction, QuickTestScore, TestSession, etc. are DTOs, not service logic
    private static readonly IObjectProvider<IType> ServiceLayer =
        Types().That().ResideInNamespace("LaptopTesterPro.Core.Services")
            .And().DoNotHaveNameEndingWith("Summary")
            .And().DoNotHaveNameEndingWith("Deduction")
            .And().DoNotHaveNameEndingWith("Score")
            .And().DoNotHaveName("TestSession")
            .And().DoNotHaveName("TestResultEntry")
            .As("Services Layer");

    private static readonly IObjectProvider<IType> ModelLayer =
        Types().That().ResideInNamespace("LaptopTesterPro.Core.Models").As("Models Layer");

    #region === Layer Dependency Rules ===

    /// <summary>
    /// Models should not depend on Services — data flows up, not down.
    /// </summary>
    [Fact]
    public void Models_ShouldNotDependOn_Services()
    {
        IArchRule rule = Types().That().Are(ModelLayer)
            .Should().NotDependOnAny(ServiceLayer)
            .Because("Models are pure data containers and should not reference service logic");

        rule.Check(Architecture);
    }

    /// <summary>
    /// Core assembly should not reference System.Windows.Controls (WPF).
    /// </summary>
    [Fact]
    public void CoreAssembly_ShouldNotReference_WpfNamespaces()
    {
        IArchRule rule = Types().That().Are(ServiceLayer)
            .Should().NotDependOnAnyTypesThat()
            .ResideInNamespace("System.Windows.Controls")
            .Because("Core services must be UI-framework agnostic");

        rule.Check(Architecture);
    }

    /// <summary>
    /// Core assembly should not reference System.Windows.Media (WPF).
    /// </summary>
    [Fact]
    public void CoreAssembly_ShouldNotReference_PresentationFramework()
    {
        IArchRule rule = Types().That().Are(ServiceLayer)
            .Should().NotDependOnAnyTypesThat()
            .ResideInNamespace("System.Windows.Media")
            .Because("Core layer must not depend on WPF presentation layer");

        rule.Check(Architecture);
    }

    #endregion

    #region === Naming Convention Rules ===

    /// <summary>
    /// Service classes should exist in the Services namespace.
    /// </summary>
    [Fact]
    public void ServiceClasses_ShouldExist()
    {
        var rule = Types().That().Are(ServiceLayer)
            .Should().Exist()
            .Because("Services layer should contain concrete service classes");

        rule.Check(Architecture);
    }

    #endregion

    #region === Dependency Injection Readiness ===

    /// <summary>
    /// Model classes should be plain data objects — no service dependencies.
    /// </summary>
    [Fact]
    public void ModelClasses_ShouldBePlainDataObjects()
    {
        IArchRule rule = Types().That().Are(ModelLayer)
            .Should().NotDependOnAnyTypesThat()
            .HaveNameEndingWith("Service")
            .Because("Models should be plain data containers without service dependencies");

        rule.Check(Architecture);
    }

    #endregion
}
