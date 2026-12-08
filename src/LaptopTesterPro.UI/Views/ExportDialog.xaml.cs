using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace LaptopTesterPro.UI.Views;

public partial class ExportDialog : Window
{
    public enum ExportFormat { PDF, HTML, JSON }
    
    public ExportFormat SelectedFormat { get; private set; } = ExportFormat.PDF;
    public bool IsBlackAndWhite { get; private set; }
    public bool IncludeNotes { get; private set; } = true;
    public bool IncludeHardware { get; private set; } = true;
    public bool MaskSensitiveData { get; private set; }
    public string OutputPath { get; private set; } = "";
    public bool DialogConfirmed { get; private set; }

    private readonly int _testCount;

    public ExportDialog(int testCount = 10, bool maskSensitiveDataDefault = false)
    {
        InitializeComponent();
        _testCount = testCount;
        MaskSensitiveCheckBox.IsChecked = maskSensitiveDataDefault;
        
        // Set default output path
        var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        var fileName = $"TestReport_{DateTime.Now:yyyyMMdd_HHmmss}";
        OutputPath = Path.Combine(desktopPath, fileName + ".pdf");
        OutputPathTextBox.Text = OutputPath;
        
        // Wire up format change events
        PdfRadio.Checked += (s, e) => UpdateFormat(ExportFormat.PDF);
        HtmlRadio.Checked += (s, e) => UpdateFormat(ExportFormat.HTML);
        JsonRadio.Checked += (s, e) => UpdateFormat(ExportFormat.JSON);
        
        // Wire up option change events
        BWCheckBox.Checked += (s, e) => UpdateEstimatedSize();
        BWCheckBox.Unchecked += (s, e) => UpdateEstimatedSize();
        NotesCheckBox.Checked += (s, e) => UpdateEstimatedSize();
        NotesCheckBox.Unchecked += (s, e) => UpdateEstimatedSize();
        HardwareCheckBox.Checked += (s, e) => UpdateEstimatedSize();
        HardwareCheckBox.Unchecked += (s, e) => UpdateEstimatedSize();
        
        UpdateEstimatedSize();
    }

    private void UpdateFormat(ExportFormat format)
    {
        SelectedFormat = format;
        var ext = format switch
        {
            ExportFormat.PDF => ".pdf",
            ExportFormat.HTML => ".html",
            ExportFormat.JSON => ".json",
            _ => ".pdf"
        };
        
        OutputPath = Path.ChangeExtension(OutputPath, ext);
        OutputPathTextBox.Text = OutputPath;
        UpdateEstimatedSize();
    }

    private void UpdateEstimatedSize()
    {
        // Estimate file size based on format and options
        var baseSize = SelectedFormat switch
        {
            ExportFormat.PDF => 80,   // KB base
            ExportFormat.HTML => 15,  // KB base
            ExportFormat.JSON => 5,   // KB base
            _ => 50
        };
        
        var size = baseSize + (_testCount * 2);
        if (IncludeHardware) size += 10;
        if (IncludeNotes) size += 2;
        if (IsBlackAndWhite && SelectedFormat == ExportFormat.PDF) size -= 10;
        
        var kb = Math.Max(5, size);
        var fmt = TryFindResource("Export.EstimatedSizeFormat") as string ?? "Estimated size: ~{0} KB";
        EstimatedSizeText.Text = string.Format(fmt, kb);
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            FileName = Path.GetFileName(OutputPath),
            InitialDirectory = Path.GetDirectoryName(OutputPath),
            Filter = SelectedFormat switch
            {
                ExportFormat.PDF => "PDF Files (*.pdf)|*.pdf",
                ExportFormat.HTML => "HTML Files (*.html)|*.html",
                ExportFormat.JSON => "JSON Files (*.json)|*.json",
                _ => "All Files (*.*)|*.*"
            }
        };
        
        if (dialog.ShowDialog() == true)
        {
            OutputPath = dialog.FileName;
            OutputPathTextBox.Text = OutputPath;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogConfirmed = false;
        DialogResult = false;
        Close();
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        // Collect all options
        IsBlackAndWhite = BWCheckBox.IsChecked == true;
        IncludeNotes = NotesCheckBox.IsChecked == true;
        IncludeHardware = HardwareCheckBox.IsChecked == true;
        MaskSensitiveData = MaskSensitiveCheckBox.IsChecked == true;
        
        DialogConfirmed = true;
        DialogResult = true;
        Close();
    }
}
