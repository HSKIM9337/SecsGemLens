namespace SecsGemLens.Core.Models;

public enum MessageDirection
{
    HostToEquipment,
    EquipmentToHost,
    Unknown
}

public enum MessageKind
{
    SecsData,
    HsmsControl
}

public sealed record SecsMessage(
    int LineNumber,
    DateTime Timestamp,
    MessageDirection Direction,
    MessageKind Kind,
    int Stream,
    int Function,
    bool WBit,
    uint? SystemBytes,
    string HeaderTag,
    string KnownName,
    string SmlBody,
    string RawHeaderLine)
{
    public string SxFy => Kind == MessageKind.HsmsControl ? HeaderTag : $"S{Stream}F{Function}";
    public string DirectionLabel => Direction switch
    {
        MessageDirection.HostToEquipment => "H -> E",
        MessageDirection.EquipmentToHost => "E -> H",
        _ => "N/A"
    };
    public string SystemBytesHex => SystemBytes.HasValue ? $"0x{SystemBytes.Value:X8}" : "-";
    public bool IsPrimary => Kind == MessageKind.SecsData && Function % 2 == 1;
    public bool IsSecondary => Kind == MessageKind.SecsData && Function % 2 == 0;
    public bool IsAbort => Kind == MessageKind.SecsData && Function == 0;
}
