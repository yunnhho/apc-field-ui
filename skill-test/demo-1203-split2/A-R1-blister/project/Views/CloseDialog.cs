using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog: 마감 내용(읽기 전용) + 작업자 사원증(필수) + QA 사원증(불량률 한도 초과일 때만).
    /// 포장기가 운전 중이면 마감 불가 — 상태는 호출한 화면이 준 값을 읽기 전용으로 보여 준다.
    /// 결과: Worker, Qa.
    /// </summary>
    internal sealed class CloseDialog : ApcForm
    {
        private const string BadgePrefix = "EMP-";
        private const string QaBadgePrefix = "EMP-7";

        private readonly bool _running;
        private readonly bool _qaRequired;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _ok = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        // 샘플: 진행 중인 작업을 포장기 운전 중에 연 상태(마감 불가)
        public CloseDialog() : this(new SampleMainViewSource().CurrentJob(), new MachineState(true, 176, 12)) { }

        public CloseDialog(JobState job, MachineState machine)
        {
            _running = machine.Running;
            _qaRequired = job.OverLimit;
            SetupDialog("실적 마감", 860);

            var order = job.Order;
            var head = new ApcInfoStrip();
            head.SetItems("작업 지시", "제품", "배치");
            head.SetValue("작업 지시", order.WorkOrder);
            head.SetValue("제품", order.ProductCode + "  " + order.ProductName);
            head.SetValue("배치", order.Batch);
            AddContent(head);

            var qty = new ApcInfoStrip();
            qty.SetItems("양품(블리스터)", "양품(정)", "불량 합계(블리스터)", "불량률(%)");
            qty.SetValue("양품(블리스터)", job.Good.ToString("#,0", CultureInfo.InvariantCulture));
            qty.SetValue("양품(정)", job.GoodTablets.ToString("#,0", CultureInfo.InvariantCulture));
            qty.SetValue("불량 합계(블리스터)", job.Defects.ToString("#,0", CultureInfo.InvariantCulture));
            qty.SetValue("불량률(%)", job.DefectRate.ToString("0.0", CultureInfo.InvariantCulture));
            AddContent(qty);

            var goal = new ApcInfoStrip();
            goal.SetItems("달성률(%)", "목표(블리스터)", "시작 시각");
            goal.SetValue("달성률(%)", job.Achievement.ToString("0.0", CultureInfo.InvariantCulture));
            goal.SetValue("목표(블리스터)", order.TargetBlisters.ToString("#,0", CultureInfo.InvariantCulture));
            goal.SetValue("시작 시각", job.StartedAt.ToString("HH:mm:ss"));
            AddContent(goal);

            _worker.Accepts = c => c.StartsWith(BadgePrefix, StringComparison.Ordinal) && !c.StartsWith(QaBadgePrefix, StringComparison.Ordinal);
            _qa.Accepts = c => c.StartsWith(QaBadgePrefix, StringComparison.Ordinal);
            _qa.Enabled = _qaRequired;
            _worker.Attach(this);
            _qa.Attach(this);
            AddFieldRow("작업자 사원증", _worker);
            AddFieldRow("QA 사원증", _qa, FieldCaption(_qaRequired ? "불량률 상한 초과 · QA 승인 필요" : "불량률 상한 이하 · 불필요"));

            var cancel = new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel };
            SetFooter(cancel, _ok);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote("");
            _ok.Click += (s, e) => Confirm();
            _worker.Scanned += (s, e) => { e.Accepted = _worker.Accepts(e.Code); Refresh2(); if (_qaRequired && e.Accepted) _qa.Focus(); };
            _qa.Scanned += (s, e) => { e.Accepted = _qa.Accepts(e.Code); Refresh2(); };
            Refresh2();
        }

        public string Worker { get { return _worker.Text; } }
        public string Qa { get { return _qaRequired ? _qa.Text : ""; } }

        /// <summary>마감을 막는 이유를 모두 모은다(빈 목록 = 마감 가능).</summary>
        private List<string> Unmet()
        {
            var unmet = new List<string>();
            if (_running) unmet.Add("포장기 운전 중(정지 후 마감)");
            if (_worker.Text.Length == 0) unmet.Add("작업자 사원증 스캔");
            if (_qaRequired && _qa.Text.Length == 0) unmet.Add("QA 사원증 스캔");
            return unmet;
        }

        private void Refresh2()
        {
            var unmet = Unmet();
            _ok.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet);
        }

        private void Confirm()
        {
            if (Unmet().Count > 0) return;
            if (!ApcDialog.Confirm(this, "실적을 마감하고 SAP로 전송할까요? 마감 후에는 되돌릴 수 없습니다.")) return;
            DialogResult = DialogResult.OK;
        }
    }
}
