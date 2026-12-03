using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>포장 박스 마감: 박스 번호·품번·수량 + 시리얼 12칸(읽기 전용) + 작업자 사원증 → 박스 라벨 발행.</summary>
    internal sealed class BoxCloseDialog : MesDialog
    {
        private const int HalfBox = Rules.BoxSize / 2;
        private readonly ApcScanBox _worker;
        private readonly ApcButton _print = Primary("라벨 발행");
        private readonly Label _note;
        private readonly string _closeBlock;

        // 샘플: 12개가 다 찬 박스, 작업자 사원증 스캔 전
        public BoxCloseDialog() : this(new BoxState("BX-0412", SampleSerials()), "58180-L1000", false) { }

        public BoxCloseDialog(BoxState box, string partNo, bool lastBox)
        {
            SetupDialog("포장 박스 마감", 760);
            int count = box.Serials.Length;
            _closeBlock = Rules.BoxCloseBlock(count, lastBox);
            string qty = count + " / " + Rules.BoxSize + (count < Rules.BoxSize && _closeBlock == null ? " · 마지막 박스" : "");
            AddContent(Strip(new[] { "박스", "품번", "수량" }, new[] { box.BoxNo, partNo, qty }));

            AddContent(SectionTitle("시리얼"));
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(HalfBox) };
            grid.Columns.Add("n1", "칸");
            grid.Columns.Add("s1", "시리얼");
            grid.Columns.Add("n2", "칸");
            grid.Columns.Add("s2", "시리얼");
            foreach (DataGridViewColumn c in grid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            for (int i = 0; i < HalfBox; i++)
                grid.Rows.Add(i + 1, At(box.Serials, i), i + 1 + HalfBox, At(box.Serials, i + HalfBox));
            AddContent(grid);

            AddContent(SectionTitle("작업자 확인"));
            _worker = BadgeBox(c => c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal));
            _worker.Scanned += (s, e) => { if (!Rules.IsBadge(e.Code)) { e.Accepted = false; WarnAfterScan("사원증 형식이 아닙니다 · " + e.Code); } };
            AddFieldRow("사원증 스캔", _worker);

            SetFooter(NewCancel(), _print);
            _note = SetFooterNote();
            _worker.TextChanged += (s, e) => UpdateState();
            _print.Click += (s, e) =>
            {
                if (ApcDialog.Confirm(this, box.BoxNo + " 박스를 마감하고 라벨을 발행할까요? (" + count + "개)", "라벨 발행", ApcButtonVariant.Primary))
                    DialogResult = DialogResult.OK;
            };
            UpdateState();
        }

        private static string[] SampleSerials()
        {
            var list = new string[Rules.BoxSize];
            for (int i = 0; i < list.Length; i++) list[i] = Rules.SerialPrefix + "261203-" + (121 + i).ToString("0000");
            return list;
        }

        private static string At(string[] values, int i) { return i < values.Length ? values[i] : ""; }

        private void UpdateState()
        {
            string reason = Unmet(_closeBlock, Rules.IsBadge(CodeOf(_worker)) ? "" : "작업자 사원증 스캔");
            _print.Enabled = reason.Length == 0;
            if (_note != null) _note.Text = reason;
        }
    }
}
