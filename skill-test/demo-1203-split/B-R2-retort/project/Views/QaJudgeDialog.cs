using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;

using APC.UI.Theming;
using RetortBatchRecorder.Data;
using RetortBatchRecorder.Logic;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정: 완료 배치를 읽기 전용으로 보여 주고 판정(출고 가능/보류/폐기) + 비고 + QA 사원증 스캔.
    /// 자동 보류 배치는 목록에 "출고 가능"이 없다. 주의 배치의 "출고 가능"은 비고 필수.
    /// 메인 화면은 OK일 때 Verdict / Remark / QaBadge를 읽어 source.SaveVerdict에 넘긴다.
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private const int MaxEventRows = 4;

        private readonly BatchRecord _batch;
        private readonly Func<string, string> _checkBadge;
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox();
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private bool _badgeOk;

        public QaJudgeDialog() : this(new SampleMainViewSource().GetBatch("RB3261130-01"), new SampleMainViewSource().CheckQaBadge) { }

        public QaJudgeDialog(BatchRecord batch, Func<string, string> checkBadge)
        {
            _batch = batch;
            _checkBadge = checkBadge;
            SetupDialog("QA 출고 판정", 780);

            BatchStatus status = BatchRules.JudgeBatch(batch.FinalF0, batch.MinF0, batch.TargetF0, batch.DeviationSec, batch.EmergencyStop);

            var info1 = new ApcInfoStrip();
            info1.SetItems("배치", "제품", "카트", "수량");
            info1.SetValue("배치", batch.BatchNo);
            info1.SetValue("제품", batch.ProductName);
            info1.SetValue("카트", batch.CartCount + "대");
            info1.SetValue("수량", BatchRules.Qty(batch.Qty));
            var info2 = new ApcInfoStrip();
            info2.SetItems("최종 F0(분)", "최소 F0(분)", "목표 F0(분)", "편차(초)");
            info2.SetValue("최종 F0(분)", BatchRules.F0(batch.FinalF0));
            info2.SetValue("최소 F0(분)", BatchRules.F0(batch.MinF0));
            info2.SetValue("목표 F0(분)", BatchRules.F0(batch.TargetF0));
            info2.SetValue("편차(초)", batch.DeviationSec.ToString());
            AddContent(info1);
            AddContent(info2);

            if (status != BatchStatus.Normal) AddContent(StatusBar(status, batch));

            AddContent(SectionTitle("이벤트"));
            AddContent(EventGrid(batch.Events));

            AddContent(SectionTitle("판정"));
            _verdict.Items.AddRange(AllowedVerdicts(status));
            _verdict.SelectedIndex = -1;   // 판정은 사람이 정한다 — 미리 고르지 않는다
            _verdict.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _remark.TextChanged += (s, e) => UpdateConfirm();
            AddFieldRow("판정", _verdict);
            AddFieldRow("비고", _remark);
            AddFieldRow("QA 사원증", _badge);
            _badge.Accepts = BatchRules.IsBadgeCode;
            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;

            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote("");
            UpdateConfirm();
        }

        public string Verdict { get; private set; }
        public string Remark { get; private set; }
        public string QaBadge { get; private set; }

        private static string[] AllowedVerdicts(BatchStatus status)
        {
            if (status == BatchStatus.Hold) return new[] { "보류", "폐기" };   // 자동 보류는 출고 가능을 고를 수 없다
            return BatchRules.Verdicts;
        }

        private static ApcNoticeBar StatusBar(BatchStatus status, BatchRecord b)
        {
            var bar = new ApcNoticeBar { Status = BatchRules.ToKind(status) };
            if (status == BatchStatus.Hold)
            {
                bar.Text = "자동 보류 배치";
                bar.Detail = b.EmergencyStop ? "이상 정지 · 출고 가능 선택 불가"
                    : b.DeviationSec >= BatchRules.HoldDeviationLimitSec ? "온도 편차 " + b.DeviationSec + "초 · 출고 가능 선택 불가"
                    : "F0 " + BatchRules.F0(b.FinalF0) + " 분 (최소 " + BatchRules.F0(b.MinF0) + ") · 출고 가능 선택 불가";
            }
            else
            {
                bar.Text = "주의 배치";
                bar.Detail = "F0 " + BatchRules.F0(b.FinalF0) + " 분 (목표 " + BatchRules.F0(b.TargetF0) + ") · 출고 가능은 비고 필수";
            }
            bar.Height = ApcTheme.Px(40);
            return bar;
        }

        private static ApcGrid EventGrid(IList<EventRecord> events)
        {
            int rows = Math.Max(1, Math.Min(MaxEventRows, events.Count));
            var grid = new ApcGrid { Height = ApcGrid.HeightForRows(rows), ReadOnly = true };
            grid.Columns.Add(new ApcLampColumn());
            grid.Columns.Add("start", "시작");
            grid.Columns.Add("end", "종료");
            grid.Columns.Add("item", "항목");
            grid.Columns.Add("value", "내용");
            grid.Columns["value"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["value"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (EventRecord e in events)
                grid.Rows.Add(e.AlarmLevel ? StatusKind.Alarm : StatusKind.Warn, e.Start.ToString("HH:mm:ss"),
                    e.End.HasValue ? e.End.Value.ToString("HH:mm:ss") : "", e.Item, e.ValueText);
            return grid;
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string reason = _checkBadge(e.Code);
            _badgeOk = reason == null;
            e.Accepted = _badgeOk;
            if (!_badgeOk) BeginInvoke((Action)(() => ApcDialog.Warn(this, reason)));
            UpdateConfirm();
        }

        private bool RemarkRequired()
        {
            BatchStatus s = BatchRules.JudgeBatch(_batch.FinalF0, _batch.MinF0, _batch.TargetF0, _batch.DeviationSec, _batch.EmergencyStop);
            return s == BatchStatus.Caution && Convert.ToString(_verdict.SelectedItem) == "출고 가능";
        }

        // 막힌 이유를 전부 글로 보여 준다
        private void UpdateConfirm()
        {
            var unmet = new List<string>();
            if (_verdict.SelectedIndex < 0) unmet.Add("판정 선택");
            if (RemarkRequired() && _remark.Text.Trim().Length == 0) unmet.Add("비고 입력");
            if (!_badgeOk) unmet.Add("QA 사원증 스캔");
            _confirm.Enabled = unmet.Count == 0;
            if (_note != null) _note.Text = string.Join(" · ", unmet.ToArray());
        }

        private void Confirm()
        {
            string verdict = Convert.ToString(_verdict.SelectedItem);
            if (!ApcDialog.Confirm(this, _batch.BatchNo + " 판정 확정: " + verdict + " (" + _batch.ProductName + ")", "판정 확정", ApcButtonVariant.Primary)) return;
            Verdict = verdict;
            Remark = _remark.Text.Trim();
            QaBadge = _badge.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
