using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정: 완료 배치를 읽기 전용으로 보여 주고(판정판 + 값 줄 + 이벤트 표), 사원증 스캔 + 판정 선택 + 비고 → [판정 확정].
    /// 자동 보류 배치는 "출고 가능"이 선택지에 없다. 주의 배치는 출고 가능이면 비고 필수. 매개변수 없는 생성자 = 자동 보류 배치 샘플(막힌 상태로 시작).
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private const int MaxEventRows = 4;
        private const string Release = "출고 가능", Hold = "보류", Discard = "폐기";
        private static readonly Regex BadgeFormat = new Regex(@"^EMP-\d{5}$");

        private readonly BatchRecord _batch;
        private readonly Func<string, string> _findQaName;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly Label _qaName = FieldCaption("");
        private readonly ApcComboBox _decision = new ApcComboBox();
        private readonly ApcTextBox _note = new ApcTextBox();
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _blockReason;
        private string _qaBadgeCode, _qaNameText;

        public QaJudgeDialog() : this(new SampleMainViewSource().GetBatch("RB2261130-01"), new SampleMainViewSource().FindQaName) { }

        public QaJudgeDialog(BatchRecord batch, Func<string, string> findQaName)
        {
            _batch = batch;
            _findQaName = findQaName;
            var verdict = batch.Verdict;
            SetupDialog("QA 출고 판정", 860);

            var judge = new ApcJudgePanel
            {
                Status = verdict.Kind,
                Text = verdict.Kind == StatusKind.Alarm ? "자동 보류" : verdict.Word,
                SubText = verdict.Kind == StatusKind.Run ? batch.BatchNo : batch.BatchNo + " · " + verdict.Reason,
                Height = ApcTheme.Px(88)
            };
            AddContent(judge);

            var info = new ApcInfoStrip();
            info.SetItems("배치", "제품", "카트", "수량");
            info.SetValue("배치", batch.BatchNo); info.SetValue("제품", batch.ProductName);
            info.SetValue("카트", batch.CartCount + "대"); info.SetValue("수량", batch.Quantity.ToString("#,0"));
            var values = new ApcInfoStrip();
            values.SetItems("최종 F0 (분)", "최소 F0 (분)", "목표 F0 (분)", "편차 누적 (초)");
            values.SetValue("최종 F0 (분)", Limits.F0(batch.F0));
            values.SetValue("최소 F0 (분)", Limits.F0(batch.Condition.MinF0));
            values.SetValue("목표 F0 (분)", Limits.F0(batch.Condition.TargetF0));
            values.SetValue("편차 누적 (초)", batch.DeviationSec.ToString());
            AddContent(info);
            AddContent(values);

            AddContent(SectionTitle("이벤트"));
            AddContent(BuildEventGrid());

            AddContent(SectionTitle("판정"));
            _badge.Width = ApcTheme.Px(220);
            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            AddFieldRow("QA 사원증", _badge, _qaName);
            _decision.Items.AddRange(verdict.Word == "보류" ? new object[] { Hold, Discard } : new object[] { Release, Hold, Discard });
            _decision.SelectedIndex = -1;   // 판정은 QA가 정한다 — 미리 고르지 않는다
            AddFieldRow("판정", _decision);
            AddFieldRow("비고", _note);

            _confirm.Enabled = false;
            _confirm.Click += (s, e) => Save();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _blockReason = SetFooterNote("");

            _badge.Scanned += (s, e) => e.Accepted = OnBadge(e.Code);   // 구독은 마지막에
            _decision.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _note.TextChanged += (s, e) => UpdateConfirm();
            UpdateConfirm();
        }

        public QaResult Result { get; private set; }

        private ApcGrid BuildEventGrid()
        {
            var events = _batch.Events;
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(Math.Max(1, Math.Min(events.Length, MaxEventRows))) };
            grid.Columns.Add(new ApcLampColumn());
            grid.Columns.Add("start", "시작"); grid.Columns.Add("end", "종료"); grid.Columns.Add("text", "내용");
            grid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            if (events.Length == 0) grid.Rows.Add(null, "", "", "이벤트 없음");
            foreach (var e in events)
                grid.Rows.Add(e.Kind, e.Start.ToString("HH:mm:ss"), e.End.HasValue ? e.End.Value.ToString("HH:mm:ss") : "진행 중",
                    e.ExtremeValue.Length == 0 ? e.Item : e.Item + " · " + e.ExtremeValue);
            return grid;
        }

        private bool OnBadge(string code)
        {
            string name = BadgeFormat.IsMatch(code) ? _findQaName(code) : null;
            if (name == null)
            {
                BeginInvoke(new Action(() => ApcDialog.Warn(this, "QA 권한이 있는 사원증이 아닙니다 · " + code)));
                return false;
            }
            _qaBadgeCode = code; _qaNameText = name; _qaName.Text = name;
            UpdateConfirm();
            return true;
        }

        // 막힌 이유를 전부 적는다. 출고 가능은 선택지에 없거나(자동 보류) 비고가 있어야 한다(주의).
        private void UpdateConfirm()
        {
            var missing = new System.Collections.Generic.List<string>();
            if (_qaBadgeCode == null) missing.Add("QA 사원증 스캔");
            if (_decision.SelectedIndex < 0) missing.Add("판정 선택");
            else if ((string)_decision.SelectedItem == Release && _batch.Verdict.Kind == StatusKind.Warn && _note.Text.Trim().Length == 0) missing.Add("주의 배치 비고 입력");
            _confirm.Enabled = missing.Count == 0;
            _blockReason.Text = string.Join(" · ", missing.ToArray());
        }

        private void Save()
        {
            string decision = (string)_decision.SelectedItem;
            if (!ApcDialog.Confirm(this, _batch.BatchNo + " 배치를 '" + decision + "'(으)로 확정할까요?", "확정", ApcButtonVariant.Primary)) return;
            Result = new QaResult(_batch.BatchNo, decision, _note.Text.Trim(), _qaBadgeCode, _qaNameText, DateTime.Now);
            DialogResult = DialogResult.OK;
        }
    }
}
