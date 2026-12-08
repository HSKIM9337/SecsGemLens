using SecsGemLens.Core.Models;
using SecsGemLens.Core.Parsing;
using Xunit;

namespace SecsGemLens.Tests;

public sealed class SmlLogParserTests
{
    private readonly SmlLogParser _parser = new();

    [Fact]
    public void Parse_ExtractsMultilineSmlAndMetadata()
    {
        const string log = """
            2026-12-08 09:00:00.500 H->E S1F13 W SB=0x00000002
            <L[0]
            >
            2026-12-08 09:00:00.542 E->H S1F14 SB=0x00000002
            <L[2]
              <B[1] 0x00>
              <L[2]
                <A "MOCK-SIM">
                <A "1.0.0">
              >
            >
            """;

        var msgs = _parser.Parse(log);

        Assert.Equal(2, msgs.Count);
        Assert.Equal(MessageDirection.HostToEquipment, msgs[0].Direction);
        Assert.Equal(1, msgs[0].Stream);
        Assert.Equal(13, msgs[0].Function);
        Assert.True(msgs[0].WBit);
        Assert.Equal(2u, msgs[0].SystemBytes);
        Assert.Contains("<L[0]", msgs[0].SmlBody);

        Assert.Equal(MessageDirection.EquipmentToHost, msgs[1].Direction);
        Assert.Equal(14, msgs[1].Function);
        Assert.False(msgs[1].WBit);
        Assert.Contains("MOCK-SIM", msgs[1].SmlBody);
    }

    [Fact]
    public void Parse_SupportsHsmsControlAndSendRecvDecimalSystemBytes()
    {
        const string log = """
            2026/12/08 10:00:00.100 SEND Linktest.req SystemBytes=42
            2026/12/08 10:00:00.115 RECV Linktest.rsp SystemBytes=42
            2026/12/08 10:00:01.000 RECV S2F41[W] SB=100
            """;

        var msgs = _parser.Parse(log);

        Assert.Equal(3, msgs.Count);
        Assert.Equal(MessageKind.HsmsControl, msgs[0].Kind);
        Assert.Equal("Linktest.req", msgs[0].SxFy);
        Assert.Equal(42u, msgs[0].SystemBytes);
        Assert.Equal(MessageDirection.EquipmentToHost, msgs[0].Direction);

        Assert.Equal(MessageDirection.HostToEquipment, msgs[2].Direction);
        Assert.True(msgs[2].WBit);
        Assert.Equal(100u, msgs[2].SystemBytes);
    }

    [Fact]
    public void Parse_EmptyOrNoiseOnlyReturnsEmpty()
    {
        Assert.Empty(_parser.Parse(""));
        Assert.Empty(_parser.Parse("random non-secs text\nanother line"));
    }
}
