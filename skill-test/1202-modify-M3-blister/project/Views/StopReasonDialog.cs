using System;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 포장기 정지 사유 dialog. 정지 시작 시각·정지 시간은 메인 화면이 넘기고(읽기 전용), 여기서는 사유와 서명(작업자 사원증 스캔)만 받는다.
    /// 서명은 현재 작업자와 같아야 한다. 막힌 기록: 사유 미선택 · 기타인데 내용 없음 · 서명 없음 — 이유는 확정 버튼 왼쪽에 글로 보인다.
    /// 한 번 기록하면 고칠 수 없다(GMP) — 확정 전에 확인창이 알린다.
    /// </summary>
    internal sealed class StopReasonDialog : ApcForm
    {
        private const int ScanWidth = 240, ReasonWidth = 200, DetailMaxLength = 100;

        private readonly string _workerId;
        private readonly ApcTextBox _start = new ApcTextBox { ReadOnly = true };
        private readonly ApcTextBox _length = new ApcTextBox { ReadOnly = true, Width = ApcTheme.Px(ReasonWidth) };
        private readonly ApcComboBox _reason = new ApcComboBox { Width = ApcTheme.Px(ReasonWidth) };
        private readonly ApcTextBox _detail = new ApcTextBox { MaxLength = DetailMaxLength };
        private readonly ApcScanBox _sign = new ApcScanBox { ScanOnly = true, Width = ApcTheme.Px(ScanWidth) };
        private readonly ApcButton _confirm = new ApcButton { Text = "기록", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        /// <summary>샘플(render): 사유·서명 비어 있음 = 막힌 상태.</summary>
        public StopReasonDialog() : this(new StopRecord(new DateTime(2026, 12, 1, 2, 10, 20), new DateTime(2026, 12, 1, 2, 17, 20)),
            new DateTime(2026, 12, 1, 12, 42, 0), "EMP-41872") { }

        /// <param name="stop">사유를 받을 정지</param><param name="now">진행 중인 정지의 길이 기준</param><param name="workerId">현재 작업자(서명과 같아야 함)</param>
        public StopReasonDialog(StopRecord stop, DateTime now, string workerId)
        {
            _workerId = workerId;
            StopStart = stop.Start;
            SetupDialog("포장기 정지 사유", 620);

            _start.Text = stop.Start.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _length.Text = ((int)stop.Duration(now).TotalMinutes).ToString(CultureInfo.InvariantCulture);
            _reason.Items.AddRange(ProductionRules.StopReasons);
            _detail.Enabled = false;
            _sign.Accepts = c => c == _workerId;
            _sign.Attach(this);

            AddContent(SectionTitle("정지"));
            AddFieldRow("정지 시작", _start);
            AddFieldRow("정지 시간 (분)", _length, Hint(stop.End.HasValue ? "다시 운전 중" : "정지 중"));
            AddContent(SectionTitle("사유"));
            AddFieldRow("정지 사유", _reason);
            AddFieldRow("기타 내용", _detail);
            AddContent(SectionTitle("서명 (사원증 스캔)"));
            AddFieldRow("작업자 사원증", _sign, Hint("현재 작업자 " + _workerId));

            _confirm.Click += (s, e) => Save();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote();

            _reason.SelectedIndexChanged += (s, e) => OnReasonChanged();
            _detail.TextChanged += (s, e) => UpdateState();
            _sign.Scanned += OnScanned;
            Shown += (s, e) => _reason.Focus();
            UpdateState();
        }

        public DateTime StopStart { get; private set; }
        public string Reason { get; private set; }
        /// <summary>기타일 때만 내용, 아니면 빈 문자열.</summary>
        public string Detail { get; private set; }
        public string SignerId { get; private set; }

        private bool IsOther { get { return (string)_reason.SelectedItem == ProductionRules.OtherStopReason; } }

        private void OnReasonChanged()
        {
            _detail.Enabled = IsOther;
            if (!IsOther) _detail.Text = "";
            UpdateState();
        }

        // 현재 작업자가 아닌 코드는 거부한다 — 경고는 스캔 처리가 끝난 뒤에 띄운다.
        private void OnScanned(object sender, ScanEventArgs e)
        {
            bool ok = e.Code == _workerId;
            e.Accepted = ok;
            if (!ok) BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "현재 작업자(" + _workerId + ")의 사원증을 스캔하세요: " + e.Code)));
            BeginInvoke((MethodInvoker)UpdateState);
        }

        private string BlockedReason()
        {
            if (_reason.SelectedIndex < 0) return "정지 사유 선택 필요";
            if (IsOther && _detail.Text.Trim().Length == 0) return "기타 내용 입력 필요";
            if (_sign.Text.Length == 0) return "작업자 사원증 스캔 필요";
            return "";
        }

        private void UpdateState()
        {
            string reason = BlockedReason();
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Save()
        {
            if (BlockedReason().Length > 0) { UpdateState(); return; }
            if (!ApcDialog.Confirm(this, "정지 사유를 기록할까요? 기록한 뒤에는 수정할 수 없습니다.", "기록", ApcButtonVariant.Primary)) return;
            Reason = (string)_reason.SelectedItem;
            Detail = IsOther ? _detail.Text.Trim() : "";
            SignerId = _sign.Text;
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
