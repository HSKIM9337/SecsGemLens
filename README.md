# SecsGemLens — SEMI E5/E30/E37 SECS/GEM Protocol Log Diagnostic Viewer

> **반도체 장비–호스트 간 SECS/GEM SML/HSMS 통신 로그에서 `SystemBytes` 기반 트랜잭션 상관 분석, T3 타임아웃·`SxF0` Abort·`S5F1` 알람 탐지, 응답 지연(P50/P95/Max) 진단을 오프라인으로 수행하는 순수 .NET 8 WPF 진단 도구**
>
> *100% 공개 SEMI 표준(E5 / E30 / E37) 및 합성(Synthetic) 시나리오 기반으로 제작되었으며, 특정 벤더 SDK·사내 코드·생산 로그를 일체 포함하지 않습니다.*

![SecsGemLens Diagnostic Viewer Preview](./docs/assets/preview.png)

---

## 1. 문제 배경 (Why)

반도체 장비(EFEM, 공정 장비)와 호스트(MES/EAP) 간 SECS/GEM 통신 장애를 분석할 때, 현장 엔지니어는 수만 줄의 텍스트 SML 로그를 열람하며 아래 작업을 반복합니다.
- 특정 Primary(`SxFy W`)와 동일 `SystemBytes`를 가진 Secondary(`SxF(y+1)` 또는 `SxF0`)를 수동으로 매칭
- 응답 지연 구간과 **T3 타임아웃(`S9F9` 또는 무응답/지연 초과)** 지점 추적
- `S5F1` 알람 보고 직전·직후에 어떤 호스트 명령(`S2F41`)이나 캐리어 액션(`S3F17`)이 꼬였는지 타임라인 파악

**SecsGemLens**는 상용 드라이버나 외부 런타임 없이, 보안 폐쇄망 Windows PC에서도 SML 로그를 드래그 앤 드롭해 **트랜잭션 단위 진단과 리포트 내보내기**를 즉시 수행할 수 있도록 설계했습니다.

---

## 2. 아키텍처 & 핵심 설계 (Architecture)

```mermaid
flowchart LR
    Log["SML / HSMS Text Log\n(File Drop · Open · Built-in Synthetic Samples)"]
    Parser["SmlLogParser\nGeneratedRegex · Multiline SML\nHSMS Control · Standard Catalog"]
    Corr["TransactionCorrelator\nO(N) SystemBytes + Opposite-Direction Matching\nT3 Timeout · SxF0 Abort · S5F1 Alarm · P95 Latency"]
    Export["DiagnosticExporter\nCSV / JSON Report"]
    UI["SecsGemLens.App (.NET 8 WPF · MVVM)\nKPI Cards · Filter · SML Side-by-Side · Findings"]

    Log --> Parser --> Corr --> UI
    Corr --> Export
```

### 주요 기술 결정
1. **UI 무의존 도메인 코어 분리 (`SecsGemLens.Core` vs `SecsGemLens.App`):** 파싱·상관 분석·통계·익스포트 로직을 순수 `.NET 8` 라이브러리(`SecsGemLens.Core`)로 분리해 WPF 없이도 CI/xUnit에서 밀리초 단위로 검증하고, 추후 CLI나 웹 API로 그대로 재사용할 수 있게 설계했습니다.
2. **외부 NuGet 의존성 0개 (배포본 기준):** `SecsGemLens.Core`와 `SecsGemLens.App` 모두 서드파티 패키지 없이 순수 `.NET 8` SDK(`[GeneratedRegex]`, `System.Text.Json`, WPF MVVM)만으로 구현해 폐쇄망 배포 및 보안 검토에 최적화했습니다.
3. **엄격한 SEMI 트랜잭션 매칭 규칙:** 단순 `SystemBytes` 일치뿐 아니라 **반대 방향(`H->E` ↔ `E->H`), 동일 Stream, `Function == F+1` 또는 Abort(`F == 0`)** 조건을 모두 검증해 오매칭을 방지하고, 매칭되지 않은 Secondary는 `OrphanSecondary`로 분리 탐지합니다.
4. **1클릭 합성(Synthetic) 시나리오 내장:** 실장비 로그 파일이 없는 검토자도 앱 실행 직후 **정상 웨이퍼 사이클 / T3 타임아웃·지연·알람 장애 / Abort & Orphan** 3종 모의 시나리오로 즉시 기능을 확인할 수 있습니다.

---

## 3. 프로젝트 구조

```text
SecsGemLens/
├── docs/
│   └── URS.md                            # 요구사항 및 제외 범위 명세 (Spec-Driven)
├── src/
│   ├── SecsGemLens.Core/                 # 순수 .NET 8 도메인 엔진 (NuGet 0개)
│   │   ├── Models/                       # SecsMessage, SecsTransaction, AnalysisReport, DiagnosticFinding
│   │   ├── Parsing/                      # SmlLogParser ([GeneratedRegex]), SecsStandardCatalog
│   │   ├── Analysis/                     # TransactionCorrelator, AnalysisOptions, DiagnosticExporter
│   │   └── Samples/                      # SyntheticLogGenerator (공개 표준 모의 시나리오 3종)
│   └── SecsGemLens.App/                  # .NET 8 WPF 진단 UI (MVVM, 다크 인더스트리얼 테마)
│       ├── ViewModels/MainViewModel.cs
│       └── MainWindow.xaml(.cs)
├── samples/
│   ├── 01_normal_wafer_cycle.log         # 합성 샘플 로그 1 (정상)
│   └── 02_t3_timeout_and_alarm.log       # 합성 샘플 로그 2 (T3/지연/알람 장애)
├── tests/
│   └── SecsGemLens.Tests/                # xUnit 단위 테스트 스위트
└── SecsGemLens.sln
```

---

## 4. 지원 진단 규칙

| Rule Code | Severity | 설명 |
| :--- | :--- | :--- |
| `S9F9_TIMEOUT` | Error | 장비로부터 명시적 `S9F9` (Transaction Timer Timeout) 수신 |
| `T3_NO_REPLY` | Error | W-Bit가 설정된 Primary에 대해 로그 종료까지 Secondary 미수신 |
| `T3_TIMEOUT_EXCEEDED` | Error | Secondary 응답 지연이 설정된 `T3TimeoutMs`(기본 45,000ms) 초과 |
| `TX_ABORTED` | Error | `SxF0` 트랜잭션 중단 프레임 수신 |
| `ALARM_REPORT` | Warning | `S5F1` 장비 알람 보고 감지 및 본문 요약 추출 |
| `SLOW_REPLY` | Warning | 응답 지연이 임계값(`SlowReplyThresholdMs`, 기본 1,000ms) 이상 |
| `ORPHAN_SECONDARY` | Warning | 열린 Primary 트랜잭션 없이 수신된 단독 Secondary |

---

## 5. 빌드, 테스트 및 실행 (Quick Start)

### 요구 사항
- Windows 10 / 11, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### 빌드 & 단위 테스트
```powershell
dotnet build SecsGemLens.sln -c Release
dotnet test SecsGemLens.sln -c Release
```

### WPF 진단 뷰어 실행
```powershell
dotnet run --project src\SecsGemLens.App\SecsGemLens.App.csproj -c Release
```
실행 시 기본으로 **T3 타임아웃·지연·알람 합성 시나리오**가 자동 로드되며, `samples\` 폴더의 `.log` 파일을 창에 드래그 앤 드롭하거나 상단 버튼으로 시나리오 전환 및 CSV/JSON 내보내기를 테스트할 수 있습니다.
