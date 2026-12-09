using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public class HistoryTestNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var raw = value as string ?? "";
        var loc = App.Services?.GetService(typeof(ILocalizationService)) as ILocalizationService;
        return CompareViewModel.ResolveTestDisplayName(raw, loc);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public partial class HistoryView : UserControl
{
    public HistoryView()
    {
        InitializeComponent();
    }

    private void StatusComboBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is DarkComboBox combo)
        {
            combo.Items.Clear();
            combo.Items.Add("All");     // Value stays English for FilterStatus matching
            combo.Items.Add("Passed");
            combo.Items.Add("Warning");
            combo.Items.Add("Failed");
            
            // Set initial value if not already set
            if (string.IsNullOrEmpty(combo.SelectedValue))
            {
                combo.SelectedValue = "All";
            }
        }
    }

    private bool _suppressSelectionChanged;

    private void OnSessionSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChanged) return;
        if (sender is ListBox listBox && listBox.SelectedItem is TestSession session)
        {
            HandleSessionAction(session);
            if (DataContext is HistoryViewModel { IsCompareMode: true })
            {
                _suppressSelectionChanged = true;
                try
                {
                    listBox.SelectedItem = null;
                }
                finally
                {
                    _suppressSelectionChanged = false;
                }
            }
        }
    }

    private void OnSessionsListPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space
            && e.OriginalSource is DependencyObject src
            && (src as FrameworkElement)?.DataContext is TestSession session
            && DataContext is HistoryViewModel { IsCompareMode: true })
        {
            HandleSessionAction(session);
            e.Handled = true;
        }
    }

    private void HandleSessionAction(TestSession session)
    {
        if (DataContext is HistoryViewModel vm)
        {
            if (vm.IsCompareMode)
            {
                vm.ToggleSelectForCompareCommand.Execute(session);
            }
            else
            {
                vm.ViewDetailsCommand.Execute(session);
            }
        }
    }
}
