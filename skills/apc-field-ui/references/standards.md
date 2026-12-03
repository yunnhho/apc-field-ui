# Detail standards (confirmed by the user; a requirement file overrides)

Read before writing screen code and again at the PNG review (SKILL.md section 6).

## Values and text

- **Window title**: screen name only, one line — there is no function-name line under it (`MainForm.TitleText`, e.g. "도장 라인 모니터링"; same for the screen `base("...")`). No customer or version. The library draws the clock in the title row — no clock or header strip in the screen. Never use the brand color in screen code (confused with alarm red).
- **Date/time**: date `yyyy-MM-dd`, same-day history `HH:mm:ss`, multi-day history `yyyy-MM-dd HH:mm:ss`.
- **Decimals** (same in cards, tables, alarm text and limit text)
  - `0.0`: ℃·%RH·kN·bar·kPa·m/min·A·V·Pa·µA, defect/availability/yield %, mΩ·nA, measured cycle time s
  - `0.00`: mm / `#,0`: counts, particles (개/ft³)
  - Integer: targets and settings a person enters (time settings s·min). Limits compared with a measurement use the measurement's decimals ("상한 28.0 s").
  - Units not listed (rpm, Hz, kg …): requirement file; if absent, ask the user.
- **Table alignment**: center by default (numbers too). Only long text columns (alarm text, remarks, reason) `MiddleLeft`.
- **Column width**: with a long text column, only that column `AutoSizeMode = Fill`. With only short value columns, every column except the lamp column is Fill.
- **No value (waiting, before communication)**: empty (`ApcValueCard.Value = ""`, cell `""`). Never `-`, `--`, `0`. A stopped unit that has a reading shows it. No value → no verdict: card `Status = Stop`, no fault reason text (process words "대기", "통신 끊김" are fine).
- **Measured-value input** (`ApcNumericBox` for weight, torque, length): starts empty — `Clear()` at start and after each accepted entry; block confirm until `HasValue` ("총중량 입력 필요"). Never use `Value <= 0` or a `ValueChanged` flag as "not entered". Setting fields keep a value (default).
- **Previous value while waiting**: if a judging screen in waiting state keeps the last inspection value on a card, its `Footer` names the source ("직전 검사 CELL0260418 · 10:15:00"). Never keep it without a source.
- **Limits** — upper/lower limits are allowed bounds.
  - A value equal to the upper limit is not alarm/NG — **above** it is (below the lower limit likewise). Lower-only specs (yield ≥ 95.0 %, Cpk ≥ 1.33): equal passes.
  - Warning starts at its start value inclusive (`>=`/`<=`). With a warning band, a value equal to the upper limit is a warning ("상한 근접 60.0 %RH (상한 60.0)"); without one, OK.
  - Judge the raw value; round only for display. Never round before comparing (168.04 h is over 168.0). When a rounded value would hide its verdict at the limit and the requirement gives no decimals for it, show one more decimal ("7.96 → 7.96 (목표 8.0)"). A format the requirement gives is kept everywhere — panel text, cards, tables, dialogs; the verdict word carries the rest ("주의 · F0 8.0 분 (목표 8.0)").
  - Text: limits "5.0 이하 OK", "기준 50.0 이하 · 경고 45.0 이상"; alarms "상한 초과 65.4 ℃ (상한 65.0)". Never "초과" or "도달 알람" for an equal value. Never show rule explanations like "같으면 OK".
  - One judge function per measured item, used by status text, lamp, card color, main tile/card, alarm history and detail dialog table alike.
- **Font**: theme font and size as is. No `new Font(...)` or size multipliers — only `ApcTheme.GetFont()` (bold `GetFont(FontStyle.Bold)`). Bold only for section/group titles and value emphasis — field labels (`Caption`, `AddFieldRow`) are regular.
- **Units**: input labels `하중 상한 (kN)`; display via `ApcValueCard.Unit` or column header `최대 하중(kN)`. Never put the unit inside a value cell. A column mixing items (최대값 of 온도·습도·풍속) → unit in the item cell of the same row (`습도 (%RH)`).
- **Spacing**: never by number. Screens use `Columns()`/`Row()`, dialogs the `ApcForm` helpers.

## Screen hierarchy

Render cannot check these — verify yourself.

- One fact, one place:
  - The most important verdict is one big `ApcJudgePanel` (one per screen; persistent states use `ApcNoticeBar`). If the requirement names "the most important information" (e.g. delivery deadline), put it in the panel's big text or `SubText` — not in a small card beside it.
  - Monitoring several units (tiles + selected-unit cards): the panel speaks for the **whole line** — the worst unit, naming it ("CF-3 알람 / ...") — and does not change with tile selection. The selected unit shows in its tile, cards and charts. Several units at the same worst level → count + the first ones ("금형 교체 필요 2건", SubText lists them).
  - Judge panel height: `S(140)` when it shares its row with value cards (`JudgeView`); alone across the full width `S(88)`. Never taller — the panel is a headline, not the screen; the space goes to the work area (scan row, diagram, table).
  - The judge panel sits in the **top row of `Body`** (the first `Columns()` under the title bar), never below tiles or tables. Only the scan/input `Row(...)` may sit above it (`JudgeView`); either order is fine, nothing else goes above.
  - A cause planted in the sample data (one unit, Bin or item stands out) must be readable on screen as text: one cause in the panel `SubText` and a table column. A cause that exists only in the data source does not count.
  - Do not repeat its reason sentence in tiles, card footers or tables (tiles/cards follow by color only). Do not restate the limit sentence on the card of a value the panel already speaks about.
  - Red border (`Alarm`) only on the faulty target itself — daily totals (NG 7 EA) see "Card `Status`" below.
- No box bigger than its content: a one-number card wider than ~1/4 of the screen, tiles taller than their default `S(96)`, a `Fill` column whose longest text uses under half its width. Narrow it with `Columns(..., percents)` and give the space to the panel/table; keep tiles at a fixed row height and let the Fill table take the rest; set short-text columns to fixed width.
- Status color on text = `ApcTheme.StatusText(kind)`. `ApcTheme.Status(kind)` is for fills/lines (yellow/green text is unreadable).
- Buttons:
  - One `Primary` main action per screen, same height as inputs (`Button(...)`). `Danger` only for irreversible or safety-bypassing actions (normal flow is `Primary`).
  - A disabled button gets `Enabled = false` + its reason right beside it as `Caption` (default color; `StatusText(Alarm)` only if the reason is an alarm; `""` when there is none).
  - In a `Row(...)` the reason follows the button: `Row(Caption("시리얼"), scan, button, reason)`; in a `Titled(...)` title row it comes before the button: `Titled(title, grid, reason = Caption(""), button)`.
- Text: judge `SubText` and card `Footer` have at most two parts (one " · "). No formulas or statistical constants (σ̂, d2). Guidance sentences only if they fit one line. No particle placeholders ("이(가)") — write "품번 불일치 · AB222 ≠ AB212".
- Tiles show the name only. If the requirement names tile states (정상/주의/이탈, 생산/교체 중) or a value, put the state word or value after the name in `Text` (two spaces): "DC-02  교체 예정", "T04  94.1 %" — state words exactly as the requirement lists them, never a reason sentence.
- Titles above tables/charts/input groups: `SectionTitle()`, `Titled()` or `ApcGroup` — never a bolded `Caption`.
- Side-by-side tables keep the default row height. Never paint row backgrounds with status colors — use lamp + bold `StatusText` in the relevant cell.
- No screen methods/helpers named like `Control` members (`Refresh`, `Text` → e.g. `Reload`). No `ShowLamp` on indicator cards without a verdict (counts, OEE).

## Operator flow

Render cannot check these — walk it yourself before the PNG review.

- Write the main task as steps — "look at X → scan/press Y → see Z → next" — for the normal case and for each NG/reject/block case. Each step's control sits next to the previous step's result; no step sends the eye or mouse across the screen and back.
- After NG, reject or a block, the screen says the next action and what releases the block (panel `SubText` or the disabled button's reason), and the control for that action is enabled right there ("거부품 빼기" → `[거부품 뺐음]` beside the scan field).
- The scan/input field shows whether it accepts input now: disabled with its reason while blocked (a disabled `ApcScanBox` still swallows scans and rejects them — the scanner Enter cannot press a button), enabled and focused when waiting.
- Acting on a picked item (tile, row, valve, process): double-click on the item opens the same dialog as the button, and the picked item is marked where the operator picked it (diagram and table alike).
- A list that collects input for the next action (carts for a new batch) belongs to that action, next to its scan field — never shared with a running unit's list.
- Dialogs that block confirm name every unmet condition, not only the first ("투입 7/12 · 거부품 빼기").
- Choice combos for a verdict, defect type or disposition start empty — never preselect an answer the operator must decide.

## Status colors (process state → `StatusKind`)

- Step tables (OCAP, approval flow) and every per-item sequence marker (step tiles, next cell to fill, next bolt, next row): done = `Run`, the current/next item = `Warn`, not started = `Stop`; the word column or cell text says which ("완료", "확인 중", "다음", "대기"). `Info` is never a "current" color. The judge panel speaks for the whole screen: normal progress ("3층 · 6번 칸") = `Run`.
- 대기·정지·통신 끊김 = `Stop` / running, in progress, normal finish (PASS·OK) = `Run` / near limit, needs check = `Warn` / NG·FAIL, equipment errors that stop work = `Alarm` / records like setting change or shift change = `Info`
- Tile and table row = the worse of process state and value verdict. Row text "공정 상태 · 사유" (e.g. "시험중 · 저항 한계 근접"); tiles carry no reason text (state word only, see "Tiles show the name only" above). Several reasons → the worst one (tie: first in screen order).
- Card `Status` = verdict of that card's value only:
  - Values without a spec (progress, counts): `Run` while updating, `Stop` when stopped — never paint a progress card red for an equipment error. A daily NG count > 0 keeps `Status = Run` and sets only `ValueStatus = Alarm` (red number, no red border).
  - Readings of a stopped/waiting unit are not judged — card/cell `Stop`, tile/row follow the process state (a cooled unit below its lower limit is not an alarm). Values of a normally finished unit are `Run`.

## Sample data

- Row count: history/list tables fill their height. Use the number render reports ("표 아래가 빔 … N개로", "표 세로 스크롤바 … N개로"); fix overlap/overflow first and re-render. Fixed-count tables stay as is.
- Time order: fault → recovery rows of the same unit in correct order.
- Variety: no repeated text or intervals (mix units, texts, values, time gaps).
- States: mostly normal with meaningful faults. Monitoring: at least one each of Warn, Alarm, Stop (no Warn if the requirement has no warning stage). Judging: a few NG (no unfounded Warn).
- Limits: at least one row **equal** to a limit (upper 5.0 Pa → a 5.0 Pa OK row; with a warning band, a row at the warning start).
