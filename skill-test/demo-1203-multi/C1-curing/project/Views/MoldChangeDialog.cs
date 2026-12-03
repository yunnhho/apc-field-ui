using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using TireCureOps.Data;

namespace TireCureOps.Views
{
    /// <summary>
    /// 금형 교체 시작 dialog: 가류기·현재/다음 규격(읽기 전용) → 새 금형 스캔(다음 규격과 일치) → 예열 확인 2 → 작업자 사원증 스캔.
    /// 가류 중인 가류기는 입력 전체를 막고 이유를 보여 준다. 남은 조건은 확정 버튼 옆에 모두 나열한다.
    /// </summary>
    internal sealed class MoldChangeDialog : ApcForm
    {
        private readonly string _nextSpec;
        private readonly bool _curing;
        private readonly ApcScanBox _mold = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcCheckBox _temp = new ApcCheckBox { Text = "금형 온도 도달 확인" };
        private readonly ApcCheckBox _bladder = new ApcCheckBox { Text = "블래더 교체 확인" };
        private readonly ApcButton _ok = new ApcButton { Text = "교체 시작", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private bool _moldOk, _badgeOk;

        // 샘플: 가류 중인 CP-03 — 막힌 상태가 PNG에 보이게
        public MoldChangeDialog() : this("CP-03", "2055516", "2255017", true) { }

        public MoldChangeDialog(string pressName, string currentSpec, string nextSpec, bool curing)
        {
            _nextSpec = nextSpec;
            _curing = curing;
            SetupDialog("금형 교체 시작", 640);

            AddContent(SectionTitle("교체 대상"));
            AddFieldRow("가류기", ReadOnlyBox(pressName));
            AddFieldRow("현재 규격", ReadOnlyBox(currentSpec));
            AddFieldRow("다음 규격", ReadOnlyBox(nextSpec));
            AddContent(SectionTitle("교체 작업"));
            _mold.Accepts = c => c.StartsWith("MD-");
            _badge.Accepts = c => c.StartsWith("EMP-");
            AddFieldRow("새 금형", _mold);
            AddFieldRow("예열 확인", _temp);
            AddFieldRow("", _bladder);
            AddFieldRow("작업자", _badge);

            _mold.Attach(this);
            _badge.Attach(this);
            _mold.Scanned += OnMoldScanned;
            _badge.Scanned += OnBadgeScanned;
            _temp.CheckedChanged += (s, e) => Recheck();
            _bladder.CheckedChanged += (s, e) => Recheck();

            _ok.Click += (s, e) => DialogResult = DialogResult.OK;
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote("");
            Recheck();
        }

        public string MoldBarcode { get { return _mold.Text; } }
        public string BadgeNo { get { return _badge.Text; } }

        private static ApcTextBox ReadOnlyBox(string text) { return new ApcTextBox { ReadOnly = true, Text = text }; }

        private void OnMoldScanned(object sender, ScanEventArgs e)
        {
            string spec;
            string problem = !CureRules.TryParseMold(e.Code, out spec) ? "금형 바코드 형식이 아닙니다 (MD-규격-nn)."
                : spec != _nextSpec ? "다음 규격(" + _nextSpec + ")과 다른 금형입니다. 스캔한 규격은 " + spec + "입니다." : null;
            _moldOk = problem == null;
            e.Accepted = _moldOk;
            if (problem != null) WarnAfterScan(problem);
            else _badge.Focus();
            Recheck();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            _badgeOk = CureRules.IsBadge(e.Code);
            e.Accepted = _badgeOk;
            if (!_badgeOk) WarnAfterScan("사원증 형식이 아닙니다 (EMP-숫자 5자리).");
            Recheck();
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(this, message)));   // 스캔 처리가 끝난 뒤에 띄운다
        }

        private void Recheck()
        {
            _mold.Enabled = _badge.Enabled = _temp.Enabled = _bladder.Enabled = !_curing;
            var unmet = new List<string>();
            if (_curing) unmet.Add("가류 중 · 교체 시작 불가");
            else
            {
                if (!_moldOk) unmet.Add("새 금형 스캔");
                if (!_temp.Checked || !_bladder.Checked) unmet.Add("예열 확인");
                if (!_badgeOk) unmet.Add("사원증 스캔");
            }
            _ok.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }
    }
}
