using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>⑥ 포장: 라벨·시리얼 스캔 → 판정판(칸 수) → 박스 마감(Primary) → 현재 박스 12칸 + 오늘 마감 박스.</summary>
    internal sealed class PackView : MesView
    {
        private readonly ApcScanBox _scan;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly SlotBoard _board = new SlotBoard { Dock = DockStyle.Fill };
        private readonly ApcButton _close = Button("박스 마감", ApcButtonVariant.Primary, 160);
        private readonly Label _closeReason = Caption("");
        private readonly Label _scanReason = Caption("");
        private readonly Panel _boardCell;
        private readonly List<string> _serials;
        private readonly string _boxNo;
        private readonly bool _lastBox;

        public PackView() : this(new SampleMainViewSource()) { }

        public PackView(IMainViewSource source) : base("포장", source)
        {
            var box = source.CurrentBox();
            _boxNo = box.BoxNo;
            _serials = new List<string>(box.Serials);
            var order = source.CurrentOrder();
            var p = source.Progress();
            _lastBox = order != null && p.Good >= order.Qty && p.Packed + _serials.Count >= p.Good;

            _scan = NewScan(320);
            _scan.Scanned += (s, e) => e.Accepted = Pack(e.Code);
            _close.Click += (s, e) => CloseBox(order);

            var closed = NewGrid();
            closed.Columns.Add(new ApcLampColumn { HeaderText = "라벨" });
            closed.Columns.Add("box", "박스");
            closed.Columns.Add("count", "수량(EA)");
            closed.Columns.Add("at", "마감 시각");
            FillShortColumns(closed);
            var boxes = source.ClosedBoxes();
            foreach (var b in boxes) closed.Rows.Add(new ApcLampValue(StatusKind.Run, "발행됨"), b[0], b[1], b[2]);

            _boardCell = Titled("현재 박스 " + _boxNo, _board);
            ShowBox();

            Body.Controls.Add(FillColumns(new Control[] { _boardCell, Titled("오늘 마감 박스 · " + boxes.Count + "개", closed) }, new[] { 62f, 38f }));
            Body.Controls.Add(Row(_close, _closeReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("박스·시리얼 스캔"), _scan, _scanReason));
            AddOrderHeader();
        }

        /// <summary>칸·판정판·마감 버튼·스캔 칸을 담긴 수에 맞춘다.</summary>
        private void ShowBox()
        {
            int count = _serials.Count;
            bool full = count >= Rules.BoxSize;
            _board.ShowSerials(_serials.ToArray());
            _judge.Text = count + " / " + Rules.BoxSize;
            _judge.Status = full ? StatusKind.Warn : StatusKind.Run;
            _judge.SubText = full ? _boxNo + " · 박스 마감 필요" : _boxNo + " · 다음 " + (count + 1) + "번 칸";
            string block = Rules.BoxCloseBlock(count, _lastBox);
            _close.Enabled = block == null;
            _closeReason.Text = block ?? "";
            _scan.Enabled = !full;
            _scanReason.Text = full ? "박스 " + count + " / " + Rules.BoxSize + " · 먼저 마감" : "";
        }

        private bool Pack(string code)
        {
            if (code.StartsWith(Rules.BoxPrefix, StringComparison.Ordinal))
            {
                WarnAfterScan("이미 열린 박스가 있습니다 · " + _boxNo + " (먼저 마감)");
                return false;
            }
            string reason = Source.CheckPackScan(code);
            if (reason != null) { WarnAfterScan(reason); return false; }
            _serials.Add(code);
            ShowBox();
            return true;
        }

        private void CloseBox(WorkOrderRow order)
        {
            using (var dlg = new BoxCloseDialog(new BoxState(_boxNo, _serials.ToArray()), order == null ? "" : order.PartNo, _lastBox) { WorkerName = Source.WorkerName })
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), _boxNo + " 마감 · 박스 라벨을 발행했습니다.");
        }
    }
}
