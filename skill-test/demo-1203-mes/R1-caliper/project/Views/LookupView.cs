using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>⑦ 제품 이력 조회: 시리얼·박스·자재 LOT + 기간 조회 → 고른 시리얼의 공정 결과·자재 LOT·불량 이력 → 자재 LOT 역조회.</summary>
    internal sealed class LookupView : MesView
    {
        private const string KindSerial = "제품 시리얼", KindBox = "박스 번호", KindLot = "자재 LOT";
        private readonly ApcComboBox _kind = new ApcComboBox();
        private readonly ApcScanBox _key;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcGrid _results = NewGrid();
        private readonly ApcGrid _process = NewGrid();
        private readonly ApcGrid _material = NewGrid();
        private readonly ApcGrid _trace = NewGrid();
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.Fill };
        private Panel _traceCell;

        public LookupView() : this(new SampleMainViewSource()) { }

        public LookupView(IMainViewSource source) : base("제품 이력 조회", source)
        {
            _kind.Items.AddRange(new object[] { KindSerial, KindBox, KindLot });
            _kind.SelectedIndex = 1;
            _kind.Width = S(160);
            _key = NewScan(300);
            _key.Text = "BX-0409";
            _key.Scanned += (s, e) => { SelectKindFor(e.Code); BeginInvoke((MethodInvoker)Search); };
            _from.Value = _to.Value = source.Now().Date;
            _from.Width = _to.Width = S(160);
            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            BuildGrids();
            _strip.SetItems("시리얼", "작업지시", "포장 박스", "불량·재작업");
            _results.ClearInitialSelection = false;
            _material.ClearInitialSelection = false;
            _results.SelectionChanged += (s, e) => ShowSelected();
            _material.CellClick += (s, e) => { if (e.RowIndex >= 0) ShowTrace(Convert.ToString(_material.Rows[e.RowIndex].Cells[1].Value)); };

            _traceCell = Titled("자재 LOT 역조회", _trace);
            Body.Controls.Add(FillColumns(new Control[] { Titled("조회 결과", _results), _traceCell }, new[] { 55f, 45f }));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4)), new Control[] { Titled("공정 결과", _process), Titled("투입 자재 LOT (행을 누르면 역조회)", _material) },
                new[] { 62f, 38f }));
            Body.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { _strip }));
            Body.Controls.Add(Row(Caption("조회 대상"), _kind, _key, Caption("기간"), _from, Caption("~"), _to, search));
            AddOrderHeader();
            Search();
        }

        private void BuildGrids()
        {
            _results.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _results.Columns.Add("serial", "시리얼");
            _results.Columns.Add("time", "시각");
            _results.Columns.Add("box", "박스");
            _results.Columns.Add("verdict", "결과");
            FillShortColumns(_results);

            _process.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _process.Columns.Add("op", "공정");
            _process.Columns.Add("time", "시각");
            _process.Columns.Add("result", "결과");
            var note = _process.Columns[_process.Columns.Add("note", "내용")];
            FillShortColumns(_process);
            note.FillWeight = 300;
            note.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            _material.Columns.Add("name", "자재");
            _material.Columns.Add("lot", "LOT");
            FillShortColumns(_material);

            _trace.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _trace.Columns.Add("serial", "시리얼");
            _trace.Columns.Add("time", "시각");
            _trace.Columns.Add("verdict", "결과");
            FillShortColumns(_trace);
        }

        private static StatusKind VerdictKind(string verdict)
        {
            return verdict.StartsWith("NG", StringComparison.Ordinal) ? StatusKind.Alarm : verdict == "OK" ? StatusKind.Run : StatusKind.Warn;
        }

        private void SelectKindFor(string code)
        {
            _kind.SelectedItem = code.StartsWith(Rules.SerialPrefix, StringComparison.Ordinal) ? KindSerial
                : code.StartsWith(Rules.BoxPrefix, StringComparison.Ordinal) ? KindBox : KindLot;
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date) { ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다."); return; }
            if (_key.Text.Trim().Length == 0) { ApcDialog.Warn(FindForm(), "시리얼·박스 번호·자재 LOT 중 하나를 스캔하거나 입력하세요."); return; }
            _results.Rows.Clear();
            foreach (var r in Source.SearchSerials(Convert.ToString(_kind.SelectedItem), _key.Text.Trim(), _from.Value, _to.Value))
                _results.Rows.Add(VerdictKind(r[3]), r[0], r[1], r[2], r[3]);
            int pick = 0;
            for (int i = 0; i < _results.Rows.Count; i++)
                if (Convert.ToString(_results.Rows[i].Cells[4].Value) != "OK") { pick = i; break; }
            if (_results.Rows.Count == 0) return;
            _results.CurrentCell = _results.Rows[pick].Cells[1];
            ShowSelected();   // 표 선택 이벤트는 창이 뜨기 전에는 오지 않을 수 있어 직접 부른다
        }

        private void ShowSelected()
        {
            if (_results.CurrentRow == null) return;
            var d = Source.GetSerial(Convert.ToString(_results.CurrentRow.Cells[1].Value));
            _strip.SetValue("시리얼", d.Serial);
            _strip.SetValue("작업지시", d.WorkOrder);
            _strip.SetValue("포장 박스", d.Box);
            _strip.SetValue("불량·재작업", d.Rework);
            _process.Rows.Clear();
            foreach (var p in d.Processes) _process.Rows.Add(VerdictKind(p[2]), p[0], p[1], p[2], p[3]);
            _material.Rows.Clear();
            foreach (var m in d.Materials) _material.Rows.Add(m[0], m[1]);
            if (_material.Rows.Count > 1) _material.CurrentCell = _material.Rows[1].Cells[0];   // 피스톤 LOT부터 역조회
            if (_material.Rows.Count > 0) ShowTrace(Convert.ToString(_material.Rows[1].Cells[1].Value));
        }

        private void ShowTrace(string lot)
        {
            _traceCell.Text = "자재 LOT 역조회 · " + lot;
            _trace.Rows.Clear();
            foreach (var r in Source.SerialsByLot(lot)) _trace.Rows.Add(VerdictKind(r[2]), r[0], r[1], r[2]);
        }
    }
}
