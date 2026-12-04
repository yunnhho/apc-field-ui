using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 포장 박스 마감: 박스 번호·품번·시리얼 12개·작업자 확인 → 박스 라벨 발행.
    /// 12개 미만은 작업지시 마지막 박스일 때만(반장 승인 불필요). 프린터 문제가 있으면 글로 막는다.
    /// </summary>
    internal sealed class BoxCloseDialog : ApcForm
    {
        private readonly ApcScanBox _worker = new ApcScanBox();
        private readonly ApcButton _close = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly bool _countOk;
        private readonly string _printerProblem;

        public BoxCloseDialog() : this(SampleBox(), "58180-L1000", false, "라벨 프린터 용지 소진") { }

        public BoxCloseDialog(PackBox box, string partNo, bool lastBoxOfOrder, string printerProblem)
        {
            SetupDialog("포장 박스 마감", 600);
            _countOk = box.Serials.Length == Judges.BoxCapacity || lastBoxOfOrder;
            _printerProblem = printerProblem;

            var strip = new ApcInfoStrip();
            strip.SetItems("박스", "품번", "수량(EA)");
            strip.SetValue("박스", box.No);
            strip.SetValue("품번", partNo);
            strip.SetValue("수량(EA)", box.Serials.Length + " / " + Judges.BoxCapacity);
            AddContent(strip);

            AddContent(SectionTitle("시리얼"));
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(Judges.BoxCapacity) };
            grid.Columns.Add("slot", "칸");
            grid.Columns.Add("serial", "시리얼");
            foreach (DataGridViewColumn c in grid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            for (int i = 0; i < Judges.BoxCapacity; i++) grid.Rows.Add(i + 1, i < box.Serials.Length ? box.Serials[i] : "");
            AddContent(grid);

            AddContent(SectionTitle("작업자 확인"));
            AddFieldRow("작업자 사원증", _worker);
            _worker.Accepts = Judges.IsBadge;
            _worker.Attach(this);
            _worker.Scanned += OnWorker;

            _close.Click += (s, e) =>
            {
                if (ApcDialog.Confirm(this, box.No + " 박스를 마감하고 라벨을 발행할까요?", "마감", ApcButtonVariant.Primary)) DialogResult = DialogResult.OK;
            };
            _note = SetFooterNote();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _close);
            ShowState();
        }

        public string Worker { get; private set; }

        private static PackBox SampleBox()
        {
            var serials = new string[Judges.BoxCapacity];
            int[] n = { 104, 106, 107, 108, 110, 111, 112, 114, 115, 116, 117, 119 };
            for (int i = 0; i < serials.Length; i++) serials[i] = "CP2-261203-" + n[i].ToString("0000");
            return new PackBox("BX-0411", serials);
        }

        private void OnWorker(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            e.Accepted = Judges.ValidBadge(code);
            Worker = e.Accepted ? code : null;
            if (e.Accepted) _worker.Text = code;
            ShowState();
        }

        private void ShowState()
        {
            string note = "";
            if (!_countOk) note = "12개 미만 · 마지막 박스 아님";
            if (Worker == null) note += (note.Length > 0 ? " · " : "") + "작업자 확인 전";
            if (_printerProblem.Length > 0) note += (note.Length > 0 ? " · " : "") + _printerProblem;
            _note.Text = note;
            _close.Enabled = note.Length == 0;
        }
    }
}
