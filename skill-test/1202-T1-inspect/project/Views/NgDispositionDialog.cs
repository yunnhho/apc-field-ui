using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using DiscFinalCheck.Data;

namespace DiscFinalCheck.Views
{
    /// <summary>
    /// NG 처리 등록 dialog. NG 디스크 정보는 읽기 전용, 처리(재가공/폐기/재검사)는 비어 있게 시작,
    /// 반장 사원증은 스캔만 받는다. 처리 선택 + 반장 사원증 스캔 전에는 [등록]이 막혀 있고 이유가 글로 보인다.
    /// </summary>
    internal sealed class NgDispositionDialog : ApcForm
    {
        private const string Rework = "재가공", Scrap = "폐기", Retest = "재검사";

        private readonly ApcComboBox _disposition = new ApcComboBox();
        private readonly ApcScanBox _chief = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _register = new ApcButton { Text = "등록", Variant = ApcButtonVariant.Primary, Enabled = false };
        private readonly Label _note;
        private readonly string _serial;

        public NgDispositionDialog() : this(new DiscMeasurement("BD-261202-0187",
            new System.DateTime(2026, 12, 2, 10, 15, 0), 280.02m, 22.01m, 0.034m, 0.006m)) { }

        public NgDispositionDialog(DiscMeasurement m)
        {
            SetupDialog("NG 처리 등록", 560);
            _serial = m.Serial;
            var inv = CultureInfo.InvariantCulture;
            var faults = DiscSpec.Faults(m);
            string items = faults.Count == 0 ? "" : faults[0].Item;
            for (int i = 1; i < faults.Count; i++) items += "·" + faults[i].Item;

            var strip = new ApcInfoStrip();
            strip.SetItems("시리얼", "NG 항목", "검사 시각");
            strip.SetValue("시리얼", m.Serial);
            strip.SetValue("NG 항목", items);
            strip.SetValue("검사 시각", m.Time.ToString("HH:mm:ss", inv));
            AddContent(strip);
            var detail = new ApcInfoStrip();
            detail.SetItems("외경(mm)", "두께(mm)", "런아웃(mm)", "평행도(mm)");
            detail.SetValue("외경(mm)", m.Outer.ToString("0.00", inv));
            detail.SetValue("두께(mm)", m.Thickness.ToString("0.00", inv));
            detail.SetValue("런아웃(mm)", m.Runout.ToString("0.000", inv));
            detail.SetValue("평행도(mm)", m.Parallelism.ToString("0.000", inv));
            AddContent(detail);

            AddContent(SectionTitle("처리"));
            _disposition.Items.AddRange(new object[] { Rework, Scrap, Retest });
            _disposition.SelectedIndex = -1;   // 작업자가 정할 답은 미리 고르지 않는다
            AddFieldRow("처리 선택", _disposition);
            AddFieldRow("반장 사원증", _chief);

            _chief.Accepts = c => c.StartsWith(DiscSpec.BadgePrefix, System.StringComparison.Ordinal);
            _chief.Attach(this);
            _chief.Scanned += OnBadgeScanned;
            _disposition.SelectedIndexChanged += (s, e) => UpdateState();

            _register.Click += (s, e) => Register();
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _register);
            UpdateState();
        }

        public string Disposition { get; private set; }
        public string ChiefBadge { get; private set; }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            // 반장 사원증이 아니면 거부(빨간 깜빡임)하고 경고창은 스캔 처리가 끝난 뒤에 띄운다
            bool chief = DiscSpec.IsChiefBadge(e.Code);
            e.Accepted = chief;
            if (!chief)
            {
                string msg = DiscSpec.IsBadge(e.Code) ? "반장 사원증이 아닙니다 · " + e.Code : "사원증이 아닙니다 · " + e.Code;
                BeginInvoke((MethodInvoker)(() => { ApcDialog.Warn(this, msg); UpdateState(); }));
                return;
            }
            UpdateState();
        }

        private bool HasChief { get { return DiscSpec.IsChiefBadge(_chief.Text); } }

        // 안 채운 조건을 모두 글로 보인다. 둘 다 채워야 [등록]이 열린다.
        private void UpdateState()
        {
            bool picked = _disposition.SelectedIndex >= 0;
            var missing = new System.Collections.Generic.List<string>();
            if (!picked) missing.Add("처리 선택");
            if (!HasChief) missing.Add("반장 사원증 스캔");
            _register.Enabled = missing.Count == 0;
            _note.Text = missing.Count == 0 ? "" : string.Join(" · ", missing.ToArray()) + " 필요";
        }

        private void Register()
        {
            string choice = (string)_disposition.SelectedItem;
            if (choice == null || !HasChief) return;
            bool scrap = choice == Scrap;
            string message = _serial + " 디스크를 " + choice + "로 등록할까요?" + (scrap ? " 폐기 등록하면 이 시리얼은 다시 검사할 수 없습니다." : "");
            bool ok = scrap ? ApcDialog.Confirm(this, message)
                            : ApcDialog.Confirm(this, message, "등록", ApcButtonVariant.Primary);
            if (!ok) return;
            Disposition = choice;
            ChiefBadge = _chief.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
