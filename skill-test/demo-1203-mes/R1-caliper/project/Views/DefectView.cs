using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>⑤ 불량·재작업: 미처리 불량 판정판 → 불량 등록(Primary, 고른 행) → 미처리 목록 → 오늘 처리 이력. 재작업 처분은 반장 승인 dialog까지 이어진다.</summary>
    internal sealed class DefectView : MesView
    {
        private const int OpenRows = 3;
        private readonly ApcGrid _open = NewGrid();
        private readonly ApcGrid _done = NewGrid();
        private readonly ApcButton _register = Button("불량 등록", ApcButtonVariant.Primary, 160);
        private readonly Label _registerReason = Caption("");
        private readonly System.Collections.Generic.List<DefectRecord> _openList;

        public DefectView() : this(new SampleMainViewSource()) { }

        public DefectView(IMainViewSource source) : base("불량·재작업", source)
        {
            var all = source.Defects();
            _openList = all.Where(d => d.Disposition.Length == 0).ToList();

            var judge = new ApcJudgePanel { Dock = DockStyle.Fill };
            if (_openList.Count == 0) { judge.Text = "미처리 불량 없음"; judge.Status = StatusKind.Run; judge.SubText = "처분이 필요한 시리얼이 없습니다"; }
            else
            {
                var first = _openList[0];
                judge.Text = "미처리 불량 " + _openList.Count + "건"; judge.Status = StatusKind.Alarm;
                judge.SubText = first.Serial + " · " + first.Process + " " + first.Item + " " + first.Value;
            }

            BuildGrid(_open, "발생 시각", "상태");
            BuildGrid(_done, "발생 시각", "처분");
            foreach (var d in _openList) _open.Rows.Add(new ApcLampValue(StatusKind.Alarm, "미처리"), d.WorkOrder, d.Serial, d.Process, d.Item, d.Value, Rules.Time(d.At));
            foreach (var d in all.Where(x => x.Disposition.Length > 0))
                _done.Rows.Add(new ApcLampValue(d.Disposition == "폐기" ? StatusKind.Stop : StatusKind.Info, d.Disposition), d.WorkOrder, d.Serial, d.Process, d.Item, d.Value, Rules.Time(d.At));

            _open.ClearInitialSelection = false;
            _register.Click += (s, e) => Register();
            _open.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Register(); };
            _open.SelectionChanged += (s, e) => UpdateRegister();
            if (_open.Rows.Count > 0) _open.CurrentCell = _open.Rows[0].Cells[1];
            UpdateRegister();

            Body.Controls.Add(Titled("오늘 처리 이력", _done));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(OpenRows)), new Control[] { Titled("미처리 불량", _open) }));
            Body.Controls.Add(Row(_register, _registerReason));
            Body.Controls.Add(Columns(S(88), new Control[] { judge }));
            AddOrderHeader();
        }

        private static void BuildGrid(ApcGrid grid, string timeHeader, string stateHeader)
        {
            grid.Columns.Add(new ApcLampColumn { HeaderText = stateHeader });
            grid.Columns.Add("wo", "작업지시");
            grid.Columns.Add("serial", "시리얼");
            grid.Columns.Add("process", "공정");
            grid.Columns.Add("item", "NG 항목");
            grid.Columns.Add("value", "측정값");
            grid.Columns.Add("at", timeHeader);
            FillShortColumns(grid);
        }

        private void UpdateRegister()
        {
            _register.Enabled = _open.CurrentRow != null;
            _registerReason.Text = _register.Enabled ? "" : _openList.Count == 0 ? "미처리 불량 없음" : "미처리 불량 행을 고르세요";
        }

        private void Register()
        {
            if (_open.CurrentRow == null) return;
            var defect = _openList[_open.CurrentRow.Index];
            using (var dlg = new DefectRegisterDialog(defect) { WorkerName = Source.WorkerName })
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (dlg.Disposition == "재작업")
                {
                    using (var approval = new ReworkApprovalDialog(defect.Serial, defect.Process) { WorkerName = Source.WorkerName })
                        if (approval.ShowDialog(FindForm()) != DialogResult.OK)
                        {
                            ApcDialog.Warn(FindForm(), "반장 승인이 없어 재작업 처분을 확정하지 않았습니다 · " + defect.Serial);
                            return;
                        }
                }
                ApcDialog.Alert(FindForm(), defect.Serial + " 처분 확정 · " + dlg.DefectType + " · " + dlg.Disposition);   // 실제로는 source에 기록하고 두 표를 다시 읽는다
            }
        }
    }
}
