using System;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 수동 불량 정정 dialog(GMP: 기록은 지우지 않고 같은 유형에 음수 정정 + 사유를 쌓는다).
    /// 차감 수량은 양수로 받아 Quantity에 음수로 담는다. 현재 누계보다 많이 차감할 수 없다(칸의 Maximum).
    /// 막힌 정정: 수량 미입력 · 사유 미선택 · 차감할 불량 없음 — 이유는 확정 버튼 왼쪽에 보인다.
    /// </summary>
    internal sealed class DefectCorrectionDialog : ApcForm
    {
        private const int NumberWidth = 130, MaxPerEntry = 9999;
        private static readonly string[] Codes = { "D01", "D03", "D04" };
        private static readonly string[] Types = { "D01 실링 불량", "D03 인쇄 불량", "D04 호일 찢김" };
        private static readonly string[] Reasons = { "수량 입력 오류", "유형 선택 오류", "기타 현장 사유" };

        private readonly int[] _current;
        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = 1, Maximum = MaxPerEntry, DecimalPlaces = 0, Increment = 1, Width = ApcTheme.Px(NumberWidth) };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcButton _confirm = new ApcButton { Text = "정정", Variant = ApcButtonVariant.Primary };
        private readonly Label _currentHint, _note;

        /// <summary>샘플(render): 수량·사유 비어 있음 = 막힌 상태.</summary>
        public DefectCorrectionDialog() : this(358, 106, 61) { }

        /// <param name="sealing">D01 현재 누계</param><param name="print">D03 현재 누계</param><param name="tear">D04 현재 누계</param>
        public DefectCorrectionDialog(int sealing, int print, int tear)
        {
            _current = new[] { sealing, print, tear };
            SetupDialog("불량 정정", 540);

            _type.Items.AddRange(Types);
            _type.SelectedIndex = 0;
            _type.Width = ApcTheme.Px(180);
            _reason.Items.AddRange(Reasons);
            _qty.Clear();
            _currentHint = Hint("현재 누계 000,000");   // 폭은 만들 때 정해진다 — 가장 긴 글자로 만든 뒤 값을 채운다

            AddContent(SectionTitle("정정할 불량"));
            AddFieldRow("불량 유형", _type, _currentHint);
            AddFieldRow("차감 수량 (블리스터)", _qty, Hint("정정은 음수로 기록됩니다"));
            AddContent(SectionTitle("사유"));
            AddFieldRow("사유", _reason);

            _confirm.Click += (s, e) => Save();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote();

            _type.SelectedIndexChanged += (s, e) => ShowLimit();
            _qty.ValueChanged += (s, e) => UpdateState();
            _reason.SelectedIndexChanged += (s, e) => UpdateState();
            ShowLimit();
        }

        public string Code { get; private set; }
        /// <summary>음수(정정).</summary>
        public int Quantity { get; private set; }
        public string Reason { get; private set; }

        private int Current { get { return _type.SelectedIndex < 0 ? 0 : _current[_type.SelectedIndex]; } }

        private void ShowLimit()
        {
            _qty.Maximum = Math.Max(1, Math.Min(MaxPerEntry, Current));
            _currentHint.Text = "현재 누계 " + Current.ToString("#,0", CultureInfo.InvariantCulture);
            UpdateState();
        }

        private string BlockedReason()
        {
            if (Current <= 0) return "정정할 불량 없음";
            if (!_qty.HasValue) return "차감 수량 입력 필요";
            if (_reason.SelectedIndex < 0) return "사유 선택 필요";
            return "";
        }

        private void UpdateState()
        {
            string reason = BlockedReason();
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Save()
        {
            _qty.Commit();
            if (BlockedReason().Length > 0) { UpdateState(); return; }
            int quantity = (int)_qty.Value;
            if (!ApcDialog.Confirm(this, _type.SelectedItem + " " + quantity + "개를 정정할까요? 기존 기록은 남고 음수 정정이 추가됩니다.", "정정", ApcButtonVariant.Danger)) return;
            Code = Codes[_type.SelectedIndex];
            Quantity = -quantity;
            Reason = (string)_reason.SelectedItem;
            DialogResult = DialogResult.OK;
        }

        private static Label Hint(string text)
        {
            var l = FieldCaption(text);
            l.ForeColor = ApcTheme.C(ApcTheme.Current.Colors.TextMuted);
            return l;
        }
    }
}
