apc-field-ui 스킬로 APCSOFT 현장 PC 프로그램 화면을 만든다. 먼저 Skill 도구로 apc-field-ui 스킬을 불러 그 지침을 끝까지 따른다(Skill 도구가 없을 때만 Read로 `C:\Users\rladb\.claude\skills\apc-field-ui\SKILL.md`를 읽는다). 앱 exe를 실행했으면 끝나기 전에 닫는다.

- 작업 폴더: C:\00P_apc-field-ui\skill-test\demo-1204-askfirst\R1-caliper\project (Git Bash: /c/00P_apc-field-ui/skill-test/demo-1204-askfirst/R1-caliper/project)
- render PNG: C:\00P_apc-field-ui\skill-test\demo-1204-askfirst\R1-caliper\out\<형식이름>.png
- 고객사 default. 사용자에게 직접 질문할 수 없다 — 빠진 값은 아래 정보로 정하고 "정한 기준값"으로 보고한다.
- 저장소의 다른 파일은 고치지 않는다. git 명령 금지.

UI·UX 기준: 실제 현장에 설치할 화면이다.
- 이 화면 사용자가 3초 안에 알아야 할 것이 가장 크게, 가장 위에 보이게 한다.
- 작업자는 바코드 스캐너와 마우스를 쓴다. 주 동작은 스캔과 Primary 버튼 하나(판정판 바로 아래 찾기 쉬운 곳), 키보드 입력은 최소로.
- 막아야 하는 동작(NG·인터락·조건 미충족)은 화면이 막고, 막은 이유를 글로 보여 준다.

진행 방식(2단계, 먼저 묻기):
- 1단계: 스킬 지침과 요구사항서를 끝까지 읽되, 코드·프로젝트는 아직 만들지 않는다. 만들기 전에 정해야 할 것을 "### 메인 세션에 질문" 섹션 하나로 최종 메시지에 낸다. 스킬의 확인 질문 형식(정한 기준값·해석·배치·데이터 모양, 최대 8개, 번호)을 따르되 문장은 "A로 하려 합니다. B로 할까요?"로 쓴다. 질문이 끝나면 멈춘다.
- 2단계: 메인 세션이 질문 번호별 답을 보내면, 그 답대로 화면을 끝까지 만들고(빌드·render 점검 포함) 아래 보고를 낸다. 2단계에서는 질문하지 않는다.

보고(2단계): 1) 만든 화면·dialog와 PNG 경로 2) 마지막 render 점검 건수, 빌드 경고·오류 수 3) UX 결정 3~5줄 4) 정한 기준값 5) 스킬 지침에서 막히거나 모호했던 점(사용한 템플릿, 템플릿·컨트롤로 표현하기 어려워 직접 만든 부분과 그 방법).

## 화면 요청
고객 요구사항서 `C:\00P_apc-field-ui\skill-test\demo-1204-askfirst\R1-caliper\REQUIREMENTS.md`(Git Bash: /c/00P_apc-field-ui/skill-test/demo-1204-askfirst/R1-caliper/REQUIREMENTS.md)를 끝까지 읽고 만든다. 프로젝트명 CaliperMES.
- 화면 틀은 요구사항서의 "화면 구성" 절이 정한 만큼만 따르고, 나머지 배치는 스킬 지침으로 정한다. 요구사항서에 나온 화면 전부와 dialog를 만든다.
- 실제 PLC·MES(REST API) 연결은 하지 않는다. 인터페이스 항목은 `IMainViewSource` 뒤의 데이터 모양으로 두고 샘플 데이터로 보여 준다(주소·함수명은 주석이나 상수로 남겨도 된다).
- 요구사항서에 "확인 필요"로 남은 항목은 정해서 "정한 기준값"으로 보고하고, 화면에 영향이 큰 것은 질문으로 올린다.
