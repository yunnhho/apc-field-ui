using System;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog. 값은 메인 화면이 넘기고(읽기 전용), 여기서는 서명(사원증 스캔)만 받는다.
    /// 막힌 마감: 포장기 운전 중 · 작업자 미서명 · 불량률 한도 초과인데 QA 미서명 — 이유는 확정 버튼 왼쪽에 글로 보인다.
    /// 포장기 운전 상태는 1초마다 다시 읽는다(정지 → 마감 가능).
    /// </summary>
    internal sealed class CloseoutDialog : ApcForm
    {
        private const int ScanWidth = 240, PollMs = 1000;

        private readonly Func<bool> _machineRunning;
        private readonly bool _qaRequired;
        private readonly int _pendingStops;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly Timer _poll = new Timer { Interval = PollMs };

        /// <summary>샘플(render): 불량률 한도 초과 + 포장기 운전 중 = 막힌 상태.</summary>
        public CloseoutDialog() : this(new SampleMainViewSource()) { }

        private CloseoutDialog(SampleMainViewSource sample)
            : this(sample.CurrentSession().Order, sample.ReadProduction(), () => sample.ReadProduction().Running) { }

        public CloseoutDialog(WorkOrder order, ProductionSnapshot totals, Func<bool> machineRunning)
        {
            _machineRunning = machineRunning;
            _pendingStops = totals.PendingStops().Count;
            _qaRequired = ProductionRules.RateExceeded(totals.Defects, totals.Punches);
            SetupDialog("실적 마감", 760);

            var order1 = new ApcInfoStrip();
            order1.SetItems("작업 지시", "제품", "배치");
            order1.SetValue("작업 지시", order.OrderNo);
            order1.SetValue("제품", order.ProductCode + "  " + order.ProductName);
            order1.SetValue("배치", order.Batch);

            decimal achievement = order.TargetBlisters > 0 ? totals.Good * 100m / order.TargetBlisters : 0m;
            var qty = new ApcInfoStrip();
            qty.SetItems("양품(블리스터)", "양품(정)", "불량 합계(블리스터)");
            qty.SetValue("양품(블리스터)", totals.Good.ToString("#,0", CultureInfo.InvariantCulture));
            qty.SetValue("양품(정)", (totals.Good * (long)order.TabletsPerBlister).ToString("#,0", CultureInfo.InvariantCulture));
            qty.SetValue("불량 합계(블리스터)", totals.Defects.ToString("#,0", CultureInfo.InvariantCulture));
            var ratio = new ApcInfoStrip();
            ratio.SetItems("불량률(%)", "달성률(%)");
            ratio.SetValue("불량률(%)", ProductionRules.RateText(totals.Defects, totals.Punches));
            ratio.SetValue("달성률(%)", achievement.ToString("0.0", CultureInfo.InvariantCulture));

            _worker.Width = ApcTheme.Px(ScanWidth);
            _qa.Width = ApcTheme.Px(ScanWidth);
            _qa.Enabled = _qaRequired;
            _worker.Accepts = c => ProductionRules.IsBadgeCode(c) && !ProductionRules.IsQaBadge(c);
            _qa.Accepts = ProductionRules.IsQaBadge;
            _worker.Attach(this);
            _qa.Attach(this);

            AddContent(SectionTitle("작업"));
            AddContent(order1);
            AddContent(SectionTitle("실적"));
            AddContent(qty);
            AddContent(ratio);
            AddContent(SectionTitle("서명 (사원증 스캔)"));
            AddFieldRow("작업자 사원증", _worker, Hint("작업자 서명"));
            AddFieldRow("QA 사원증", _qa, Hint(_qaRequired ? "불량률 한도 초과 · QA 필수" : "불량률 한도 이내 · 불필요"));

            _confirm.Click += (s, e) => Submit(order);
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote();

            _worker.Scanned += (s, e) => OnScanned(e, _worker, "작업자 사원증");
            _qa.Scanned += (s, e) => OnScanned(e, _qa, "QA 사원증(EMP-7…)");
            _poll.Tick += (s, e) => UpdateState();
            FormClosed += (s, e) => { _poll.Stop(); _poll.Dispose(); };
            Shown += (s, e) => { _poll.Start(); _worker.Focus(); };
            UpdateState();
        }

        public string WorkerId { get; private set; }
        public string QaId { get; private set; }

        // 이 칸이 받지 못하는 코드(다른 칸이 못 받은 코드)는 거부한다 — 경고는 스캔 처리가 끝난 뒤에 띄운다.
        private void OnScanned(ScanEventArgs e, ApcScanBox box, string expected)
        {
            bool ok = box.Accepts(e.Code);
            e.Accepted = ok;
            if (!ok) BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, expected + "을 스캔하세요: " + e.Code)));
            else if (box == _worker && _qaRequired && _qa.Text.Length == 0) BeginInvoke((MethodInvoker)(() => _qa.Focus()));
            BeginInvoke((MethodInvoker)UpdateState);
        }

        private string BlockedReason()
        {
            if (_pendingStops > 0) return "정지 사유 입력 필요 · " + _pendingStops + "건";
            if (_machineRunning()) return "포장기 운전 중 · 정지 후 마감";
            if (_worker.Text.Length == 0) return "작업자 사원증 스캔 필요";
            if (_qaRequired && _qa.Text.Length == 0) return "QA 사원증 스캔 필요";
            return "";
        }

        private void UpdateState()
        {
            string reason = BlockedReason();
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Submit(WorkOrder order)
        {
            if (BlockedReason().Length > 0) { UpdateState(); return; }   // 운전이 다시 시작됐을 수 있다
            if (!ApcDialog.Confirm(this, order.OrderNo + " 실적을 마감하고 SAP로 전송할까요? 마감 후에는 수정할 수 없습니다.", "마감", ApcButtonVariant.Danger)) return;
            WorkerId = _worker.Text;
            QaId = _qaRequired ? _qa.Text : "";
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
