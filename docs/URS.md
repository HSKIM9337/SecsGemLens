# URS: SecsGemLens — SEMI E5/E37 SECS/GEM 프로토콜 로그 분석 및 트랜잭션 진단 도구

> **문서 버전:** v1.0  
> **표준 기반:** SEMI E5 (SECS-II), SEMI E30 (GEM), SEMI E37 (HSMS-SS) 공개 표준 명세 기반  
> **보안 원칙:** 특정 벤더 SDK·사내 코드·실제 생산 팹(Fab) 로그를 일체 포함하지 않는 100% 공개 표준 및 합성(Synthetic) 시나리오 기반 포트폴리오 프로젝트

---

## 1. 문제 정의 (Why)
반도체 장비(EFEM, 공정 장비 등)와 호스트(MES/EAP) 간 SECS/GEM 통신 장애를 분석할 때, 수만 줄의 텍스트 SML 로그에서 특정 `SystemBytes`의 Primary–Secondary 쌍을 눈으로 찾아 응답 지연(Latency), T3 타임아웃, `SxF0` Abort, `S5F1` 알람 연쇄 패턴을 추적하는 데 많은 시간이 소요됩니다.

**SecsGemLens**는 외부 패키지나 상용 드라이버 없이도 오프라인 Windows PC에서 표준 SML/HSMS 로그를 즉시 파싱하고, 트랜잭션 단위 상관 분석과 장애 진단을 수행하는 경량 .NET 8 WPF 진단 도구입니다.

---

## 2. 핵심 요구사항 (Scope)

### 기능 요구사항
1. **표준 SML/HSMS 로그 파싱 (`SecsGemLens.Core`)**
   - 타임스탬프, 방향(`H->E`/`E->H` 또는 `SEND`/`RECV`), `SxFy`, `W-Bit`, `SystemBytes(SB)`, HSMS 제어 메시지(`Select.req/rsp`, `Linktest.req/rsp`, `Separate.req`), 멀티라인 SML 본문을 파싱한다.
2. **`SystemBytes` 기반 트랜잭션 상관 분석 (`TransactionCorrelator`)**
   - Primary(홀수 Function, W-Bit 설정)와 Secondary(짝수 Function `F+1` 또는 Abort `F=0`)를 동일 `SystemBytes` 및 반대 방향 기준으로 매칭하고 응답 지연 시간(`ms`)을 계산한다.
   - `W-Bit` 없는 Primary는 `NoReplyExpected`로 분류하고, 매칭되지 않은 Secondary는 `OrphanSecondary`로 분류한다.
3. **자동 이상 탐지 (Diagnostic Rules)**
   - **T3 타임아웃 (`T3_TIMEOUT`):** 응답 대기 시간이 설정된 `T3TimeoutMs`(기본 45,000ms)를 초과하거나 로그 종료 시점까지 Secondary가 수신되지 않은 경우, 또는 `S9F9` 수신 시 탐지
   - **트랜잭션 중단 (`TX_ABORTED`):** `SxF0` 수신 탐지
   - **응답 지연 (`SLOW_REPLY`):** 응답 지연이 임계값(기본 1,000ms) 이상인 트랜잭션 탐지
   - **장비 알람 (`ALARM_REPORT`):** `S5F1` 알람 보고 집계 및 하이라이트
4. **진단 통계 & 리포트 내보내기**
   - 전체 메시지 수, 트랜잭션 수, T3 타임아웃/Abort/Alarm 건수, 응답 지연 P50/P95/Max 산출
   - 필터링된 트랜잭션과 진단 결과를 **CSV / JSON**으로 내보내기
5. **WPF 진단 UI & 내장 합성 시나리오 (`SecsGemLens.App`)**
   - 로그 파일 열기 / 드래그 앤 드롭 지원
   - 별도 실장비 로그 없이 1클릭으로 체험 가능한 **합성(Synthetic) 시나리오 3종** 내장 (정상 웨이퍼 처리 사이클 / T3 타임아웃·지연 장애 / 알람 폭주 & Abort)
   - KPI 요약 바, 상태/방향/검색어 필터, Primary ↔ Secondary SML 나란히 비교 뷰어 제공

### 비기능 및 제외 범위 (Out of Scope)
- **Out of Scope:** 실제 TCP/IP HSMS 소켓 통신 드라이버 기능, 상용 SECS 라이브러리(XCom/XGem 등) 연동, 바이너리 HSMS 패킷 캡처(pcap) 파싱 (v1은 텍스트 SML 로그 분석에 집중)
- **의존성 원칙:** 앱 배포 프로젝트(`SecsGemLens.Core`, `SecsGemLens.App`)는 외부 NuGet 패키지 0개(순수 .NET 8 SDK)로 유지하며, xUnit 의존성은 테스트 프로젝트에만 격리한다.
