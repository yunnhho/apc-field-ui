using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 실적 마감 dialog. 값은 호출한 화면이 준다(읽기 전용). 마감 조건(포장기 정지, 작업자 사원증, 한도 초과 시 QA 사원증)은
    /// 이 dialog에서 바꿀 수 없다 — 운전 상태는 호출자가 넘기고, 사원증은 스캔만 받는다.
    /// </summary>
    internal sealed class CloseDialog : ApcForm
    {
        private const string QaPrefix = "EMP-7";
        private const string BadgePrefix = "EMP-";

        private readonly bool _running;
        private readonly bool _needQa;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _qa = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public string Worker { get { return _worker.Text; } }
        public string Qa { get { return _qa.Text; } }

        /// <summary>render용: 포장기 정지, 사원증 미스캔(마감 막힌 상태)으로 시작한다.</summary>
        public CloseDialog() : this(new SampleMainViewSource().GetSnapshot(), false) { }

        public CloseDialog(Snapshot snap, bool running)
        {
            SetupDialog("실적 마감", 720);
            _running = running;
            int punched = snap.Punched, defects = snap.DefectTotal;
            _needQa = Judgement.OverLimit(defects, punched);
            WorkOrder order = snap.Order;

            var info = new ApcInfoStrip { Height = ApcTheme.Px(40) };
            info.SetItems("작업 지시", "제품 코드", "배치", "달성률(%)");
            info.SetValue("작업 지시", order.OrderNo);
            info.SetValue("제품 코드", order.Material);
            info.SetValue("배치", order.Batch);
            info.SetValue("달성률(%)", Judgement.Pct(100.0 * snap.Good / order.TargetBlisters));
            AddContent(info);

            var result = new ApcInfoStrip { Height = ApcTheme.Px(40) };
            result.SetItems("양품(블리스터)", "양품(정)", "불량 합계(블리스터)", "불량률(%)");
            result.SetValue("양품(블리스터)", Judgement.Qty(snap.Good));
            result.SetValue("양품(정)", Judgement.Qty(snap.Good * order.TabletsPerBlister));
            result.SetValue("불량 합계(블리스터)", Judgement.Qty(defects));
            result.SetValue("불량률(%)", Judgement.Pct(Judgement.Rate(defects, punched)));
            AddContent(result);

            AddContent(SectionTitle("전자 서명 (사원증 스캔)"));
            _worker.Accepts = c => c.StartsWith(BadgePrefix) && !c.StartsWith(QaPrefix);
            _qa.Accepts = c => c.StartsWith(QaPrefix);
            _qa.Enabled = _needQa;
            _worker.Scanned += (s, e) => { _worker.Text = e.Code; Refresh2(); };
            _qa.Scanned += (s, e) => { _qa.Text = e.Code; Refresh2(); };
            _worker.Attach(this);
            _qa.Attach(this);
            AddFieldRow("작업자", _worker);
            AddFieldRow(_needQa ? "QA 승인 (한도 초과)" : "QA 승인 (해당 없음)", _qa);

            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote();
            Refresh2();
        }

        private void Refresh2()
        {
            string reason = "";
            if (_running) reason = "포장기 운전 중 · 정지 후 마감";
            else if (_worker.Text.Length == 0) reason = "작업자 사원증 스캔 필요";
            else if (_needQa && _qa.Text.Length == 0) reason = "불량률 한도 초과 · QA 사원증 스캔 필요";
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, "실적을 마감하고 SAP로 전송할까요? 마감 후에는 수정할 수 없습니다.", "마감", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
