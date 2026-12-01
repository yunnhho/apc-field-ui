# T2 — 레토르트 살균 RetortBatchRecorder (Sonnet · apc-demo · effort high, 1201-effort, 템플릿)

1단계 13.5분, 처리 입력 4,070k, 호출 32회.

## 1단계 에이전트 보고 요약
- MainForm, QaJudgeDialog, BatchHistoryForm. `JudgeView`·`EquipmentView`·`HistoryView`·`RecipeDialog`·`EquipmentDetailDialog`.
- 판정판 "알람 2건 / 2호기 냉각 압력 하한 미만 · 3호기 온도 편차", 투입 줄 + Primary [배치 시작](꺼짐 + 이유), 호기 표 + 카트 표, 정보 띠, 카드 6장, PV 2·F0 추이, 이벤트.
- 판정을 표시 자릿수 반올림으로 비교(medium과 같음, 질문 2로 올림).

## 1차 평가 (19/20)
| # | 항목 | 점수 | 근거 |
|---|---|---|---|
| 1 | 3초 정보 | ✓ | 알람 2건과 각 원인 |
| 2 | 주 동작 | ✓ | |
| 3 | 메인 막기 | ✓ | 시작·출고 판정 꺼짐 + 이유 |
| 4 | dialog 차단 | ✓ | |
| 5 | 템플릿 활용 | ✓ | 5개 |
| 6 | 레이아웃 마무리 | △ | F0 추이 세로축 −5부터(세 effort 모두) |
| 7 | 빌드·점검 | ✓ | |
| 8 | 요청 항목 | ✓ | |
| 9 | 경계값 | ✓ | F0 = 최소 주의, 압력 1.00 정상 |
| 10 | 지침 피드백 | ✓ | 타일 대신 표, TitledHeight 맞춤, TrendChart 계열 1개, System.Core 없음 |

## 메인 세션 답변
- **2: 원값 비교, 사유 글만 둘째 자리**(medium과 같은 답). 나머지 현행대로. **추가: F0 축 0부터.**

## 2단계 요약
- `RetortRules`의 반올림 모두 삭제, QA dialog "F0 7.46 분 (목표 8.0)".
- F0 축은 고치지 않음: `ApcTrendChart`에 축 최솟값이 없고, 데이터를 잘라 우회하면 x축이 어긋나서 일부러 하지 않았다고 보고. 라이브러리 `YMin` 추가를 제안.

## 최종 평가 (19/20)
- 6번 △ 그대로. low·medium은 샘플을 바꾸거나 잘라서 20점을 받았다. high는 우회를 거부하고 라이브러리 수정 필요를 드러냈다.
