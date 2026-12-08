using System.IO;
using System.Windows;
using Microsoft.Win32;
using SecsGemLens.App.ViewModels;

namespace SecsGemLens.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open SECS/GEM SML Log File",
            Filter = "Log / Text Files (*.log;*.txt;*.sml)|*.log;*.txt;*.sml|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            TryLoadFile(dialog.FileName);
        }
    }

    private void LoadNormalSample_Click(object sender, RoutedEventArgs e) => _vm.LoadScenario("normal");
    private void LoadT3Sample_Click(object sender, RoutedEventArgs e) => _vm.LoadScenario("t3_incident");
    private void LoadAbortSample_Click(object sender, RoutedEventArgs e) => _vm.LoadScenario("abort_storm");

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Transactions CSV",
            Filter = "CSV File (*.csv)|*.csv",
            FileName = "secsgem-transactions.csv"
        };

        if (dialog.ShowDialog(this) == true)
        {
            File.WriteAllText(dialog.FileName, _vm.ExportFilteredCsv());
            MessageBox.Show($"CSV 리포트를 저장했습니다:\n{dialog.FileName}", "SecsGemLens", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Diagnostic Report JSON",
            Filter = "JSON File (*.json)|*.json",
            FileName = "secsgem-report.json"
        };

        if (dialog.ShowDialog(this) == true)
        {
            File.WriteAllText(dialog.FileName, _vm.ExportReportJson());
            MessageBox.Show($"JSON 진단 리포트를 저장했습니다:\n{dialog.FileName}", "SecsGemLens", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && File.Exists(files[0]))
        {
            TryLoadFile(files[0]);
        }
    }

    private void TryLoadFile(string path)
    {
        try
        {
            _vm.LoadFile(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"로그 파일을 읽을 수 없습니다:\n{ex.Message}", "SecsGemLens", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
