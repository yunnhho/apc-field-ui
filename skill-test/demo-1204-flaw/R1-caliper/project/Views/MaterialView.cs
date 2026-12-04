using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// ② 자재 투입: 자재 상태 판정판 → LOT 스캔 + [LOT 교체] Primary(표에서 고른 자재) → BOM 4종 현재 LOT 표 → 투입·거부 이력.
    /// 스캔 거부(BOM 외 품번·유효기간·선입선출)는 경고창과 이력의 사유 글로 남는다.
    /// </summary>
    internal sealed class MaterialView : CaliperView
    {
        private const string NoSelection = "교체할 자재를 표에서 고르세요";
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan;
        private readonly ApcButton _replace = Button("LOT 교체", ApcButtonVariant.Primary, 130);
        private readonly Label _reason = ReasonCaption();
        private readonly ApcGrid _lots = NewGrid(), _history = NewGrid("reason");

        public MaterialView() : this(new SampleMainViewSource()) { }

        public MaterialView(IMainViewSource source) : base("자재 투입", source)
        {
            _scan = NewScan(320, OnScanned);
            BuildLots();
            BuildHistory();

            Body.Controls.Add(Titled("투입 · 거부 이력", _history));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4)), new Control[] { Titled("현재 투입 LOT (BOM 4종)", _lots) }));
            Body.Controls.Add(Row(Caption("자재 LOT"), _scan, _replace, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            AddHeader(1);

            var gate = source.MaterialGate();
            _scan.Enabled = gate.Allowed;
            ShowJudge(gate);
            _replace.Click += (s, e) => Replace();
            _lots.SelectionChanged += (s, e) => ShowReplaceState();
            ShowReplaceState();
        }

        private void ShowJudge(Gate gate)
        {
            if (!gate.Allowed) { _judge.Status = StatusKind.Stop; _judge.Text = "투입 불가"; _judge.SubText = gate.Reason; return; }
            var worst = Source.LoadedLots().OrderByDescending(l => (int)Rank(l)).First();
            StatusKind kind = Judges.Remaining(worst.Remaining);
            _judge.Status = kind;
            if (kind == StatusKind.Run) { _judge.Text = "자재 투입 완료"; _judge.SubText = "BOM 4종 모두 투입 · 조립 가능"; return; }
            _judge.Text = worst.Name + (kind == StatusKind.Alarm ? " 소진" : " 잔량 부족");
            _judge.SubText = worst.Lot + " · 잔량 " + Judges.Qty(worst.Remaining) + "개";
        }

        private static int Rank(LotState l)
        {
            StatusKind k = Judges.Remaining(l.Remaining);
            return k == StatusKind.Alarm ? 2 : k == StatusKind.Warn ? 1 : 0;
        }

        private void BuildLots()
        {
            _lots.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _lots.Columns.Add("name", "자재");
            _lots.Columns.Add("code", "품번");
            _lots.Columns.Add("lot", "현재 LOT");
            _lots.Columns.Add("rem", "잔량(개)");
            _lots.Columns.Add("per", "소요(개/EA)");
            _lots.Columns.Add("at", "투입 시각");
            _lots.Columns.Add("exp", "유효기간");
            FinishColumns(_lots);
            var bom = Source.Bom(Source.CurrentOrder.No);
            foreach (var l in Source.LoadedLots())
            {
                StatusKind k = Judges.Remaining(l.Remaining);
                int row = _lots.Rows.Add(new ApcLampValue(k, Judges.RemainingWord(l.Remaining)), l.Name, l.Code, l.Lot,
                    Judges.Qty(l.Remaining), bom.First(b => b.Code == l.Code).PerUnit, Judges.Time(l.LoadedAt), Judges.Date(l.Expires));
                if (k != StatusKind.Run) MarkBad(_lots.Rows[row].Cells[4], k);
            }
        }

        private void BuildHistory()
        {
            _history.Columns.Add("time", "시각");
            _history.Columns.Add("scan", "스캔한 LOT");
            _history.Columns.Add("mat", "자재");
            _history.Columns.Add(new ApcLampColumn { HeaderText = "결과" });
            _history.Columns.Add("reason", "내용");
            FinishColumns(_history);
            foreach (var e in Source.LotHistory())
                _history.Rows.Add(Judges.Time(e.At), e.Scan, e.Material, new ApcLampValue(e.Status, e.Result), e.Reason);
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            var result = Source.TryLoadLot(code);
            e.Accepted = result.Status == StatusKind.Run;
            _history.Rows.Insert(0, Judges.Time(DateTime.Now), code, result.Material, new ApcLampValue(result.Status, result.Result), result.Reason);
            if (!e.Accepted) WarnAfterScan(result.Reason + " · " + code);
        }

        private void ShowReplaceState()
        {
            bool picked = _lots.CurrentRow != null;
            _replace.Enabled = picked;
            _reason.Text = picked ? "" : NoSelection;
        }

        private void Replace()
        {
            if (_lots.CurrentRow == null) return;
            string code = (string)_lots.CurrentRow.Cells[2].Value;
            var lot = Source.LoadedLots().First(l => l.Code == code);
            using (var dlg = new LotReplaceDialog(lot))
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), lot.Lot + " 잔량을 반납으로 기록하고 " + dlg.NewLot + "를 투입했습니다.");
        }
    }
}
