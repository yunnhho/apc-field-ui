using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog. 값은 호출한 화면이 준다(읽기 전용). 이 dialog가 하는 일은 사원증 스캔뿐:
    /// 작업자 사원증 필수, 불량률 한도 초과면 QA 사원증(EMP-7…)까지. 운전 중이면 마감 불가.
    /// </summary>
    internal sealed class CloseDialog : ApcForm
    {
        private const string QaPrefix = "EMP-7";
        private const string BadgePrefix = "EMP-";

        private readonly bool _over;
        private readonly bool _running;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public string WorkerId { get { return _worker.Text.Trim(); } }
        public string QaId { get { return _over ? _qa.Text.Trim() : ""; } }

        // 샘플: 한도 초과 + 포장기 정지 + 아직 스캔 없음 → 마감 버튼이 막힌 상태
        public CloseDialog() : this(new SampleMainViewSource(), false) { }

        public CloseDialog(IMainViewSource source, bool machineRunning)
        {
            var order = source.GetOrder();
            var c = source.GetCounters();
            _running = machineRunning;
            _over = PackRules.IsOverLimit(c.DefectTotal, c.Punch);
            SetupDialog("실적 마감", 760);

            var orderStrip = new ApcInfoStrip();
            orderStrip.SetItems("작업 지시", "제품", "배치");
            orderStrip.SetValue("작업 지시", order.OrderNo);
            orderStrip.SetValue("제품", order.MaterialCode + " " + order.MaterialName);
            orderStrip.SetValue("배치", order.Batch);
            AddContent(orderStrip);

            var qtyStrip = new ApcInfoStrip();
            qtyStrip.SetItems("양품(블리스터)", "양품(정)", "불량 합계");
            qtyStrip.SetValue("양품(블리스터)", PackRules.Count(c.Good));
            qtyStrip.SetValue("양품(정)", PackRules.Count((long)c.Good * order.TabletsPerBlister));
            qtyStrip.SetValue("불량 합계", PackRules.Count(c.DefectTotal));
            AddContent(qtyStrip);

            var rateStrip = new ApcInfoStrip();
            rateStrip.SetItems("불량률(%)", "달성률(%)");
            rateStrip.SetValue("불량률(%)", PackRules.Percent(PackRules.RatePercent(c.DefectTotal, c.Punch)));
            rateStrip.SetValue("달성률(%)", PackRules.Percent(PackRules.AchievePercent(c.Good, order.TargetBlisters)));
            AddContent(rateStrip);

            if (_over)
                AddContent(new ApcNoticeBar { Status = StatusKind.Warn, Text = "불량률 한도 초과", Detail = "한도 " + PackRules.Percent(PackRules.DefectRateLimitPercent) + " % · QA 사원증 스캔 필요" });

            _worker.Accepts = code => code.StartsWith(BadgePrefix, StringComparison.Ordinal) && !code.StartsWith(QaPrefix, StringComparison.Ordinal);
            _qa.Accepts = code => code.StartsWith(QaPrefix, StringComparison.Ordinal);
            _worker.Scanned += OnScanned;
            _qa.Scanned += OnScanned;
            AddFieldRow("작업자 사원증", _worker);
            if (_over) AddFieldRow("QA 사원증", _qa);
            _worker.Attach(this);
            if (_over) _qa.Attach(this);

            _confirm.Click += (s, e) => ConfirmClose(order);
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote("");
            UpdateConfirm();
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            var box = (ApcScanBox)sender;
            e.Accepted = box.Accepts(e.Code);
            if (!e.Accepted)
                BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, box == _worker ? "작업자 사원증이 아닙니다: " + e.Code : "QA 사원증(EMP-7…)이 아닙니다: " + e.Code)));
            else
                BeginInvoke((MethodInvoker)UpdateConfirm);
        }

        // 막힌 이유를 모두 나열한다(첫 번째만이 아니라)
        private void UpdateConfirm()
        {
            var reasons = new List<string>();
            if (_running) reasons.Add("포장기 운전 중 · 정지 후 마감");
            if (WorkerId.Length == 0) reasons.Add("작업자 사원증 스캔");
            if (_over && _qa.Text.Trim().Length == 0) reasons.Add("QA 사원증 스캔");
            _confirm.Enabled = reasons.Count == 0;
            _note.Text = string.Join(" · ", reasons.ToArray());
        }

        private void ConfirmClose(OrderInfo order)
        {
            if (!ApcDialog.Confirm(this, order.OrderNo + " 실적을 마감하고 SAP로 전송합니다. 마감 후에는 수정할 수 없습니다.", "마감", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
