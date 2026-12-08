namespace SecsGemLens.Core.Models;

public enum TransactionStatus
{
    Ok,
    SlowReply,
    NoReplyExpected,
    T3Timeout,
    Aborted,
    OrphanSecondary,
    HsmsControl
}

public sealed record SecsTransaction(
    int SequenceId,
    SecsMessage? Primary,
    SecsMessage? Secondary,
    TransactionStatus Status,
    double? ReplyLatencyMs,
    string Summary)
{
    public DateTime Timestamp => (Primary ?? Secondary)!.Timestamp;
    public string DirectionLabel => (Primary ?? Secondary)!.DirectionLabel;
    public string SxFyPair
    {
        get
        {
            if (Primary is not null && Secondary is not null)
                return $"{Primary.SxFy} / {Secondary.SxFy}";
            if (Primary is not null)
                return Primary.WBit ? $"{Primary.SxFy} W" : Primary.SxFy;
            return Secondary?.SxFy ?? "-";
        }
    }

    public string KnownName => (Primary ?? Secondary)?.KnownName ?? string.Empty;
    public string SystemBytesHex => (Primary ?? Secondary)?.SystemBytesHex ?? "-";
    public string LatencyText => ReplyLatencyMs.HasValue ? $"{ReplyLatencyMs.Value:F1} ms" : "-";
    public bool IsAlarm => Primary is { Kind: MessageKind.SecsData, Stream: 5, Function: 1 };
    public bool IsAnomaly => Status is TransactionStatus.T3Timeout or TransactionStatus.Aborted or TransactionStatus.OrphanSecondary or TransactionStatus.SlowReply || IsAlarm;
}
