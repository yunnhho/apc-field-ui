using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;
using RetortBatchRecorder.Domain;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정 dialog. 배치 값은 메인 화면에서 넘겨받아 읽기 전용으로 보이고, 이 dialog가 하는 일은 판정·비고·QA 사원증 스캔뿐이다.
    /// 막힘: 판정 미선택, 자동 보류 배치의 출고 가능, 주의 배치의 출고 가능 + 빈 비고, 권한 없는 사원증 → 저장 버튼 비활성 + 이유 글.
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private const string Release = "출고 가능", Hold = "보류", Discard = "폐기";

        private readonly BatchRecord _batch;
        private readonly Func<string, string> _qaNameOf;
        private readonly ApcComboBox _decision = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox();
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Width = ApcTheme.Px(240) };
        private readonly Label _qaLabel = FieldCaption("");
        private readonly ApcButton _save = new ApcButton { Text = "판정 저장", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public QaJudgeDialog() : this(new SampleMainViewSource().GetPendingJudge(4), new SampleMainViewSource().FindQaName) { }

        public QaJudgeDialog(BatchRecord batch, Func<string, string> qaNameOf)
        {
            _batch = batch;
            _qaNameOf = qaNameOf;
            var c = batch.Condition;
            SetupDialog("QA 출고 판정", 760);

            var strip1 = new ApcInfoStrip();
            strip1.SetItems("배치 번호", "호기", "제품", "카트 수");
            strip1.SetValue("배치 번호", batch.BatchNo);
            strip1.SetValue("호기", batch.Unit + "호기");
            strip1.SetValue("제품", c.Label);
            strip1.SetValue("카트 수", batch.CartCount + "대");
            var strip2 = new ApcInfoStrip();
            strip2.SetItems("수량(개)", "최종 F0(분)", "F0 최소 · 목표(분)", "편차 누적(초)");
            strip2.SetValue("수량(개)", batch.Quantity.ToString("#,0"));
            strip2.SetValue("최종 F0(분)", Sterilization.F0Text(batch.FinalF0));
            strip2.SetValue("F0 최소 · 목표(분)", Sterilization.F0Text(c.MinF0) + " · " + Sterilization.F0Text(c.TargetF0));
            strip2.SetValue("편차 누적(초)", batch.DeviationSec.ToString());
            AddContent(strip1);
            AddContent(strip2);

            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(Math.Max(batch.Events.Length, 3)) };
            grid.Columns.Add(new ApcLampColumn());
            grid.Columns.Add("time", "시각");
            grid.Columns.Add("text", "내용");
            grid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (var e in batch.Events) grid.Rows.Add(e.Kind, e.Time.ToString("HH:mm:ss"), e.Text);
            AddContent(SectionTitle("배치 이벤트"));
            AddContent(grid);

            _decision.Items.AddRange(new object[] { Release, Hold, Discard });
            AddContent(SectionTitle("판정"));
            AddFieldRow("판정", _decision);
            AddFieldRow("비고", _remark);
            AddFieldRow("QA 사원증", _badge, _qaLabel);

            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _save);   // Enter 기본 버튼 없음(스캔 Enter 방지)
            _badge.Attach(this);
            UpdateState();

            _decision.SelectedIndexChanged += (s, e) => UpdateState();
            _remark.TextChanged += (s, e) => UpdateState();
            _badge.Scanned += OnBadgeScanned;
            _save.Click += (s, e) => Save();
        }

        public string Decision { get; private set; }
        public string Remark { get; private set; }
        public string QaName { get; private set; }

        private string _qa;   // 권한이 확인된 QA 이름(스캔 성공 시에만)

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            string name = code.StartsWith("EMP-") ? _qaNameOf(code) : null;
            _qa = name;
            _qaLabel.Text = name ?? "";
            if (name == null)
            {
                e.Accepted = false;
                string msg = code.StartsWith("EMP-") ? "QA 권한이 없는 사원증입니다 · " + code : "사원증이 아닙니다 · " + code;
                BeginInvoke(new Action(() => ApcDialog.Warn(this, msg)));
            }
            UpdateState();
        }

        /// <summary>저장을 막는 이유. 비어 있으면 저장할 수 있다.</summary>
        private string BlockReason()
        {
            string d = _decision.SelectedItem as string;
            if (d == null) return "판정을 선택하세요";
            if (d == Release && _batch.State == BatchState.AutoHold) return "자동 보류 배치 · 출고 가능 선택 불가";
            if (d == Release && _batch.State == BatchState.Caution && _remark.Text.Trim().Length == 0) return "주의 배치 · 비고를 적으세요";
            if (_qa == null) return _badge.Text.Length > 0 ? "권한 없는 사원증 · 판정 불가" : "QA 사원증을 스캔하세요";
            return "";
        }

        private void UpdateState()
        {
            string reason = BlockReason();
            _save.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Save()
        {
            if (BlockReason().Length > 0) return;
            string d = (string)_decision.SelectedItem;
            string msg = "배치 " + _batch.BatchNo + " 판정: " + d + ". 저장할까요?";
            if (!ApcDialog.Confirm(this, msg, "저장", d == Discard ? ApcButtonVariant.Danger : ApcButtonVariant.Primary)) return;
            Decision = d;
            Remark = _remark.Text.Trim();
            QaName = _qa;
            DialogResult = DialogResult.OK;
        }
    }
}
