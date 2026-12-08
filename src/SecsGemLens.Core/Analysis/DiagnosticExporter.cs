using System.Globalization;
using System.Text;
using System.Text.Json;
using SecsGemLens.Core.Models;

namespace SecsGemLens.Core.Analysis;

public static class DiagnosticExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string ToCsv(IEnumerable<SecsTransaction> transactions)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Seq,Timestamp,Direction,SxFy,Name,SystemBytes,Status,LatencyMs,Summary");

        foreach (var tx in transactions)
        {
            var latency = tx.ReplyLatencyMs.HasValue
                ? tx.ReplyLatencyMs.Value.ToString("F1", CultureInfo.InvariantCulture)
                : string.Empty;

            sb.Append(tx.SequenceId).Append(',')
              .Append(Escape(tx.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))).Append(',')
              .Append(Escape(tx.DirectionLabel)).Append(',')
              .Append(Escape(tx.SxFyPair)).Append(',')
              .Append(Escape(tx.KnownName)).Append(',')
              .Append(Escape(tx.SystemBytesHex)).Append(',')
              .Append(Escape(tx.Status.ToString())).Append(',')
              .Append(latency).Append(',')
              .AppendLine(Escape(tx.Summary));
        }

        return sb.ToString();
    }

    public static string ToJson(AnalysisReport report)
    {
        var payload = new
        {
            report.SourceName,
            report.AnalyzedAt,
            Summary = new
            {
                report.TotalMessages,
                report.TotalTransactions,
                report.T3TimeoutCount,
                report.AbortCount,
                report.AlarmCount,
                report.SlowReplyCount,
                report.OrphanCount,
                report.Latency
            },
            Findings = report.Findings,
            Transactions = report.Transactions.Select(t => new
            {
                t.SequenceId,
                t.Timestamp,
                Direction = t.DirectionLabel,
                t.SxFyPair,
                t.KnownName,
                t.SystemBytesHex,
                Status = t.Status.ToString(),
                t.ReplyLatencyMs,
                t.Summary
            })
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static string Escape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
