using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// QA 출고 판정. 배치 정보·이벤트는 읽기 전용, 입력은 판정·비고·QA 사원증 스캔뿐.
    /// 자동 보류 배치는 "출고 가능"이 목록에 없고, 주의 배치를 출고 가능으로 고르면 비고가 필요하다.
    /// </summary>
    internal sealed class QaJudgeDialog : ApcForm
    {
        private const string Release = "출고 가능", Hold = "보류", Discard = "폐기";
        private const int MaxEventRows = 6;

        private readonly QaBatch _batch;
        private readonly Func<string, bool> _isQa;
        private readonly ApcComboBox _decision = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox();
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public QaJudgeDialog() : this(new SampleMainViewSource().GetQaBatch("RB4261201-01"), new SampleMainViewSource().IsQa) { }

        public QaJudgeDialog(QaBatch batch, Func<string, bool> isQa)
        {
            _batch = batch;
            _isQa = isQa;
            SetupDialog("QA 출고 판정", 760);

            var cond = batch.Condition;
            var info = new ApcInfoStrip();
            info.SetItems("배치 번호", "호기", "제품", "카트 수");
            info.SetValue("배치 번호", batch.BatchNo);
            info.SetValue("호기", batch.RetortNo + "호기");
            info.SetValue("제품", cond.Product);
            info.SetValue("카트 수", batch.CartCount.ToString());
            var result = new ApcInfoStrip();
            result.SetItems("수량(개)", "최종 F0(분)", "최소 · 목표(분)", "편차 누적(초)");
            result.SetValue("수량(개)", batch.Quantity.ToString("#,0"));
            result.SetValue("최종 F0(분)", BatchRules.F1(batch.F0));
            result.SetValue("최소 · 목표(분)", BatchRules.F1(cond.MinF0) + " · " + BatchRules.F1(cond.TargetF0));
            result.SetValue("편차 누적(초)", batch.LowSec.ToString());
            AddContent(info);
            AddContent(result);

            var auto = batch.Auto;
            AddContent(new ApcNoticeBar { Status = auto.Kind, Text = "자동 판정 " + auto.Text, Detail = auto.Reason });

            AddContent(SectionTitle("이벤트 목록"));
            AddContent(EventTable(batch));

            AddContent(SectionTitle("QA 판정"));
            if (!auto.AutoHold) _decision.Items.Add(Release);   // 자동 보류는 출고 가능을 고를 수 없다
            _decision.Items.AddRange(new object[] { Hold, Discard });
            _decision.SelectedIndex = 0;
            _badge.Attach(this);
            _badge.Accepts = c => c.StartsWith("EMP-");
            AddFieldRow("판정", _decision);
            AddFieldRow("비고", _remark);
            AddFieldRow("QA 사원증", _badge);

            var cancel = new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel };
            _confirm.Click += (s, e) => Confirm();
            SetFooter(cancel, _confirm);
            _note = SetFooterNote("");

            _badge.Scanned += OnBadgeScanned;
            _decision.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _remark.TextChanged += (s, e) => UpdateConfirm();
            UpdateConfirm();
        }

        public string Decision { get; private set; }
        public string Remark { get; private set; }
        public string Badge { get; private set; }

        private static ApcGrid EventTable(QaBatch batch)
        {
            var grid = new ApcGrid { ReadOnly = true };
            grid.Columns.Add("time", "시각");
            grid.Columns.Add(new ApcLampColumn { HeaderText = "구분" });
            grid.Columns.Add("text", "내용");
            grid.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            grid.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[2].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (var e in batch.Events)
                grid.Rows.Add(e.Time.ToString("HH:mm:ss"), new ApcLampValue(e.Kind, KindWord(e.Kind)), e.Text);
            grid.Height = ApcGrid.HeightForRows(Math.Max(3, Math.Min(MaxEventRows, batch.Events.Count)));
            return grid;
        }

        private static string KindWord(StatusKind k)
        {
            return k == StatusKind.Alarm ? "알람" : k == StatusKind.Warn ? "주의" : "기록";
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            bool qa = _isQa(e.Code);
            _badge.Text = e.Code;
            e.Accepted = qa;
            UpdateConfirm();
            if (!qa) BeginInvoke(new Action(() => ApcDialog.Warn(this, "QA 권한이 없는 사원증입니다 · " + e.Code)));
        }

        /// <summary>막는 이유를 하나씩 우선순위대로 보여 준다.</summary>
        private string BlockReason()
        {
            if (_badge.Text.Length == 0) return "QA 사원증 스캔 필요";
            if (!_isQa(_badge.Text)) return "QA 권한 없는 사원증 · 판정 불가";
            if ((string)_decision.SelectedItem == Release && _batch.Auto.Kind == StatusKind.Warn && _remark.Text.Trim().Length == 0)
                return "주의 배치 출고 가능 · 비고 필수";
            return "";
        }

        private void UpdateConfirm()
        {
            string reason = BlockReason();
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Confirm()
        {
            if (BlockReason().Length != 0) return;
            string decision = (string)_decision.SelectedItem;
            string ask = _batch.BatchNo + " 배치를 '" + decision + "'로 확정할까요?";
            bool ok = decision == Discard ? ApcDialog.Confirm(this, ask)   // 폐기는 되돌릴 수 없다(빨간 확인)
                : ApcDialog.Confirm(this, ask, "확정", ApcButtonVariant.Primary);
            if (!ok) return;
            Decision = decision;
            Remark = _remark.Text.Trim();
            Badge = _badge.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
