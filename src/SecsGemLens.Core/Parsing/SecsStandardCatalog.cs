namespace SecsGemLens.Core.Parsing;

/// <summary>
/// Public SEMI E5 (SECS-II) / E30 (GEM) standard message name catalog.
/// </summary>
public static class SecsStandardCatalog
{
    private static readonly Dictionary<(int Stream, int Function), string> StandardNames = new()
    {
        // Stream 1: Equipment Status
        [(1, 1)] = "Are You There Request",
        [(1, 2)] = "On Line Data",
        [(1, 3)] = "Selected Equipment Status Request",
        [(1, 4)] = "Selected Equipment Status Data",
        [(1, 11)] = "Status Variable Namelist Request",
        [(1, 12)] = "Status Variable Namelist Reply",
        [(1, 13)] = "Establish Communications Request",
        [(1, 14)] = "Establish Communications Acknowledge",
        [(1, 15)] = "Request OFF-LINE",
        [(1, 16)] = "OFF-LINE Acknowledge",
        [(1, 17)] = "Request ON-LINE",
        [(1, 18)] = "ON-LINE Acknowledge",

        // Stream 2: Equipment Control and Diagnostics
        [(2, 13)] = "Equipment Constant Request",
        [(2, 14)] = "Equipment Constant Data",
        [(2, 15)] = "New Equipment Constant Send",
        [(2, 16)] = "New Equipment Constant Acknowledge",
        [(2, 17)] = "Date and Time Request",
        [(2, 18)] = "Date and Time Data",
        [(2, 31)] = "Date and Time Set Request",
        [(2, 32)] = "Date and Time Set Acknowledge",
        [(2, 33)] = "Define Report",
        [(2, 34)] = "Define Report Acknowledge",
        [(2, 35)] = "Link Event Report",
        [(2, 36)] = "Link Event Report Acknowledge",
        [(2, 37)] = "Enable/Disable Event Report",
        [(2, 38)] = "Enable/Disable Event Report Acknowledge",
        [(2, 41)] = "Host Command Send",
        [(2, 42)] = "Host Command Acknowledge",
        [(2, 49)] = "Enhanced Remote Command",
        [(2, 50)] = "Enhanced Remote Command Acknowledge",

        // Stream 3: Materials Status (Carrier / LoadPort)
        [(3, 17)] = "Carrier Action Request",
        [(3, 18)] = "Carrier Action Acknowledge",
        [(3, 25)] = "Port Action Request",
        [(3, 26)] = "Port Action Acknowledge",

        // Stream 5: Exception Handling (Alarms)
        [(5, 1)] = "Alarm Report Send",
        [(5, 2)] = "Alarm Report Acknowledge",
        [(5, 3)] = "Enable/Disable Alarm Send",
        [(5, 4)] = "Enable/Disable Alarm Acknowledge",
        [(5, 5)] = "List Alarms Request",
        [(5, 6)] = "List Alarms Data",

        // Stream 6: Data Collection (Events / Traces)
        [(6, 1)] = "Trace Data Send",
        [(6, 2)] = "Trace Data Acknowledge",
        [(6, 11)] = "Event Report Send",
        [(6, 12)] = "Event Report Acknowledge",

        // Stream 7: Process Program Management (Recipes)
        [(7, 1)] = "Process Program Load Inquire",
        [(7, 2)] = "Process Program Load Grant",
        [(7, 3)] = "Process Program Send",
        [(7, 4)] = "Process Program Acknowledge",
        [(7, 5)] = "Process Program Request",
        [(7, 6)] = "Process Program Data",
        [(7, 19)] = "Current EPPD Request",
        [(7, 20)] = "Current EPPD Data",

        // Stream 9: System Errors
        [(9, 1)] = "Unrecognized Device ID",
        [(9, 3)] = "Unrecognized Stream Type",
        [(9, 5)] = "Unrecognized Function Type",
        [(9, 7)] = "Illegal Data",
        [(9, 9)] = "Transaction Timer Timeout",
        [(9, 11)] = "Data Too Long",
        [(9, 13)] = "Conversation Timeout",

        // Stream 10: Terminal Services
        [(10, 1)] = "Terminal Request",
        [(10, 2)] = "Terminal Request Acknowledge",
        [(10, 3)] = "Terminal Display, Single",
        [(10, 4)] = "Terminal Display, Single Acknowledge",

        // Stream 14 / 16: Object Services & Process Job
        [(14, 1)] = "GetAttr Request",
        [(14, 2)] = "GetAttr Data",
        [(16, 11)] = "PRJobCreateEnh",
        [(16, 12)] = "PRJobCreateEnh Acknowledge"
    };

    public static string Resolve(int stream, int function)
    {
        if (function == 0 && stream > 0)
            return $"Abort Transaction (S{stream}F0)";

        return StandardNames.TryGetValue((stream, function), out var name)
            ? name
            : $"SECS-II S{stream}F{function}";
    }

    public static string ResolveControl(string controlTag) => controlTag.ToLowerInvariant() switch
    {
        "select.req" => "HSMS Select Request",
        "select.rsp" => "HSMS Select Response",
        "deselect.req" => "HSMS Deselect Request",
        "deselect.rsp" => "HSMS Deselect Response",
        "linktest.req" => "HSMS Linktest Request",
        "linktest.rsp" => "HSMS Linktest Response",
        "reject.req" => "HSMS Reject Request",
        "separate.req" => "HSMS Separate Request",
        _ => $"HSMS Control ({controlTag})"
    };
}
