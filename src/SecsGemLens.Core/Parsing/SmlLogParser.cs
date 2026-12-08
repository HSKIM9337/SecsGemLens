using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SecsGemLens.Core.Models;

namespace SecsGemLens.Core.Parsing;

/// <summary>
/// Parses standard SEMI E5/E37 text SML/HSMS communication logs into structured SecsMessage records.
/// Supports flexible timestamp formats, H->E/E->H or SEND/RECV markers, SxFy [W], SystemBytes(SB),
/// HSMS control frames, and multiline SML bodies.
/// </summary>
public sealed partial class SmlLogParser
{
    private static readonly string[] TimestampFormats =
    [
        "yyyy-MM-dd HH:mm:ss.fff",
        "yyyy-MM-dd HH:mm:ss,fff",
        "yyyy-MM-ddTHH:mm:ss.fff",
        "yyyy/MM/dd HH:mm:ss.fff",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy/MM/dd HH:mm:ss",
        "HH:mm:ss.fff",
        "HH:mm:ss"
    ];

    [GeneratedRegex(
        @"^(?<ts>(?:\d{4}[-/]\d{2}[-/]\d{2}[ T])?\d{2}:\d{2}:\d{2}(?:[.,]\d{1,3})?)\s+.*?(?<dir>H->E|E->H|H2E|E2H|SEND|RECV|TX|RX)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex HeaderPrefixRegex();

    [GeneratedRegex(@"\bS(?<stream>\d{1,3})F(?<func>\d{1,3})(?<w>\s+W\b|\s*\[W\])?", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SxFyRegex();

    [GeneratedRegex(@"\b(?<ctrl>(?:Select|Deselect|Linktest|Reject|Separate)\.(?:req|rsp))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex HsmsControlRegex();

    [GeneratedRegex(@"\b(?:SB|SystemBytes|SysBytes)\s*[=:]\s*(?:0x(?<hex>[0-9A-Fa-f]+)|(?<dec>\d+))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SystemBytesRegex();

    public IReadOnlyList<SecsMessage> Parse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return [];

        var lines = content.Replace("\r\n", "\n").Split('\n');
        var messages = new List<SecsMessage>();

        PendingHeader? current = null;
        var bodyBuilder = new StringBuilder();

        for (int i = 0; i < lines.Length; i++)
        {
            var rawLine = lines[i];
            var lineNum = i + 1;

            if (TryParseHeader(rawLine, lineNum, out var header))
            {
                if (current is not null)
                {
                    messages.Add(FinalizeMessage(current, bodyBuilder.ToString()));
                    bodyBuilder.Clear();
                }
                current = header;
                continue;
            }

            if (current is not null)
            {
                var trimmed = rawLine.TrimEnd();
                if (trimmed.Length == 0 && bodyBuilder.Length == 0)
                    continue;

                if (bodyBuilder.Length > 0)
                    bodyBuilder.AppendLine();
                bodyBuilder.Append(trimmed);
            }
        }

        if (current is not null)
        {
            messages.Add(FinalizeMessage(current, bodyBuilder.ToString()));
        }

        return messages;
    }

    private static bool TryParseHeader(string line, int lineNumber, out PendingHeader? header)
    {
        header = null;
        var prefix = HeaderPrefixRegex().Match(line);
        if (!prefix.Success)
            return false;

        var tsText = prefix.Groups["ts"].Value;
        if (!TryParseTimestamp(tsText, out var timestamp))
            return false;

        var direction = ParseDirection(prefix.Groups["dir"].Value);
        var sb = ParseSystemBytes(line);

        var sxfy = SxFyRegex().Match(line);
        if (sxfy.Success)
        {
            var stream = int.Parse(sxfy.Groups["stream"].Value, CultureInfo.InvariantCulture);
            var func = int.Parse(sxfy.Groups["func"].Value, CultureInfo.InvariantCulture);
            var wBit = sxfy.Groups["w"].Success;
            header = new PendingHeader(
                lineNumber,
                timestamp,
                direction,
                MessageKind.SecsData,
                stream,
                func,
                wBit,
                sb,
                $"S{stream}F{func}",
                SecsStandardCatalog.Resolve(stream, func),
                line.Trim());
            return true;
        }

        var ctrl = HsmsControlRegex().Match(line);
        if (ctrl.Success)
        {
            var tag = ctrl.Groups["ctrl"].Value;
            header = new PendingHeader(
                lineNumber,
                timestamp,
                direction,
                MessageKind.HsmsControl,
                0,
                0,
                false,
                sb,
                tag,
                SecsStandardCatalog.ResolveControl(tag),
                line.Trim());
            return true;
        }

        return false;
    }

    private static SecsMessage FinalizeMessage(PendingHeader header, string body)
    {
        return new SecsMessage(
            header.LineNumber,
            header.Timestamp,
            header.Direction,
            header.Kind,
            header.Stream,
            header.Function,
            header.WBit,
            header.SystemBytes,
            header.HeaderTag,
            header.KnownName,
            body.Trim(),
            header.RawHeaderLine);
    }

    private static bool TryParseTimestamp(string text, out DateTime timestamp)
    {
        if (DateTime.TryParseExact(text, TimestampFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp))
            return true;

        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp);
    }

    private static MessageDirection ParseDirection(string token) => token.ToUpperInvariant() switch
    {
        "H->E" or "H2E" or "RECV" or "RX" => MessageDirection.HostToEquipment,
        "E->H" or "E2H" or "SEND" or "TX" => MessageDirection.EquipmentToHost,
        _ => MessageDirection.Unknown
    };

    private static uint? ParseSystemBytes(string line)
    {
        var match = SystemBytesRegex().Match(line);
        if (!match.Success)
            return null;

        if (match.Groups["hex"].Success &&
            uint.TryParse(match.Groups["hex"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hexVal))
            return hexVal;

        if (match.Groups["dec"].Success &&
            uint.TryParse(match.Groups["dec"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var decVal))
            return decVal;

        return null;
    }

    private sealed record PendingHeader(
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
        string RawHeaderLine);
}
