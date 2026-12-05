using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class StorageTestView : UserControl
{
    private bool _isLoaded;
    
    public StorageTestView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }
    
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Only load once
        if (_isLoaded) return;
        _isLoaded = true;
        
        // Load drives when view is shown
        if (DataContext is StorageTestViewModel vm)
        {
            try
            {
                // Fire and forget - don't await to avoid blocking
                _ = vm.RefreshDrivesCommand.ExecuteAsync(null);
            }
            catch
            {
                // Ignore errors - VM will show appropriate message
            }
        }
    }
}
