# LaptopTester Pro - Test Suite

## 📋 Overview

This test project contains unit and integration tests for the LaptopTester Pro application.

## 🧪 Test Structure

```
LaptopTesterPro.Tests/
├── Models/                    # Model tests
│   ├── AntiFakeReportTests.cs
│   └── HardwareModelsTests.cs
├── Services/                  # Service tests
│   ├── AntiFakeServiceTests.cs
│   ├── HardwareServiceTests.cs
│   └── TemperatureServiceTests.cs
└── Helpers/                   # Test utilities
    └── TestDataBuilder.cs
```

## 🔧 Technologies

- **xUnit** - Testing framework
- **FluentAssertions** - Assertion library for readable tests
- **Moq** - Mocking framework (for future use)
- **Coverlet** - Code coverage tool

## ▶️ Running Tests

### Run all tests
```bash
dotnet test
```

### Run with detailed output
```bash
dotnet test --verbosity detailed
```

### Run with code coverage
```bash
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=cobertura
```

### Run specific test class
```bash
dotnet test --filter "FullyQualifiedName~HardwareServiceTests"
```

## 📊 Test Categories

### Unit Tests
- **Model Tests**: Verify data models work correctly
  - `AntiFakeReportTests` - Tests for anti-spoofing report model
  - `HardwareModelsTests` - Tests for hardware information models

### Integration Tests
- **Service Tests**: Test services with real system resources
  - `HardwareServiceTests` - Tests hardware detection
  - `AntiFakeServiceTests` - Tests spoofing detection
  - `TemperatureServiceTests` - Tests temperature monitoring
  - `BatteryLifePredictionServiceTests` - Tests battery lifespan prediction (TDD)

## 📝 Test Naming Convention

Tests follow the pattern: `MethodName_Scenario_ExpectedBehavior`

Examples:
- `GetFullReportAsync_ShouldReturnReport`
- `RiskLevel_ShouldReturnCorrectDescription`
- `AntiFakeReport_IsSuspicious_ShouldBeTrueWhenRiskLevelIsHigh`

## 🎯 Current Test Coverage

| Component | Tests | Status |
|-----------|-------|--------|
| Models | 11 | ✅ |
| Services | 27 | ✅ |
| **Total** | **38** | **✅** |

## 🚀 Future Improvements

- [ ] Add more service tests
- [ ] Implement mocking for isolated unit tests
- [ ] Add UI/ViewModel tests
- [ ] Increase code coverage to >80%
- [ ] Add performance tests
- [ ] Add end-to-end tests

## 📖 Writing New Tests

### Example Test

```csharp
[Fact]
public async Task MethodName_Scenario_ExpectedBehavior()
{
    // Arrange
    var service = new MyService();
    
    // Act
    var result = await service.DoSomethingAsync();
    
    // Assert
    result.Should().NotBeNull();
    result.Value.Should().Be(expected);
}
```

### Using Test Data Builder

```csharp
var hardwareReport = TestDataBuilder.CreateSampleHardwareInfo();
var antiFakeReport = TestDataBuilder.CreateSafeAntiFakeResult();
```

## 🐛 Debugging Tests

### In Visual Studio
1. Right-click on test method
2. Select "Debug Test(s)"

### In VS Code
1. Install C# Dev Kit extension
2. Click "Debug Test" code lens above test method

### Command Line
```bash
# Run tests with debugging
dotnet test --logger "console;verbosity=detailed"
```

## 📚 Resources

- [xUnit Documentation](https://xunit.net/)
- [FluentAssertions Documentation](https://fluentassertions.com/)
- [.NET Testing Best Practices](https://docs.microsoft.com/en-us/dotnet/core/testing/unit-testing-best-practices)
