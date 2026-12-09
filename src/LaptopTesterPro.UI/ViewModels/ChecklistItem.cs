using CommunityToolkit.Mvvm.ComponentModel;

namespace LaptopTesterPro.UI.ViewModels;

/// <summary>
/// Checklist item for pre-test verification before running a battery stress test.
/// </summary>
public partial class ChecklistItem : ObservableObject
{
    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    private bool _isChecked;

    [ObservableProperty]
    private bool _canAutomate = true;

    [ObservableProperty]
    private string _key = "";

    public override string ToString() => IsChecked ? $"✓ {Text}" : Text;
}
