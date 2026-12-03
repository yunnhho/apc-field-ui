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
    /// 설비 1대의 칸(저속 2 · 고속 4)별 LOT 입력. LOT 칸에 스캔 → SAP 조회 → SPEC · 시간 · 결과 → 바렐번호(수기) → 다음 칸.
    /// 문제(SAP에 없음 · 레시피 없음 · 시간 다름 · 같은 LOT)는 바로 경고창, [확인]은 막히고 막힌 이유가 버튼 왼쪽에 보인다.
    /// LOT 입력란을 누르면 그 칸의 LOT · SPEC · 시간 · 결과가 지워진다(바렐번호는 남김). 결과는 Inputs / TargetMinutes.
    /// </summary>
    internal sealed class LotInputDialog : ApcForm
    {
        private const int ColLot = 2, ColBarrel = 3, ColTime = 4, ColResult = 5;

        private readonly ApcGrid _grid = new ApcGrid { ClearInitialSelection = false, EditMode = DataGridViewEditMode.EditOnEnter,
            SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = false, ScrollBars = ScrollBars.None };
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly Func<string, LotInfo> _lookup;
        private readonly LotInfo[] _lots;
        private readonly int _slotCount;
        private readonly ApcButton _ok = new ApcButton { Text = "확인", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private bool _clearing;

        // 샘플: 두 칸을 넣었는데 시간이 달라 막힌 상태(막힌 이유 표시 확인용)
        public LotInputDialog() : this("저속 연마기 ST-GR-01 (1열 1단)",
            new[] { new SlotValue("S3216X7R475K500NRINN02F", "B052611105614", "126"), new SlotValue("S2012X5R474K500NRENN03F", "B052611200201", "102") },
            lot => new SampleMainViewSource().LookupLot(lot, ""), 1) { }

        /// <param name="current">행에 이미 있는 칸 값(칸 수 = 블럭의 칸 수). 다시 열면 그대로 불러온다.</param>
        /// <param name="focusSlot">누른 칸(커서 위치). -1이면 첫 빈 칸</param>
        public LotInputDialog(string equipment, IList<SlotValue> current, Func<string, LotInfo> lookup, int focusSlot)
        {
            _lookup = lookup;
            _slotCount = current.Count;
            _lots = new LotInfo[_slotCount];
            SetupDialog("LOT 입력", 1000);

            _info.SetItems("설비", "운전목표시간");
            _info.SetValue("설비", equipment);
            AddContent(_info);

            int rowH = ApcTheme.Px(52), headH = ApcTheme.Px(40);
            _grid.RowTemplate.Height = rowH;
            _grid.ColumnHeadersHeight = headH;
            _grid.AllowUserToResizeColumns = false;
            Col("slot", "칸", 70, true).DefaultCellStyle.Font = ApcTheme.GetFont(FontStyle.Bold);
            Col("spec", "SPEC", 270, true);
            Col("lot", "LOT No (스캔)", 240, false).AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            Col("barrel", "바렐번호", 120, false);
            Col("time", "시간 (시:분)", 120, true);
            _grid.Columns.Add(new ApcLampColumn { Name = "result", HeaderText = "결과", Width = ApcTheme.Px(170) });
            foreach (DataGridViewColumn c in _grid.Columns)
            {
                c.SortMode = DataGridViewColumnSortMode.NotSortable;
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            for (int i = 0; i < _slotCount; i++)
            {
                var v = current[i];
                _lots[i] = v.Lot.Length == 0 ? null : _lookup(v.Lot);
                _grid.Rows.Add(SlotRules.Name(i), v.Spec, v.Lot, v.Barrel, "", null);
                ShowRow(i);
            }
            _grid.CellEndEdit += (s, e) => EndEdit(e.RowIndex, e.ColumnIndex);
            _grid.CellClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == ColLot) ClearLot(e.RowIndex); };
            _grid.Height = headH + rowH * _slotCount + 2;
            AddContent(_grid);

            _ok.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote();
            Refresh2();
            Shown += (s, e) =>
            {
                int row = focusSlot >= 0 ? focusSlot : FirstEmpty();
                _grid.CurrentCell = _grid.Rows[row].Cells[ColLot];
                _grid.Focus();
            };
        }

        public IList<SlotInput> Inputs { get; private set; }
        public int TargetMinutes { get; private set; }

        private string Cell(int row, int col) { return Convert.ToString(_grid.Rows[row].Cells[col].Value).Trim(); }

        private int FirstEmpty()
        {
            for (int i = 0; i < _slotCount; i++) if (Cell(i, ColLot).Length == 0) return i;
            return 0;
        }

        private IList<SlotInput> Collect(bool dummyBarrels)
        {
            var list = new List<SlotInput>();
            for (int i = 0; i < _slotCount; i++)
            {
                string barrel = Cell(i, ColBarrel);
                if (dummyBarrels && barrel.Length == 0) barrel = (i + 1).ToString();
                list.Add(new SlotInput(Cell(i, ColLot), barrel, _lots[i]));
            }
            return list;
        }

        private void EndEdit(int row, int col)
        {
            if (_clearing) return;
            if (col == ColLot) ScanLot(row);
            else if (col == ColBarrel) AfterBarrel(row);
        }

        private void ScanLot(int row)
        {
            string lot = Cell(row, ColLot);
            _lots[row] = lot.Length == 0 ? null : _lookup(lot);
            ShowRow(row);
            Refresh2();
            if (lot.Length == 0) return;
            int target;
            string problem = SlotRules.Check(Collect(true), out target);
            if (problem != null)
            {
                BeginInvoke(new Action(() => { ApcDialog.Warn(this, problem); _grid.CurrentCell = _grid.Rows[row].Cells[ColLot]; _grid.BeginEdit(true); }));
                return;
            }
            BeginInvoke(new Action(() => _grid.CurrentCell = _grid.Rows[row].Cells[ColBarrel]));   // 스캔의 Enter 뒤 같은 칸의 바렐번호로
        }

        private void AfterBarrel(int row)
        {
            string text = Cell(row, ColBarrel);
            int n;
            Refresh2();
            if (text.Length > 0 && (!int.TryParse(text, out n) || n < SlotRules.BarrelMin || n > SlotRules.BarrelMax))
            {
                BeginInvoke(new Action(() =>
                {
                    ApcDialog.Warn(this, SlotRules.Name(row) + " : 바렐번호는 " + SlotRules.BarrelMin + " ~ " + SlotRules.BarrelMax + " 숫자로 입력하십시오.");
                    _grid.Rows[row].Cells[ColBarrel].Value = "";
                    _grid.CurrentCell = _grid.Rows[row].Cells[ColBarrel];
                    Refresh2();
                }));
                return;
            }
            if (text.Length > 0 && row + 1 < _slotCount) BeginInvoke(new Action(() => _grid.CurrentCell = _grid.Rows[row + 1].Cells[ColLot]));
        }

        private void ClearLot(int row)
        {
            if (Cell(row, ColLot).Length == 0) return;
            _clearing = true;
            _lots[row] = null;
            _grid.Rows[row].Cells[ColLot].Value = "";
            ShowRow(row);
            _clearing = false;
            Refresh2();
        }

        private void ShowRow(int row)
        {
            var info = _lots[row];
            var r = _grid.Rows[row];
            bool has = Cell(row, ColLot).Length > 0;
            r.Cells[1].Value = info != null && info.Found ? info.Spec : "";
            r.Cells[ColTime].Value = info != null && info.Found ? TimeText.Format(info.TargetMinutes) : "";
            if (!has) r.Cells[ColResult].Value = null;
            else if (info == null || !info.Found) r.Cells[ColResult].Value = new ApcLampValue(StatusKind.Alarm, "SAP에 없음");
            else if (info.TargetMinutes <= 0) r.Cells[ColResult].Value = new ApcLampValue(StatusKind.Alarm, "레시피 없음");
            else r.Cells[ColResult].Value = new ApcLampValue(StatusKind.Run, "조회됨");
        }

        /// <summary>[확인] 가능 여부와 막힌 이유(버튼 왼쪽), 운전목표시간 표시. 같은 검사 함수를 [확인]도 쓴다.</summary>
        private void Refresh2()
        {
            int target;
            string problem = SlotRules.Check(Collect(false), out target);
            _ok.Enabled = problem == null;
            if (_note != null) _note.Text = problem ?? "";
            _info.SetValue("운전목표시간", TargetText());
        }

        /// <summary>조회된 칸의 시간이 하나면 그 시간, 서로 다르면 "칸마다 다름", 아직 조회 전이면 "—".</summary>
        private string TargetText()
        {
            int first = 0;
            foreach (var info in _lots)
            {
                if (info == null || !info.Found || info.TargetMinutes <= 0) continue;
                if (first == 0) first = info.TargetMinutes;
                else if (info.TargetMinutes != first) return "칸마다 다름";
            }
            return first == 0 ? "—" : TimeText.Format(first);
        }

        private void Confirm()
        {
            _grid.EndEdit();
            int target;
            var inputs = Collect(false);
            string problem = SlotRules.Check(inputs, out target);
            if (problem != null) { ApcDialog.Warn(this, problem); return; }
            Inputs = inputs;
            TargetMinutes = target;
            DialogResult = DialogResult.OK;
        }

        private DataGridViewColumn Col(string name, string header, int width, bool readOnly)
        {
            var c = _grid.Columns[_grid.Columns.Add(name, header)];
            c.Width = ApcTheme.Px(width);
            c.ReadOnly = readOnly;
            return c;
        }
    }
}
