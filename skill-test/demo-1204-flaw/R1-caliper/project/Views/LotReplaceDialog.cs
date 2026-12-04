using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 자재 LOT 교체(잔량이 남은 LOT를 바꿀 때): 사유 선택 + 새 LOT 스캔 + 반장 사원증.
    /// 확정하면 이전 LOT 잔량은 반납으로 기록하고 새 LOT를 투입한다(데이터 쪽 일).
    /// </summary>
    internal sealed class LotReplaceDialog : ApcForm
    {
        private readonly LotState _current;
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcScanBox _lot = new ApcScanBox(), _badge = new ApcScanBox();
        private readonly ApcButton _confirm = new ApcButton { Text = "교체", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public LotReplaceDialog() : this(new SampleMainViewSource().LoadedLots()[1]) { }

        public LotReplaceDialog(LotState current)
        {
            SetupDialog("자재 LOT 교체", 640);
            _current = current;

            var strip = new ApcInfoStrip();
            strip.SetItems("자재", "현재 LOT", "반납 잔량(개)");
            strip.SetValue("자재", current.Name);
            strip.SetValue("현재 LOT", current.Lot);
            strip.SetValue("반납 잔량(개)", Judges.Qty(current.Remaining));
            AddContent(strip);

            _reason.Items.AddRange(new object[] { "불량 자재", "유효기간", "기타" });   // 시작은 빈 상태: 사유는 작업자가 정한다
            AddContent(SectionTitle("교체"));
            AddFieldRow("사유", _reason);
            AddFieldRow("새 LOT", _lot);
            AddFieldRow("반장 사원증", _badge);

            _lot.Accepts = c => !Judges.IsBadge(c);
            _badge.Accepts = Judges.IsBadge;
            _lot.Attach(this);
            _badge.Attach(this);
            _lot.Scanned += OnLot;
            _badge.Scanned += OnBadge;
            _reason.SelectedIndexChanged += (s, e) => ShowState();

            _confirm.Click += (s, e) => Confirm();
            _note = SetFooterNote();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            ShowState();
        }

        public string Reason { get { return _reason.SelectedItem as string; } }
        public string NewLot { get; private set; }
        public string Supervisor { get; private set; }

        private void OnLot(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            bool ok = code.StartsWith(_current.Code + "-L", StringComparison.Ordinal) && code != _current.Lot;
            e.Accepted = ok;
            NewLot = ok ? code : null;
            if (ok) _lot.Text = code;
            else BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "새 LOT가 아닙니다: " + code + " (" + _current.Name + " " + _current.Code + " 자재 LOT만 가능)")));
            ShowState();
        }

        private void OnBadge(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            bool ok = Judges.ValidBadge(code) && Judges.IsSupervisor(code);
            e.Accepted = ok;
            Supervisor = ok ? code : null;
            if (ok) _badge.Text = code;
            else BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "반장 사원증이 아닙니다: " + code)));
            ShowState();
        }

        private void ShowState()
        {
            string note = "";
            if (Reason == null) note = "사유 선택 전";
            if (NewLot == null) note += (note.Length > 0 ? " · " : "") + "새 LOT 스캔 전";
            if (Supervisor == null) note += (note.Length > 0 ? " · " : "") + "반장 사원증 전";
            _note.Text = note;
            _confirm.Enabled = note.Length == 0;
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, _current.Lot + " 잔량 " + Judges.Qty(_current.Remaining) + "개를 반납하고 " + NewLot + "로 교체할까요?", "교체", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
