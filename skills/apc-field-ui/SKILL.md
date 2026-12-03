---
name: apc-field-ui
description: Builds and modifies APCSOFT field-PC program screens and dialogs in WinForms (.NET Framework 4.x) with the APC.UI library, then verifies them with an MSBuild build and render layout checks. Use when building or modifying an APCSOFT field PC program screen — 현장 PC 프로그램, MES·스마트팩토리 현장 화면, 설비 모니터링, 라인별/센서 모니터링, OEE·가동률 화면, SPC 관리도 화면, 수율·불량 화면, LOT·바코드 스캔, 트래킹(Track-in/out), 체결, 작업 시작·실적·불량 입력, 공정 설비 프로그램(Failure Analysis 등), 새 화면·새 프로젝트, 기존 APC.UI 화면 수정·dialog(다이얼로그·팝업·설정 창) 추가, APC.UI, ApcForm, ApcGrid. Not for WPF, web, or .NET 6/8 projects.
compatibility: Windows + Git Bash, .NET Framework 4.x WinForms, Visual Studio or Build Tools MSBuild, APC.UI repository cloned and built locally; Node.js only when new SVG assets are needed.
---

<!-- Source copy: tools/install-skill.sh replaces C:\apc-field-ui and /c/apc-field-ui with the real repository path. -->

# APC field UI screens

> **Write `.cs` sources with the Write tool, one file each. Never use a Bash heredoc** — Korean text in a heredoc breaks quote parsing and leaves partial or missing files. If you already used a heredoc, rewrite every file with Write. Use Edit for partial changes.

Screens are built with the **APC.UI library**. Repository: `C:\apc-field-ui` (Git Bash `/c/apc-field-ui`; use the paths below as written).
Deliverable: **one main screen + dialogs if requested**, filled with sample data, plus a **data interface** for later wiring. Do not write real PLC/DB/serial code.
All on-screen text is Korean. Write your final report to the user in Korean.

**Always read [references/standards.md](references/standards.md)** before writing screen code and again at the PNG review — values and text, screen hierarchy, operator flow, status colors, sample data.

Other reference files (read only when the case applies):
- [references/setup.md](references/setup.md) — the work folder already has a csproj
- [references/dialog.md](references/dialog.md) — creating or changing a dialog
- [references/assets.md](references/assets.md) — a new SVG image is needed
- [references/troubleshooting.md](references/troubleshooting.md) — build, render or run fails
## 1. Inputs

| Required | Optional |
|---|---|
| **Purpose**: monitoring (whole line / sensors on equipment) or process equipment program (Failure Analysis etc.) | Capture of the old program |
| **Main functions** | Customer requirement file |
| **Detail dialogs or not** | Extra details |

Ask for missing required items once, all together. If all three are given, proceed. Fill out the function list from the requirement file if there is one. No customer name → use `default` and say so.

## 2. Setup

- Tools: if `/c/apc-field-ui/src/APC.UI.Tools/bin/Debug/APC.UI.Tools.exe` is missing, run `bash /c/apc-field-ui/build.sh` (expect `ALL PASSED`).
- No csproj in the work folder → `bash /c/apc-field-ui/tools/new-project.sh <folder> <ProjectName> <customer> [--framework v4.x]` (default v4.0, v4.0–v4.8.1; creates the folder if missing). Relay any `알림:` line to the user.
- A csproj already exists (existing project, editing an APC.UI screen) → follow [references/setup.md](references/setup.md).
- C# 7.3 at most (no `record`, `init`, `string?`, switch expressions, target-typed `new()`).

## 3. API

Read only the needed sections of `/c/apc-field-ui/docs/api.md` (generated): see the `Contents:` line at the top, then find a section with `grep -n "^## ApcGrid" /c/apc-field-ui/docs/api.md`. **api.md is the source for usage (properties, methods, arguments)**; this file only decides what to use when. Do not read control sources. Read only the 1–2 templates chosen below from `/c/apc-field-ui/src/APC.UI.Demo/Templates/`.

## 4. Layout

Layout is constructor code only (no designer files). Scale sizes: `S(px)` in a screen (`ApcTemplateView`), `ApcTheme.Px(px)` elsewhere (dialogs). With a capture, keep the original information layout (what goes where) and change only the look.

### 4a. Main screen

| Purpose | Start from template |
|---|---|
| Monitoring: whole line (equipment tiles + value cards + alarm history, tile opens detail) | `EquipmentView` |
| Monitoring: sensor value cards and trends | `TempHumiView` |
| Monitoring: units × managed items (current-value table with a lamp per cell, one trend row per unit × item columns) | `TrendMatrixView` |
| Process equipment: judge one unit (scan → OK/NG, measurements, today's totals, history) | `JudgeView` |
| Process equipment: analysis table for several units | `FailureAnalysisView` |
| Work input: start, output, defects | `WorkStartView`, `ProductionView`, `DefectView` |
| Lookup | `HistoryView` |

- **Copying a template**: templates are `internal sealed` demo classes and cannot be referenced. Copy into a new project file: change namespace and class name, move hard-coded sample values (arrays, repeated `Rows.Add`) into `SampleMainViewSource`, and let the screen read `IMainViewSource`. Do not copy `ApcTemplateView` helpers (`Columns`, `Row`, `Titled`, `S` …).
- No matching template → build a **new layout from existing Apc controls** on `ApcTemplateView`.
- Fill the empty `MainView` / `IMainViewSource` made by `new-project.sh`. Set `MainForm.TitleText` (standards.md "Window title").
- **Docking**: add the Fill control to `Body` first, then Top rows from the bottom of the screen upward. A fixed row below the Fill cell (tables under a diagram): `Columns(...)` with `Dock = DockStyle.Bottom`, added after the Fill.
- **Constructor order**: create data and every control first, subscribe events (`ValueChanged`, `Resize`, `Scanned`, `SelectedIndexChanged`) last — `Clear()`, `Titled` layout and `Rows.Add` fire them during construction.
- One row of cards/tiles/judge panel: `Columns(S(height), cells[, percents])`. A row takes height + 12 — a Panel or `ApcGroup` holding several rows is `(S(height) + S(12)) × rows` (group: `group.HeightFor(...)`). Never guess heights.
- `SectionTitle()` / `Caption()` added directly to `Body` need `Dock = DockStyle.Top` (otherwise they overlap the row above). Inside `Row()`, leave them.
- **Section title + table/chart** = one `Titled(title, content[, buttons…])` cell placed in a `Columns()` cell or as the `Body` Fill. Title-row buttons go here too — never put `SectionTitle` and a button together in `Row()`. Two list tables side by side filling the remaining height: `FillColumns(...)`. Do not hand-build a TableLayoutPanel.
- **Fixed-height `Titled` cell**: `Columns(TitledHeight(ApcGrid.HeightForRows(n)), cells)` — `TitledHeight(content[, hasTools])` adds the title row and gap. Never measure the title row yourself.
- **Fixed-count table that must fill a Fill cell** (10 bolt results beside a diagram, 8 steps): `grid.FillRows = true` — rows share the height.
  - Never compute row heights in `Resize`, never pad a fixed list with fake rows.
  - Rows stop at `ApcGrid.MaxFillRowFactor` (2) × the default row height, so a short table (5–6 materials, Bin top 5) as a Fill cell leaves an empty area under its last row (render notes it) — put it in a `Columns()` row above, or transpose it (see below), and give the height to something else.
- **Several tables**: fixed-count tables (checklist, 12 cart slots, Bin top 5) get a fixed height via `ApcGrid.HeightForRows(n)`; only one list table fills the remaining height. Do not put a fixed table beside the Fill list table (the shorter one leaves a gap) — put it in a `Columns()` row above. Other cells in that row match its height.
- **Fixed tables with different row counts in one row** (Hard Bin 8 beside Soft Bin 5): give every cell the taller table's `TitledHeight(ApcGrid.HeightForRows(max))` and leave the shorter table's empty rows — never fill the gap with a card or `ApcNoticeBar`. A table with few categories and short values can instead be transposed (categories as columns, 2–3 rows).
- A fixed-height table/chart stacked in `Body` outside `Columns()` is still wrapped: `Columns(S(height), new Control[] { grid })` (a bare Add overlaps or loses the bottom gap).
- **Selection**: when tapping a tile makes the cards/chart below show that unit, set `Selected = true` on that tile only. When a table row is chosen, `ClearInitialSelection = false` + select the row. A "selected row" button does nothing when `CurrentRow == null`.
- **No settings button inside the screen.** Only a program with a settings screen calls `UseSettingsButton(...)` (title-bar gear). Open order: `AdminPasswordDialog` → `SettingsDialog` (`FailureAnalysisView.OpenSettings`). Buttons opening non-settings dialogs go in the related section's `Titled(..., Button(...))` (disabled reason: standards.md "Buttons").

### 4b. Dialogs

Read [references/dialog.md](references/dialog.md). Gist: inherit `ApcForm`, constructor starts with `SetupDialog`, lay out with `ApcForm` helpers only (never set margins/sizes by number), provide a parameterless constructor with sample values (for render).

### 4c. Controls

| Element | Control |
|---|---|
| Text input / barcode | `ApcTextBox` / `ApcScanBox` |
| Choice / number / date | `ApcComboBox` / `ApcNumericBox` / `ApcDateBox` |
| Button | `ApcButton` (Normal, Primary, Danger) |
| Confirm check (preheat checked, clamp fastened) | `ApcCheckBox` — `Text` is the full sentence; a blocked confirm follows `CheckedChanged` |
| Table / input table (type or scan into cells) | `ApcGrid` / `ApcGrid { ReadOnly = false, ClearInitialSelection = false }` + per-column `ReadOnly` |
| Read-only single value (current barcode, LOT, operator) | `ApcTextBox { ReadOnly = true }` or `ApcValueCard` |
| Large current value (sensor, count, defect rate) | `ApcValueCard` |
| Equipment state cell, tap for detail | `ApcStatusTile` (no subtitle — the reason lives in one place: judge panel or table) |
| Large OK/NG verdict | `ApcJudgePanel` (OK=Run, NG=Alarm, waiting=Stop). Monitoring screens also put the one "act now" item here |
| Persistent state (interlock bypassed, test mode, manual run) | `ApcNoticeBar` (not a judge panel). In `Body`: `Columns(bar.Height, new Control[] { bar })` |
| Name-value of the current target (process, unit, Lot ID, product, recipe) | `ApcInfoStrip`. Inside `Row()`: `Dock = None` + `Width` ≥ `PreferredWidth` (set values first) |
| Trend chart / status lamp | `ApcTrendChart` (`YMin = 0` for values that cannot go negative: F0, counts) / `ApcLamp` |
| Value bar on a scale — weighing progress with a tolerance band, cycle time per process against takt, fill level | `ApcBar` — see "Value bars" below |
| Numbered cell of a slot diagram (pallet layer, kiln car, jig position) — big order number + one line (product code, "다음 자리") | `ApcSlotCell` (`Text` = number, `SubText`, `Status`: empty Stop, filled Run, next Warn). Number grows with the cell; bounds from `ApcLayout.Slots` |
| Settings group (instead of GroupBox) | `ApcGroup` |
| Tabs (unit group / line switch, instead of TabControl) | `ApcTabStrip` — never fake it with several `ApcButton`s. Top row of body `Row(tabs, ...)` (`FailureAnalysisView`) |

- **Value bars** (`ApcBar`: `Minimum`/`Maximum`, `Value`, `BandLow`/`BandHigh`, `Reference`, `Status`, `Vertical`, `Text` = value). Never assemble bars from Labels.
  - Set the scale the requirement names (0 ~ target + tolerance) and do not hand-zoom it — a band narrower than 10 % of the scale is widened to 10 % by the bar itself.
  - Empty slot = `Value = NaN` (bare track: no fill, band or reference line).
  - Several bars: same scale, same `TextWidth` (so bar ends line up), bounds from `ApcLayout.Slots`.
- **Scan fields** (`ApcScanBox`):
  - Only attached boxes raise `Scanned` — screen: `OnHandleCreated` + `FindForm()`; dialog: `Attach(this)` in the constructor.
  - Several scan fields in one form (mold + badge): attach all and give each `Accepts` (`_badge.Accepts = c => c.StartsWith("EMP-")`) — a code goes to the box that accepts it whatever has focus, so never route by prefix yourself. A code no box accepts lands in the focused box (else the first attached) for you to reject.
  - Move `Focus()` to the next empty box in `Scanned`.
  - Typed text + Enter in a scan box also raises `Scanned` (unreadable label or badge; `AllowTyped`, default true) — so no confirm button beside a scan box. Employee badge boxes are normal scan boxes (typing allowed). `ScanOnly = true` only when the requirement forbids typing a value — no typing, editing or typed entry; never compare "scanned value = box text" yourself.
  - A rejected code (`Accepted = false`) stays selected and the next scan replaces it — do not clear it.
- **Table status column**: `ApcLampColumn` (header "상태"). For short status words (가동·대기·전송됨) use `ApcLampValue` (lamp + word in one cell) and no separate text column; the column widens itself to the word (do not set `Width`). Otherwise the lamp must also be readable from a text column in the same row, headed "판정" or "내용".
- **Row actions** (send, reset): no drawn buttons — `ApcIconColumn`. In `CellClick`, ignore when `ApcIconColumn.IsEnabled(cell)` is false.
- **Out-of-spec cell**: `cell.Style.ForeColor = ApcTheme.StatusText(kind)` + bold.
- **Two-value card** (temperature + humidity): main value `Value`, second value `Footer`. `Status` = the worse one; per-item colors `ValueStatus` / `FooterStatus` (omit them and a normal value shows in warning color). Two or more footer values → `SetFooterParts`. Side-by-side cards share one height.
- Text values without a verdict (Lot ID, recipe) go in `ApcInfoStrip`, not `ApcValueCard` (the card bottom stays empty).
- **No standard controls**: no `Button`/`TextBox`/`CheckBox`/`RadioButton`/`ComboBox`/`NumericUpDown`/`DateTimePicker`/`DataGridView`/`TabControl`/`Form`, and no `Control` subclasses drawing their own cards/tiles/charts. Standard ones allowed: `Label` and layout `Panel`/`FlowLayoutPanel`/`TableLayoutPanel`. If an element is missing from the table, do not build it — tell the user.
- **Label assembly (allowed)**: a screen shape no control covers (gantt/timeline bars, cell map, step track; not value bars — `ApcBar`; not numbered slot cells — `ApcSlotCell`) may be assembled from standard `Label`s placed inside a `Panel`. Not for things a control already does (buttons, inputs, tables, cards). Name the assembled part in the report's 확인 질문 (배치).
  - Position/size computed, no `OnPaint`/`Graphics` drawing — a `Panel` subclass that only places Labels (`GanttBoard : Panel`) is fine.
  - Fill colors `ApcTheme.Status(kind)`; text on a status fill `ApcTheme.TextOn(kind)` — never black on a dark fill. `ApcTheme.StatusText(kind)` is only for colored text on a white/panel background.
  - Theme font only (a number that must grow with its cell is an `ApcSlotCell`, which may sit inside the assembled `Panel`); meaning carried by color gets an `ApcStatusLegend` or text.
  - Placement: repeated items (bolts, cells, tanks, stations) get their bounds from `ApcLayout.Slots(area, cols, rows, fill, square)` in `OnResize` — evenly spaced, sized as a share of the area (`fill` 0.5~0.7). No fixed px item sizes, no `Math.Min(Px(64), …)` caps, no hand-picked `W * .46` positions. Items on the edge of an outline (bolts around a cover) = `Slots` over the outline's client area; connectors (pipes, arrows) are placed from the slot centers.
  - Layers: a fill inside a frame (tank level, progress) and items drawn on an outline (bolts on a part) are children of the frame/outline `Panel`, not siblings.
  - Crossing lines are textless `Label`s, `BringToFront()`/`SendToBack()` as needed. Render allows them to overlap: thin lines (current time, ticks, alarm level) at most 6 px; pipes/connectors at most 24 px thick and at least 5× as long.
  - Draw one continuous pipe under the valves/pumps; never split a bar or pipe to dodge a crossing.
  - Legend on the title row: `Titled("...", content, legend)` (no `Dock` on the legend).
  - Two judged values in one caption (tank "91 % · 55.0 ℃"): one Label per value, each colored by its own verdict — never one color for the whole line.
- **Confirm**: irreversible actions `ApcDialog.Confirm(this, "...")` (red); safe ones like save `ApcDialog.Confirm(this, "...", "저장", ApcButtonVariant.Primary)`.
- **Warnings**:
  - Input errors and operation warnings (reversed period, empty LOT, wrong/duplicate scan, job already running …) use `ApcDialog.Warn(FindForm(), "...")` even on the main screen (`this` inside a dialog). During a scan event, show it via `BeginInvoke` after handling (`ProductionView.WarnAfterScan`).
  - Notices with nothing wrong (connection result, done) use `ApcDialog.Alert`.
  - Equipment faults and NG show through on-screen lamps/tiles/judge panel (no bottom alarm strip).
- State = `StatusKind` (Run/Warn/Alarm/Stop/Info). The theme owns the colors.

## 5. Data interface

The main screen depends only on `Data/IMainViewSource`; `Data/SampleMainViewSource` supplies samples. Adapt its methods and row models to the screen. Keep a **parameterless constructor** on the screen (uses samples) — render needs it. Dialogs receive values from the main screen and have no interface of their own. Sample values agree (alarm limit = settings table = chart reference line, last trend point = current value).

## 6. Done check

Copy this list into your response and tick each item. On failure, fix and redo from that step.

```
- [ ] verify.sh: build warnings 0, errors 0, every type 점검 0건
- [ ] PNG review against standards.md (yes/no each):
  - [ ] Values and text — decimals, empty values, limit wording, units as in standards.md?
  - [ ] Status colors — each state mapped as in standards.md?
  - [ ] Screen hierarchy — judge panel top row at S(140)/S(88), cause readable as text, no box bigger than its content?
  - [ ] Operator flow walked for the normal and each NG/block case?
  - [ ] Blocked actions cannot be unlocked by changing a combo/field?
  - [ ] No empty area beside/below a table or chart, no lopsided row?
  - [ ] Units and lamp/tile status readable as text?
  - [ ] Sample values agree (section 5)?
- [ ] Report: PNG paths, 점검 0건, build warnings 0
- [ ] 확인 질문 section (6-4)
```

1. **Build + render + checks** in one command:
   `bash /c/apc-field-ui/tools/verify.sh <sln> bin/Debug/<App>.exe <customer> <PNG folder> MainForm <Dialog1> <Dialog2>…`
   - Type names are class names only. Existing project: only the types you created or changed (setup.md "Existing project"). With a capture, append `--compare <capture.png>` (shown beside the first type).
   - Fix every `점검:` line and build warning, rerun until the `== 완료` line. If the same `점검:` line survives 3 fixes, stop and report it as a 확인 질문 (배치). `참고:` lines do not count but are judged by standards.md "Sample data". Render owns the check list.
2. **Open the PNGs** and check what the tool cannot: all of standards.md, section 5 consistency, status readable as text not just color. Fix and go back to 1.
3. **Report** (in Korean): PNG paths, last `점검 0건`, build warnings 0. Keep limits you chose as constants next to the judge function.
4. **확인 질문** — after the first build, turn every choice you made yourself (not from the requirement) into a question, in its own report section with these sub-headings:
   - **정한 기준값**: limits, warning start, boundary inclusion, decimals the requirement did not give.
   - **해석**: wording readable two ways (a percent with no stated base, "highlight X" when every row matches, which actions count as blocked), including any ambiguous or conflicting rule that changed the screen.
   - **배치**: where two rules conflicted or no example existed and you picked a layout.
   - **데이터 모양**: things you invented — barcode/label format, reason lists, approver IDs, which fields the data source supplies.

   Each item is "A로 했습니다. B로 할까요?" ("전처리 관리 범위를 베이스와 같게(21.0~25.0 ℃) 했습니다. 부스별로 따로 둘까요?"). At most 8, blocking and verdict rules first; merge minor ones. If an ask-user tool is available, ask the top 4 with it (first option = what you built) and list the rest. Apply the answers and go back to 6-1.

## Never

| Never | Instead |
|---|---|
| Change status hues (run=green, warn=yellow, alarm=red, stop=gray, info=blue) | Lightness only, in the customer `theme.json` |
| Edit repository `themes/default` or `assets-src/*.svg` | Project `themes/<customer>`, `assets-src/` |
| Guess a control API | Check `docs/api.md` |
| Leave the app running | Verify with render. If you ran it, close it before finishing (it locks `bin`) |
