using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>② 자재 투입: 자재 LOT 스캔 → 판정판(조립 가능 여부) → LOT 교체(Primary) → BOM 4종 현재 LOT·잔량 → 투입 이력.</summary>
    internal sealed class MaterialView : MesView
    {
        private readonly ApcScanBox _scan;
        private readonly ApcGrid _grid = NewGrid();
        private readonly ApcGrid _log = NewGrid();
        private readonly ApcButton _swap = Button("자재 LOT 교체", ApcButtonVariant.Primary, 160);

        public MaterialView() : this(new SampleMainViewSource()) { }

        public MaterialView(IMainViewSource source) : base("자재 투입", source)
        {
            var bom = source.Bom();
            bool started = source.CurrentOrder() != null;
            _scan = NewScan(320);
            _scan.Enabled = started;
            _scan.Scanned += (s, e) => e.Accepted = LoadLot(e.Code);
            var scanReason = Caption(started ? "" : "작업지시 시작 전");

            var judge = new ApcJudgePanel { Dock = DockStyle.Fill };
            ShowVerdict(judge, bom);

            BuildGrid(bom);
            BuildLog(source);
            _swap.Click += (s, e) => Swap();
            _swap.Enabled = false;
            var swapReason = Caption("교체할 자재 행을 고르세요");
            _grid.SelectionChanged += (s, e) =>
            {
                _swap.Enabled = _grid.CurrentRow != null && Selected().Lot.Length > 0;
                swapReason.Text = _grid.CurrentRow == null ? "교체할 자재 행을 고르세요" : _swap.Enabled ? "" : "투입된 LOT 없음";
            };
            _grid.ClearInitialSelection = false;
            int low = bom.ToList().FindIndex(b => Rules.Stock(b.Lot, b.Remaining) != StatusKind.Run);
            if (low >= 0) _grid.CurrentCell = _grid.Rows[low].Cells[1];

            Body.Controls.Add(Titled("투입 이력", _log));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4)), new Control[] { Titled("BOM 4종 현재 투입 LOT", _grid) }));
            Body.Controls.Add(Row(_swap, swapReason));
            Body.Controls.Add(Columns(S(88), new Control[] { judge }));
            Body.Controls.Add(Row(Caption("자재 LOT 스캔"), _scan, scanReason));
            AddOrderHeader();
        }

        /// <summary>판정판은 라인 전체를 말한다: 조립 막힘(미투입·소진) > 잔량 경고 > 정상.</summary>
        private static void ShowVerdict(ApcJudgePanel judge, System.Collections.Generic.IList<BomLine> bom)
        {
            var blocked = bom.FirstOrDefault(b => { var k = Rules.Stock(b.Lot, b.Remaining); return k == StatusKind.Stop || k == StatusKind.Alarm; });
            var low = bom.FirstOrDefault(b => Rules.Stock(b.Lot, b.Remaining) == StatusKind.Warn);
            if (blocked != null)
            {
                judge.Text = "조립 불가"; judge.Status = StatusKind.Alarm;
                judge.SubText = blocked.Lot.Length == 0 ? "자재 미투입 · " + blocked.Name : "잔량 0 · " + blocked.Name;
            }
            else if (low != null)
            {
                judge.Text = "조립 가능"; judge.Status = StatusKind.Warn;
                judge.SubText = "잔량 부족 · " + low.Name + " " + Rules.Count(low.Remaining) + "개";
            }
            else
            {
                judge.Text = "조립 가능"; judge.Status = StatusKind.Run; judge.SubText = "BOM 4종 투입됨";
            }
        }

        private void BuildGrid(System.Collections.Generic.IList<BomLine> bom)
        {
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("name", "자재");
            _grid.Columns.Add("code", "품번");
            _grid.Columns.Add("per", "소요(개/대)");
            _grid.Columns.Add("lot", "현재 투입 LOT");
            _grid.Columns.Add("rest", "잔량(개)");
            _grid.Columns.Add("at", "투입 시각");
            _grid.Columns.Add("exp", "유효기간");
            FillShortColumns(_grid);
            foreach (var b in bom)
            {
                var kind = Rules.Stock(b.Lot, b.Remaining);
                string word = kind == StatusKind.Stop ? "미투입" : kind == StatusKind.Alarm ? "소진" : kind == StatusKind.Warn ? "잔량 경고" : "정상";
                int row = _grid.Rows.Add(new ApcLampValue(kind, word), b.Name, b.Code, b.PerUnit, b.Lot,
                    b.Lot.Length == 0 ? "" : Rules.Count(b.Remaining), b.Lot.Length == 0 ? "" : Rules.Time(b.LoadedAt), b.Lot.Length == 0 ? "" : Rules.Date(b.ExpiryDate));
                if (kind == StatusKind.Warn || kind == StatusKind.Alarm)
                {
                    var cell = _grid.Rows[row].Cells[5];
                    cell.Style.ForeColor = ApcTheme.StatusText(kind);
                    cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
                }
            }
        }

        private void BuildLog(IMainViewSource source)
        {
            _log.Columns.Add("at", "시각");
            _log.Columns.Add("mat", "자재");
            _log.Columns.Add("lot", "LOT");
            var kind = _log.Columns[_log.Columns.Add("kind", "구분")];
            foreach (DataGridViewColumn c in _log.Columns) if (c != kind) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            kind.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            kind.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (var e in source.MaterialLog()) _log.Rows.Add(Rules.Time(e.At), e.Material, e.Lot, e.Kind);
        }

        private BomLine Selected()
        {
            string code = Convert.ToString(_grid.CurrentRow.Cells[2].Value);
            return Source.Bom().First(b => b.Code == code);
        }

        private bool LoadLot(string code)
        {
            string reason = Source.CheckMaterialScan(code);
            if (reason != null) { WarnAfterScan(reason); return false; }
            int at = code.IndexOf("-L", StringComparison.Ordinal);
            _log.Rows.Insert(0, Rules.Time(Source.Now()), code.Substring(0, at), code, "투입");   // 실제로는 source가 기록하고 BOM 표를 다시 읽는다
            return true;
        }

        private void Swap()
        {
            if (_grid.CurrentRow == null) return;
            using (var dlg = new MaterialSwapDialog(Selected()) { WorkerName = Source.WorkerName })
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), dlg.NewLot + " 투입 · 이전 LOT 잔량을 반납으로 기록했습니다.");
        }
    }
}
