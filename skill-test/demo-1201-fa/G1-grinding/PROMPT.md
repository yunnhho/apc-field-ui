apc-field-ui 스킬로 APCSOFT 현장 PC 프로그램 화면을 만든다. 먼저 Skill 도구로 apc-field-ui 스킬을 불러 그 지침을 끝까지 따른다(Skill 도구가 없을 때만 Read로 `C:\Users\rladb\.claude\skills\apc-field-ui\SKILL.md`를 읽는다). 앱 exe를 실행했으면 끝나기 전에 닫는다.

- 작업 폴더: C:\00P_apc-field-ui\skill-test\demo-1201-fa\G1-grinding\project (Git Bash: /c/00P_apc-field-ui/skill-test/demo-1201-fa/G1-grinding/project)
- render PNG: C:\00P_apc-field-ui\skill-test\demo-1201-fa\G1-grinding\out\<형식이름>.png
- 고객사 default. 사용자에게 직접 질문할 수 없다 — 빠진 값은 아래 자료로 정하고 "정한 기준값"으로 보고한다.
- 저장소의 다른 파일과 `C:\00W_FA`는 고치지 않는다. git 명령 금지.

UI·UX 기준: 실제 현장에 설치할 화면이다.
- 이 화면 사용자가 3초 안에 알아야 할 것이 가장 크게, 가장 위에 보이게 한다.
- 작업자는 바코드 스캐너와 마우스를 쓴다. 주 동작은 스캔과 Primary 버튼 하나(찾기 쉬운 곳), 키보드 입력은 최소로.
- 막아야 하는 동작(NG·인터락·조건 미충족)은 화면이 막고, 막은 이유를 글로 보여 준다.

## 읽지 말 것 (이번 시연의 조건)
기존 연마기 화면을 보지 않고 요구사항 문서만으로 만들 수 있는지 보는 시연이다.
- `src/APC.UI.Demo/Templates/FailureAnalysisView.cs`, `references/FailureAnalysis.png` — 열지 않는다. 스킬 표에서 이 템플릿이 맞아 보여도 쓰지 않고, 다른 템플릿이나 "맞는 템플릿 없음 → 기존 Apc 컨트롤로 새 배치" 규칙을 따른다. 설정 dialog 여는 순서(`AdminPasswordDialog` → `SettingsDialog`)는 SKILL.md 글만 보고 따른다.
- `C:\00W_FA`의 소스 코드(`*.cs`, `Cls/`, `View/`, `ExternalSap/`, `*.csproj`), 화면 캡처(`images/`, `Resources/`), `Analysis/` — 열지 않는다.
- `skill-test/`의 다른 시연 폴더 — 열지 않는다.

## 화면 요청
아래 고객 자료를 끝까지 읽고 만든다. 프로젝트명 GrindingBarcode.
- `C:\00W_FA\연마공정 바코드 시스템 구축 정보_R2.xlsx` — 고객 요구사항 원본. 숨김 시트 포함 모든 시트. 셀은 `python -X utf8`과 openpyxl로 읽는다(그림은 못 봐도 된다, 못 본 것은 보고한다).
- `C:\00W_FA\구현계획.md` — 설계 문서·결정 기록(가장 자세함). `C:\00W_FA\CODEMAP.md` — 프로그램 개요. `C:\00W_FA\연마 RFC 함수.txt`, `C:\00W_FA\VirtualSap.txt`(샘플 LOT·목표시간), `C:\00W_FA\App.config`(설정 키와 주석).
- 화면 틀은 자료가 정한 만큼만 따르고(열 구성·상단 구성 등 "[확정]" 항목), 나머지 배치는 스킬 지침으로 정한다. 메인 화면과, 자료에 나온 dialog(LOT 입력, 설정 등)를 만든다.
- 실제 Modbus(CT·LP)·SAP 연결은 하지 않는다. 인터페이스 항목은 `IMainViewSource` 뒤의 데이터 모양으로 두고 샘플 데이터(VirtualSap.txt 값 활용)로 보여 준다(주소·RFC 함수명은 주석이나 상수로 남겨도 된다).
- 자료에 "결정 필요"·미정으로 남은 항목은 정해서 "정한 기준값"으로 보고하고, 화면에 영향이 큰 것은 질문으로 올린다.

진행 방식(2단계):
- 1단계: 화면을 끝까지 만들고(빌드·render 점검 포함) 아래 보고를 최종 메시지로 낸다. 보고 끝에 "### 메인 세션에 질문" 섹션을 두고, 스킬의 확인 질문 형식대로 정한 기준값·해석·배치·데이터 모양 질문을 적는다(최대 8개, 번호). 질문이 끝나면 멈춘다. 백그라운드 작업을 띄우지 않는다.
- 2단계: 메인 세션이 질문 번호별 답을 보내면, 그 답대로 수정하고 다시 빌드·render 점검 후 "바뀐 것(질문 번호별)·PNG 경로·render 점검 건수·빌드 경고/오류 수"를 보고한다. 답에 없는 것은 바꾸지 않는다.

1단계 보고: 1) 만든 화면·dialog와 PNG 경로 2) 마지막 render 점검 건수, 빌드 경고·오류 수 3) UX 결정 3~5줄 4) 정한 기준값 5) 자료에서 읽은 핵심 요구(화면에 반영한 것 / 반영 못 한 것과 이유) 6) 스킬 지침에서 막히거나 모호했던 점(사용한 템플릿, 템플릿·컨트롤로 표현하기 어려워 직접 만든 부분과 그 방법). 읽은 파일 목록도 적는다.
