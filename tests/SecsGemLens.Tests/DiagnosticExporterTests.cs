using System.Text.Json;
using SecsGemLens.Core.Analysis;
using SecsGemLens.Core.Parsing;
using SecsGemLens.Core.Samples;
using Xunit;

namespace SecsGemLens.Tests;

public sealed class DiagnosticExporterTests
{
    [Fact]
    public void ExportCsvAndJson_ProducesValidStructuredOutput()
    {
        var parser = new SmlLogParser();
        var correlator = new TransactionCorrelator();
        var report = correlator.Analyze("sample", parser.Parse(SyntheticLogGenerator.T3TimeoutAndAlarmIncident()));

        var csv = DiagnosticExporter.ToCsv(report.Transactions);
        var lines = csv.Trim().Split('\n');
        Assert.StartsWith("Seq,Timestamp,Direction,SxFy,Name,SystemBytes,Status,LatencyMs,Summary", lines[0]);
        Assert.Equal(report.Transactions.Count + 1, lines.Length);

        var json = DiagnosticExporter.ToJson(report);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("sample", doc.RootElement.GetProperty("SourceName").GetString());
        Assert.Equal(report.TotalTransactions, doc.RootElement.GetProperty("Summary").GetProperty("TotalTransactions").GetInt32());
        Assert.True(doc.RootElement.GetProperty("Findings").GetArrayLength() >= 4);
    }
}
