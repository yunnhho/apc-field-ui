using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder
{
    /// <summary>
    /// QA 출고 판정 dialog. 끝난 배치의 결과는 읽기 전용(판정판 + 정보 줄 + 이벤트 표), 입력은 사원증 스캔·판정·비고뿐이다.
    /// 자동 보류 배치의 "출고 가능"은 배치 상태(데이터)가 막으므로 이 dialog에서 풀 방법이 없다.
    /// 판정 결과: Verdict, Remark, QaId. 매개변수 없는 생성자는 render용 샘플(자동 보류 배치에 출고 가능을 고른, 막힌 모습).
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private static readonly QaVerdict[] Choices = { QaVerdict.Release, QaVerdict.Hold, QaVerdict.Discard };

        private readonly BatchRecord _record;
        private readonly Predicate<string> _isQaBadge;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox();
        private readonly ApcButton _ok = new ApcButton { Text = "판정 저장", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private string _qaId;

        public QaVerdict Verdict { get; private set; }
        public string Remark { get; private set; }
        public string QaId { get { return _qaId; } }

        public QaJudgeDialog() : this(new SampleMainViewSource()) { }

        private QaJudgeDialog(IMainViewSource sample) : this(sample.GetBatch(sample.GetRetorts()[1].BatchNo), sample.IsQaBadge)
        {
            _badge.Text = _qaId = "EMP-31007";
            _verdict.SelectedIndex = 0;
        }

        public QaJudgeDialog(BatchRecord record, Predicate<string> isQaBadge)
        {
            _record = record;
            _isQaBadge = isQaBadge;
            SetupDialog("QA 출고 판정", 860);

            var judge = new ApcJudgePanel
            {
                Height = ApcTheme.Px(110), Status = BatchRules.StateKind(record.State),
                Text = record.State == BatchState.Hold ? "자동 보류" : BatchRules.StateText(record.State),
                SubText = record.State == BatchState.Normal ? "자동 판정 이상 없음" : record.StateReason,
            };
            var info = new ApcInfoStrip();
            info.SetItems("배치", "제품", "카트 수", "수량");
            info.SetValue("배치", record.Retort + "호기 · " + record.BatchNo);
            info.SetValue("제품", record.ProductName);
            info.SetValue("카트 수", record.CartCount + "대");
            info.SetValue("수량", BatchRules.Count(record.Quantity));
            var result = new ApcInfoStrip();
            result.SetItems("최종 F0(분)", "최소 F0(분)", "목표 F0(분)", "온도 편차(초)");
            result.SetValue("최종 F0(분)", BatchRules.F0(record.FinalF0));
            result.SetValue("최소 F0(분)", BatchRules.F0(record.MinF0));
            result.SetValue("목표 F0(분)", BatchRules.F0(record.TargetF0));
            result.SetValue("온도 편차(초)", record.DeviationSec.ToString());

            AddContent(judge);
            AddContent(info);
            AddContent(result);
            AddContent(SectionTitle("이벤트"));
            AddContent(BuildEventGrid(record));

            AddContent(SectionTitle("판정"));
            AddFieldRow("QA 사원증", _badge);
            _verdict.Items.AddRange(Choices.Select(v => (object)BatchRules.VerdictText(v)).ToArray());
            AddFieldRow("판정", _verdict);
            AddFieldRow("비고", _remark);

            var cancel = new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel };
            SetFooter(cancel, _ok);
            _note = SetFooterNote();
            _badge.Attach(this);
            UpdateConfirm();

            // 이벤트는 마지막에
            _badge.Scanned += (s, e) => e.Accepted = OnBadgeScanned(e.Code);
            _verdict.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _remark.TextChanged += (s, e) => UpdateConfirm();
            _ok.Click += (s, e) => Save();
        }

        private static ApcGrid BuildEventGrid(BatchRecord record)
        {
            int rows = Math.Max(1, Math.Min(record.Events.Length, 4));
            var grid = new ApcGrid { Height = ApcGrid.HeightForRows(rows), ReadOnly = true };
            grid.Columns.Add(new ApcLampColumn());
            grid.Columns.Add("item", "내용");
            grid.Columns.Add("start", "시작");
            grid.Columns.Add("end", "종료");
            grid.Columns.Add("value", "값");
            grid.Columns["item"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["item"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (BatchEvent e in record.Events)
            {
                string value = e.Value.HasValue ? e.Value.Value.ToString("F" + e.Decimals, System.Globalization.CultureInfo.InvariantCulture) : "";
                grid.Rows.Add(e.Status, e.Unit.Length == 0 ? e.Item : e.Item + " (" + e.Unit + ")", BatchRules.TimeText(e.Start), BatchRules.TimeText(e.End), value);
            }
            return grid;
        }

        private bool OnBadgeScanned(string code)
        {
            string reason = null;
            if (!(code.Length == 9 && code.StartsWith("EMP-", StringComparison.Ordinal) && code.Substring(4).All(char.IsDigit))) reason = "사원증(EMP-00000)이 아닙니다 · " + code;
            else if (!_isQaBadge(code)) reason = "QA 권한이 없는 사원증입니다 · " + code;
            _qaId = reason == null ? code : null;
            UpdateConfirm();
            if (reason == null) return true;
            BeginInvoke(new Action(() => ApcDialog.Warn(this, reason)));
            return false;
        }

        /// <summary>저장을 막는 이유(첫 번째). 막을 이유가 없으면 null.</summary>
        private string ConfirmBlocker()
        {
            if (_verdict.SelectedIndex < 0) return "판정 선택 필요";
            QaVerdict v = Choices[_verdict.SelectedIndex];
            if (v == QaVerdict.Release && _record.State == BatchState.Hold) return "자동 보류 배치 · 출고 가능 불가 (재살균 후 새 배치)";
            if (_qaId == null) return "QA 사원증 스캔 필요";
            if (v == QaVerdict.Release && _record.State == BatchState.Caution && _remark.Text.Trim().Length == 0) return "주의 배치 출고 가능 · 비고 필요";
            return null;
        }

        private void UpdateConfirm()
        {
            string blocker = ConfirmBlocker();
            _ok.Enabled = blocker == null;
            _note.Text = blocker ?? "";
        }

        private void Save()
        {
            if (ConfirmBlocker() != null) return;
            QaVerdict v = Choices[_verdict.SelectedIndex];
            if (!ApcDialog.Confirm(this, _record.BatchNo + " 배치를 '" + BatchRules.VerdictText(v) + "'(으)로 판정하고 ERP로 전송합니다.", "판정 저장", ApcButtonVariant.Primary)) return;
            Verdict = v;
            Remark = _remark.Text.Trim();
            DialogResult = DialogResult.OK;
        }
    }
}
