using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog. 작업 지시·양품·불량 합계·불량률은 메인에서 받아 읽기 전용으로 보인다.
    /// 작업자 사원증 스캔 후 마감. 불량률이 한도를 넘으면 QA 사원증(EMP-7…)까지 스캔해야 한다.
    /// 사원증 칸은 스캔 전용이라 직접 입력으로 열 수 없다.
    /// </summary>
    internal sealed class CloseDialog : ApcForm
    {
        private readonly bool _overLimit;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary, Enabled = false };
        private readonly Label _note;

        // 샘플: 불량률 한도 초과 상태에서 아직 아무것도 스캔하지 않은(마감 막힘) 모습
        public CloseDialog() : this("WO-261130-003", 9400, 58) { }

        public CloseDialog(string workOrder, int good, int defect)
        {
            double rate = PackRules.DefectRatePercent(good, defect);
            _overLimit = PackRules.IsOverLimit(good, defect);
            SetupDialog("실적 마감", 600);

            AddFieldRow("작업 지시", ReadOnlyBox(workOrder));
            AddFieldRow("양품 (블리스터)", ReadOnlyBox(PackRules.Count(good)));
            AddFieldRow("불량 합계 (블리스터)", ReadOnlyBox(PackRules.Count(defect)));
            AddFieldRow("불량률 (%)", ReadOnlyBox(PackRules.Percent(rate)));

            if (_overLimit)
                AddContent(new ApcNoticeBar { Status = StatusKind.Warn, Text = "불량률 한도 초과",
                    Detail = "한도 " + PackRules.Percent(PackRules.DefectRateLimitPercent) + " % · QA 사원증까지 스캔해야 마감됩니다" });

            AddContent(SectionTitle("사원증 스캔"));
            AddFieldRow("작업자 사원증", _worker);
            if (_overLimit) AddFieldRow("QA 사원증", _qa);

            _worker.Accepts = c => PackRules.IsBadge(c) && !PackRules.IsQaBadge(c);
            _qa.Accepts = PackRules.IsQaBadge;
            _worker.Attach(this);
            _qa.Attach(this);

            _confirm.Click += (s, e) => Finish();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote("");
            UpdateState();

            _worker.Scanned += OnWorkerScanned;
            _qa.Scanned += OnQaScanned;
        }

        public string WorkerBadge { get { return _worker.Text; } }
        public string QaBadge { get { return _overLimit ? _qa.Text : ""; } }

        private bool WorkerOk { get { return PackRules.IsBadge(_worker.Text) && !PackRules.IsQaBadge(_worker.Text); } }
        private bool QaOk { get { return !_overLimit || PackRules.IsQaBadge(_qa.Text); } }

        private void OnWorkerScanned(object sender, ScanEventArgs e)
        {
            if (PackRules.IsQaBadge(e.Code)) { Reject(e, "QA 사원증은 작업자 칸에 사용할 수 없습니다 · " + e.Code); return; }
            if (!PackRules.IsBadge(e.Code)) { Reject(e, "사원증이 아닙니다 · " + e.Code); return; }
            UpdateState();
            if (_overLimit && !QaOk) _qa.Focus();
        }

        private void OnQaScanned(object sender, ScanEventArgs e)
        {
            if (!PackRules.IsQaBadge(e.Code)) { Reject(e, "QA 사원증이 아닙니다 · " + e.Code); return; }
            UpdateState();
        }

        // 스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창 — 스캔 이벤트 안에서 모달을 열지 않는다
        private void Reject(ScanEventArgs e, string message)
        {
            e.Accepted = false;
            BeginInvoke((MethodInvoker)(() => { ApcDialog.Warn(this, message); UpdateState(); }));
        }

        private void UpdateState()
        {
            _confirm.Enabled = WorkerOk && QaOk;
            _note.Text = !WorkerOk ? "작업자 사원증 스캔 필요" : !QaOk ? "QA 사원증 스캔 필요" : "";
        }

        private void Finish()
        {
            if (!_confirm.Enabled) return;
            if (!ApcDialog.Confirm(this, "실적을 마감할까요?", "마감", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }

        private static ApcTextBox ReadOnlyBox(string text) { return new ApcTextBox { ReadOnly = true, Text = text }; }
    }
}
