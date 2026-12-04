using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>불량 등록: 유형 + 처분(폐기 / 재작업) + 작업자 사원증. 유형·처분은 빈 상태로 시작. 폐기는 여기서 바로 확정, 재작업은 이후 반장 승인.</summary>
    internal sealed class DefectDialog : ApcForm
    {
        private static readonly string[] Types = { "압입 불량", "체결 불량", "누설", "외관", "기타" };
        public const string Scrap = "폐기", Rework = "재작업";

        private readonly string _serial;
        private readonly ApcComboBox _type = new ApcComboBox(), _disposition = new ApcComboBox();
        private readonly ApcScanBox _badge = new ApcScanBox();
        private readonly ApcButton _register = new ApcButton { Text = "등록", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public DefectDialog() : this("CP2-261203-0138", "OP30", "누설량 상한 초과", "0.62 cc/min") { }

        public DefectDialog(string serial, string process, string ngItem, string measured)
        {
            _serial = serial;
            SetupDialog("불량 등록", 600);

            var strip = new ApcInfoStrip();
            strip.SetItems("시리얼", "공정", "NG 항목", "측정값");
            strip.SetValue("시리얼", serial); strip.SetValue("공정", process); strip.SetValue("NG 항목", ngItem); strip.SetValue("측정값", measured);
            AddContent(strip);

            _type.Items.AddRange(Types);
            _disposition.Items.AddRange(new object[] { Scrap, Rework });
            AddFieldRow("불량 유형", _type);
            AddFieldRow("처분", _disposition);
            AddFieldRow("작업자 사원증", _badge);

            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _register);

            _badge.Scanned += (s, e) =>
            {
                if (!Spec.IsBadge(e.Code)) { e.Accepted = false; ApcDialog.Warn(this, "사원증이 아닙니다 · " + e.Code); }
                else Worker = e.Code;
                ShowState();
            };
            _type.SelectedIndexChanged += (s, e) => ShowState();
            _disposition.SelectedIndexChanged += (s, e) => ShowState();
            _register.Click += (s, e) => Confirm();
            ShowState();
        }

        public string DefectType { get { return _type.SelectedItem == null ? "" : _type.SelectedItem.ToString(); } }
        public string Disposition { get { return _disposition.SelectedItem == null ? "" : _disposition.SelectedItem.ToString(); } }
        public string Worker { get; private set; }

        private void ShowState()
        {
            var unmet = new List<string>();
            if (_type.SelectedIndex < 0) unmet.Add("불량 유형 선택");
            if (_disposition.SelectedIndex < 0) unmet.Add("처분 선택");
            if (string.IsNullOrEmpty(Worker)) unmet.Add("사원증 미스캔");
            _register.Enabled = unmet.Count == 0;
            _note.Text = unmet.Count > 0 ? string.Join(" · ", unmet.ToArray()) : Disposition == Rework ? "재작업은 등록 후 반장 승인이 필요합니다" : "";
        }

        private void Confirm()
        {
            bool scrap = Disposition == Scrap;
            string message = scrap ? _serial + "를 폐기로 확정할까요? 사용 자재(피스톤·볼트)는 불량 손실로 기록됩니다."
                                   : _serial + "를 재작업으로 등록할까요? 반장 승인 후 확정됩니다.";
            bool ok = scrap ? ApcDialog.Confirm(this, message) : ApcDialog.Confirm(this, message, "등록", ApcButtonVariant.Primary);
            if (ok) DialogResult = DialogResult.OK;
        }
    }
}
