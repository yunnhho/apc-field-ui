using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace PalletPacker.Views
{
    /// <summary>
    /// 팔레트 마감: 박스 수(호출자가 줌, 읽기 전용) + 팔레트 라벨·사원증 스캔 + 총중량 입력.
    /// 박스 부족·중량 범위 밖·미입력이면 [마감]을 막고 이유를 버튼 왼쪽에 적는다.
    /// </summary>
    internal sealed class PalletCloseDialog : ApcForm
    {
        public const decimal BoxKg = 12.5m, EmptyPalletKg = 22.0m, TolerancePercent = 2.0m;
        private static readonly Regex PalletLabel = new Regex(@"^PLT-\d{6}-\d{3}$");
        private static readonly Regex EmployeeId = new Regex(@"^EMP-\d{5}$");

        private readonly int _boxCount, _targetBoxes;
        private readonly decimal _weightLow, _weightHigh;
        private readonly ApcScanBox _pallet = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("PLT-") };
        private readonly ApcScanBox _employee = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly ApcNumericBox _weight = new ApcNumericBox { Minimum = 0, Maximum = 2000, DecimalPlaces = 1, Increment = 0.1m };
        private readonly ApcBar _bar = new ApcBar();
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _reason;

        public PalletCloseDialog() : this("AB212", 21, 40) { }

        public PalletCloseDialog(string partNo, int boxCount, int targetBoxes)
        {
            SetupDialog("팔레트 마감", 620);
            _boxCount = boxCount; _targetBoxes = targetBoxes;
            decimal target = EmptyPalletKg + BoxKg * targetBoxes;
            _weightLow = Math.Round(target * (100 - TolerancePercent) / 100, 1);
            _weightHigh = Math.Round(target * (100 + TolerancePercent) / 100, 1);

            var strip = new ApcInfoStrip();
            strip.SetItems("품번", "박스 수", "총중량 허용(kg)");
            strip.SetValue("품번", partNo);
            strip.SetValue("박스 수", boxCount + " / " + targetBoxes);
            strip.SetValue("총중량 허용(kg)", _weightLow.ToString("0.0", CultureInfo.InvariantCulture) + " ~ " + _weightHigh.ToString("0.0", CultureInfo.InvariantCulture));
            AddContent(strip);

            _weight.Clear();
            _bar.Minimum = 0; _bar.Maximum = (double)(_weightHigh + 30m);
            _bar.BandLow = (double)_weightLow; _bar.BandHigh = (double)_weightHigh;
            _bar.Value = double.NaN; _bar.Height = ApcTheme.Px(ApcLayout.FieldHeight);

            AddContent(SectionTitle("스캔 · 측정"));
            AddFieldRow("팔레트 라벨", _pallet);
            AddFieldRow("작업자 사원증", _employee);
            AddFieldRow("총중량 (kg)", _weight);
            AddContent(_bar);

            _reason = SetFooterNote("");
            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter 기본 버튼 없음(스캔 Enter 방지)

            _pallet.Attach(this); _employee.Attach(this);
            _pallet.Scanned += (s, e) => OnScan(e, PalletLabel, "팔레트 라벨이 아님", _employee);
            _employee.Scanned += (s, e) => OnScan(e, EmployeeId, "사원증이 아님", _weight.TextBox);
            _weight.ValueChanged += (s, e) => UpdateState();
            UpdateState();
        }

        public string PalletCode { get { return _pallet.Text; } }
        public string EmployeeCode { get { return _employee.Text; } }
        public decimal TotalKg { get { return _weight.Value; } }

        private void OnScan(ScanEventArgs e, Regex format, string message, Control next)
        {
            e.Accepted = format.IsMatch(e.Code);
            if (!e.Accepted) { BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, message + " · " + e.Code))); return; }
            UpdateState();
            next.Focus();
        }

        /// <summary>막는 이유 하나(첫 번째)를 돌려준다. 통과면 null. 경계값(하·상한)은 통과.</summary>
        private string BlockReason()
        {
            if (_boxCount < _targetBoxes) return "박스 부족 · " + _boxCount + "/" + _targetBoxes;
            if (_pallet.Text.Length == 0) return "팔레트 라벨 스캔 필요";
            if (_employee.Text.Length == 0) return "사원증 스캔 필요";
            if (!_weight.HasValue) return "총중량 입력 필요";
            if (_weight.Value > _weightHigh) return "상한 초과 " + Kg(_weight.Value) + " kg (상한 " + Kg(_weightHigh) + ")";
            if (_weight.Value < _weightLow) return "하한 미달 " + Kg(_weight.Value) + " kg (하한 " + Kg(_weightLow) + ")";
            return null;
        }

        private void UpdateState()
        {
            string reason = BlockReason();
            _confirm.Enabled = reason == null;
            _reason.Text = reason ?? "";
            _reason.ForeColor = reason != null && reason.StartsWith("상한") || reason != null && reason.StartsWith("하한")
                ? ApcTheme.StatusText(StatusKind.Alarm) : _reason.ForeColor;
            bool has = _weight.HasValue;
            _bar.Value = has ? (double)_weight.Value : double.NaN;
            _bar.Text = has ? Kg(_weight.Value) : "";
            _bar.Status = !has ? StatusKind.Stop : (_weight.Value > _weightHigh || _weight.Value < _weightLow ? StatusKind.Alarm : StatusKind.Run);
        }

        private void Confirm()
        {
            _weight.Commit();
            if (BlockReason() != null) { UpdateState(); return; }
            if (!ApcDialog.Confirm(this, "팔레트 " + _pallet.Text + "를 마감할까요?", "마감", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }

        private static string Kg(decimal v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
