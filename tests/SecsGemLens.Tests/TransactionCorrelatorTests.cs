using SecsGemLens.Core.Analysis;
using SecsGemLens.Core.Models;
using SecsGemLens.Core.Parsing;
using SecsGemLens.Core.Samples;
using Xunit;

namespace SecsGemLens.Tests;

public sealed class TransactionCorrelatorTests
{
    private readonly SmlLogParser _parser = new();
    private readonly TransactionCorrelator _correlator = new();

    [Fact]
    public void NormalWaferCycle_MatchesAllTransactionsWithZeroErrors()
    {
        var messages = _parser.Parse(SyntheticLogGenerator.NormalWaferCycle());
        var report = _correlator.Analyze("normal", messages);

        Assert.Equal(12, report.TotalMessages);
        Assert.Equal(0, report.T3TimeoutCount);
        Assert.Equal(0, report.AbortCount);
        Assert.Equal(0, report.AlarmCount);
        Assert.Equal(0, report.OrphanCount);
        Assert.Equal(4, report.Latency.SampleCount);
        Assert.True(report.Latency.MaxMs < 100);
    }

    [Fact]
    public void T3IncidentScenario_DetectsSlowReplyAlarmExplicitS9F9AndTimeout()
    {
        var messages = _parser.Parse(SyntheticLogGenerator.T3TimeoutAndAlarmIncident());
        var report = _correlator.Analyze("t3_incident", messages, new AnalysisOptions(T3TimeoutMs: 45_000, SlowReplyThresholdMs: 1_000));

        Assert.Equal(1, report.SlowReplyCount); // S2F41 -> S2F42 = 1450 ms
        Assert.Equal(1, report.AlarmCount);     // S5F1 VACUUM_SENSOR_TIMEOUT_LP1
        Assert.Equal(3, report.T3TimeoutCount); // S3F17 no-reply + explicit S9F9 + S7F19 late reply (47,300 ms > 45,000 ms)
        Assert.Contains(report.Findings, f => f.RuleCode == "ALARM_REPORT");
        Assert.Contains(report.Findings, f => f.RuleCode == "S9F9_TIMEOUT");
        Assert.Contains(report.Findings, f => f.RuleCode == "T3_NO_REPLY");
        Assert.Contains(report.Findings, f => f.RuleCode == "T3_TIMEOUT_EXCEEDED");
    }

    [Fact]
    public void AbortAndOrphanScenario_DetectsAbortOrphanAndNoReplyExpected()
    {
        var messages = _parser.Parse(SyntheticLogGenerator.AbortAndOrphanScenario());
        var report = _correlator.Analyze("abort", messages);

        Assert.Equal(1, report.AbortCount);
        Assert.Equal(1, report.OrphanCount);
        Assert.Contains(report.Transactions, t => t.Status == TransactionStatus.Aborted && t.Secondary!.SxFy == "S2F0");
        Assert.Contains(report.Transactions, t => t.Status == TransactionStatus.OrphanSecondary && t.Secondary!.SystemBytes == 0x999u);
        Assert.Contains(report.Transactions, t => t.Status == TransactionStatus.NoReplyExpected && t.Primary!.SxFy == "S6F11");
    }

    [Fact]
    public void SystemBytesMatching_EnforcesOppositeDirectionAndMatchingStream()
    {
        const string log = """
            2026-12-08 12:00:00.000 H->E S1F1 W SB=0x00000010
            2026-12-08 12:00:00.010 H->E S1F2 SB=0x00000010
            2026-12-08 12:00:00.020 E->H S2F2 SB=0x00000010
            2026-12-08 12:00:00.050 E->H S1F2 SB=0x00000010
            """;

        var report = _correlator.Analyze("direction", _parser.Parse(log));

        // Same-direction S1F2 and wrong-stream S2F2 must be orphans; real E->H S1F2 matches at 50 ms
        Assert.Equal(2, report.OrphanCount);
        var matched = Assert.Single(report.Transactions, t => t.Status == TransactionStatus.Ok);
        Assert.Equal(50.0, matched.ReplyLatencyMs!.Value, precision: 1);
    }
}
