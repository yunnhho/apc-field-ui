using System;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감: 지시·수량을 읽기 전용으로 보여 주고, 작업자 사원증(불량률 한도 초과면 QA 사원증까지)을 스캔해야 마감한다.
    /// 불량률 초과 여부는 호출한 화면이 넘긴 값이라 이 dialog에서 바꿀 수 없다. 처음엔 막힌 상태.
    /// </summary>
    internal sealed class CloseDialog : ApcForm
    {
        private const string WorkerPrefix = "EMP-", QaPrefix = "EMP-7";
        private const int ProductNameMaxChars = 30;

        private readonly CloseSummary _summary;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public CloseDialog() : this(SampleSummary()) { }

        public CloseDialog(CloseSummary summary)
        {
            _summary = summary;
            SetupDialog("실적 마감", 700);

            var order = new ApcInfoStrip();
            order.SetItems("작업 지시", "제품", "배치");
            order.SetValue("작업 지시", summary.Order.WorkOrder);
            order.SetValue("제품", Shorten(summary.Order.ProductName));
            order.SetValue("배치", summary.Order.Batch);

            var good = new ApcInfoStrip();
            good.SetItems("양품 (블리스터)", "양품 (정)", "달성률 (%)");
            good.SetValue("양품 (블리스터)", summary.GoodBlisters.ToString("#,0", CultureInfo.InvariantCulture));
            good.SetValue("양품 (정)", summary.GoodTablets.ToString("#,0", CultureInfo.InvariantCulture));
            good.SetValue("달성률 (%)", (100.0 * summary.GoodTablets / summary.Order.TargetTablets).ToString("0.0", CultureInfo.InvariantCulture));

            var defect = new ApcInfoStrip();
            defect.SetItems("불량 합계 (블리스터)", "불량률 (%)");
            defect.SetValue("불량 합계 (블리스터)", summary.DefectTotal.ToString("#,0", CultureInfo.InvariantCulture));
            defect.SetValue("불량률 (%)", RateRule.Text(summary.DefectTotal, summary.TotalPunched));

            AddContent(order);
            AddContent(good);
            AddContent(defect);

            if (summary.OverLimit)
                AddContent(new ApcNoticeBar { Status = StatusKind.Warn, Text = "불량률 한도 초과", Detail = "QA 사원증까지 스캔해야 마감" });

            AddContent(SectionTitle("전자 서명 (사원증 스캔)"));
            AddFieldRow("작업자 사원증", _worker);
            if (summary.OverLimit) AddFieldRow("QA 사원증", _qa);

            _worker.Accepts = c => c.StartsWith(WorkerPrefix, StringComparison.OrdinalIgnoreCase) && !c.StartsWith(QaPrefix, StringComparison.OrdinalIgnoreCase);
            _qa.Accepts = c => c.StartsWith(QaPrefix, StringComparison.OrdinalIgnoreCase);
            _worker.Attach(this);
            if (summary.OverLimit) _qa.Attach(this);

            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote("");
            UpdateGate();

            // 스캔 이벤트는 모든 칸을 만든 뒤에 연결한다.
            _worker.Scanned += (s, e) => OnScanned(_worker, e, "작업자 사원증(EMP-)이 아닙니다: ", _qa);
            _qa.Scanned += (s, e) => OnScanned(_qa, e, "QA 사원증(EMP-7)이 아닙니다: ", null);
        }

        public string WorkerBadge { get { return _worker.Text.Trim(); } }
        public string QaBadge { get { return _qa.Text.Trim(); } }

        private static string Shorten(string name)
        {
            return name.Length <= ProductNameMaxChars ? name : name.Substring(0, ProductNameMaxChars - 1) + "…";
        }

        private static CloseSummary SampleSummary()
        {
            var order = new SampleMainViewSource().FindOrder("WO-261130-021");
            return new CloseSummary(order, 82460, 520, 82980, true, new DateTime(2026, 11, 30, 8, 30, 0));
        }

        private void OnScanned(ApcScanBox box, ScanEventArgs e, string rejectText, ApcScanBox next)
        {
            bool ok = box.Accepts(e.Code);
            e.Accepted = ok;
            if (!ok)
            {
                BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, rejectText + e.Code)));
                return;
            }
            box.Text = e.Code;
            UpdateGate();
            if (next != null && next.Text.Length == 0) next.Focus();
        }

        private void UpdateGate()
        {
            bool workerOk = _worker.Text.Trim().Length > 0;
            bool qaOk = !_summary.OverLimit || _qa.Text.Trim().Length > 0;
            _confirm.Enabled = workerOk && qaOk;
            _note.Text = !workerOk ? "작업자 사원증 스캔 필요" : !qaOk ? "QA 사원증 스캔 필요 · 불량률 한도 초과" : "";
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, "실적을 마감할까요? 마감 후에는 수정할 수 없습니다.")) return;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
