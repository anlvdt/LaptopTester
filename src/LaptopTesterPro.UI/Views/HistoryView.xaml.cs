using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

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

    private void OnSessionSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: TestSession session })
            HandleSessionAction(session);
    }

    private void OnSessionClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is TestSession session)
        {
            HandleSessionAction(session);
        }
    }

    private void OnSessionButtonClick(object sender, RoutedEventArgs e)
    {
        // Prefer button DataContext; ignore nested delete button clicks (they set Handled)
        if (e.OriginalSource is DependencyObject src)
        {
            var parentButton = FindParentButton(src);
            if (parentButton != null && parentButton != sender && parentButton.Command != null)
                return; // nested action button
        }
        if (sender is FrameworkElement element && element.DataContext is TestSession session)
        {
            HandleSessionAction(session);
            e.Handled = true;
        }
    }

    private static System.Windows.Controls.Button? FindParentButton(DependencyObject? node)
    {
        while (node != null)
        {
            if (node is System.Windows.Controls.Button b) return b;
            node = System.Windows.Media.VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    private void OnSessionKeyDown(object sender, KeyEventArgs e)
    {
        if ((e.Key == Key.Enter || e.Key == Key.Space) && sender is FrameworkElement element && element.DataContext is TestSession session)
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
