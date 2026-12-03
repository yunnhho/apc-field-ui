using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using GrindingBarcode.Data;

namespace GrindingBarcode.Views
{
    /// <summary>
    /// 연마 공정 바코드 메인 화면. 위: 라인 전체 판정판(가장 나쁜 설비 1건) → 블럭 탭 + [LOT 입력] → 설비 표.
    /// 표 한 줄 = 설비 1대(저속 칸 2, 고속 칸 4 = 2줄). 칸을 누르면 LOT 입력 창, 줄 끝 아이콘이 전송 · 초기화.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int HighSpeedSlotsPerLine = 2;   // 고속 4칸 = 칸 묶음 2개 × 2줄(구현계획 6.2)

        private readonly IMainViewSource _source;
        private readonly IList<BlockInfo> _blocks;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcTabStrip _tabs = new ApcTabStrip();
        private readonly ApcButton _input;
        private readonly Label _inputReason = Caption("");
        private ApcGrid _grid;
        private IList<EquipmentRow> _rows;
        private bool _loading;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : this(source, 0) { }

        public MainView(IMainViewSource source, int startBlock) : base("연마 공정 바코드")
        {
            _source = source;
            _blocks = source.GetBlocks();
            _input = Button("LOT 입력", ApcButtonVariant.Primary, 130);
            _input.Enabled = false;
            _inputReason.Text = "표에서 설비를 선택하세요";
            UseSettingsButton((s, e) => OpenSettings());

            _grid = NewGrid(0);
            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(_tabs, _input, _inputReason));
            Body.Controls.Add(Columns(S(110), new Control[] { _judge }));

            _input.Click += (s, e) => { var r = SelectedEquipment(); if (r >= 0) OpenLotInput(r, -1); };
            _tabs.SetTabs(TabTexts());
            _tabs.SelectedIndex = startBlock;
            SwapGridFor(startBlock);
            Reload();
            _tabs.SelectedIndexChanged += (s, e) => { if (!_loading) { _loading = true; SwapGrid(); _loading = false; } };
        }

        // ---- 데이터 → 화면 ----

        private string[] TabTexts()
        {
            var texts = new string[_blocks.Count];
            for (int b = 0; b < texts.Length; b++)
            {
                int bad = 0;
                foreach (var r in _source.GetRows(b)) if (Abnormal(r)) bad++;
                texts[b] = _blocks[b].Name + (bad > 0 ? "  이상 " + bad : "");
            }
            return texts;
        }

        private static bool Abnormal(EquipmentRow r)
        {
            return r.State == EquipState.Stopped || r.State == EquipState.Offline || r.TargetMismatch;
        }

        private int Block { get { return Math.Max(0, _tabs.SelectedIndex); } }

        private void Reload()
        {
            _loading = true;
            int keep = Block;
            _tabs.SetTabs(TabTexts());
            _tabs.Width = _tabs.PreferredTabsWidth;
            _tabs.SelectedIndex = keep;
            _loading = false;
            Fill();
            ShowLineVerdict();
        }

        private void SwapGrid() { SwapGridFor(Block); }

        private void SwapGridFor(int block)
        {
            Body.Controls.Remove(_grid);
            _grid.Dispose();
            _grid = NewGrid(block);
            Body.Controls.Add(_grid);
            Body.Controls.SetChildIndex(_grid, 0);
            Fill();
            UpdateInputButton();
        }

        private void Fill()
        {
            int sel = SelectedEquipment();
            _rows = _source.GetRows(Block);
            bool high = _blocks[Block].SlotCount > HighSpeedSlotsPerLine;
            _grid.Rows.Clear();
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                int line = _grid.Rows.Add(RowCells(i, r, 0, high));
                _grid.Rows[line].Tag = new[] { i, 0 };
                StyleRow(_grid.Rows[line], r);
                if (!high) continue;
                int second = _grid.Rows.Add(RowCells(i, r, 1, high));
                _grid.Rows[second].Tag = new[] { i, 1 };
            }
            if (sel >= 0) SelectEquipment(sel);
            UpdateInputButton();
        }

        private object[] RowCells(int index, EquipmentRow r, int line, bool high)
        {
            int slotsPerLine = Math.Min(2, _blocks[Block].SlotCount);
            var cells = new List<object>();
            bool first = line == 0;
            cells.Add(first ? (object)(index + 1).ToString() : "");
            cells.Add(first ? r.Name : "");
            for (int c = 0; c < 2; c++)
            {
                int slot = line * 2 + c;
                var v = slot < r.Slots.Count ? r.Slots[slot] : SlotValue.Empty;
                string tag = high && v.Lot.Length > 0 ? SlotRules.Name(slot) + "  " : "";
                cells.Add(v.Spec.Length > 0 ? tag + v.Spec : "");
                cells.Add(v.Lot);
                cells.Add(v.Barrel);
            }
            cells.Add(first ? r.Rpm : "");
            cells.Add(first ? TimeText.Format(r.TargetMinutes) : "");
            bool shows = r.State == EquipState.Run || r.State == EquipState.Stopped || r.State == EquipState.Done;
            cells.Add(first && shows ? TimeText.Format(r.ElapsedMinutes) : "");
            cells.Add(first && r.ShowsRemaining ? TimeText.FormatRemaining(r.TargetMinutes - r.ElapsedMinutes) : "");
            cells.Add(first ? SendIcon(r) : null);
            cells.Add(first ? ResetIcon(r) : null);
            cells.Add(first ? (object)StateOf(r) : null);
            return cells.ToArray();
        }

        private static bool HasLot(EquipmentRow r)
        {
            foreach (var s in r.Slots) if (s.Lot.Length > 0) return true;
            return false;
        }

        private static object SendIcon(EquipmentRow r)
        {
            if (!HasLot(r)) return null;
            return r.State == EquipState.Idle || (r.State == EquipState.Sent && r.TargetMismatch);
        }

        private static object ResetIcon(EquipmentRow r)
        {
            if (!HasLot(r) && r.State == EquipState.Idle) return null;
            return r.State != EquipState.Offline;
        }

        /// <summary>상태 열: 공정 상태와 값 판정 중 나쁜 쪽. 사유는 판정판과 목표시간 열(빨강)이 말한다.</summary>
        private static ApcLampValue StateOf(EquipmentRow r)
        {
            switch (r.State)
            {
                case EquipState.Offline: return new ApcLampValue(StatusKind.Stop, "끊김");
                case EquipState.Stopped: return new ApcLampValue(StatusKind.Alarm, "정지");
                case EquipState.Idle: return HasLot(r) ? new ApcLampValue(StatusKind.Warn, "전송 필요") : new ApcLampValue(StatusKind.Stop, "대기");
            }
            if (r.TargetMismatch) return new ApcLampValue(StatusKind.Warn, "시간 불일치");
            if (r.PrepareNextLot) return new ApcLampValue(StatusKind.Warn, "운전 · LOT 준비");
            if (r.State == EquipState.Sent) return new ApcLampValue(StatusKind.Info, "전송됨");
            return new ApcLampValue(StatusKind.Run, r.State == EquipState.Run ? "운전" : "완료");
        }

        private void StyleRow(DataGridViewRow row, EquipmentRow r)
        {
            if (r.TargetMismatch) Emphasize(row.Cells["target"], StatusKind.Alarm);
            if (r.PrepareNextLot) Emphasize(row.Cells["remain"], StatusKind.Warn);
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        // ---- 라인 전체 판정판 ----

        private void ShowLineVerdict()
        {
            var alarm = new List<string>(); var warn = new List<string>(); var stop = new List<string>();
            string alarmDetail = "";
            int run = 0, done = 0;
            for (int b = 0; b < _blocks.Count; b++)
            {
                foreach (var r in _source.GetRows(b))
                {
                    string name = ShortName(r.Name);
                    if (r.State == EquipState.Stopped) { alarm.Add(name); alarmDetail = "운전 중 멈춤 · 현재 " + TimeText.Format(r.ElapsedMinutes) + " / 목표 " + TimeText.Format(r.TargetMinutes); }
                    else if (r.State == EquipState.Offline) stop.Add(name);
                    else if (r.TargetMismatch) warn.Add(name);
                    if (r.State == EquipState.Run) run++;
                    if (r.State == EquipState.Done) done++;
                }
            }
            if (alarm.Count > 0) Verdict(StatusKind.Alarm, alarm, " 정지", "정지 ", alarmDetail);
            else if (warn.Count > 0) Verdict(StatusKind.Warn, warn, " 시간 불일치", "시간 불일치 ", "CT 설정값이 운전목표시간과 다름 · 다시 전송");
            else if (stop.Count > 0) Verdict(StatusKind.Stop, stop, " 통신 끊김", "통신 끊김 ", "");
            else { _judge.Status = StatusKind.Run; _judge.Text = "이상 없음"; _judge.SubText = "운전 " + run + "대 · 완료 " + done + "대"; }
        }

        private void Verdict(StatusKind kind, List<string> names, string one, string many, string detail)
        {
            _judge.Status = kind;
            if (names.Count == 1) { _judge.Text = names[0] + one; _judge.SubText = detail.Length > 0 ? detail : "통신 확인 필요"; return; }
            _judge.Text = many + names.Count + "대";
            _judge.SubText = names.Count == 2 ? names[0] + " · " + names[1] : names[0] + " 외 " + (names.Count - 1) + "대";
        }

        private static string ShortName(string name)
        {
            int cut = name.IndexOf("ST-", StringComparison.Ordinal);
            return cut > 0 ? name.Substring(cut) : name;
        }

        // ---- 표 ----

        private ApcGrid NewGrid(int block)
        {
            var g = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToResizeColumns = false, FillRows = true };
            bool high = _blocks[block].SlotCount > HighSpeedSlotsPerLine;
            Col(g, "no", "No", 45);
            var name = g.Columns[g.Columns.Add("name", "설비명칭")];
            name.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            name.MinimumWidth = S(180);
            name.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            for (int c = 0; c < 2; c++)
            {
                Col(g, "spec" + c, "SPEC", 240).Tag = c;
                Col(g, "lot" + c, "LOT No", 135).Tag = c;
                Col(g, "barrel" + c, "바렐", 55).Tag = c;
            }
            Col(g, "rpm", "RPM", 70);
            Col(g, "target", "운전목표 (시:분)", 125);
            Col(g, "elapsed", "현재운전 (시:분)", 125);
            Col(g, "remain", "잔여 (시:분)", 105);
            g.Columns.Add(new ApcIconColumn { Name = "send", HeaderText = "전송", IconName = "icon_play", Width = S(55), SortMode = DataGridViewColumnSortMode.NotSortable });
            g.Columns.Add(new ApcIconColumn { Name = "reset", HeaderText = "초기화", IconName = "icon_reset", Width = S(65), SortMode = DataGridViewColumnSortMode.NotSortable });
            g.Columns.Add(new ApcLampColumn { Name = "state", HeaderText = "상태" });
            foreach (DataGridViewColumn c in g.Columns)
            {
                c.SortMode = DataGridViewColumnSortMode.NotSortable;
                if (c != name && !(c is ApcIconColumn) && !(c is ApcLampColumn)) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            g.AddColumnGroup(high ? "B1 · B3" : "B1", 2, 4);
            g.AddColumnGroup(high ? "B2 · B4" : "B2", 5, 7);
            g.CellClick += GridCellClick;
            g.SelectionChanged += (s, e) => UpdateInputButton();
            return g;
        }

        private static DataGridViewColumn Col(ApcGrid g, string name, string header, int width)
        {
            var c = g.Columns[g.Columns.Add(name, header)];
            c.Width = S(width);
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            return c;
        }

        private int SelectedEquipment()
        {
            if (_grid == null || _grid.CurrentRow == null) return -1;
            var tag = _grid.CurrentRow.Tag as int[];
            return tag == null ? -1 : tag[0];
        }

        private void SelectEquipment(int index)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var tag = row.Tag as int[];
                if (tag != null && tag[0] == index && tag[1] == 0) { _grid.CurrentCell = row.Cells[1]; return; }
            }
        }

        private void UpdateInputButton()
        {
            int i = SelectedEquipment();
            if (i < 0 || _rows == null || i >= _rows.Count) { _input.Enabled = false; _inputReason.Text = "표에서 설비를 선택하세요"; return; }
            string blocked = LotInputBlockedReason(_rows[i]);
            _input.Enabled = blocked == null;
            _inputReason.Text = blocked ?? "";
        }

        private static string LotInputBlockedReason(EquipmentRow r)
        {
            if (r.State == EquipState.Run) return "운전 중 · LOT 변경 불가";
            if (r.State == EquipState.Offline) return "통신 끊김 · LOT 입력 불가";
            return null;
        }

        private void GridCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var tag = _grid.Rows[e.RowIndex].Tag as int[];
            if (tag == null) return;
            var col = _grid.Columns[e.ColumnIndex];
            var r = _rows[tag[0]];
            if (col is ApcIconColumn)
            {
                if (!ApcIconColumn.IsEnabled(_grid[e.ColumnIndex, e.RowIndex])) return;
                if (col.Name == "send") Send(tag[0]); else Reset(tag[0]);
                return;
            }
            if (col.Name.StartsWith("spec") || col.Name.StartsWith("lot") || col.Name.StartsWith("barrel"))
            {
                string blocked = LotInputBlockedReason(r);
                if (blocked != null) { ApcDialog.Warn(FindForm(), r.Name + "\n" + blocked); return; }
                OpenLotInput(tag[0], tag[1] * 2 + (int)col.Tag);
            }
        }

        // ---- 동작 ----

        private void Send(int index)
        {
            string problem = _source.Send(Block, index);
            if (problem != null) { ApcDialog.Warn(FindForm(), problem); return; }
            Reload();
        }

        private void Reset(int index)
        {
            var r = _rows[index];
            if (r.State == EquipState.Run || r.State == EquipState.Stopped) { ResetRunning(index, r); return; }
            if (!ApcDialog.Confirm(FindForm(), r.Name + "\n입력한 LOT과 전송한 시간을 지웁니다.\n초기화할까요?")) return;
            _source.Reset(Block, index);
            Reload();
        }

        /// <summary>운전·정지 중 초기화: 관리자 비밀번호 + 사유(ResetRunningDialog) → 기록과 함께 초기화.</summary>
        private void ResetRunning(int index, EquipmentRow r)
        {
            string progress = TimeText.Format(r.ElapsedMinutes) + " / " + TimeText.Format(r.TargetMinutes);
            using (var dlg = new ResetRunningDialog(r.Name, r.State == EquipState.Run ? "운전" : "정지", progress, _source.CheckAdminPassword))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ResetRunning(Block, index, dlg.Reason);
            }
            Reload();
        }

        private void OpenLotInput(int index, int focusSlot)
        {
            var r = _rows[index];
            using (var dlg = new LotInputDialog(r.Name, r.Slots, lot => _source.LookupLot(lot, r.Name), focusSlot))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SetLots(Block, index, dlg.Inputs, dlg.TargetMinutes);
            }
            Reload();
        }

        private void OpenSettings()
        {
            using (var ask = new AdminPasswordDialog())
            {
                if (ask.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (!_source.CheckAdminPassword(ask.Password)) { ApcDialog.Warn(FindForm(), "비밀번호가 틀렸습니다."); return; }
            }
            using (var dlg = new SettingsDialog(_source.GetSettings(), b => _source.TryConnect(b)))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK) _source.SaveSettings(dlg.Result, dlg.NewPassword);
            }
        }
    }
}
