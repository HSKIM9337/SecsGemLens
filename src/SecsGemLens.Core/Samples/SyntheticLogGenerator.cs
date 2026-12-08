namespace SecsGemLens.Core.Samples;

/// <summary>
/// 100% synthetic SEMI E5/E30/E37 compliant mock log scenarios for offline demonstration and testing.
/// Contains zero proprietary or real production data.
/// </summary>
public static class SyntheticLogGenerator
{
    public static IReadOnlyList<(string Key, string Title, string Content)> AllScenarios { get; } =
    [
        ("normal", "01. Normal Wafer Transfer Cycle (Healthy)", NormalWaferCycle()),
        ("t3_incident", "02. T3 Timeout + Slow Reply + S5F1 Alarm Incident", T3TimeoutAndAlarmIncident()),
        ("abort_storm", "03. Host Command Abort (S2F0) + Orphan Secondary", AbortAndOrphanScenario())
    ];

    public static string NormalWaferCycle() => """
2026-12-08 09:00:00.100 H->E Select.req SB=0x00000001
2026-12-08 09:00:00.118 E->H Select.rsp SB=0x00000001
2026-12-08 09:00:00.500 H->E S1F13 W SB=0x00000002
<L[0]
>
2026-12-08 09:00:00.542 E->H S1F14 SB=0x00000002
<L[2]
  <B[1] 0x00>
  <L[2]
    <A "MOCK-EFEM-SIM">
    <A "1.0.0">
  >
>
2026-12-08 09:00:01.000 H->E S1F17 W SB=0x00000003
2026-12-08 09:00:01.031 E->H S1F18 SB=0x00000003
<B[1] 0x00>
2026-12-08 09:00:02.100 E->H S6F11 W SB=0x00000010
<L[3]
  <U4 101>
  <U4 3001>
  <L[1]
    <L[2]
      <U4 10>
      <L[1]
        <A "CARRIER_ARRIVED_LP1">
      >
    >
  >
>
2026-12-08 09:00:02.154 H->E S6F12 SB=0x00000010
<B[1] 0x00>
2026-12-08 09:00:03.200 H->E S2F41 W SB=0x00000011
<L[2]
  <A "START_TRANSFER">
  <L[1]
    <L[2]
      <A "LOT_ID">
      <A "DEMO-LOT-001">
    >
  >
>
2026-12-08 09:00:03.285 E->H S2F42 SB=0x00000011
<L[2]
  <B[1] 0x00>
  <L[0]>
>
2026-12-08 09:00:08.000 H->E Linktest.req SB=0x00000012
2026-12-08 09:00:08.012 E->H Linktest.rsp SB=0x00000012
""";

    public static string T3TimeoutAndAlarmIncident() => """
2026-12-08 10:15:00.000 H->E S1F1 W SB=0x00000101
2026-12-08 10:15:00.025 E->H S1F2 SB=0x00000101
<L[2]
  <A "MOCK-EFEM-SIM">
  <A "1.0.0">
>
2026-12-08 10:15:01.000 H->E S2F41 W SB=0x00000102
<L[2]
  <A "CLAMP_AND_DOCK">
  <L[1]
    <L[2]
      <A "PORT">
      <U1 1>
    >
  >
>
2026-12-08 10:15:02.450 E->H S2F42 SB=0x00000102
<L[2]
  <B[1] 0x00>
  <L[0]>
>
2026-12-08 10:15:05.100 E->H S5F1 W SB=0x00000103
<L[3]
  <B[1] 0x80>
  <U4 5042>
  <A "VACUUM_SENSOR_TIMEOUT_LP1">
>
2026-12-08 10:15:05.145 H->E S5F2 SB=0x00000103
<B[1] 0x00>
2026-12-08 10:15:10.000 H->E S3F17 W SB=0x00000104
<L[5]
  <U4 1>
  <A "ProceedWithCarrier">
  <A "CARRIER-DEMO-99">
  <U1 1>
  <L[0]>
>
2026-12-08 10:15:55.010 E->H S9F9 SB=0x00000105
<B[10] 0x00 0x00 0x83 0x11 0x00 0x00 0x00 0x00 0x01 0x04>
2026-12-08 10:15:58.200 H->E S7F19 W SB=0x00000106
2026-12-08 10:16:45.500 E->H S7F20 SB=0x00000106
<L[2]
  <A "RECIPE_DEMO_A">
  <A "RECIPE_DEMO_B">
>
""";

    public static string AbortAndOrphanScenario() => """
2026-12-08 11:00:00.000 H->E S2F41 W SB=0x00000201
<L[2]
  <A "UNKNOWN_CMD">
  <L[0]>
>
2026-12-08 11:00:00.064 E->H S2F0 SB=0x00000201
2026-12-08 11:00:01.000 E->H S6F12 SB=0x00000999
<B[1] 0x00>
2026-12-08 11:00:02.000 E->H S6F11 SB=0x00000202
<L[3]
  <U4 202>
  <U4 4010>
  <L[0]>
>
""";
}
