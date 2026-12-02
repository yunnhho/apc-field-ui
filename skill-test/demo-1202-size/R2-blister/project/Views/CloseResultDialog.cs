using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>실적 마감: 값은 읽기 전용, 작업자 사원증(불량률 초과면 QA 사원증도) 스캔 후에만 마감.</summary>
    internal sealed class CloseResultDialog : ApcForm
    {
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly bool _overLimit, _running;

        public string WorkerBadge { get { return _worker.Text; } }
        public string QaBadge { get { return _overLimit ? _qa.Text : ""; } }

        // 샘플: 불량률 한도 초과, 사원증을 아직 스캔하지 않은 막힌 상태
        public CloseResultDialog() : this(SampleSession(), SampleTotals(), false) { }

        public CloseResultDialog(WorkSession session, ProductionTotals totals, bool running)
        {
            _running = running;
            _overLimit = PackRules.IsOverLimit(totals.DefectTotal, totals.Punched);
            SetupDialog("실적 마감", 640);
            WorkOrder order = session.Order;

            AddContent(Strip(new[] { "작업 지시", "배치" }, new[] { order.OrderNo, order.Charg }));
            AddContent(Strip(new[] { "제품" }, new[] { order.Maktx }));
            AddContent(Strip(new[] { "양품(블리스터)", "양품(정)", "달성률(%)" },
                new[] { PackRules.Count(totals.Good), PackRules.Count(totals.Good * order.TabletsPerBlister), (totals.Good * 100m / order.TargetBlisters).ToString("0.0") }));
            AddContent(Strip(new[] { "불량 합계", "불량률(%)" },
                new[] { PackRules.Count(totals.DefectTotal), PackRules.FormatRate(totals.DefectTotal, totals.Punched) }));
            if (_overLimit)
                AddContent(new ApcNoticeBar { Status = StatusKind.Warn, Text = "불량률 한도 초과", Detail = "QA 사원증 스캔 필요", Height = ApcTheme.Px(44) });

            _worker.Accepts = c => PackRules.IsBadge(c) && !PackRules.IsQaBadge(c);
            _qa.Accepts = c => PackRules.IsQaBadge(c);
            _worker.Attach(this);
            AddFieldRow("작업자 사원증", _worker);
            if (_overLimit) { _qa.Attach(this); AddFieldRow("QA 사원증", _qa); }
            _worker.Scanned += OnScanned;
            _qa.Scanned += OnScanned;

            var cancel = new ApcButton { Text = "취소" };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            _confirm.Click += (s, e) => DialogResult = DialogResult.OK;
            SetFooter(cancel, _confirm);
            _note = SetFooterNote("");
            Update();
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            var box = (ApcScanBox)sender;
            bool ok = box.Accepts(e.Code);
            e.Accepted = ok;
            if (ok) Update();
            else BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, box == _qa ? "QA 사원증(EMP-7…)이 아닙니다: " + e.Code : "작업자 사원증(QA 제외)이 아닙니다: " + e.Code)));
        }

        private new void Update()
        {
            string block = _running ? "포장기 운전 중 · 정지 후 마감"
                : _worker.Text.Length == 0 ? "작업자 사원증 스캔 전"
                : _overLimit && _qa.Text.Length == 0 ? "QA 사원증 스캔 전"
                : null;
            _confirm.Enabled = block == null;
            _note.Text = block ?? "";
        }

        private static ApcInfoStrip Strip(string[] names, string[] values)
        {
            var strip = new ApcInfoStrip();
            strip.SetItems(names);
            for (int i = 0; i < names.Length; i++) strip.SetValue(names[i], values[i]);
            return strip;
        }

        private static WorkSession SampleSession()
        {
            return new WorkSession(new WorkOrder("WO-261130-021", "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0347", 1500000, 10, 3, "REL"), "EMP-41872", "05:10:05");
        }

        private static ProductionTotals SampleTotals()
        {
            return new ProductionTotals(129900, new[] { 183, 399, 121, 100 });
        }
    }
}
