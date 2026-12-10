using CommunityToolkit.Mvvm.ComponentModel;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class BIOSCheckViewModel : ObservableObject
{
    private readonly ILocalizationService? _localization;

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _biosOk;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private string _recommendation = "";

    [ObservableProperty]
    private bool _hasRecommendation;

    [ObservableProperty]
    private bool _isChecked;

    public BIOSCheckViewModel() : this(null) { }

    public BIOSCheckViewModel(ILocalizationService? localization)
    {
        _localization = localization;
        StatusMessage = L("bios.notChecked");
    }

    public void SetBiosOk()
    {
        BiosOk = true;
        IsChecked = true;
        StatusMessage = "✓ " + L("bios.okStatus");
        Recommendation = "🌟 " + L("bios.okRecommendation");
        HasRecommendation = true;
        TestResultsStore.Instance.UpdateResult(
            TestNames.Bios,
            TestStatus.Passed,
            L("bios.okStatus"),
            TestSource.Manual);
    }

    public void SetBiosFail()
    {
        BiosOk = false;
        IsChecked = true;
        StatusMessage = "⚠ " + L("bios.failStatus");
        Recommendation = "🔴 " + L("bios.failRecommendation");
        HasRecommendation = true;
        TestResultsStore.Instance.UpdateResult(
            TestNames.Bios,
            TestStatus.Failed,
            L("bios.failStatus"),
            TestSource.Manual);
    }
}
