# 20점 결과물 모음

시연 채점(10항목 × 2점)에서 최종 20점이 나온 결과물만 따로 모았다(2026-11-30 기준). 원래 시연 폴더를 정리해도 남도록 복사본으로 둔다.
폴더마다 `PROMPT.md`(요청 원문) · `REPORT.md`(에이전트 보고·채점) · `out/`(render PNG) · `project/`(소스, bin·obj 제외)가 있다.

| 폴더 | 화면 | 종류 | 모델 · APC.UI | 1차 → 최종 | 원본 |
|---|---|---|---|---|---|
| `1126-ab-R5-finaltest-opus` | 반도체 Final Test 수율·Bin 모니터링 | 템플릿 | Opus · 1.26.0.0 | 20 | `model-ab-1125/R5` |
| `1127-r5-M2-torque` | 실린더 헤드 커버 체결 순서 | 조합(도식) | Sonnet · 1.31.0.0 | 20 | `demo-1127-r5/M2-torque` |
| `1127-r5-M3-tank` | 배합 탱크 공정 흐름 | 조합(도식) | Sonnet · 1.31.0.0 | 20 | `demo-1127-r5/M3-tank` |
| `1127-f-T2-inspect` | 브레이크 디스크 최종 치수 검사 | 템플릿 | Sonnet · 1.31.0.0 | 20 → 20 | `demo-1127-f/T2-inspect` |
| `1127-f-C1-linebalance` | 조립 라인 밸런스·작업자 배치 | 조합(막대) | Sonnet · 1.31.0.0 | 20 → 20 | `demo-1127-f/C1-linebalance` |
| `1127-f2-C2-weighing` | 고무 배합 원료 계량 | 조합 | Sonnet · 1.32.0.0 | 18 → 20 | `demo-1127-f2/C2-weighing` |
| `1130-Y1-finaltest` | 반도체 Final Test 수율·Bin 모니터링 | 템플릿 | Sonnet · 1.32.0.0 | 20 → 20 | `demo-1130-low/Y1-finaltest` |
| `1130-C2-weighing` | 고무 배합 원료 계량 | 조합 | Sonnet · 1.32.0.0 | 19 → 20 | `demo-1130-low/C2-weighing` |
| `1130-D1-paintbooth` | 범퍼 도장 부스 환경 모니터링 | 템플릿 | Sonnet · 1.32.0.0 | 20 → 20 | `demo-1130-low/D1-paintbooth` |
| `1130-new-C1-feeder` | SMT 피더 셋업 검증 | 조립 | Sonnet · 1.32.0.0 | 20 → 20 | `demo-1130-new/C1-feeder` |
| `1130-new-C2-cellmatch` | 배터리 모듈 셀 매칭 적층 | 조립 | Sonnet · 1.32.0.0 | 19 → 20 | `demo-1130-new/C2-cellmatch` |
| `1130-new-T1-blister` | 제약 PTP 포장 실적·불량 입력 | 템플릿 | Sonnet · 1.32.0.0 | 20 → 20 | `demo-1130-new/T1-blister` |
| `1130-new-R1-plating` | PCB 동도금 Lot 투입·도금 시간 관리 | 요구사항서 | Sonnet · 1.32.0.0 | 20 → 20 | `demo-1130-new/R1-plating` |
| `1130-new-R2-retort` | 레토르트 살균 배치 기록·출고 판정 | 요구사항서 | Sonnet · 1.32.0.0 | 19 → 20 | `demo-1130-new/R2-retort` |

- 최종 20은 질의응답(2단계)으로 고친 뒤 점수다. `out/`·`project/`는 최종 상태.
- 1.31 이하 결과물은 그 뒤 바뀐 것(1.32 기능명 줄 삭제, `ApcBar` 등)이 반영되지 않았다. 지금 라이브러리 기준 예시로는 1.32 결과물을 먼저 본다.
- '원본' 폴더는 11/30 정리로 지웠다(커밋 `76a136b`까지의 git 기록에 있음). 예전에 지운 `demo-1126-q2` D1 20점도 git 기록에만 있다.
- `1130-new-R*`은 화면 틀만 간단한 가상 요구사항서(`REQUIREMENTS.md`)를 줬다. 5개 모두 1.32.1.0 dll·전체 화면 반영(R1만 다시 빌드·render). 1차 PNG(`out-1/`)는 옮기면서 뺐다(커밋 `24ba7af` 기록에 있음).
- 문제가 남은 시연은 `../open-issues/`.
