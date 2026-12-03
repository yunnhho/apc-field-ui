using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog. 값은 읽기 전용, 입력은 사원증 스캔뿐.
    /// 작업자 사원증 필수, 불량률이 한도 초과면 QA 사원증(EMP-7…)까지. 막힌 이유는 확인 버튼 왼쪽에 모두 글로 보인다.
    /// 포장기 운전 중 여부는 호출한 화면이 준다(dialog에서 바꿀 수 없음).
    /// </summary>
    internal sealed class CloseOutDialog : ApcForm
    {
        private readonly CloseSummary _summary;
        private readonly bool _needQa;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _ok = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly System.Windows.Forms.Label _note;

        public CloseOutDialog() : this(new CloseSummary(
            new OrderInfo("WO-261130-021", "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0347", 120000, 10, 3, "REL"), 7520, 29, false)) { }

        public CloseOutDialog(CloseSummary summary)
        {
            _summary = summary;
            _needQa = PackJudge.OverLimit(summary.DefectTotal, summary.Punched);
            SetupDialog("실적 마감", 760);

            var o = summary.Order;
            var info = new ApcInfoStrip();
            info.SetItems("작업 지시", "제품", "배치");
            info.SetValue("작업 지시", o.OrderNo);
            info.SetValue("제품", o.Matnr);
            info.SetValue("배치", o.Charg);
            AddContent(info);

            var result = new ApcInfoStrip();
            result.SetItems("양품(블리스터)", "양품(정)", "불량 합계", "불량률(%)");
            result.SetValue("양품(블리스터)", PackJudge.Count(summary.Good));
            result.SetValue("양품(정)", PackJudge.Count(summary.GoodTablets));
            result.SetValue("불량 합계", PackJudge.Count(summary.DefectTotal));
            result.SetValue("불량률(%)", PackJudge.RateText(summary.DefectTotal, summary.Punched));
            AddContent(result);

            var achieve = new ApcInfoStrip();
            achieve.SetItems("달성률(%)", "목표(정)");
            achieve.SetValue("달성률(%)", (100.0 * summary.GoodTablets / o.TargetTablets).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            achieve.SetValue("목표(정)", PackJudge.Count(o.TargetTablets));
            AddContent(achieve);

            _worker.Accepts = c => c.StartsWith(PackJudge.WorkerBadgePrefix, StringComparison.Ordinal) && !c.StartsWith(PackJudge.QaBadgePrefix, StringComparison.Ordinal);
            _qa.Accepts = c => c.StartsWith(PackJudge.QaBadgePrefix, StringComparison.Ordinal);
            _qa.Enabled = _needQa;
            AddContent(SectionTitle("전자 서명 (사원증 스캔)"));
            AddFieldRow("작업자", _worker);
            AddFieldRow("QA 승인", _qa, FieldCaption(_needQa ? "불량률 한도 초과 · QA 필요" : "한도 이내 · QA 불필요"));

            _ok.Click += (s, e) => DialogResult = DialogResult.OK;
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);

            _worker.Attach(this);
            _qa.Attach(this);
            _worker.Scanned += (s, e) => { e.Accepted = true; UpdateState(); };
            _qa.Scanned += (s, e) => { e.Accepted = true; UpdateState(); };
            UpdateState();
        }

        public string Worker { get { return _worker.Text; } }
        public string Qa { get { return _needQa ? _qa.Text : ""; } }

        private void UpdateState()
        {
            var reasons = new System.Collections.Generic.List<string>();
            if (_summary.MachineRunning) reasons.Add("포장기 운전 중");
            if (_worker.Text.Length == 0) reasons.Add("작업자 사원증 스캔 필요");
            if (_needQa && _qa.Text.Length == 0) reasons.Add("QA 사원증 스캔 필요");
            _note.Text = string.Join(" · ", reasons.ToArray());
            _ok.Enabled = reasons.Count == 0;
        }
    }
}
