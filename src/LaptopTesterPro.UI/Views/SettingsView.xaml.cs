using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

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
        // Distribute supporting sections cleanly across the two vertical columns.
        MoveGroup(SettingsDataGroup, SettingsGeneralColumn, new Thickness(0, 20, 0, 0));
        MoveGroup(SettingsProductGroup, SettingsAiColumn, new Thickness(0, 20, 0, 0));
        MoveGroup(SettingsCreditsGroup, SettingsAiColumn, new Thickness(0));
        SettingsGrid.Children.Remove(SettingsAboutColumn);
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
        // ScrollViewer reports its previous ViewportWidth during the first part of
        // a resize. Recalculate after WPF finishes arranging to avoid narrow
        // columns and a large unused strip after maximizing the window.
        Dispatcher.BeginInvoke(() => ApplyResponsiveLayout(fallbackWidth),
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ApplyResponsiveLayout(double width)
    {
        var availableWidth = SettingsScrollViewer.ViewportWidth > 0
            ? SettingsScrollViewer.ViewportWidth
            : width;
        if (availableWidth <= 0) return;

        // Keep long forms readable on ultrawide displays and avoid the previous
        // three-column layout, which made the primary cards unnecessarily narrow.
        var contentWidth = Math.Min(availableWidth, 1440);
        SettingsGrid.Width = contentWidth;

        const double gap = 20;
        var hasTwoPrimaryColumns = contentWidth >= 900;
        var columnWidth = hasTwoPrimaryColumns
            ? Math.Floor((contentWidth - gap) / 2)
            : contentWidth;

        SettingsGeneralColumn.Width = columnWidth;
        SettingsAiColumn.Width = columnWidth;

        SettingsGeneralColumn.Margin = new Thickness(0, 0, hasTwoPrimaryColumns ? gap : 0, 20);
        SettingsAiColumn.Margin = new Thickness(0, 0, 0, 16);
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

    private void OpenOfficialWebsite(object sender, RoutedEventArgs e)
    {
        OpenUrl(OfficialSources.WebsiteUrl);
    }

    private void OpenGitHub(object sender, RoutedEventArgs e)
    {
        OpenUrl(OfficialSources.GitHubUrl);
    }

    private void OpenBatteryTestCredit(object sender, RoutedEventArgs e)
    {
        OpenUrl("https://github.com/duyluandethuong/laptop_battery_test");
    }

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] Failed to open URL: {Url}", url);
        }
    }
}
