# C1-curing — TireCureOps 1단계 보고 (apc-demo Sonnet, 2026-12-03)

에이전트 사용량: 172,319 토큰 · 도구 48회 · 702초.

## 에이전트 보고

### 1) 만든 화면·dialog와 PNG
화면 전환: `ApcTabStrip` 탭 3개(MainView가 탭을 들고 화면 3개를 담음).
- MainForm (탭 포함 첫 화면): `out/MainForm.png`
- 화면 1 가류기 현황 `CureStatusView`: `out/CureStatusView.png`
- 화면 2 그린타이어 투입 `GreenTireLoadView`: `out/GreenTireLoadView.png`
- 화면 3 금형 교체 계획 `MoldPlanView`: `out/MoldPlanView.png`
- dialog 금형 교체 시작 `MoldChangeDialog`: `out/MoldChangeDialog.png`
- dialog 가류 이상 보류 `FaultHoldDialog`: `out/FaultHoldDialog.png`

### 2) 점검
- verify.sh: 빌드 경고 0·오류 0, 6개 형식 점검 0건.
- 중간 점검 2건(탭 폭 0, 막대판 눈금 라벨 겹침)·경고 2건(`Update()`가 `Control.Update()` 숨김) 수정.
- Gantt 막대판 눈금선·행선 z-order 수정은 마지막 verify 뒤 PNG를 다시 보지 않음.

### 3) UX 결정
- 화면 바꾸기: 본문 맨 위 `ApcTabStrip`. 바꿀 때마다 그 화면이 데이터를 다시 읽음.
- 판정판(화면마다 맨 위): 현황 "가류 이상 2대"(부제 CP-06 온도 이탈 · CP-11 시간 초과, 타일 선택과 무관), 투입 READY/투입 가능/투입 불가(부제 규격 불일치·숙성 부족/초과), 계획 "금형 교체 필요 3대"(부제 CP-14 35타 · CP-03 180타).
- 주 버튼(화면마다 Primary 하나, 판정판 바로 아래): 현황 [이상 보류](선택 가류기가 이상 아니면 막음+이유), 투입 [투입 확정](OK 전 막음+이유), 계획 [금형 교체 시작](가류 중이면 막음).
- dialog: 금형 교체는 가류 중이면 입력 전체 막고 남은 조건 나열(샘플 막힌 상태). 이상 보류는 남은 조건 나열, 사유 콤보 빈 채 시작. 반장 사원증 EMP-9만, 아니면 Warn 후 거부.
- 스캔: `Accepts` 라우팅(MD-, EMP-), 사원증 칸 `ScanOnly`.

### 4) 정한 기준값
- 가류 설정 12:00, 온도 170±3 ℃, 압력 15.0±0.5 bar(경계 정상), 숙성 2~24시간 경계 포함, 시간 초과는 12:00 초과.
- 이상 판정은 가류 중인 가류기만, 대기·금형교체는 Stop.
- 투입 판정 순서 형식 → 규격 → 숙성, 첫 위반 하나만.
- 숙성 시간 HH:mm:ss 표시.
- 남은 타수 200 이하(같아도) 경고, Warn 색·굵게.
- 상태 색: 가동 Run, 대기 Stop, 이상 Alarm, 금형교체 Info. 계획: 교체 중 Run, 타수 경고 Warn, 예정 Stop.
- 금형 교체 소요 90분, 시간축 현재일 08:00부터 24시간.
- 샘플 현재 시각 2026-12-03 10:30:00 고정, 가류 시간은 Reload 때만 갱신.

### 5) 스킬 지침에서 막히거나 모호했던 점
- 템플릿: JudgeView, EquipmentView, LotInputDialog 참고, 컨트롤 조합.
- 직접 만든 부분: 16대 배치도(`ApcStatusTile` + `ApcLayout.Slots(2열×8행)` Panel 서브클래스, 타일 이름 뒤에 상태·남은 시간), 금형 교체 막대판 `GanttBoard`(표준 Label을 Panel에 계산 위치로, 색 `ApcTheme.Status`·글자 `TextOn`, `ApcStatusLegend` + "검은 세로선=현재", 현재선 2px). 불변 DTO `PressInfo`·`PlanItem`·`LoadRecord`·`TireVerdict`.
- **한 화면을 다른 `ApcTemplateView` 안에 넣는 방법이 지침에 없음** → 하위 화면을 `ApcTemplateView` 서브클래스로 만들고 `Body.Padding = 0`. 단독 render용 생성자 따로.
- `ApcTabStrip`을 `Row()`에 넣으면 폭 0으로 접힘 → `Width = PreferredTabsWidth` 직접 지정. 지침에 없음.
- 계획 표는 16행으로 맞추려 샘플을 16대 전부로 만들고 `FillRows = true`. 가변 목록이면 행 수를 맞춰야 하는지 모호.
- 숨은 탭의 `ApcScanBox`가 스캔을 가져갈 수 있어 보이지 않을 때 `Scanned`에서 `e.Accepted = false`. Detach 수단 없음.
- `ApcSlotCell`은 선택 표시가 없어 배치도는 `ApcStatusTile` 사용.

### 메인 세션에 질문
1. (기준값) 숙성 시작 = 그린타이어 생산 시각, 데이터 소스 `TryGetProducedAt(바코드)`가 줌(샘플은 가짜 규칙). 이 방식, 또는 생산 시각을 따로 스캔·입력?
2. (기준값) 시간 초과 = 12:00 초과(같으면 정상). 맞나?
3. (해석) L → R 순서 자동 배정, 스캔 → [투입 확정] 두 번, R까지 확정하면 가동. 처음에 대기 목록 첫 가류기 선택. 유지, 또는 L/R 작업자 선택·처음엔 비움?
4. (해석) 이상 보류 확정 시 가류기를 "대기"로, 타이어 바코드 비움. 보류 후 상태?
5. (해석) 금형 교체 계획은 가류기 단위, L/R 구분 없이 한 줄. L/R 따로?
6. (배치) 현황: 판정판 → [이상 보류] → 집계 카드 5개 → 좌 배치도(50 %) + 우 상세(상태·금형, 값 카드 3개, 온도·압력 추이 차트 2개). 요구 안 한 차트를 뺄까?
7. (데이터) 보류 사유 "타이어 재검사 / 금형 점검 필요 / 온도·압력 센서 점검 / 가류기 설비 점검 / 기타(반장 판단)". 맞나? 타이어 바코드는 L·R 두 개 읽기 전용.
8. (데이터) 금형 MD-규격-nn은 규격만 검사(nn 무시), 사원증 EMP-숫자 5자리, 반장 EMP-9. 맞나?
