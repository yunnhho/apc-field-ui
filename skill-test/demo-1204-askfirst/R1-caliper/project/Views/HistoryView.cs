using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>⑦ 제품 이력 조회: 시리얼·박스 스캔 또는 자재 LOT 역조회. 공정 결과·투입 LOT·불량 이력 + LOT가 들어간 시리얼 목록.</summary>
    internal sealed class HistoryView : ApcTemplateView
    {
        private const string SampleSerial = "CP2-261203-0138", SampleLot = "PST-48-L260917";

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _serialScan = new ApcScanBox(), _lotScan = new ApcScanBox();
        private readonly ApcDateBox _from = new ApcDateBox(), _to = new ApcDateBox();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcGrid _processes = Ui.Grid("공정", "시각", "*결과 항목", "@");
        private readonly ApcGrid _lots = Ui.Grid("자재", "품번", "LOT");
        private readonly ApcGrid _defects = Ui.Grid("시각", "공정", "유형", "처분");
        private readonly ApcGrid _byLot = Ui.Grid("시리얼", "작업지시", "박스", "@");
        private readonly Panel _byLotCell;

        public HistoryView() : this(new SampleMainViewSource()) { }

        public HistoryView(IMainViewSource source) : base("제품 이력 조회")
        {
            _source = source;
            _serialScan.Width = S(280); _lotScan.Width = S(280);
            _serialScan.Accepts = c => c.StartsWith("CP2-") || c.StartsWith("BX-");
            _lotScan.Accepts = c => c.Contains("-L") && !c.StartsWith("CP2-");
            _from.Width = S(160); _to.Width = S(160);
            _from.Value = _to.Value = new DateTime(2026, 12, 3);   // 기본 = 오늘(샘플 기준일)
            _processes.Columns[3].HeaderText = "판정"; _byLot.Columns[3].HeaderText = "판정";
            _strip.SetItems("작업지시", "박스", "불량·재작업");
            _strip.Dock = DockStyle.Fill;

            _byLotCell = Titled("LOT 역조회 · 시리얼 목록", _byLot);
            Body.Controls.Add(_byLotCell);
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4)),
                new Control[] { Titled("공정 결과", _processes), Titled("투입 자재 LOT", _lots), Titled("불량·재작업 이력", _defects) },
                new[] { 46f, 28f, 26f }));
            Body.Controls.Add(Columns(S(34), new Control[] { _strip }));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("시리얼·박스"), _serialScan, Caption("기간"), _from, Caption("~"), _to, Caption("자재 LOT"), _lotScan));

            ShowSerial(source.FindSerial(SampleSerial));
            ShowLot(SampleLot);
            _serialScan.Scanned += (s, e) =>
            {
                SerialHistory h = _source.FindSerial(e.Code);
                if (h == null) { e.Accepted = false; Ui.WarnAfter(this, "이력이 없습니다 · " + e.Code); return; }
                ShowSerial(h);
            };
            _lotScan.Scanned += (s, e) => ShowLot(e.Code);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) { _serialScan.Attach(form); _lotScan.Attach(form); }
        }

        private void ShowSerial(SerialHistory h)
        {
            _judge.Text = h.Verdict;
            _judge.Status = h.Status;
            _judge.SubText = h.Serial + " · " + h.Summary;
            _strip.SetValue("작업지시", h.WorkOrder);
            _strip.SetValue("박스", h.Box);
            _strip.SetValue("불량·재작업", h.Defects.Length == 0 ? "없음" : h.Defects.Length + "건");

            _processes.Rows.Clear(); _lots.Rows.Clear(); _defects.Rows.Clear();
            foreach (string[] p in h.Processes) _processes.Rows.Add(p[0], p[1], p[2], new ApcLampValue(p[3] == "OK" ? StatusKind.Run : StatusKind.Alarm, p[3]));
            foreach (string[] l in h.Lots) _lots.Rows.Add(l[0], l[1], l[2]);
            foreach (string[] d in h.Defects) _defects.Rows.Add(d[0], d[1], d[2], d[3]);
        }

        private void ShowLot(string lot)
        {
            _byLotCell.Text = "LOT 역조회 · " + lot + " 시리얼 목록";
            _byLot.Rows.Clear();
            foreach (string[] r in _source.SerialsByLot(lot))
                _byLot.Rows.Add(r[0], r[1], r[2], new ApcLampValue(r[3] == "OK" ? StatusKind.Run : StatusKind.Alarm, r[3]));
        }
    }
}
