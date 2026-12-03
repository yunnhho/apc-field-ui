using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace KilnCarLoader.Views
{
    /// <summary>
    /// 대차 투입 dialog. 적재 수는 호출한 화면이 주고(읽기 전용), 여기서는 대차 라벨·사원증 스캔과 확인 체크만 입력한다.
    /// 6자리가 다 차지 않았거나 라벨·사원증·체크가 빠지면 [투입]을 막고 빠진 것을 모두 글로 보여 준다.
    /// </summary>
    internal sealed class DispatchDialog : ApcForm
    {
        private readonly string _carNo;
        private readonly int _loaded, _total;
        private readonly ApcScanBox _car = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("KC-") };
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly ApcCheckBox _level = new ApcCheckBox { Text = "선반이 수평으로 놓였는지 확인했습니다" };
        private readonly ApcCheckBox _wheel = new ApcCheckBox { Text = "대차 바퀴 고정을 풀었습니다" };
        private readonly ApcButton _ok = new ApcButton { Text = "투입", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public string CarLabel { get { return _car.Text; } }
        public string Badge { get { return _badge.Text; } }

        // 샘플: 4/6만 찬 막힌 상태
        public DispatchDialog() : this("K-07", 4, 6) { }

        public DispatchDialog(string carNo, int loaded, int total)
        {
            _carNo = carNo;
            _loaded = loaded;
            _total = total;
            SetupDialog("대차 투입", 760);

            var info = new ApcInfoStrip();
            info.SetItems("대차", "적재");
            info.SetValue("대차", carNo);
            info.SetValue("적재", loaded + "/" + total);
            AddContent(info);
            AddContent(SectionTitle("스캔"));
            AddFieldRow("대차 라벨", _car);
            AddFieldRow("사원증", _badge);
            AddContent(SectionTitle("투입 전 확인"));
            AddFieldRow("선반", _level);
            AddFieldRow("바퀴", _wheel);

            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);
            _ok.Click += (s, e) => Confirm();
            _car.Attach(this);
            _badge.Attach(this);
            _car.Scanned += OnCarScanned;
            _badge.Scanned += (s, e) => { Update2(); if (_car.Text.Length == 0) _car.Focus(); };
            _level.CheckedChanged += (s, e) => Update2();
            _wheel.CheckedChanged += (s, e) => Update2();
            Update2();
        }

        private string ExpectedCarLabel { get { return "KC-" + _carNo.Substring(_carNo.IndexOf('-') + 1); } }

        private void OnCarScanned(object sender, ScanEventArgs e)
        {
            e.Accepted = e.Code == ExpectedCarLabel;
            if (!e.Accepted) BeginInvoke((System.Action)(() => ApcDialog.Warn(this, "다른 대차 라벨 · " + e.Code + " ≠ " + ExpectedCarLabel)));
            if (e.Accepted) _car.Text = e.Code;
            Update2();
        }

        /// <summary>안 맞는 조건을 모두 모아 보여 준다(Form.Update와 이름이 겹치지 않게).</summary>
        private void Update2()
        {
            var unmet = new List<string>();
            if (_loaded < _total) unmet.Add("적재 " + _loaded + "/" + _total);
            if (_car.Text != ExpectedCarLabel) unmet.Add("대차 라벨");
            if (_badge.Text.Length == 0) unmet.Add("사원증");
            if (!_level.Checked) unmet.Add("선반 수평");
            if (!_wheel.Checked) unmet.Add("바퀴 해제");
            _ok.Enabled = unmet.Count == 0;
            _note.Text = unmet.Count == 0 ? "" : "막힘 · " + string.Join(" · ", unmet);
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, "대차 " + _carNo + "을(를) 소성로에 투입합니다. 투입 후에는 되돌릴 수 없습니다.", "투입", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
