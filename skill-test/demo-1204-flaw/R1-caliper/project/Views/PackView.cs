using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// ⑥ 포장: 판정판(스캔 결과·거부 이유) → 스캔 + [박스 마감] Primary → 집계 카드 → 현재 박스 12칸.
    /// 빈 박스 라벨(BX-)로 박스를 열고 OP30 OK 시리얼만 담는다. 12개가 차면(또는 작업지시 마지막 박스) 마감 dialog.
    /// </summary>
    internal sealed class PackView : CaliperView
    {
        private const string BoxPrefix = "BX-";
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan;
        private readonly ApcButton _close = Button("박스 마감", ApcButtonVariant.Primary, 130);
        private readonly Label _reason = ReasonCaption();
        private readonly SlotBoard _board = new SlotBoard(Judges.BoxCapacity);
        private readonly ApcValueCard _closed = Card("마감 박스", "개"), _filled = Card("현재 박스", "/ 12"), _packed = Card("오늘 포장", "EA"), _waiting = Card("포장 대기", "EA");
        private readonly Panel _boardCell;
        private readonly List<string> _serials;
        private readonly string _boxNo;

        public PackView() : this(new SampleMainViewSource()) { }

        public PackView(IMainViewSource source) : base("포장", source)
        {
            _scan = NewScan(320, OnScanned);
            _serials = source.CurrentBox.Serials.ToList();
            _boxNo = source.CurrentBox.No;
            var counts = source.Counts();
            _closed.Value = Judges.Qty(source.ClosedBoxes);
            _packed.Value = Judges.Qty(counts.Packed);
            _waiting.Value = Judges.Qty(counts.Op30Ok - counts.Packed);
            foreach (var c in new[] { _closed, _filled, _packed, _waiting }) c.Status = StatusKind.Run;

            _boardCell = Titled("현재 박스 " + _boxNo, _board);
            Body.Controls.Add(_boardCell);
            Body.Controls.Add(Columns(S(130), new Control[] { _closed, _filled, _packed, _waiting }));
            Body.Controls.Add(Row(Caption("시리얼 · 박스"), _scan, _close, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            AddHeader(5);

            _close.Click += (s, e) => CloseBox();
            ShowBox();
            // 샘플 시작 상태: 직전에 스캔한 시리얼이 누설 NG로 거부된 상태 — 거부된 코드는 스캔 칸에 남는다.
            _scan.Text = "CP2-261203-0138";
            ShowRejected(source.PackGate("CP2-261203-0138"));
        }

        private string PrinterProblem()
        {
            var p = Source.Equipment().FirstOrDefault(e => e.Name.Contains("프린터") && e.Status == StatusKind.Alarm);
            return p == null ? "" : "프린터 " + p.StateWord;
        }

        private bool LastBoxOfOrder() { return Source.CurrentOrder != null && Source.CurrentOrder.Good >= Source.CurrentOrder.Qty; }

        private void ShowBox()
        {
            _board.SetSerials(_serials.ToArray());
            _filled.Value = _serials.Count.ToString();
            string note = "";
            if (_serials.Count < Judges.BoxCapacity && !LastBoxOfOrder()) note = _serials.Count + "/" + Judges.BoxCapacity;
            string printer = PrinterProblem();
            if (printer.Length > 0) note += (note.Length > 0 ? " · " : "") + printer;
            _close.Enabled = note.Length == 0;
            _reason.Text = note;
        }

        private void ShowRejected(Gate gate)
        {
            _judge.Status = StatusKind.Warn;
            _judge.Text = "포장 불가";
            _judge.SubText = gate.Reason;
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            if (code.StartsWith(BoxPrefix, StringComparison.Ordinal))
            {
                e.Accepted = false;
                ShowRejected(Gate.Block("열린 박스 " + _boxNo + " 먼저 마감"));
                WarnAfterScan("열린 박스 " + _boxNo + "를 먼저 마감하세요.");
                return;
            }
            var gate = Source.PackGate(code);
            if (!gate.Allowed)
            {
                e.Accepted = false;
                ShowRejected(gate);
                WarnAfterScan(gate.Reason + " · " + code);
                return;
            }
            if (_serials.Count >= Judges.BoxCapacity)
            {
                e.Accepted = false;
                ShowRejected(Gate.Block("박스가 찼습니다 · 마감하세요"));
                return;
            }
            _serials.Add(code);
            ShowBox();
            _judge.Status = StatusKind.Run;
            _judge.Text = "담음";
            _judge.SubText = _boxNo + " · " + _serials.Count + "/" + Judges.BoxCapacity;
            _scan.Clear();
        }

        private void CloseBox()
        {
            var box = new PackBox(_boxNo, _serials.ToArray());
            var order = Source.CurrentOrder;
            using (var dlg = new BoxCloseDialog(box, order == null ? "" : order.PartNo, LastBoxOfOrder(), PrinterProblem()))
                dlg.ShowDialog(FindForm());
        }
    }
}
