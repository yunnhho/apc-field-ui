using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CrimpCellOps.Data;

namespace CrimpCellOps.Views
{
    /// <summary>
    /// 작업 종료: 지시·양품·불량·불량률·달성률은 읽기 전용, 작업자 사원증 스캔.
    /// 불량률이 한도를 넘으면 반장 사원증(EMP-9…)까지 스캔해야 [작업 종료]가 켜진다.
    /// </summary>
    internal sealed class EndWorkDialog : ApcForm
    {
        private const int DialogWidth = 640;

        private readonly ApcScanBox _operator = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _foreman = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "작업 종료", Variant = ApcButtonVariant.Danger };
        private readonly bool _needForeman;
        private readonly Label _note;

        // 샘플: 불량률 한도 초과 상태(반장 확인이 필요한 막힘 상태)로 시작해 PNG에 이유가 보이게 한다.
        public EndWorkDialog() : this(new WorkSnapshot("WO-261203-002", "도어 하네스 FR-LH", 12000, 7628, 31, DateTime.Today.AddHours(6), "AP-014", 312450)) { }

        public EndWorkDialog(WorkSnapshot work)
        {
            SetupDialog("작업 종료", DialogWidth);
            _needForeman = CrimpRules.IsDefectRateOver(work.Good, work.Bad);

            var first = new ApcInfoStrip();
            first.SetItems("지시", "양품(EA)", "불량(EA)");
            first.SetValue("지시", work.OrderNo);
            first.SetValue("양품(EA)", CrimpRules.Qty(work.Good));
            first.SetValue("불량(EA)", CrimpRules.Qty(work.Bad));
            AddContent(first);
            var second = new ApcInfoStrip();
            second.SetItems("불량률(%)", "달성률(%)");
            second.SetValue("불량률(%)", CrimpRules.Percent(CrimpRules.DefectRatePercent(work.Good, work.Bad)));
            second.SetValue("달성률(%)", CrimpRules.Percent(CrimpRules.AchievementPercent(work.Good, work.TargetQty)));
            AddContent(second);

            if (_needForeman)
            {
                var bar = new ApcNoticeBar { Status = StatusKind.Alarm, Text = "불량률 한도 초과", Detail = "한도 " + CrimpRules.Percent(CrimpRules.DefectRateLimitPercent) + " % · 반장 확인 필요" };
                AddContent(bar);
            }

            _operator.Accepts = c => CrimpRules.IsBadge(c) && !(_needForeman && CrimpRules.IsForeman(c));
            _operator.Attach(this);
            _operator.Scanned += (s, e) => { e.Accepted = _operator.Accepts(e.Code); ShowUnmet(); };
            AddFieldRow("작업자 사원증", _operator);
            if (_needForeman)
            {
                _foreman.Accepts = CrimpRules.IsForeman;
                _foreman.Attach(this);
                _foreman.Scanned += (s, e) => { e.Accepted = CrimpRules.IsForeman(e.Code); ShowUnmet(); };
                AddFieldRow("반장 사원증", _foreman);
            }

            _confirm.Click += (s, e) => { if (ShowUnmet()) DialogResult = DialogResult.OK; };
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote("");
            ShowUnmet();
        }

        public string OperatorId { get { return _operator.Text; } }
        public string ForemanId { get { return _needForeman ? _foreman.Text : null; } }

        private bool ShowUnmet()
        {
            var unmet = new List<string>();
            if (!CrimpRules.IsBadge(_operator.Text)) unmet.Add("작업자 사원증 스캔");
            if (_needForeman && !CrimpRules.IsForeman(_foreman.Text)) unmet.Add("반장 사원증 스캔");
            _confirm.Enabled = unmet.Count == 0;
            if (_note != null) _note.Text = string.Join(" · ", unmet.ToArray());
            return unmet.Count == 0;
        }
    }
}
