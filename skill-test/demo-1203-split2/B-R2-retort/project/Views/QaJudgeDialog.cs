using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정 dialog. 완료된 배치를 읽기 전용으로 보여 주고(판정판 + 값 띠 + 이벤트 표), 판정·비고·QA 사원증 스캔을 받는다.
    /// 막는 조건(사원증 미스캔·권한 없음, 자동 보류 배치의 출고 가능, 주의 배치의 비고 없음)은 [판정 확정]을 끄고 이유를 모두 글로 보인다.
    /// 배치의 자동 판정(보류·주의)은 데이터에서 받은 값이며 이 dialog에서 바꾸는 입력이 아니다.
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private static readonly Judgement[] Choices = { Judgement.Release, Judgement.Hold, Judgement.Discard };

        private readonly BatchRecord _batch;
        private readonly IMainViewSource _source;
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox();
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private string _qaEmp;
        private string _badgeProblem = "";

        // render용: 자동 보류 배치에 "출고 가능"이 골라진, 막힌 상태로 시작
        public QaJudgeDialog() : this(new SampleMainViewSource()) { _verdict.SelectedIndex = 0; }

        private QaJudgeDialog(IMainViewSource source) : this(SampleBatch(source), source) { }

        public QaJudgeDialog(BatchRecord batch, IMainViewSource source)
        {
            _batch = batch;
            _source = source;
            SetupDialog("QA 출고 판정", 760);

            var state = batch.State;
            var panel = new ApcJudgePanel
            {
                Height = ApcTheme.Px(88),
                Status = Judge.StateKind(state),
                Text = state == BatchState.Hold ? "자동 보류" : state == BatchState.Caution ? "주의" : "정상",
                SubText = state == BatchState.Normal ? "F0 " + Judge.F0Text(batch.F0) + " 분 (목표 " + Judge.F0Text(batch.Condition.TargetF0) + ")" : Judge.FinalReason(batch.F0, batch.Condition, batch.DeviationSec, batch.Fault),
            };
            AddContent(panel);

            var info = new ApcInfoStrip();
            info.SetItems("배치 번호", "제품", "카트", "수량(개)");
            info.SetValue("배치 번호", batch.BatchNo);
            info.SetValue("제품", batch.ProductName);
            info.SetValue("카트", batch.Carts.ToString());
            info.SetValue("수량(개)", batch.Pouches.ToString("#,0"));
            AddContent(info);

            var result = new ApcInfoStrip();
            result.SetItems("최종 F0(분)", "최소 F0(분)", "목표 F0(분)", "온도 편차(초)");
            result.SetValue("최종 F0(분)", Judge.F0Text(batch.F0));
            result.SetValue("최소 F0(분)", Judge.F0Text(batch.Condition.MinF0));
            result.SetValue("목표 F0(분)", Judge.F0Text(batch.Condition.TargetF0));
            result.SetValue("온도 편차(초)", batch.DeviationSec.ToString());
            AddContent(result);

            AddContent(SectionTitle("이벤트"));
            AddContent(BuildEventGrid(batch));

            AddContent(SectionTitle("판정"));
            _verdict.Items.AddRange(Choices.Select(Judge.JudgementWord).ToArray());
            AddFieldRow("판정", _verdict);
            AddFieldRow("비고", _remark);
            AddFieldRow("QA 사원증", _badge);

            _badge.Attach(this);
            _badge.Accepts = c => c.StartsWith("EMP-");
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 기본 버튼 없음(스캔 Enter로 확정되지 않게)

            _badge.Scanned += (s, e) => e.Accepted = OnBadge(e.Code);
            _verdict.SelectedIndexChanged += (s, e) => ShowState();
            _remark.TextChanged += (s, e) => ShowState();
            _confirm.Click += (s, e) => Save();
            ShowState();
        }

        public Judgement Result { get; private set; }
        public string Remark { get; private set; }
        public string QaEmp { get; private set; }

        private static BatchRecord SampleBatch(IMainViewSource source)
        {
            return source.QueryBatches(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), 0, null, Judgement.None).First(r => r.State == BatchState.Hold);
        }

        private static ApcGrid BuildEventGrid(BatchRecord batch)
        {
            const int EventRows = 3;
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(EventRows) };
            grid.Columns.Add("start", "시작");
            grid.Columns.Add("end", "종료");
            grid.Columns.Add("item", "항목");
            grid.Columns.Add("extreme", "최저·최대 값");
            foreach (DataGridViewColumn c in grid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var e in batch.Events.Take(EventRows))
                grid.Rows.Add(e.Start.ToString("HH:mm:ss"), e.End.ToString("HH:mm:ss"), e.Item, e.Extreme);
            return grid;
        }

        private bool OnBadge(string code)
        {
            bool ok = _source.IsQaEmployee(code);
            _qaEmp = ok ? code : null;
            _badgeProblem = ok ? "" : code + " · QA 권한 없음";
            ShowState();
            return ok;
        }

        private Judgement Selected()
        {
            return _verdict.SelectedIndex < 0 ? Judgement.None : Choices[_verdict.SelectedIndex];
        }

        // 확정을 막는 조건을 모두 모아 보여 준다(첫 번째만이 아니라).
        private void ShowState()
        {
            var unmet = new List<string>();
            var choice = Selected();
            if (_qaEmp == null) unmet.Add(_badgeProblem != "" ? _badgeProblem : "QA 사원증 스캔 필요");
            if (choice == Judgement.None) unmet.Add("판정 선택 필요");
            if (choice == Judgement.Release && _batch.State == BatchState.Hold) unmet.Add("자동 보류 배치는 출고 가능 불가");
            if (choice == Judgement.Release && _batch.State == BatchState.Caution && _remark.Text.Trim().Length == 0) unmet.Add("주의 배치는 비고 필수");
            _confirm.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }

        private void Save()
        {
            var choice = Selected();
            if (!ApcDialog.Confirm(this, _batch.BatchNo + " 배치를 '" + Judge.JudgementWord(choice) + "'로 판정하고 ERP로 전송할까요?", "확정", ApcButtonVariant.Primary)) return;
            if (!_source.SaveJudgement(_batch.BatchNo, choice, _qaEmp, _remark.Text.Trim()))
            {
                ApcDialog.Warn(this, "ERP 전송에 실패했습니다. 다시 시도하세요.");
                return;
            }
            Result = choice;
            Remark = _remark.Text.Trim();
            QaEmp = _qaEmp;
            DialogResult = DialogResult.OK;
        }
    }
}
