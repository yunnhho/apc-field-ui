using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감: 읽기 전용 요약 + 작업자 사원증 스캔(+ 불량률 상한 초과면 QA 사원증).
    /// 막는 조건(운전 중·서명 없음)은 호출한 쪽이 넘긴 값과 스캔 결과로만 정해지고, 화면에서 풀 수 없다.
    /// </summary>
    internal sealed class CloseResultDialog : ApcForm
    {
        private const int CardHeight = 130;
        private readonly CloseSummary _summary;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _ok = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        /// <summary>마감 서명한 작업자 / QA(필요 없으면 "").</summary>
        public string Worker { get; private set; }
        public string Qa { get; private set; }

        public CloseResultDialog() : this(SampleSummary()) { }

        private static CloseSummary SampleSummary()
        {
            var src = new SampleMainViewSource();
            MachineState m = src.GetMachine();
            var counts = src.GetDefectCounts();
            int defects = 0;
            foreach (int v in counts.Values) defects += v;
            return new CloseSummary(src.GetRun(), m.TotalPunched - defects, m.TotalPunched, counts, false);   // 정지 상태, 서명 전 = 막힌 상태
        }

        public CloseResultDialog(CloseSummary summary)
        {
            _summary = summary;
            WorkOrder order = summary.Run.Order;
            SetupDialog("실적 마감", 1100);

            var strip = new ApcInfoStrip { Height = ApcTheme.Px(ApcLayout.FieldHeight) };
            strip.SetItems("작업 지시", "제품", "배치 번호");
            strip.SetValue("작업 지시", order.Code);
            strip.SetValue("제품", order.ProductName);
            strip.SetValue("배치 번호", order.Batch);
            AddContent(strip);

            decimal rate = PackJudge.Rate(summary.DefectTotal, summary.Punched);
            decimal achieved = 100m * summary.GoodBlisters / order.TargetBlisters;
            var rateStatus = summary.OverLimit ? StatusKind.Warn : StatusKind.Run;
            AddContentRow(
                Card("양품", PackJudge.Count(summary.GoodBlisters), "블리스터", PackJudge.Count(summary.GoodBlisters * order.TabletsPerBlister) + " 정", StatusKind.Run),
                Card("불량 합계", PackJudge.Count(summary.DefectTotal), "블리스터", "", StatusKind.Run),
                Card("불량률", PackJudge.Percent(rate), "%", summary.OverLimit ? "상한 초과 (상한 " + PackJudge.Percent(PackJudge.DefectRateLimit) + ")" : "상한 " + PackJudge.Percent(PackJudge.DefectRateLimit) + " 이하", rateStatus),
                Card("달성률", PackJudge.Percent(achieved), "%", "목표 " + PackJudge.Count(order.TargetBlisters) + " 블리스터", StatusKind.Run));

            _worker.Accepts = Barcodes.IsWorker;
            _qa.Accepts = Barcodes.IsQa;
            _worker.Attach(this);
            _qa.Attach(this);
            _worker.Scanned += (s, e) => OnBadge(_worker, e, Barcodes.IsWorker, "작업자 사원증이 아닙니다: ");
            _qa.Scanned += (s, e) => OnBadge(_qa, e, Barcodes.IsQa, "QA 사원증(EMP-7…)이 아닙니다: ");

            AddFieldRow("작업자 서명", _worker);
            if (summary.OverLimit) AddFieldRow("QA 승인", _qa);
            else
            {
                _qa.Enabled = false;
                _qa.Width = ApcTheme.Px(300);
                AddFieldRow("QA 승인", _qa, FieldCaption("불량률 상한 이내 · 서명 불필요"));
            }

            _note = SetFooterNote("");
            _ok.Click += (s, e) => Finish();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);   // 스캔 Enter가 있으므로 AcceptButton 없음
            UpdateState();
        }

        private static ApcValueCard Card(string title, string value, string unit, string footer, StatusKind status)
        {
            return new ApcValueCard { Title = title, Value = value, Unit = unit, Footer = footer, Status = status, Height = ApcTheme.Px(CardHeight) };
        }

        private void OnBadge(ApcScanBox box, ScanEventArgs e, Predicate<string> valid, string message)
        {
            e.Accepted = valid(e.Code);
            if (e.Accepted) { UpdateState(); return; }
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, message + e.Code)));   // 스캔 처리 뒤에 경고창
        }

        private bool NeedQa { get { return _summary.OverLimit; } }

        private void UpdateState()
        {
            string reason = _summary.MachineRunning ? "포장기 운전 중 · 정지 후 마감"
                : !Barcodes.IsWorker(_worker.Text) ? "작업자 사원증 스캔 필요"
                : NeedQa && !Barcodes.IsQa(_qa.Text) ? "QA 사원증 스캔 필요 · 불량률 상한 초과"
                : "";
            _ok.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Finish()
        {
            if (!_ok.Enabled) return;
            Worker = _worker.Text;
            Qa = NeedQa ? _qa.Text : "";
            DialogResult = DialogResult.OK;
        }
    }
}
