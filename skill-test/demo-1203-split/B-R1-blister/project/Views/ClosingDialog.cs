using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog. 값은 읽기 전용, 작업자 사원증 스캔 필수, 불량률이 한도를 넘으면 QA 사원증(EMP-7…)까지.
    /// 부른 쪽은 ShowDialog(FindForm()) == OK일 때 WorkerBadge·QaBadge를 읽어 SAP 실적 저장으로 넘긴다.
    /// </summary>
    internal sealed class ClosingDialog : ApcForm
    {
        private const int DialogWidth = 640;
        private const int ScanWidth = 240;

        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly bool _qaRequired;

        public ClosingDialog() : this(new SampleMainViewSource()) { }

        private ClosingDialog(SampleMainViewSource s) : this(s.GetJob(), GoodOf(s), s.GetDefects(), s.GetCounter().TotalPunched) { }

        public ClosingDialog(JobState job, int good, DefectCounts defects, int totalPunched)
        {
            _qaRequired = PackRules.IsOverLimit(defects.Total, totalPunched);
            SetupDialog("실적 마감", DialogWidth);

            OrderInfo o = job.Order;
            double achieved = good * (double)o.TabletsPerBlister * 100.0 / o.TargetTablets;
            double rate = PackRules.RatePercent(defects.Total, totalPunched);

            AddContent(Strip(new[] { "작업 지시", "제품", "배치 번호" }, new[] { o.WorkOrder, o.ProductName, o.Batch }));
            AddContent(Strip(new[] { "양품(블리스터)", "양품(정)", "달성률(%)" },
                new[] { PackRules.Count(good), PackRules.Count(good * o.TabletsPerBlister), PackRules.Pct(achieved) }));
            AddContent(Strip(new[] { "불량 합계(블리스터)", "불량률(%)" },
                new[] { PackRules.Count(defects.Total), PackRules.Pct(rate) }));

            AddContent(SectionTitle("전자 서명 (사원증 스캔)"));
            _worker.Width = ApcTheme.Px(ScanWidth);
            _qa.Width = ApcTheme.Px(ScanWidth);
            _qa.Enabled = _qaRequired;
            AddFieldRow("작업자", _worker, FieldCaption(job.WorkerBadge == null ? "" : "작업 시작: " + job.WorkerBadge));
            AddFieldRow("QA", _qa, FieldCaption(_qaRequired ? "한도 초과 · QA 필수" : "한도 이내 · QA 불필요"));

            _worker.Accepts = c => c.StartsWith("EMP-", StringComparison.Ordinal) && !PackRules.IsQaBadge(c);
            _qa.Accepts = c => _qaRequired && PackRules.IsQaBadge(c);
            _worker.Attach(this);
            _qa.Attach(this);

            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote("");
            _confirm.Click += (sender, e) => DialogResult = DialogResult.OK;   // Enter는 스캔과 섞이므로 AcceptButton 없음

            _worker.Scanned += OnWorkerScanned;
            _qa.Scanned += OnQaScanned;
            UpdateConfirm();
            Shown += (sender, e) => _worker.Focus();
        }

        public string WorkerBadge { get { return _worker.Text; } }
        public string QaBadge { get { return _qaRequired ? _qa.Text : ""; } }

        private static int GoodOf(IMainViewSource s)
        {
            return s.GetCounter().TotalPunched - s.GetDefects().Total;
        }

        private static ApcInfoStrip Strip(string[] names, string[] values)
        {
            var strip = new ApcInfoStrip();
            strip.SetItems(names);
            for (int i = 0; i < names.Length; i++) strip.SetValue(names[i], values[i]);
            return strip;
        }

        private void OnWorkerScanned(object sender, ScanEventArgs e)
        {
            bool ok = Regex.IsMatch(e.Code, PackRules.BadgePattern) && !PackRules.IsQaBadge(e.Code);
            e.Accepted = ok;
            if (!ok) WarnAfterScan(PackRules.IsQaBadge(e.Code)
                ? "QA 사원증은 불량률이 한도를 넘었을 때만 스캔합니다."
                : "사원증 바코드가 아닙니다: " + e.Code);
            if (ok) { if (_qaRequired) _qa.Focus(); UpdateConfirm(); }
        }

        private void OnQaScanned(object sender, ScanEventArgs e)
        {
            bool ok = Regex.IsMatch(e.Code, PackRules.BadgePattern) && PackRules.IsQaBadge(e.Code);
            e.Accepted = ok;
            if (!ok) WarnAfterScan("QA 사원증(EMP-7…)이 아닙니다: " + e.Code);
            if (ok) UpdateConfirm();
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, message)));
        }

        private void UpdateConfirm()
        {
            string reason = "";
            if (_worker.Text.Length == 0) reason = "작업자 사원증 스캔";
            if (_qaRequired && _qa.Text.Length == 0) reason += (reason.Length > 0 ? " · " : "") + "QA 사원증 스캔";
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
        }
    }
}
