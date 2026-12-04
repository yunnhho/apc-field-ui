using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>포장 박스 마감: 박스 번호·품번·시리얼 12개·작업자 확인 → 박스 라벨 발행. 12개 미만은 작업지시 마지막 박스만(반장 승인 불필요).</summary>
    internal sealed class BoxCloseDialog : ApcForm
    {
        private const int Half = Spec.BoxSize / 2;

        private readonly BoxState _box;
        private readonly bool _allowShort;
        private readonly ApcScanBox _worker = new ApcScanBox();
        private readonly ApcButton _issue = new ApcButton { Text = "라벨 발행", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public BoxCloseDialog() : this(new SampleMainViewSource().CurrentBox(), new SampleMainViewSource().Current, false) { }

        public BoxCloseDialog(BoxState box, WorkOrderInfo order, bool allowShort = false)
        {
            _box = box;
            _allowShort = allowShort;
            SetupDialog("포장 박스 마감", 700);

            var strip = new ApcInfoStrip();
            strip.SetItems("박스", "품번", "수량");
            strip.SetValue("박스", box.No); strip.SetValue("품번", order.Part); strip.SetValue("수량", box.Filled + " / " + Spec.BoxSize + " EA");
            AddContent(strip);

            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(Half) };
            foreach (string h in new[] { "번호", "시리얼", "번호", "시리얼" })
            {
                int i = grid.Columns.Add("c" + grid.Columns.Count, h);
                grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
            for (int r = 0; r < Half; r++)
                grid.Rows.Add((r + 1).ToString(), box.Serials[r], (r + 1 + Half).ToString(), box.Serials[r + Half]);
            AddContent(SectionTitle("시리얼 " + Spec.BoxSize + "개"));
            AddContent(grid);

            AddFieldRow("작업자 사원증", _worker);
            _worker.Accepts = c => c.StartsWith("EMP-");
            _worker.Attach(this);
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _issue);

            _worker.Scanned += (s, e) =>
            {
                if (!Spec.IsBadge(e.Code)) { e.Accepted = false; ApcDialog.Warn(this, "사원증이 아닙니다 · " + e.Code); }
                else Worker = e.Code;
                ShowState();
            };
            _issue.Click += (s, e) =>
            {
                if (!ApcDialog.Confirm(this, _box.No + " 박스를 마감하고 라벨을 발행할까요?", "라벨 발행", ApcButtonVariant.Primary)) return;
                DialogResult = DialogResult.OK;
            };
            ShowState();
        }

        public string Worker { get; private set; }

        private void ShowState()
        {
            var unmet = new List<string>();
            if (_box.Filled < Spec.BoxSize && !_allowShort) unmet.Add(_box.Filled + " / " + Spec.BoxSize + " · " + (Spec.BoxSize - _box.Filled) + "칸 더 필요");
            if (string.IsNullOrEmpty(Worker)) unmet.Add("사원증 미스캔");
            _issue.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }
    }
}
