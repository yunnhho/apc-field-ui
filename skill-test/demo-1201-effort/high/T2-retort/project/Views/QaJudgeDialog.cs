using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정 dialog(RecipeDialog·EquipmentDetailDialog 골격): 배치 요약 줄 + 자동 판정판 + 이벤트 목록(읽기 전용) + QA 사원증 스캔 · 판정 · 비고.
    /// 자동 판정(선행 조건)은 호출한 쪽이 준 값으로 계산해 보여 줄 뿐이고 이 화면에서 바꿀 수 없다:
    /// 자동 보류 배치는 판정 목록에 "출고 가능"이 없고, 주의 배치를 출고 가능으로 고르면 비고가 있어야 하고, QA 권한이 아닌 사원증은 판정할 수 없다.
    /// 매개변수 없는 생성자는 render용 샘플(막힌 상태: 사원증 스캔 전).
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private static readonly Regex BadgeCode = new Regex(@"^EMP-\d{5}$");

        private readonly BatchRecord _batch;
        private readonly AutoVerdict _auto;
        private readonly Predicate<string> _isQaBadge;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Accepts = c => BadgeCode.IsMatch(c) };
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcTextBox _note = new ApcTextBox { MaxLength = 100 };
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _footerNote;
        private string _badgeCode;
        private bool _badgeIsQa;

        public QaJudgeDialog() : this(new SampleMainViewSource()) { }

        private QaJudgeDialog(SampleMainViewSource sample)
            : this(sample.GetCompletedBatch(1), sample.GetBatchEvents("RB1261201-02"), sample.IsQaBadge) { }

        public QaJudgeDialog(BatchRecord batch, IList<EventRow> events, Predicate<string> isQaBadge)
        {
            _batch = batch;
            _isQaBadge = isQaBadge;
            var cond = batch.Condition;
            string autoReason;
            _auto = RetortRules.AutoVerdictOf(batch.FinalF0, cond, batch.DeviationSec, batch.AbnormalStop, out autoReason);

            SetupDialog("QA 출고 판정", 820);   // 높이는 내용으로 자동

            var summary = new ApcInfoStrip();
            summary.SetItems("배치 번호", "제품", "카트 수(대)", "수량(개)");
            summary.SetValue("배치 번호", batch.BatchNo);
            summary.SetValue("제품", batch.Product);
            summary.SetValue("카트 수(대)", batch.CartCount.ToString());
            summary.SetValue("수량(개)", batch.Quantity.ToString("#,0"));
            var f0Strip = new ApcInfoStrip();
            f0Strip.SetItems("최종 F0(분)", "최소 F0(분)", "목표 F0(분)", "온도 편차 누적(초)");
            f0Strip.SetValue("최종 F0(분)", batch.FinalF0.ToString("0.0"));
            f0Strip.SetValue("최소 F0(분)", cond.MinF0.ToString("0.0"));
            f0Strip.SetValue("목표 F0(분)", cond.TargetF0.ToString("0.0"));
            f0Strip.SetValue("온도 편차 누적(초)", batch.DeviationSec.ToString());

            var judge = new ApcJudgePanel { Height = ApcTheme.Px(110), Status = RetortRules.ToStatus(_auto) };
            judge.Text = _auto == AutoVerdict.Hold ? "보류" : _auto == AutoVerdict.Caution ? "주의" : "정상";
            judge.SubText = _auto == AutoVerdict.Normal ? "자동 판정 정상 · F0 목표 이상"
                : "자동 판정 " + judge.Text + " · " + (autoReason == "F0 목표 미달" ? "F0 " + batch.FinalF0.ToString("0.00") + " 분 (목표 " + cond.TargetF0.ToString("0.0") + ")"
                : autoReason == "F0 최소 미달" ? "F0 " + batch.FinalF0.ToString("0.00") + " 분 (최소 " + cond.MinF0.ToString("0.0") + ")" : autoReason);

            var grid = new ApcGrid { Height = ApcGrid.HeightForRows(events.Count), ReadOnly = true };
            grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            grid.Columns.Add("time", "시각");
            grid.Columns.Add("text", "내용");
            grid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (var e in events) grid.Rows.Add(e.Kind, e.At.ToString("HH:mm:ss"), e.Text);

            _verdict.Width = ApcTheme.Px(220);
            if (_auto != AutoVerdict.Hold) _verdict.Items.Add(Verdicts.Release);   // 자동 보류 배치는 목록에 없다
            _verdict.Items.Add(Verdicts.Hold);
            _verdict.Items.Add(Verdicts.Scrap);

            AddContent(summary);
            AddContent(f0Strip);
            AddContent(judge);
            AddContent(SectionTitle("이벤트 목록"));
            AddContent(grid);
            AddContent(SectionTitle("판정"));
            AddFieldRow("QA 사원증", _badge);
            if (_auto == AutoVerdict.Hold) AddFieldRow("판정", _verdict, Hint("자동 보류 · 출고 가능 선택 불가"));
            else AddFieldRow("판정", _verdict);
            AddFieldRow("비고", _note);

            _badge.Attach(this);   // 다이얼로그는 폼 자신이라 생성자에서 붙인다
            _confirm.Click += (s, e) => Save();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter 기본 버튼 없음(스캔 Enter로 확정되지 않게)
            _footerNote = SetFooterNote();
            UpdateState();

            _badge.Scanned += (s, e) => OnBadgeScanned(e);
            _verdict.SelectedIndexChanged += (s, e) => UpdateState();
            _note.TextChanged += (s, e) => UpdateState();
        }

        public string Verdict { get; private set; }
        public string Note { get; private set; }
        public string QaId { get; private set; }

        private void OnBadgeScanned(ScanEventArgs e)
        {
            _badgeCode = e.Code;
            _badgeIsQa = _isQaBadge(e.Code);
            e.Accepted = _badgeIsQa;
            UpdateState();
        }

        /// <summary>확정이 막힌 이유(막히지 않았으면 ""). 저장 시점에도 다시 쓴다.</summary>
        private string BlockedReason()
        {
            if (_badgeCode == null) return "QA 사원증 스캔 필요";
            if (!_badgeIsQa) return "QA 권한 없음 · 판정 불가";
            string verdict = _verdict.SelectedItem as string;
            if (verdict == null) return "판정 선택 필요";
            if (verdict == Verdicts.Release && _auto == AutoVerdict.Hold) return "자동 보류 · 출고 가능 불가";
            if (verdict == Verdicts.Release && _auto == AutoVerdict.Caution && _note.Text.Trim().Length == 0) return "주의 배치 · 비고 필수";
            return "";
        }

        private void UpdateState()
        {
            string reason = BlockedReason();
            _confirm.Enabled = reason.Length == 0;
            _footerNote.Text = reason;
            _footerNote.ForeColor = _badgeCode != null && !_badgeIsQa ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void Save()
        {
            string blocked = BlockedReason();
            if (blocked.Length > 0) { ApcDialog.Warn(this, blocked); return; }
            string verdict = (string)_verdict.SelectedItem;
            string message = _batch.BatchNo + " 판정을 확정할까요? 판정: " + verdict;
            bool ok = verdict == Verdicts.Scrap
                ? ApcDialog.Confirm(this, message + " (되돌릴 수 없습니다)")
                : ApcDialog.Confirm(this, message, "확정", ApcButtonVariant.Primary);
            if (!ok) return;
            Verdict = verdict;
            Note = _note.Text.Trim();
            QaId = _badgeCode;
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
