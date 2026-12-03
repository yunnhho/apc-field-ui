using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog: 실적 읽기 전용 + 작업자 사원증 스캔(+ 불량률 한도 초과면 QA 사원증).
    /// 운전 중이면 마감 불가. 막힌 조건은 모두 확정 버튼 옆 글로 보인다. 결과는 OperatorId / QaId.
    /// </summary>
    internal sealed class CloseJobDialog : ApcForm
    {
        private readonly CloseSummary _summary;
        private readonly ApcScanBox _operator = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        // 샘플: 불량률 한도 초과 + 스캔 전 → 마감 막힘 상태
        public CloseJobDialog() : this(CloseSummary.From(new SampleMainViewSource())) { }

        public CloseJobDialog(CloseSummary summary)
        {
            _summary = summary;
            SetupDialog("실적 마감", 900);

            var order = summary.Order;
            var top = new ApcInfoStrip();
            top.SetItems("작업 지시", "제품", "배치 번호", "달성률(%)");
            top.SetValue("작업 지시", order.WorkOrder);
            top.SetValue("제품", order.ProductName);
            top.SetValue("배치 번호", order.Batch);
            top.SetValue("달성률(%)", ProductionStats.Pct(summary.AchievementPct));
            AddContent(top);

            var sums = new ApcInfoStrip();
            sums.SetItems("양품(블리스터)", "양품(정)", "불량 합계(블리스터)", "불량률(%)");
            sums.SetValue("양품(블리스터)", ProductionStats.Qty(summary.GoodBlisters));
            sums.SetValue("양품(정)", ProductionStats.Qty(summary.GoodTablets));
            sums.SetValue("불량 합계(블리스터)", ProductionStats.Qty(summary.Defects));
            sums.SetValue("불량률(%)", ProductionStats.Pct(summary.RatePct));
            AddContent(sums);

            _operator.Accepts = ProductionStats.IsOperatorBadge;
            _operator.Scanned += (s, e) => OnBadgeScanned(_operator, e, ProductionStats.IsOperatorBadge, "작업자 사원증(EMP-)이 아닙니다: ");
            _operator.Attach(this);
            AddFieldRow("작업자 사원증", _operator);

            if (summary.RateOver)
            {
                _qa.Accepts = ProductionStats.IsQaBadge;
                _qa.Scanned += (s, e) => OnBadgeScanned(_qa, e, ProductionStats.IsQaBadge, "QA 사원증(EMP-7)이 아닙니다: ");
                _qa.Attach(this);
                AddFieldRow("QA 사원증", _qa);
            }

            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote();
            UpdateConfirm();
            Shown += (s, e) => _operator.Focus();
        }

        public string OperatorId { get; private set; }
        public string QaId { get; private set; }

        private void OnBadgeScanned(ApcScanBox box, ScanEventArgs e, Predicate<string> valid, string message)
        {
            if (!valid(e.Code))
            {
                e.Accepted = false;
                string text = message + e.Code;
                BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, text)));
                return;
            }
            box.Text = e.Code;
            UpdateConfirm();
            if (box == _operator && _summary.RateOver) _qa.Focus();
        }

        // 막힌 조건을 모두 이어서 보여 준다(확정 버튼 왼쪽 글)
        private List<string> Unmet()
        {
            var unmet = new List<string>();
            if (_summary.Running) unmet.Add("포장기 운전 중 · 정지 후 마감");
            if (_operator.Text.Length == 0) unmet.Add("작업자 사원증 스캔");
            if (_summary.RateOver && _qa.Text.Length == 0) unmet.Add("QA 사원증 스캔");
            return unmet;
        }

        private void UpdateConfirm()
        {
            var unmet = Unmet();
            _confirm.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet);
        }

        private void Confirm()
        {
            if (Unmet().Count > 0) return;
            if (!ApcDialog.Confirm(this, _summary.Order.WorkOrder + " 실적을 마감하고 SAP로 전송할까요?", "마감", ApcButtonVariant.Primary)) return;
            OperatorId = _operator.Text;
            QaId = _summary.RateOver ? _qa.Text : null;
            DialogResult = DialogResult.OK;
        }
    }
}
