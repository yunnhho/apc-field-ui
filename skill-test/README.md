# 스킬 시연 테스트 데이터

2026-12-03 정리. 화면마다 **가장 최근에 최종 20점**을 받은 시연 하나와 기존 화면 수정 시연 3개만 남겼다.
폴더마다 `PROMPT.md`(요청 원문) · `REPORT.md`(에이전트 보고·채점) · `out/`(render PNG) · `project/`(소스, bin·obj 제외)가 있다. 일부는 `REQUIREMENTS.md`, `out-1/`(1차), `out-before/`(수정 전)도 있다.

`PROMPT.md` 안의 작업 폴더 경로는 시연 당시 경로다. 다시 시연하려면 폴더를 복사한 뒤 경로를 바꾼다.

## 화면별 최신 20점

| 폴더 | 화면 | 종류 | APC.UI | 원본 |
|---|---|---|---|---|
| `1202-T1-inspect` | 브레이크 디스크 최종 치수 검사 | 템플릿 | 1.33.1.0 | `demo-1202-judge/T1-inspect` |
| `1202-C1-cellmatch` | 배터리 모듈 셀 매칭 적층 | 조립 | 1.33.1.0 | `demo-1202-judge/C1-cellmatch` |
| `1202-C2-linebalance` | 조립 라인 밸런스·작업자 배치 | 조립 | 1.33.1.0 | `demo-1202-judge/C2-linebalance` |
| `1202-R1-blister` | 제약 PTP 포장 실적 | 요구사항서 | 1.33.1.0 | `demo-1202-judge/R1-blister` |
| `1202-R2-retort` | 레토르트 살균 배치 기록·출고 판정 | 요구사항서 | 1.33.1.0 | `demo-1202-judge/R2-retort` |
| `1201-R1-feeder` | SMT 피더 셋업 검증 | 요구사항서 | 1.32.1.0 | `demo-1201-effort/high/R1-feeder` |
| `1201-C1-plating` | PCB 동도금 Lot 투입·도금 시간 | 조립 | 1.32.1.0 | `demo-1201-effort/high/C1-plating` |
| `1130-Y1-finaltest` | 반도체 Final Test 수율·Bin | 템플릿 | 1.32.0.0 | `best-20/1130-Y1-finaltest` |
| `1130-C2-weighing` | 고무 배합 원료 계량 | 조합 | 1.32.0.0 | `best-20/1130-C2-weighing` |
| `1130-D1-paintbooth` | 범퍼 도장 부스 환경 모니터링 | 템플릿 | 1.32.0.0 | `best-20/1130-D1-paintbooth` |
| `1127-M3-tank` | 배합 탱크 공정 흐름 | 조합(도식) | 1.31.0.0 | `best-20/1127-r5-M3-tank` |

## 기존 화면 수정 (20점)

| 폴더 | 화면 | 수정 내용 |
|---|---|---|
| `1202-modify-M1-torque` | 체결 순서 | 체결 시각 열, 공구 교정 인터락, 작업 중단 dialog (원본 best-20 1127-r5-M2) |
| `1202-modify-M2-grinding` | 연마 공정 바코드 | 잔여 열, 운전 중 초기화 비밀번호·사유 dialog (원본 1201-fa G1) |
| `1202-modify-M3-blister` | PTP 포장 실적 | 정지 사유 dialog, 정지(분) 열 (원본 1201 high R2) |

`project/`는 수정 뒤 상태다. 수정 전 소스는 표의 원본 시연에 있다(커밋 `3c9b672`의 `skill-test/` 아래). 수정 전 화면은 `out-before/`.

## 남은 문제 (`open-issues/`)

지금은 비어 있다. 앞으로 고치지 못한 감점이 나온 시연을 여기에 모은다(방법은 `open-issues/README.md`). 이전 항목의 처리는 `docs/1203.md`, 지운 결과물은 커밋 `2a6b5c6`에 있다.

## 지운 것

커밋 `3c9b672`까지의 git 기록에 있다.
- 더 최근 20점으로 대체된 결과: `best-20`의 1126-opus · 1127-f-T2 · 1127-f-C1 · 1127-f2-C2 · 1127-r5-M2 · 1130-new 5개, `demo-1130-swap`, `demo-1201-effort`(low, high의 T1·T2·R2).
- 한 조건만 바꾼 비교 시연(결과는 `docs/12xx.md`에 기록): `demo-1202-data`, `demo-1202-size`, `demo-1203-split`, `demo-1203-split2`.
- `demo-1201-fa`(G1 연마, 실제 FA 화면 비교), `eval-1201-external`(외부 평가 질문지, 결정은 `docs/1202.md`).
