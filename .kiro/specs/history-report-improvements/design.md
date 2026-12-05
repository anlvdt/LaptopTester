# Design Document: History & Report Improvements

## Overview

Thiết kế cải thiện UI/UX và Logic cho tính năng History và Report trong LaptopTester. Mục tiêu là nâng cao trải nghiệm người dùng với giao diện trực quan hơn, xuất báo cáo chuyên nghiệp hơn, và logic xử lý dữ liệu tối ưu hơn.

## Architecture

### Component Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    History & Report System                   │
├─────────────────────────────────────────────────────────────┤
│  Views                                                       │
│  ├── HistoryView.xaml (improved cards, filters, details)    │
│  ├── ReportView.xaml (summary, export options)              │
│  └── ExportDialog.xaml (new unified export dialog)          │
├─────────────────────────────────────────────────────────────┤
│  ViewModels                                                  │
│  ├── HistoryViewModel.cs (sorting, quick filters, state)    │
│  └── ReportViewModel.cs (notes, export options)             │
├─────────────────────────────────────────────────────────────┤
│  Services                                                    │
│  ├── ReportService.cs (PDF/HTML generation)                 │
│  └── TestHistoryService.cs (data persistence)               │
└─────────────────────────────────────────────────────────────┘
```

## Components and Interfaces

### 1. Improved History Session Card

```xml
<!-- Enhanced Session Card Template -->
<DataTemplate x:Key="SessionCardTemplate">
    <Border Style="{DynamicResource ClickableCard}" 
            BorderThickness="2"
            BorderBrush="{Binding FailedTests, Converter={StaticResource FailedToBorderConverter}}">
        <Grid>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="Auto"/>
                <ColumnDefinition Width="*"/>
                <ColumnDefinition Width="Auto"/>
                <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            
            <!-- Date Badge -->
            <Border Background="{DynamicResource AccentSubtle}" 
                    Width="56" Height="56" CornerRadius="8">
                <StackPanel VerticalAlignment="Center">
                    <TextBlock Text="{Binding Date, StringFormat='{}{0:dd}'}" 
                               FontSize="18" FontWeight="Bold"/>
                    <TextBlock Text="{Binding Date, StringFormat='{}{0:MMM}'}" 
                               FontSize="12"/>
                </StackPanel>
            </Border>
            
            <!-- Info Section -->
            <StackPanel Grid.Column="1" Margin="16,0">
                <TextBlock Text="{Binding MachineName}" Style="{DynamicResource CardTitle}"/>
                <TextBlock Text="{Binding MachineModel}" Style="{DynamicResource SmallText}"/>
                <StackPanel Orientation="Horizontal" Margin="0,4,0,0">
                    <TextBlock Text="{Binding Hardware.CPU}" 
                               Style="{DynamicResource TinyText}" 
                               MaxWidth="150" TextTrimming="CharacterEllipsis"/>
                    <TextBlock Text=" • " Style="{DynamicResource TinyText}"/>
                    <TextBlock Text="{Binding Hardware.RAM}" Style="{DynamicResource TinyText}"/>
                </StackPanel>
            </StackPanel>
            
            <!-- Status Badges -->
            <StackPanel Grid.Column="2" Orientation="Horizontal">
                <!-- Pass/Warning/Fail badges -->
            </StackPanel>
            
            <!-- Actions -->
            <StackPanel Grid.Column="3" Orientation="Horizontal">
                <!-- Export, Delete buttons -->
            </StackPanel>
        </Grid>
    </Border>
</DataTemplate>
```

### 2. Quick Filter Buttons

```xml
<!-- Quick Filter Panel -->
<StackPanel Orientation="Horizontal" Margin="0,0,0,12">
    <Button Content="Today" Command="{Binding QuickFilterCommand}" 
            CommandParameter="Today" Style="{DynamicResource FilterChip}"/>
    <Button Content="This Week" Command="{Binding QuickFilterCommand}" 
            CommandParameter="Week" Style="{DynamicResource FilterChip}"/>
    <Button Content="This Month" Command="{Binding QuickFilterCommand}" 
            CommandParameter="Month" Style="{DynamicResource FilterChip}"/>
</StackPanel>

<!-- Active Filter Tags -->
<ItemsControl ItemsSource="{Binding ActiveFilters}">
    <ItemsControl.ItemTemplate>
        <DataTemplate>
            <Border Style="{DynamicResource FilterTag}">
                <StackPanel Orientation="Horizontal">
                    <TextBlock Text="{Binding}"/>
                    <Button Content="✕" Command="{Binding RemoveFilterCommand}"/>
                </StackPanel>
            </Border>
        </DataTemplate>
    </ItemsControl.ItemTemplate>
</ItemsControl>
```

### 3. Sorting Options

```csharp
// HistoryViewModel additions
public enum SortOption
{
    DateDesc,
    DateAsc,
    StatusDesc,
    MachineName
}

[ObservableProperty]
private SortOption _currentSort = SortOption.DateDesc;

[ObservableProperty]
private ObservableCollection<string> _activeFilters = new();

[RelayCommand]
private void QuickFilter(string period)
{
    var now = DateTime.Now;
    FilterDateFrom = period switch
    {
        "Today" => now.Date,
        "Week" => now.AddDays(-(int)now.DayOfWeek),
        "Month" => new DateTime(now.Year, now.Month, 1),
        _ => null
    };
    FilterDateTo = now;
    UpdateActiveFilters();
}

private void ApplySort()
{
    var sorted = CurrentSort switch
    {
        SortOption.DateDesc => _allSessions.OrderByDescending(s => s.Date),
        SortOption.DateAsc => _allSessions.OrderBy(s => s.Date),
        SortOption.StatusDesc => _allSessions.OrderByDescending(s => s.FailedTests),
        SortOption.MachineName => _allSessions.OrderBy(s => s.MachineName),
        _ => _allSessions.OrderByDescending(s => s.Date)
    };
    // Apply to Sessions collection
}
```

### 4. Visual Pass Rate Indicator

```xml
<!-- Pass Rate Ring -->
<Grid Width="120" Height="120">
    <Ellipse Stroke="{DynamicResource Surface}" StrokeThickness="8"/>
    <Path Stroke="{Binding PassRateColor}" StrokeThickness="8"
          Data="{Binding PassRateArc}"/>
    <StackPanel VerticalAlignment="Center" HorizontalAlignment="Center">
        <TextBlock Text="{Binding PassRate, StringFormat='{}{0:F0}%'}" 
                   FontSize="28" FontWeight="Bold"/>
        <TextBlock Text="Pass Rate" FontSize="12" 
                   Foreground="{DynamicResource TextMuted}"/>
    </StackPanel>
</Grid>
```

### 5. Enhanced PDF Report Structure

```csharp
// ReportService PDF improvements
private void GeneratePdfDocument(FullTestReport report, string outputPath, bool bw)
{
    Document.Create(container =>
    {
        // Cover Page
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.Content().Element(c => ComposeCoverPage(c, report, bw));
        });
        
        // Results Page(s)
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(30);
            page.Header().Element(c => ComposeHeader(c, report, bw));
            page.Content().Element(c => ComposeContent(c, report, bw));
            page.Footer().Element(c => ComposeFooter(c, bw));
        });
    }).GeneratePdf(outputPath);
}

private void ComposeCoverPage(IContainer container, FullTestReport report, bool bw)
{
    var accentColor = bw ? Colors.Black : DesignColors.Accent;
    var statusColor = GetOverallStatusColor(report, bw);
    
    container.Column(column =>
    {
        // Logo/Title
        column.Item().PaddingTop(100).AlignCenter()
            .Text("LAPTOP TESTER PRO").FontSize(32).Bold();
        
        // Machine Info
        column.Item().PaddingTop(40).AlignCenter()
            .Text($"{report.System.Manufacturer} {report.System.Model}")
            .FontSize(24);
        
        // Overall Status Badge
        column.Item().PaddingTop(60).AlignCenter()
            .Background(statusColor).Padding(20, 10)
            .Text(GetOverallStatus(report)).FontSize(18).Bold();
        
        // Summary Stats
        column.Item().PaddingTop(40).Row(row =>
        {
            row.RelativeItem().AlignCenter().Column(c =>
            {
                c.Item().Text(report.PassedTests.ToString()).FontSize(36).Bold();
                c.Item().Text("Passed").FontSize(12);
            });
            row.RelativeItem().AlignCenter().Column(c =>
            {
                c.Item().Text(report.WarningTests.ToString()).FontSize(36).Bold();
                c.Item().Text("Warning").FontSize(12);
            });
            row.RelativeItem().AlignCenter().Column(c =>
            {
                c.Item().Text(report.FailedTests.ToString()).FontSize(36).Bold();
                c.Item().Text("Failed").FontSize(12);
            });
        });
        
        // Date
        column.Item().PaddingTop(80).AlignCenter()
            .Text(report.GeneratedAt.ToString("dd MMMM yyyy, HH:mm"))
            .FontSize(14);
    });
}
```

### 6. Responsive HTML Report

```csharp
private static string GenerateHtmlReport(FullTestReport report, bool bw)
{
    return $@"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>Test Report - {report.System.Model}</title>
    <style>
        * {{ margin: 0; padding: 0; box-sizing: border-box; }}
        body {{ 
            font-family: 'Segoe UI', system-ui, sans-serif; 
            background: {(bw ? "#fff" : "#121212")}; 
            color: {(bw ? "#000" : "#fff")}; 
            line-height: 1.6;
        }}
        .container {{ max-width: 900px; margin: 0 auto; padding: 20px; }}
        
        /* Responsive Grid */
        .stats-grid {{ 
            display: grid; 
            grid-template-columns: repeat(4, 1fr); 
            gap: 12px; 
            margin: 20px 0; 
        }}
        @media (max-width: 600px) {{
            .stats-grid {{ grid-template-columns: repeat(2, 1fr); }}
        }}
        
        /* Collapsible Sections */
        .section {{ margin: 16px 0; }}
        .section-header {{ 
            display: flex; 
            justify-content: space-between; 
            align-items: center;
            padding: 12px 16px;
            background: {(bw ? "#f5f5f5" : "#181818")};
            border-radius: 8px;
            cursor: pointer;
        }}
        .section-content {{ 
            padding: 12px 16px; 
            display: none; 
        }}
        .section.open .section-content {{ display: block; }}
        .section-toggle {{ 
            transition: transform 0.2s; 
        }}
        .section.open .section-toggle {{ transform: rotate(180deg); }}
        
        /* Print Styles */
        @media print {{
            body {{ background: #fff; color: #000; }}
            .section-content {{ display: block !important; }}
            .no-print {{ display: none; }}
        }}
    </style>
</head>
<body>
    <div class=""container"">
        {GenerateHtmlHeader(report, bw)}
        {GenerateHtmlStats(report, bw)}
        {GenerateHtmlSections(report, bw)}
        {GenerateHtmlFooter(report)}
    </div>
    <script>
        document.querySelectorAll('.section-header').forEach(header => {{
            header.addEventListener('click', () => {{
                header.parentElement.classList.toggle('open');
            }});
        }});
    </script>
</body>
</html>";
}
```

### 7. Export Dialog

```xml
<!-- ExportDialog.xaml -->
<Window x:Class="LaptopTesterPro.UI.Views.ExportDialog"
        Title="Export Report" Width="400" Height="500">
    <Grid Margin="20">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>
        
        <!-- Format Selection -->
        <TextBlock Text="Export Format" Style="{DynamicResource SectionHeader}"/>
        <StackPanel Grid.Row="1" Margin="0,8,0,16">
            <RadioButton Content="PDF Document" IsChecked="{Binding IsPdfSelected}"/>
            <RadioButton Content="HTML Report" IsChecked="{Binding IsHtmlSelected}"/>
            <RadioButton Content="JSON Data" IsChecked="{Binding IsJsonSelected}"/>
        </StackPanel>
        
        <!-- Options -->
        <TextBlock Grid.Row="2" Text="Options" Style="{DynamicResource SectionHeader}"/>
        <StackPanel Grid.Row="3" Margin="0,8,0,16">
            <CheckBox Content="Black &amp; White (Print-friendly)" 
                      IsChecked="{Binding IsBlackAndWhite}"/>
            <CheckBox Content="Include Notes" IsChecked="{Binding IncludeNotes}"/>
            <CheckBox Content="Include Hardware Details" 
                      IsChecked="{Binding IncludeHardwareDetails}"/>
        </StackPanel>
        
        <!-- Output Location -->
        <Grid Grid.Row="4">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*"/>
                <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            <TextBox Text="{Binding OutputPath}" IsReadOnly="True"/>
            <Button Grid.Column="1" Content="Browse..." 
                    Command="{Binding BrowseCommand}"/>
        </Grid>
        
        <!-- Estimated Size -->
        <TextBlock Grid.Row="4" Text="{Binding EstimatedSize}" 
                   Style="{DynamicResource SmallText}" Margin="0,8,0,0"/>
        
        <!-- Actions -->
        <StackPanel Grid.Row="5" Orientation="Horizontal" 
                    HorizontalAlignment="Right" Margin="0,16,0,0">
            <Button Content="Cancel" Command="{Binding CancelCommand}" 
                    Style="{DynamicResource SecondaryButton}"/>
            <Button Content="Export" Command="{Binding ExportCommand}" 
                    Style="{DynamicResource PrimaryButton}" Margin="8,0,0,0"/>
        </StackPanel>
    </Grid>
</Window>
```

### 8. Notes Section

```csharp
// ReportViewModel additions
[ObservableProperty]
private string _notes = "";

[ObservableProperty]
private bool _includeNotesInExport = true;

// Include notes in report generation
private void IncludeNotesInReport(FullTestReport report)
{
    if (IncludeNotesInExport && !string.IsNullOrWhiteSpace(Notes))
    {
        report.Notes = Notes;
    }
}
```

## Data Models

### TestSession Extensions

```csharp
public class TestSession
{
    // Existing properties...
    
    // New properties
    public string Notes { get; set; } = "";
    public TimeSpan? TotalDuration { get; set; }
    public Dictionary<string, TimeSpan> TestDurations { get; set; } = new();
}
```

### Export Options Model

```csharp
public class ExportOptions
{
    public ExportFormat Format { get; set; } = ExportFormat.Pdf;
    public bool IsBlackAndWhite { get; set; }
    public bool IncludeNotes { get; set; } = true;
    public bool IncludeHardwareDetails { get; set; } = true;
    public string OutputPath { get; set; } = "";
}

public enum ExportFormat
{
    Pdf,
    Html,
    Json
}
```



## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system-essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

Based on the prework analysis, the following properties can be tested:

### Property 1: Status-to-Visual Mapping Consistency

*For any* test session with a specific status (passed/warning/failed), the visual indicator (border color, status color) SHALL consistently map to the correct color based on the status.

**Validates: Requirements 1.4, 4.2**

### Property 2: Sorting Correctness

*For any* list of test sessions and any sort option (date, status, machine name), applying the sort SHALL produce a correctly ordered list according to the sort criteria.

**Validates: Requirements 1.5**

### Property 3: Search Filter Correctness

*For any* search term and list of sessions, the filtered results SHALL contain only sessions where the search term matches machine name, model, CPU, GPU, or workflow type.

**Validates: Requirements 2.1**

### Property 4: Clear Filters Restores All Sessions

*For any* filter state (search text, status filter, date range), clearing all filters SHALL restore the session list to show all sessions in the original order.

**Validates: Requirements 2.4**

### Property 5: Active Filters Display Accuracy

*For any* combination of active filters, the active filter tags collection SHALL accurately reflect all currently applied filters.

**Validates: Requirements 2.3**

### Property 6: PDF Color and B&W Consistency

*For any* test report, both color and black-and-white PDF versions SHALL contain the same test results and data, differing only in color scheme.

**Validates: Requirements 5.6**

### Property 7: HTML and PDF Content Consistency

*For any* test report, the HTML export SHALL contain the same test results, status, and summary data as the PDF export.

**Validates: Requirements 6.5**

### Property 8: Batch Export Completeness

*For any* selection of multiple test sessions, batch export SHALL produce one export file per session with correct data for each.

**Validates: Requirements 7.4**

### Property 9: Notes Persistence in Export

*For any* report with notes, when "include notes" option is enabled, the exported file (PDF/HTML) SHALL contain the notes content.

**Validates: Requirements 8.2**

## Error Handling

### Export Failures
- If PDF generation fails (e.g., disk full, permission denied), show error dialog with retry option
- If HTML export fails, provide fallback to clipboard copy
- Log all export errors for debugging

### Data Loading Failures
- If history data is corrupted, show warning and offer to reset
- If session details fail to load, show partial data with error indicator

### Filter Edge Cases
- Empty search results should show "No results found" message
- Invalid date range (from > to) should be auto-corrected

## Testing Strategy

### Unit Tests
- Test sorting algorithms with various session lists
- Test filter logic with edge cases (empty search, special characters)
- Test status-to-color mapping
- Test notes persistence

### Integration Tests
- Test export flow end-to-end
- Test history navigation and state persistence
- Test batch export with multiple sessions

### Manual Testing
- Visual inspection of PDF/HTML reports
- Responsive testing of HTML on mobile devices
- Print preview testing for B&W mode
- Animation smoothness testing

