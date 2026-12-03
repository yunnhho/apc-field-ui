using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정 dialog. 완료된 배치 내용은 읽기 전용(데이터에서 받음), 입력은 판정·비고·QA 사원증 스캔뿐.
    /// 자동 보류 배치는 "출고 가능"이 목록에 없다(재살균은 새 배치). 주의 배치는 "출고 가능" 선택 시 비고 필수.
    /// 확정 못 하는 이유는 풀어야 할 조건을 전부 푸터에 보인다.
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private const string Release = "출고 가능", Hold = "보류", Discard = "폐기";

        private readonly BatchRecord _batch;
        private readonly bool _autoHold;
        private readonly bool _caution;
        private readonly Predicate<string> _isQaBadge;
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox();
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _blockReason;
        private bool _badgeOk;

        /// <summary>render·갤러리용: 샘플 데이터의 4호기 완료 배치(주의), 판정 전.</summary>
        public QaJudgeDialog() : this(Sample()) { }

        private QaJudgeDialog(SampleMainViewSource source) : this(source.GetPendingBatch(4), source.GetCondition("S121-40"), source.IsQaBadge) { }

        public QaJudgeDialog(BatchRecord batch, SterCondition condition, Predicate<string> isQaBadge)
        {
            _batch = batch;
            _isQaBadge = isQaBadge;
            Verdict judged = RetortRules.JudgeBatch(batch, condition);
            _autoHold = judged.Status == StatusKind.Alarm;
            _caution = judged.Status == StatusKind.Warn;
            SetupDialog("QA 출고 판정", 900);

            var notice = new ApcNoticeBar { Status = judged.Status };
            if (_autoHold) { notice.Text = "자동 보류"; notice.Detail = judged.Reason + " · 출고 가능 선택 불가"; }
            else if (_caution) { notice.Text = "주의 배치"; notice.Detail = judged.Reason + " · 출고 가능은 비고 필수"; }
            else { notice.Text = "정상 배치"; notice.Detail = "F0 " + batch.FinalF0.ToString("0.0") + " 분 (목표 " + condition.TargetF0.ToString("0.0") + " 이상)"; }
            AddContent(notice);

            var info1 = new ApcInfoStrip();
            info1.SetItems("배치 번호", "제품", "카트 수", "수량");
            info1.SetValue("배치 번호", batch.BatchNo);
            info1.SetValue("제품", batch.ProductName);
            info1.SetValue("카트 수", batch.CartCount + "대");
            info1.SetValue("수량", batch.Qty.ToString("#,0"));
            AddContent(info1);

            var info2 = new ApcInfoStrip();
            info2.SetItems("최종 F0(분)", "최소 F0(분)", "목표 F0(분)", "편차 누적(초)");
            info2.SetValue("최종 F0(분)", batch.FinalF0.ToString("0.0"));
            info2.SetValue("최소 F0(분)", condition.MinF0.ToString("0.0"));
            info2.SetValue("목표 F0(분)", condition.TargetF0.ToString("0.0"));
            info2.SetValue("편차 누적(초)", batch.DeviationSec.ToString());
            AddContent(info2);

            AddContent(SectionTitle("이벤트"));
            AddContent(EventGrid(batch));

            AddContent(SectionTitle("판정"));
            _verdict.Items.AddRange(_autoHold ? new object[] { Hold, Discard } : new object[] { Release, Hold, Discard });
            AddFieldRow("판정", _verdict);
            AddFieldRow("비고", _remark);
            _badge.Attach(this);
            AddFieldRow("QA 사원증", _badge);

            _blockReason = SetFooterNote("");
            _confirm.Click += (s, e) => Save();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음

            _badge.Scanned += OnBadgeScanned;
            _verdict.SelectedIndexChanged += (s, e) => ShowBlockReason();
            _remark.TextChanged += (s, e) => ShowBlockReason();
            ShowBlockReason();
        }

        public string ResultVerdict { get; private set; }
        public string ResultRemark { get; private set; }
        public string ResultBadge { get; private set; }

        private static SampleMainViewSource Sample() { return new SampleMainViewSource(); }

        private static ApcGrid EventGrid(BatchRecord batch)
        {
            var grid = new ApcGrid { ReadOnly = true };
            grid.Columns.Add(new ApcLampColumn());
            grid.Columns.Add("start", "시작");
            grid.Columns.Add("end", "종료");
            grid.Columns.Add("item", "내용");
            grid.Columns.Add("value", "값");
            grid.Columns["item"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["item"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (RetortEvent e in batch.Events)
            {
                string value = double.IsNaN(e.Extreme) ? "" : e.Extreme.ToString(e.Decimals == 1 ? "0.0" : "0.00");
                grid.Rows.Add(e.IsAlarm ? StatusKind.Alarm : StatusKind.Info, e.Start.ToString("HH:mm:ss"), e.End.ToString("HH:mm:ss"), e.Item, value);
            }
            grid.Height = ApcGrid.HeightForRows(Math.Max(2, batch.Events.Count));
            return grid;
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            _badgeOk = _isQaBadge(e.Code);
            e.Accepted = _badgeOk;
            ShowBlockReason();
            if (!_badgeOk) BeginInvoke((Action)(() => ApcDialog.Warn(this, "QA 권한이 없는 사원증입니다 · " + e.Code)));
        }

        private bool NeedsRemark()
        {
            return _caution && Convert.ToString(_verdict.SelectedItem) == Release && _remark.Text.Trim().Length == 0;
        }

        // 확정을 막는 조건을 전부 모아 푸터에 보인다
        private void ShowBlockReason()
        {
            var unmet = new System.Collections.Generic.List<string>();
            if (_verdict.SelectedIndex < 0) unmet.Add("판정 선택");
            if (NeedsRemark()) unmet.Add("비고 입력");
            if (!_badgeOk) unmet.Add("QA 사원증 스캔");
            _confirm.Enabled = unmet.Count == 0;
            _blockReason.Text = string.Join(" · ", unmet.ToArray());
        }

        private void Save()
        {
            if (!_confirm.Enabled) return;
            string verdict = Convert.ToString(_verdict.SelectedItem);
            if (!ApcDialog.Confirm(this, "배치 " + _batch.BatchNo + " · 판정 " + verdict + "\n확정하고 ERP로 전송할까요?", "확정", ApcButtonVariant.Primary)) return;
            ResultVerdict = verdict;
            ResultRemark = _remark.Text.Trim();
            ResultBadge = _badge.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
