namespace SecsGemLens.Core.Models;

public enum FindingSeverity
{
    Info,
    Warning,
    Error
}

public sealed record DiagnosticFinding(
    FindingSeverity Severity,
    string RuleCode,
    DateTime Timestamp,
    int? TransactionId,
    string SystemBytesHex,
    string Message);

public sealed record LatencyStats(
    int SampleCount,
    double MinMs,
    double P50Ms,
    double P95Ms,
    double MaxMs,
    double AverageMs);

public sealed record AnalysisReport(
    string SourceName,
    DateTime AnalyzedAt,
    int TotalMessages,
    int TotalTransactions,
    int T3TimeoutCount,
    int AbortCount,
    int AlarmCount,
    int SlowReplyCount,
    int OrphanCount,
    LatencyStats Latency,
    IReadOnlyList<SecsMessage> Messages,
    IReadOnlyList<SecsTransaction> Transactions,
    IReadOnlyList<DiagnosticFinding> Findings);
