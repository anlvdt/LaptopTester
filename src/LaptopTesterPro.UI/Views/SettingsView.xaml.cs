using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        BuildBalancedColumnLayout();
        Loaded += SettingsView_Loaded;
        SizeChanged += (_, e) => ScheduleResponsiveLayout(e.NewSize.Width);
        SettingsScrollViewer.SizeChanged += (_, e) => ScheduleResponsiveLayout(e.NewSize.Width);
    }

    private void BuildBalancedColumnLayout()
    {
        // Distribute sections across two columns, surfacing About / Credit Lê Ẩn prominently at top-right.
        MoveGroup(SettingsDataGroup, SettingsGeneralColumn, new Thickness(0, 20, 0, 0));
        InsertGroupAtTop(SettingsProductGroup, SettingsAiColumn, new Thickness(0, 0, 0, 20));
        MoveGroup(SettingsCreditsGroup, SettingsAiColumn, new Thickness(0, 20, 0, 0));
        SettingsGrid.Children.Remove(SettingsAboutColumn);
    }

    private static void InsertGroupAtTop(StackPanel group, Panel target, Thickness margin)
    {
        if (group.Parent is Panel source)
            source.Children.Remove(group);

        group.Width = double.NaN;
        group.Margin = margin;
        target.Children.Insert(0, group);
    }

    private static void MoveGroup(StackPanel group, Panel target, Thickness margin)
    {
        if (group.Parent is Panel source)
            source.Children.Remove(group);

        group.Width = double.NaN;
        group.Margin = margin;
        target.Children.Add(group);
    }

    private void SettingsView_Loaded(object sender, RoutedEventArgs e)
    {
        SettingsScrollViewer.ScrollToTop();
        ScheduleResponsiveLayout(ActualWidth);

        // Load API token from ViewModel to PasswordBox
        if (DataContext is SettingsViewModel vm)
        {
            vm.RefreshHistory();
            if (!string.IsNullOrEmpty(vm.CloudflareApiToken))
                ApiTokenBox.Password = vm.CloudflareApiToken;
        }
    }

    private void ScheduleResponsiveLayout(double fallbackWidth)
    {
        // Recalculate after WPF arranges ScrollViewer viewport width.
        Dispatcher.BeginInvoke(() => ApplyResponsiveLayout(fallbackWidth),
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ApplyResponsiveLayout(double width)
    {
        var availableWidth = SettingsScrollViewer.ViewportWidth > 0
            ? SettingsScrollViewer.ViewportWidth
            : width;
        if (availableWidth <= 0) return;

        var hasTwoPrimaryColumns = availableWidth >= 900;
        if (hasTwoPrimaryColumns)
        {
            SettingsLeftCol.Width = new GridLength(1, GridUnitType.Star);
            SettingsGapCol.Width = new GridLength(20);
            SettingsRightCol.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(SettingsAiColumn, 0);
            Grid.SetColumn(SettingsAiColumn, 2);
            SettingsGeneralColumn.Margin = new Thickness(0, 0, 0, 16);
            SettingsAiColumn.Margin = new Thickness(0, 0, 0, 16);
        }
        else
        {
            SettingsLeftCol.Width = new GridLength(1, GridUnitType.Star);
            SettingsGapCol.Width = new GridLength(0);
            SettingsRightCol.Width = new GridLength(0);
            Grid.SetRow(SettingsAiColumn, 1);
            Grid.SetColumn(SettingsAiColumn, 0);
            SettingsGeneralColumn.Margin = new Thickness(0, 0, 0, 20);
            SettingsAiColumn.Margin = new Thickness(0, 0, 0, 16);
        }
    }

    private void ApiTokenBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
        {
            vm.CloudflareApiToken = ApiTokenBox.Password;
        }
    }

    private void OpenCloudflareSignup(object sender, RoutedEventArgs e)
    {
        OpenUrl("https://dash.cloudflare.com/sign-up/workers-and-pages");
    }

    private void OpenFacebook(object sender, RoutedEventArgs e)
    {
        OpenUrl(OfficialSources.FacebookUrl);
    }

    private void OpenGitHub(object sender, RoutedEventArgs e)
    {
        OpenUrl(OfficialSources.GitHubUrl);
    }

    private void OpenReleases(object sender, RoutedEventArgs e)
    {
        OpenUrl(OfficialSources.ReleasesUrl);
    }

    private void OpenBatteryTestCredit(object sender, RoutedEventArgs e)
    {
        OpenUrl("https://github.com/duyluandethuong/laptop_battery_test");
    }

    private static void OpenUrl(string url)
    {
        UrlHelper.OpenUrl(url);
    }
}
