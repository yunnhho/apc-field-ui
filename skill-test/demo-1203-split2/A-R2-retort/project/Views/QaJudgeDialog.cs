using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정 dialog: 완료 배치 요약(읽기 전용) + 이벤트 표 → 사원증 스캔 + 판정 선택 + 비고.
    /// 자동 보류 배치는 "출고 가능"을 목록에서 뺀다. 주의 배치는 출고 가능 선택 시 비고 필수.
    /// 값은 메인 화면이 넘긴다(자체 데이터 인터페이스 없음). 매개변수 없는 생성자는 render용 샘플(주의 배치, 확정 막힌 상태).
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private const string Release = "출고 가능", HoldJudge = "보류", Discard = "폐기";

        private readonly Predicate<string> _isQaBadge;
        private readonly bool _isHold, _isCaution;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _judgement = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox();
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private bool _qaVerified;

        public QaJudgeDialog() : this(new SampleMainViewSource(), "RB2261130-01") { }

        private QaJudgeDialog(IMainViewSource src, string batchNo)
            : this(src.GetBatch(batchNo), src.GetCondition(src.GetBatch(batchNo).SterCode), src.GetBatchEvents(batchNo), src.IsQaBadge) { }

        public QaJudgeDialog(BatchRecord batch, SterCondition cond, IList<BatchEvent> events, Predicate<string> isQaBadge)
        {
            _isQaBadge = isQaBadge;
            string word;
            Rules.BatchStatus(batch, cond, out word);
            _isHold = word == Rules.Hold;
            _isCaution = word == Rules.Caution;

            SetupDialog("QA 출고 판정 · " + batch.Unit + "호기", 860);

            if (_isHold || _isCaution) AddContent(BuildNotice(batch, cond));
            AddContent(Strip(new[] { "배치 번호", "제품", "카트 수", "수량" },
                new[] { batch.BatchNo, batch.ProductName, batch.Carts.Length + "대", Rules.Qty(batch.Qty) }));
            AddContent(Strip(new[] { "최종 F0(분)", "최소 F0", "목표 F0", "편차 누적(초)" },
                new[] { Rules.F0(batch.F0), Rules.F0(cond.MinF0), Rules.F0(cond.TargetF0), batch.DeviationSec.ToString() }));

            AddContent(SectionTitle("이벤트"));
            AddContent(BuildEventGrid(events));

            AddContent(SectionTitle("판정"));
            _badge.Attach(this);
            _badge.Accepts = c => c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal);
            _judgement.Items.AddRange(_isHold ? new object[] { HoldJudge, Discard } : new object[] { Release, HoldJudge, Discard });
            AddFieldRow("QA 사원증", _badge);
            AddFieldRow("판정", _judgement);
            AddFieldRow("비고", _remark);

            var cancel = new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel };
            SetFooter(cancel, _confirm);   // Enter 기본 버튼 없음(스캔 Enter로 확정되지 않게)
            _note = SetFooterNote("");
            _confirm.Click += (s, e) => Confirm(batch);
            _badge.Scanned += OnBadgeScanned;
            _judgement.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _remark.TextChanged += (s, e) => UpdateConfirm();
            UpdateConfirm();
        }

        public string Judgement { get; private set; }
        public string Remark { get; private set; }
        public string QaBadge { get; private set; }

        private Control BuildNotice(BatchRecord b, SterCondition c)
        {
            if (_isHold)
            {
                string reason = b.Stopped ? "이상 정지 발생"
                    : b.DeviationSec >= Rules.DeviationHoldSeconds ? "온도 편차 누적 " + b.DeviationSec + "초 (" + Rules.DeviationHoldSeconds + "초 이상)"
                    : "F0 " + Rules.F0(b.F0) + " (최소 " + Rules.F0(c.MinF0) + " 미만)";
                return new ApcNoticeBar { Status = StatusKind.Alarm, Text = "자동 보류 배치", Detail = reason + " · 출고 가능 선택 불가, 재살균 후 새 배치로 진행" };
            }
            return new ApcNoticeBar { Status = StatusKind.Warn, Text = "주의 배치", Detail = "F0 " + Rules.F0(b.F0) + " (목표 " + Rules.F0(c.TargetF0) + " 미만) · 출고 가능을 고르면 비고 필수" };
        }

        private static ApcInfoStrip Strip(string[] names, string[] values)
        {
            var strip = new ApcInfoStrip();
            strip.SetItems(names);
            for (int i = 0; i < names.Length; i++) strip.SetValue(names[i], values[i]);
            return strip;
        }

        private static ApcGrid BuildEventGrid(IList<BatchEvent> events)
        {
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(Math.Max(events.Count, 1)) };
            grid.Columns.Add(new ApcLampColumn());
            grid.Columns.Add("start", "시작");
            grid.Columns.Add("end", "종료");
            grid.Columns.Add("item", "항목");
            grid.Columns.Add("detail", "내용");
            grid.Columns["detail"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["detail"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (BatchEvent e in events)
                grid.Rows.Add(e.Kind, e.Start.ToString("HH:mm:ss"), e.End.HasValue ? e.End.Value.ToString("HH:mm:ss") : "", e.Item, e.Detail);
            return grid;
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            _qaVerified = _isQaBadge(e.Code);
            e.Accepted = _qaVerified;
            UpdateConfirm();
            if (!_qaVerified) BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "QA 권한이 없는 사원증입니다 · " + e.Code)));
        }

        // 확정을 막는 조건을 전부 글로 보인다. 막힌 판정(자동 보류의 출고 가능)은 목록에 없어 고를 수 없다.
        private void UpdateConfirm()
        {
            var unmet = new List<string>();
            if (!_qaVerified) unmet.Add("QA 사원증 스캔");
            string pick = _judgement.SelectedItem as string;
            if (pick == null) unmet.Add("판정 선택");
            if (_isCaution && pick == Release && _remark.Text.Trim().Length == 0) unmet.Add("비고 입력");
            _confirm.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }

        private void Confirm(BatchRecord batch)
        {
            string pick = (string)_judgement.SelectedItem;
            string msg = batch.BatchNo + " 배치를 '" + pick + "'로 판정할까요? 결과는 ERP로 전송됩니다.";
            bool ok = pick == Discard ? ApcDialog.Confirm(this, msg) : ApcDialog.Confirm(this, msg, "확정", ApcButtonVariant.Primary);
            if (!ok) return;
            Judgement = pick;
            Remark = _remark.Text.Trim();
            QaBadge = _badge.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
