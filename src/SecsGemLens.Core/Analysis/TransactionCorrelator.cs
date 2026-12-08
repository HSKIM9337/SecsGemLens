using SecsGemLens.Core.Models;

namespace SecsGemLens.Core.Analysis;

public sealed record AnalysisOptions(
    double T3TimeoutMs = 45_000,
    double SlowReplyThresholdMs = 1_000);

/// <summary>
/// Correlates SECS-II Primary and Secondary messages by SystemBytes and opposite direction,
/// detecting T3 timeouts, SxF0 aborts, S5F1 alarms, slow replies, and orphan secondaries.
/// </summary>
public sealed class TransactionCorrelator
{
    public AnalysisReport Analyze(string sourceName, IReadOnlyList<SecsMessage> messages, AnalysisOptions? options = null)
    {
        options ??= new AnalysisOptions();

        var transactions = new List<SecsTransaction>();
        var findings = new List<DiagnosticFinding>();
        var pendingByKey = new Dictionary<(uint SystemBytes, MessageDirection PrimaryDir), List<int>>();
        var seq = 0;

        foreach (var msg in messages)
        {
            // HSMS Control frames (Select / Linktest / Separate)
            if (msg.Kind == MessageKind.HsmsControl)
            {
                seq++;
                transactions.Add(new SecsTransaction(
                    seq,
                    msg,
                    null,
                    TransactionStatus.HsmsControl,
                    null,
                    msg.KnownName));
                continue;
            }

            // Explicit Stream 9 Transaction Timer Timeout (S9F9)
            if (msg.Stream == 9 && msg.Function == 9)
            {
                seq++;
                transactions.Add(new SecsTransaction(
                    seq,
                    msg,
                    null,
                    TransactionStatus.T3Timeout,
                    null,
                    "Explicit S9F9 Transaction Timer Timeout reported"));
                findings.Add(new DiagnosticFinding(
                    FindingSeverity.Error,
                    "S9F9_TIMEOUT",
                    msg.Timestamp,
                    seq,
                    msg.SystemBytesHex,
                    "S9F9 Transaction Timer Timeout received from equipment."));
                continue;
            }

            if (msg.IsPrimary)
            {
                seq++;
                if (msg.Stream == 5 && msg.Function == 1)
                {
                    findings.Add(new DiagnosticFinding(
                        FindingSeverity.Warning,
                        "ALARM_REPORT",
                        msg.Timestamp,
                        seq,
                        msg.SystemBytesHex,
                        ExtractAlarmSummary(msg.SmlBody)));
                }

                if (!msg.WBit)
                {
                    transactions.Add(new SecsTransaction(
                        seq,
                        msg,
                        null,
                        TransactionStatus.NoReplyExpected,
                        null,
                        $"{msg.KnownName} (No W-Bit)"));
                    continue;
                }

                var txIndex = transactions.Count;
                transactions.Add(new SecsTransaction(
                    seq,
                    msg,
                    null,
                    TransactionStatus.T3Timeout, // Provisional until Secondary arrives
                    null,
                    $"Awaiting S{msg.Stream}F{msg.Function + 1} reply"));

                if (msg.SystemBytes.HasValue)
                {
                    var key = (msg.SystemBytes.Value, msg.Direction);
                    if (!pendingByKey.TryGetValue(key, out var list))
                    {
                        list = [];
                        pendingByKey[key] = list;
                    }
                    list.Add(txIndex);
                }
                continue;
            }

            // Secondary or Abort (even function)
            var matchedIndex = TryPopMatchingPrimary(msg, transactions, pendingByKey);
            if (matchedIndex.HasValue)
            {
                var openTx = transactions[matchedIndex.Value];
                var primary = openTx.Primary!;
                var latencyMs = Math.Max(0, (msg.Timestamp - primary.Timestamp).TotalMilliseconds);

                TransactionStatus status;
                string summary;

                if (msg.IsAbort)
                {
                    status = TransactionStatus.Aborted;
                    summary = $"Aborted by {msg.SxFy} after {latencyMs:F1} ms";
                    findings.Add(new DiagnosticFinding(
                        FindingSeverity.Error,
                        "TX_ABORTED",
                        msg.Timestamp,
                        openTx.SequenceId,
                        msg.SystemBytesHex,
                        $"{primary.SxFy} aborted by {msg.SxFy} ({latencyMs:F1} ms)."));
                }
                else if (latencyMs > options.T3TimeoutMs)
                {
                    status = TransactionStatus.T3Timeout;
                    summary = $"Reply exceeded T3 ({latencyMs:F1} ms > {options.T3TimeoutMs:F0} ms)";
                    findings.Add(new DiagnosticFinding(
                        FindingSeverity.Error,
                        "T3_TIMEOUT_EXCEEDED",
                        msg.Timestamp,
                        openTx.SequenceId,
                        msg.SystemBytesHex,
                        $"{primary.SxFy} reply arrived after {latencyMs:F1} ms (T3 limit: {options.T3TimeoutMs:F0} ms)."));
                }
                else if (latencyMs >= options.SlowReplyThresholdMs)
                {
                    status = TransactionStatus.SlowReply;
                    summary = $"Slow reply ({latencyMs:F1} ms >= {options.SlowReplyThresholdMs:F0} ms)";
                    findings.Add(new DiagnosticFinding(
                        FindingSeverity.Warning,
                        "SLOW_REPLY",
                        msg.Timestamp,
                        openTx.SequenceId,
                        msg.SystemBytesHex,
                        $"{primary.SxFy} -> {msg.SxFy} took {latencyMs:F1} ms."));
                }
                else
                {
                    status = TransactionStatus.Ok;
                    summary = $"{primary.KnownName} ({latencyMs:F1} ms)";
                }

                transactions[matchedIndex.Value] = openTx with
                {
                    Secondary = msg,
                    Status = status,
                    ReplyLatencyMs = latencyMs,
                    Summary = summary
                };
            }
            else
            {
                seq++;
                transactions.Add(new SecsTransaction(
                    seq,
                    null,
                    msg,
                    TransactionStatus.OrphanSecondary,
                    null,
                    $"Unmatched secondary {msg.SxFy} (no open primary with SB={msg.SystemBytesHex})"));
                findings.Add(new DiagnosticFinding(
                    FindingSeverity.Warning,
                    "ORPHAN_SECONDARY",
                    msg.Timestamp,
                    seq,
                    msg.SystemBytesHex,
                    $"Secondary {msg.SxFy} has no matching primary transaction."));
            }
        }

        // Any remaining open W-Bit primary without secondary is flagged as T3 timeout / unacknowledged
        for (int i = 0; i < transactions.Count; i++)
        {
            var tx = transactions[i];
            if (tx.Primary is not null && tx.Secondary is null && tx.Primary.WBit && tx.Status == TransactionStatus.T3Timeout)
            {
                transactions[i] = tx with
                {
                    Summary = $"No reply received before log end (T3 timeout suspect, T3={options.T3TimeoutMs:F0} ms)"
                };
                findings.Add(new DiagnosticFinding(
                    FindingSeverity.Error,
                    "T3_NO_REPLY",
                    tx.Primary.Timestamp,
                    tx.SequenceId,
                    tx.SystemBytesHex,
                    $"{tx.Primary.SxFy} W ({tx.Primary.KnownName}) never received a secondary reply."));
            }
        }

        var latencies = transactions
            .Where(t => t.ReplyLatencyMs.HasValue)
            .Select(t => t.ReplyLatencyMs!.Value)
            .OrderBy(v => v)
            .ToArray();

        var latencyStats = ComputeLatencyStats(latencies);

        return new AnalysisReport(
            sourceName,
            DateTime.Now,
            messages.Count,
            transactions.Count,
            transactions.Count(t => t.Status == TransactionStatus.T3Timeout),
            transactions.Count(t => t.Status == TransactionStatus.Aborted),
            transactions.Count(t => t.IsAlarm),
            transactions.Count(t => t.Status == TransactionStatus.SlowReply),
            transactions.Count(t => t.Status == TransactionStatus.OrphanSecondary),
            latencyStats,
            messages,
            transactions,
            findings.OrderBy(f => f.Timestamp).ToList());
    }

    private static int? TryPopMatchingPrimary(
        SecsMessage secondary,
        List<SecsTransaction> transactions,
        Dictionary<(uint SystemBytes, MessageDirection PrimaryDir), List<int>> pendingByKey)
    {
        if (!secondary.SystemBytes.HasValue)
            return null;

        var expectedPrimaryDir = OppositeDirection(secondary.Direction);
        var key = (secondary.SystemBytes.Value, expectedPrimaryDir);
        if (!pendingByKey.TryGetValue(key, out var candidates) || candidates.Count == 0)
            return null;

        for (int i = 0; i < candidates.Count; i++)
        {
            var txIndex = candidates[i];
            var primary = transactions[txIndex].Primary!;
            bool matchesStream = primary.Stream == secondary.Stream;
            bool matchesFunc = secondary.Function == 0 || secondary.Function == primary.Function + 1;
            if (matchesStream && matchesFunc)
            {
                candidates.RemoveAt(i);
                return txIndex;
            }
        }

        return null;
    }

    private static MessageDirection OppositeDirection(MessageDirection dir) => dir switch
    {
        MessageDirection.HostToEquipment => MessageDirection.EquipmentToHost,
        MessageDirection.EquipmentToHost => MessageDirection.HostToEquipment,
        _ => MessageDirection.Unknown
    };

    private static string ExtractAlarmSummary(string smlBody)
    {
        if (string.IsNullOrWhiteSpace(smlBody))
            return "S5F1 Alarm Report received.";

        var compact = string.Join(" ", smlBody
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(5));
        return $"S5F1 Alarm Report: {compact}";
    }

    private static LatencyStats ComputeLatencyStats(double[] sorted)
    {
        if (sorted.Length == 0)
            return new LatencyStats(0, 0, 0, 0, 0, 0);

        return new LatencyStats(
            sorted.Length,
            sorted[0],
            Percentile(sorted, 0.50),
            Percentile(sorted, 0.95),
            sorted[^1],
            sorted.Average());
    }

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 1) return sorted[0];
        var index = (sorted.Length - 1) * p;
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        if (lower == upper) return sorted[lower];
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (index - lower);
    }
}
