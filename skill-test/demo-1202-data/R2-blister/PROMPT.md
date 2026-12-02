apc-field-ui 스킬로 APCSOFT 현장 PC 프로그램 화면을 만든다. 먼저 Skill 도구로 apc-field-ui 스킬을 불러 그 지침을 끝까지 따른다(Skill 도구가 없을 때만 Read로 `C:\Users\rladb\.claude\skills\apc-field-ui\SKILL.md`를 읽는다). 앱 exe를 실행했으면 끝나기 전에 닫는다.

- 작업 폴더: C:\00P_apc-field-ui\skill-test\demo-1202-data\R2-blister\project (Git Bash: /c/00P_apc-field-ui/skill-test/demo-1202-data/R2-blister/project)
- render PNG: C:\00P_apc-field-ui\skill-test\demo-1202-data\R2-blister\out\<형식이름>.png
- 고객사 default. 사용자에게 직접 질문할 수 없다 — 빠진 값은 아래 정보로 정하고 "정한 기준값"으로 보고한다.
- 샘플 데이터 상태: 정상 운전 한 장면으로 끝내지 않는다. 메인 화면을 다음 세 상태로도 render해 남긴다 — ① 근무 시작 직후(목록·이력 0건, 값 아직 미수신) ② 넘침(40자 넘는 제품명, 999,999 같은 큰 수, 행이 화면보다 많음) ③ 통신 끊김(PLC·SAP 응답 없음). PNG 이름은 `MainForm_Empty.png`, `MainForm_Overflow.png`, `MainForm_Offline.png`.
- 저장소의 다른 파일은 고치지 않는다. git 명령 금지.

UI·UX 기준: 실제 현장에 설치할 화면이다.
- 이 화면 사용자가 3초 안에 알아야 할 것이 가장 크게, 가장 위에 보이게 한다.
- 작업자는 바코드 스캐너와 마우스를 쓴다. 주 동작은 스캔과 Primary 버튼 하나(판정판 바로 아래 찾기 쉬운 곳), 키보드 입력은 최소로.
- 막아야 하는 동작(NG·인터락·조건 미충족)은 화면이 막고, 막은 이유를 글로 보여 준다.

진행 방식(2단계):
- 1단계: 화면을 끝까지 만들고(빌드·render 점검 포함) 아래 보고를 최종 메시지로 낸다. 보고 끝에 "### 메인 세션에 질문" 섹션을 두고, 스킬의 확인 질문 형식대로 정한 기준값·해석·배치·데이터 모양 질문을 적는다(최대 8개, 번호). 질문이 끝나면 멈춘다.
- 2단계: 메인 세션이 질문 번호별 답을 보내면, 그 답대로 수정하고 다시 빌드·render 점검 후 "바뀐 것(질문 번호별)·PNG 경로·render 점검 건수·빌드 경고/오류 수"를 보고한다. 답에 없는 것은 바꾸지 않는다.

1단계 보고: 1) 만든 화면·dialog와 PNG 경로 2) 마지막 render 점검 건수, 빌드 경고·오류 수 3) UX 결정 3~5줄 4) 정한 기준값 5) 스킬 지침에서 막히거나 모호했던 점(사용한 템플릿, 템플릿·컨트롤로 표현하기 어려워 직접 만든 부분과 그 방법).

## 화면 요청
고객 요구사항서 `C:\00P_apc-field-ui\skill-test\demo-1202-data\R2-blister\REQUIREMENTS.md`(Git Bash: /c/00P_apc-field-ui/skill-test/demo-1202-data/R2-blister/REQUIREMENTS.md)를 끝까지 읽고 만든다. 프로젝트명 BlisterPackOutput.
- 화면 틀은 요구사항서의 "화면 구성" 절이 정한 만큼만 따르고, 나머지 배치는 스킬 지침으로 정한다. 메인 화면과, 요구사항서에 나온 dialog·조회 화면을 만든다.
- 실제 PLC·MES·ERP(SAP RFC) 연결은 하지 않는다. 인터페이스 항목은 `IMainViewSource` 뒤의 데이터 모양으로 두고 샘플 데이터로 보여 준다(주소·함수명은 주석이나 상수로 남겨도 된다).
- 요구사항서에 "확인 필요"로 남은 항목은 정해서 "정한 기준값"으로 보고하고, 화면에 영향이 큰 것은 질문으로 올린다.
