using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using KilnCarLoader.Data;

namespace KilnCarLoader.Views
{
    /// <summary>
    /// 대차 투입 dialog. 적재 현황은 호출한 화면이 준 값을 읽기 전용으로 보인다(여기서 바꿀 수 없다).
    /// 입력은 대차 라벨·사원증 스캔과 투입 전 확인 체크 둘. 하나라도 빠지면 [투입]을 막고 빠진 것을 모두 적는다.
    /// 샘플은 4/6 적재(막힌 상태)로 시작한다.
    /// </summary>
    internal sealed class CartDispatchDialog : ApcForm
    {
        private readonly string _cartNo, _expectedLabel;
        private readonly int _loaded, _total;
        private readonly ApcScanBox _cart = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcCheckBox _level = new ApcCheckBox { Text = "선반 수평을 확인했습니다" };
        private readonly ApcCheckBox _wheel = new ApcCheckBox { Text = "대차 바퀴 고정을 해제했습니다" };
        private readonly ApcButton _confirm = new ApcButton { Text = "투입", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public CartDispatchDialog() : this("K-07", "KC-07", 4, 6) { }

        public CartDispatchDialog(string cartNo, string expectedLabel, int loaded, int total)
        {
            _cartNo = cartNo; _expectedLabel = expectedLabel; _loaded = loaded; _total = total;
            SetupDialog("대차 투입", 720);

            var strip = new ApcInfoStrip();
            strip.SetItems("대차", "적재");
            strip.SetValue("대차", cartNo);
            strip.SetValue("적재", loaded + "/" + total + (loaded == total ? " 완료" : ""));
            AddContent(strip);

            _cart.Accepts = c => c.StartsWith("KC-");
            _badge.Accepts = c => c.StartsWith("EMP-");
            _cart.Scanned += (s, e) => e.Accepted = OnCartScanned(e.Code);
            _badge.Scanned += (s, e) => e.Accepted = OnBadgeScanned(e.Code);
            _cart.Attach(this);
            _badge.Attach(this);

            AddContent(SectionTitle("스캔"));
            AddFieldRow("대차 라벨", _cart);
            AddFieldRow("사원증", _badge);
            AddContent(SectionTitle("투입 전 확인"));
            AddFieldRow("선반", _level);
            AddFieldRow("바퀴", _wheel);

            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote("");
            _level.CheckedChanged += (s, e) => UpdateBlock();
            _wheel.CheckedChanged += (s, e) => UpdateBlock();
            UpdateBlock();
        }

        public string CartNo { get { return _cartNo; } }
        public string CartLabel { get; private set; }
        public string Badge { get; private set; }

        private bool OnCartScanned(string code)
        {
            string problem = !SetterLabel.IsCartLabel(code) ? "대차 라벨 형식이 아님"
                : code != _expectedLabel ? "다른 대차 " + code + " ≠ " + _expectedLabel : null;
            if (problem != null) { WarnAfterScan(problem); return false; }
            _badge.Focus();
            UpdateBlock();
            return true;
        }

        private bool OnBadgeScanned(string code)
        {
            if (!SetterLabel.IsBadge(code)) { WarnAfterScan("사원증 형식이 아님"); return false; }
            UpdateBlock();
            return true;
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke((Action)(() => ApcDialog.Warn(this, message)));
        }

        /// <summary>빠진 조건을 모두 모아 [투입]을 막고 이유를 적는다. 스캔 값은 맞는 형식으로만 들어오므로 비어 있는지만 본다.</summary>
        private void UpdateBlock()
        {
            var missing = new List<string>();
            if (_loaded < _total) missing.Add("적재 " + _loaded + "/" + _total);
            if (_cart.Text.Length == 0) missing.Add("대차 라벨");
            if (_badge.Text.Length == 0) missing.Add("사원증");
            if (!_level.Checked) missing.Add("선반 수평");
            if (!_wheel.Checked) missing.Add("바퀴 해제");
            _confirm.Enabled = missing.Count == 0;
            _note.Text = missing.Count == 0 ? "" : "필요 · " + string.Join(" · ", missing.ToArray());
            _note.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, "대차 " + _cartNo + "을 소성로에 투입할까요?", "투입", ApcButtonVariant.Danger)) return;
            CartLabel = _cart.Text;
            Badge = _badge.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
