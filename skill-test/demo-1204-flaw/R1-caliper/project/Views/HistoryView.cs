using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// ⑦ 제품 이력 조회: 시리얼·박스·자재 LOT 스캔(또는 입력 후 Enter) + 기간 → 시리얼 목록 → 고른 시리얼의 공정·자재 LOT·불량 이력,
    /// 자재 LOT를 고르면(또는 LOT를 스캔하면) 그 LOT가 들어간 시리얼 목록(클레임 대응).
    /// </summary>
    internal sealed class HistoryView : CaliperView
    {
        private const int StepRows = 3, LotRows = 4;
        private readonly ApcScanBox _scan;
        private readonly ApcDateBox _from = new ApcDateBox(), _to = new ApcDateBox();
        private readonly ApcGrid _list = NewGrid(), _steps = NewGrid("result"), _lots = NewGrid(), _defects = NewGrid(), _reverse = NewGrid();
        private readonly ApcInfoStrip _info = new ApcInfoStrip { Dock = DockStyle.None };
        private readonly Panel _reverseCell;

        public HistoryView() : this(new SampleMainViewSource()) { }

        public HistoryView(IMainViewSource source) : base("제품 이력 조회", source)
        {
            _scan = NewScan(300, OnScanned);
            var today = source.CurrentOrder != null ? source.CurrentOrder.Due : DateTime.Today;
            _from.Value = today;
            _to.Value = today;
            _from.Width = _to.Width = S(160);
            var search = Button("기간 조회", ApcButtonVariant.Primary, 120);
            _info.SetItems("작업지시", "박스", "최종 상태");
            _info.Width = S(560);

            BuildList();
            _steps.Columns.Add("op", "공정");
            _steps.Columns.Add("time", "시각");
            _steps.Columns.Add("result", "결과");
            FinishColumns(_steps);
            _lots.Columns.Add("mat", "자재");
            _lots.Columns.Add("lot", "자재 LOT");
            FinishColumns(_lots);
            _defects.Columns.Add("time", "시각");
            _defects.Columns.Add("type", "유형 · 공정");
            _defects.Columns.Add("disp", "처분");
            FinishColumns(_defects);
            _reverse.Columns.Add("serial", "시리얼");
            FinishColumns(_reverse);

            var right = new Panel { Dock = DockStyle.Fill, BackColor = System.Drawing.Color.Transparent };
            _reverseCell = Titled("LOT 역조회", _reverse);
            right.Controls.Add(_reverseCell);
            right.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(LotRows)), new Control[] { Titled("들어간 자재 LOT", _lots), Titled("불량 · 재작업 이력", _defects) }, new[] { 55f, 45f }));
            right.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(StepRows)), new Control[] { Titled("공정 결과", _steps) }));
            right.Controls.Add(Row(_info));

            Body.Controls.Add(FillColumns(new Control[] { Titled("조회 결과", _list), right }, new[] { 38f, 62f }));
            Body.Controls.Add(Row(Caption("시리얼 · 박스 · LOT"), _scan, Caption("기간"), _from, Caption("~"), _to, search));
            AddHeader(6);

            search.Click += (s, e) => Search(_scan.Text.Trim());
            _list.ClearInitialSelection = false;
            _lots.ClearInitialSelection = false;
            Search("");
            _list.SelectionChanged += (s, e) => ShowDetail();
            _lots.CurrentCellChanged += (s, e) => LookupSelectedLot();
            ShowDetail();
        }

        private void BuildList()
        {
            _list.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _list.Columns.Add("serial", "시리얼");
            _list.Columns.Add("time", "시각");
            _list.Columns.Add("box", "박스");
            FinishColumns(_list);
        }

        private void Search(string key)
        {
            if (_from.Value.Date > _to.Value.Date) { ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다."); return; }
            _list.Rows.Clear();
            foreach (var r in Source.SearchSerials(key, _from.Value, _to.Value))
                _list.Rows.Add(new ApcLampValue(r.Status, r.Verdict), r.Serial, Judges.Time(r.At), r.Box);
            if (_list.Rows.Count > 0) _list.CurrentCell = _list.Rows[0].Cells[1];
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            bool lot = code.Contains("-L") && !code.StartsWith("CP2-", StringComparison.Ordinal);
            bool known = code.StartsWith("CP2-", StringComparison.Ordinal) || code.StartsWith("BX-", StringComparison.Ordinal) || lot;
            e.Accepted = known;
            if (!known) { WarnAfterScan("시리얼·박스·자재 LOT 바코드가 아닙니다: " + code); return; }
            if (lot) ShowReverse(code); else Search(code);
        }

        private string SelectedSerial()
        {
            return _list.CurrentRow == null ? null : (string)_list.CurrentRow.Cells[1].Value;
        }

        private void ShowDetail()
        {
            string serial = SelectedSerial();
            _steps.Rows.Clear(); _lots.Rows.Clear(); _defects.Rows.Clear();
            if (serial == null) return;
            var info = Source.SerialInfo(serial);
            _info.SetValue("작업지시", info[0]);
            _info.SetValue("박스", info[1]);
            _info.SetValue("최종 상태", info[2]);
            _info.Width = Math.Max(S(560), _info.PreferredWidth);
            foreach (var s in Source.SerialSteps(serial)) _steps.Rows.Add(s[0], s[1], s[2]);
            foreach (var l in Source.SerialLots(serial)) _lots.Rows.Add(l[0], l[1]);
            if (_lots.Rows.Count > 1) _lots.CurrentCell = _lots.Rows[1].Cells[1];   // 클레임 대응: 고른 LOT의 역조회가 바로 보이게
            foreach (var d in Source.SerialDefects(serial)) _defects.Rows.Add(d[0], d[1], d[2]);
        }

        private void LookupSelectedLot()
        {
            if (_lots.CurrentRow == null) return;
            ShowReverse((string)_lots.CurrentRow.Cells[1].Value);
        }

        private void ShowReverse(string lot)
        {
            var serials = Source.SerialsOfLot(lot);
            _reverse.Rows.Clear();
            foreach (var s in serials) _reverse.Rows.Add(s);
            _reverseCell.Text = "LOT 역조회 · " + lot + " · " + Judges.Qty(serials.Count) + "개";
        }
    }
}
