using System.Windows.Controls;

namespace LaptopTesterPro.UI.Views;

public partial class WorkflowSelectionView : UserControl
{
    public WorkflowSelectionView()
    {
        InitializeComponent();
        
        // Force binding refresh on load to ensure localized labels display correctly
        Loaded += (s, e) =>
        {
            if (DataContext is ViewModels.WorkflowSelectionViewModel vm)
            {
                DataContext = null;
                DataContext = vm;
            }
        };
    }
}
