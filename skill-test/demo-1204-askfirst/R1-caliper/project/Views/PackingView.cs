using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>⑥ 포장: 스캔(OP30 OK만) → 현재 박스 12칸 + 오늘 마감 박스. 12개가 차면 박스 마감 dialog.</summary>
    internal sealed class PackingView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly SlotBoard _board = new SlotBoard { Dock = DockStyle.Fill };
        private readonly ApcButton _closeBox = Button("박스 마감", ApcButtonVariant.Primary, 130);
        private readonly Label _closeReason = Caption("");
        private readonly Panel _boardCell;

        public PackingView() : this(new SampleMainViewSource()) { }

        public PackingView(IMainViewSource source) : base("포장")
        {
            _source = source;
            _scan.Width = S(300);
            _scan.Accepts = c => c.StartsWith("CP2-") || c.StartsWith("BX-");
            var hint = Caption("OP30 OK 시리얼만 · 박스는 12개까지");

            _boardCell = Titled("현재 박스", _board);
            int closedBoxes = source.ClosedBoxes().Length, closedQty = closedBoxes * Spec.BoxSize;
            WorkProgress p = source.Progress();
            var cards = new[]
            {
                Card("오늘 마감 박스", "박스", closedBoxes.ToString()),
                Card("마감 수량", "EA", Spec.Qty(closedQty)),
                Card("포장 대기 양품", "EA", Spec.Qty(Math.Max(0, p.Good - p.Packed))),
                Card("양품 대비 포장", "%", p.Good == 0 ? "" : Spec.F1(100.0 * p.Packed / p.Good)),
            };

            Body.Controls.Add(_boardCell);
            Body.Controls.Add(Columns(S(130), new Control[] { cards[0], cards[1], cards[2], cards[3] }));
            Body.Controls.Add(Row(_closeBox, _closeReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("박스·시리얼"), _scan, hint));

            Reload();
            _scan.Scanned += OnScanned;
            _closeBox.Click += (s, e) => CloseBox();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string reject = e.Code.StartsWith("BX-") ? "열린 박스 " + _source.CurrentBox().No + " 있음 · 먼저 박스 마감" : _source.ScanPack(e.Code);
            if (reject != null) { e.Accepted = false; Ui.WarnAfter(this, reject); return; }
            Reload();
        }

        private void Reload()
        {
            BoxState box = _source.CurrentBox();
            int filled = box.Filled;
            _board.Show(box);
            _boardCell.Text = "현재 박스 " + box.No;

            bool full = filled == Spec.BoxSize;
            WorkProgress p = _source.Progress();
            bool last = p.Good >= p.Ordered && filled > 0;   // 작업지시 마지막 박스는 12개 미만으로 마감 가능
            _judge.Text = filled + " / " + Spec.BoxSize;
            _judge.Status = full ? StatusKind.Warn : StatusKind.Run;
            _judge.SubText = full ? box.No + " · 박스 마감" : box.No + " · " + (Spec.BoxSize - filled) + "칸 남음";
            _closeBox.Enabled = full || last;
            _closeReason.Text = _closeBox.Enabled ? "" : filled + " / " + Spec.BoxSize + " · " + (Spec.BoxSize - filled) + "칸 더 필요";
        }

        private static ApcValueCard Card(string title, string unit, string value)
        {
            return new ApcValueCard { Title = title, Unit = unit, Value = value, Status = StatusKind.Run, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        private void CloseBox()
        {
            BoxState box = _source.CurrentBox();
            using (var dlg = new BoxCloseDialog(box, _source.Current))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.CloseBox(dlg.Worker);
                Reload();
            }
        }
    }
}
