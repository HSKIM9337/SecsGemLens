using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using SecsGemLens.Core.Analysis;
using SecsGemLens.Core.Models;
using SecsGemLens.Core.Parsing;
using SecsGemLens.Core.Samples;

namespace SecsGemLens.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly SmlLogParser _parser = new();
    private readonly TransactionCorrelator _correlator = new();

    private string _rawContent = string.Empty;
    private string _sourceName = "No log loaded";
    private string _searchQuery = string.Empty;
    private string _selectedStatusFilter = "All";
    private double _t3TimeoutMs = 45_000;
    private double _slowReplyMs = 1_000;
    private AnalysisReport? _currentReport;
    private SecsTransaction? _selectedTransaction;

    public ObservableCollection<SecsTransaction> FilteredTransactions { get; } = [];
    public ObservableCollection<DiagnosticFinding> Findings { get; } = [];

    public IReadOnlyList<string> StatusFilters { get; } =
    [
        "All",
        "Anomalies Only",
        "T3 Timeout",
        "Aborted",
        "Slow Reply",
        "Alarms (S5F1)",
        "HSMS Control"
    ];

    public IReadOnlyList<(string Key, string Title, string Content)> BuiltInScenarios => SyntheticLogGenerator.AllScenarios;

    public string SourceName
    {
        get => _sourceName;
        private set => SetField(ref _sourceName, value);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetField(ref _searchQuery, value))
                ApplyFilter();
        }
    }

    public string SelectedStatusFilter
    {
        get => _selectedStatusFilter;
        set
        {
            if (SetField(ref _selectedStatusFilter, value))
                ApplyFilter();
        }
    }

    public double T3TimeoutMs
    {
        get => _t3TimeoutMs;
        set
        {
            if (SetField(ref _t3TimeoutMs, Math.Max(100, value)))
                Reanalyze();
        }
    }

    public double SlowReplyMs
    {
        get => _slowReplyMs;
        set
        {
            if (SetField(ref _slowReplyMs, Math.Max(1, value)))
                Reanalyze();
        }
    }

    public AnalysisReport? CurrentReport
    {
        get => _currentReport;
        private set
        {
            if (SetField(ref _currentReport, value))
            {
                OnPropertyChanged(nameof(TotalTransactionsText));
                OnPropertyChanged(nameof(T3TimeoutText));
                OnPropertyChanged(nameof(AbortCountText));
                OnPropertyChanged(nameof(AlarmCountText));
                OnPropertyChanged(nameof(LatencySummaryText));
            }
        }
    }

    public SecsTransaction? SelectedTransaction
    {
        get => _selectedTransaction;
        set
        {
            if (SetField(ref _selectedTransaction, value))
            {
                OnPropertyChanged(nameof(PrimaryDetailText));
                OnPropertyChanged(nameof(SecondaryDetailText));
            }
        }
    }

    public string TotalTransactionsText => CurrentReport is null ? "0" : $"{CurrentReport.TotalTransactions} ({CurrentReport.TotalMessages} msgs)";
    public string T3TimeoutText => CurrentReport?.T3TimeoutCount.ToString() ?? "0";
    public string AbortCountText => CurrentReport?.AbortCount.ToString() ?? "0";
    public string AlarmCountText => CurrentReport?.AlarmCount.ToString() ?? "0";
    public string LatencySummaryText => CurrentReport is null || CurrentReport.Latency.SampleCount == 0
        ? "-"
        : $"P50 {FormatDuration(CurrentReport.Latency.P50Ms)} · P95 {FormatDuration(CurrentReport.Latency.P95Ms)} · Max {FormatDuration(CurrentReport.Latency.MaxMs)}";

    private static string FormatDuration(double ms) =>
        ms >= 1000 ? $"{ms / 1000.0:F2}s" : $"{ms:F0}ms";

    public string PrimaryDetailText => SelectedTransaction?.Primary is null
        ? "(No Primary message)"
        : FormatMessageDetail(SelectedTransaction.Primary);

    public string SecondaryDetailText => SelectedTransaction?.Secondary is null
        ? "(No Secondary reply)"
        : FormatMessageDetail(SelectedTransaction.Secondary);

    public MainViewModel()
    {
        // Load T3 incident sample on startup so users/reviewers immediately see live diagnostics.
        LoadScenario("t3_incident");
    }

    public void LoadFile(string filePath)
    {
        var content = File.ReadAllText(filePath);
        LoadContent(Path.GetFileName(filePath), content);
    }

    public void LoadScenario(string key)
    {
        var scenario = SyntheticLogGenerator.AllScenarios.FirstOrDefault(s => s.Key == key);
        if (string.IsNullOrEmpty(scenario.Key))
            scenario = SyntheticLogGenerator.AllScenarios[0];

        LoadContent($"[Sample] {scenario.Title}", scenario.Content);
    }

    public void LoadContent(string sourceName, string content)
    {
        SourceName = sourceName;
        _rawContent = content;
        Reanalyze();
    }

    public void Reanalyze()
    {
        if (string.IsNullOrWhiteSpace(_rawContent))
            return;

        var messages = _parser.Parse(_rawContent);
        var options = new AnalysisOptions(T3TimeoutMs, SlowReplyMs);
        var report = _correlator.Analyze(SourceName, messages, options);
        CurrentReport = report;

        Findings.Clear();
        foreach (var finding in report.Findings)
            Findings.Add(finding);

        ApplyFilter();
    }

    public string ExportFilteredCsv() => DiagnosticExporter.ToCsv(FilteredTransactions);
    public string ExportReportJson() => CurrentReport is null ? "{}" : DiagnosticExporter.ToJson(CurrentReport);

    private void ApplyFilter()
    {
        FilteredTransactions.Clear();
        if (CurrentReport is null) return;

        var query = SearchQuery.Trim();
        foreach (var tx in CurrentReport.Transactions)
        {
            if (!MatchesStatusFilter(tx, SelectedStatusFilter))
                continue;

            if (!string.IsNullOrEmpty(query) && !MatchesQuery(tx, query))
                continue;

            FilteredTransactions.Add(tx);
        }

        SelectedTransaction = FilteredTransactions.FirstOrDefault(t => t.IsAnomaly) ?? FilteredTransactions.FirstOrDefault();
    }

    private static bool MatchesStatusFilter(SecsTransaction tx, string filter) => filter switch
    {
        "Anomalies Only" => tx.IsAnomaly,
        "T3 Timeout" => tx.Status == TransactionStatus.T3Timeout,
        "Aborted" => tx.Status == TransactionStatus.Aborted,
        "Slow Reply" => tx.Status == TransactionStatus.SlowReply,
        "Alarms (S5F1)" => tx.IsAlarm,
        "HSMS Control" => tx.Status == TransactionStatus.HsmsControl,
        _ => true
    };

    private static bool MatchesQuery(SecsTransaction tx, string query)
    {
        return tx.SxFyPair.Contains(query, StringComparison.OrdinalIgnoreCase)
            || tx.KnownName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || tx.SystemBytesHex.Contains(query, StringComparison.OrdinalIgnoreCase)
            || tx.Summary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (tx.Primary?.SmlBody.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (tx.Secondary?.SmlBody.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private static string FormatMessageDetail(SecsMessage msg)
    {
        var header = $"Line {msg.LineNumber} | {msg.Timestamp:yyyy-MM-dd HH:mm:ss.fff} | {msg.DirectionLabel} | {msg.SxFy}{(msg.WBit ? " W" : "")} | SB={msg.SystemBytesHex}\n{msg.KnownName}\n" + new string('-', 56);
        return string.IsNullOrWhiteSpace(msg.SmlBody)
            ? $"{header}\n(Header-only message)"
            : $"{header}\n{msg.SmlBody}";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
