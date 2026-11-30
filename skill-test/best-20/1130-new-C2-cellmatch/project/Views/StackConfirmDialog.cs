using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 모듈 적층 확정. 모듈 시리얼·셀 수·최대 편차는 호출한 화면이 준 값을 읽기만 한다(바꿀 수 없음).
    /// 12장이 안 쌓였거나 거부 셀이 남아 있으면 확정 버튼이 잠긴다. 입력은 사원증 스캔뿐.
    /// </summary>
    internal sealed class StackConfirmDialog : ApcForm
    {
        private readonly string _serial;
        private readonly string _blockReason;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        // 샘플은 막힌 상태(거부 셀 남음)로 시작해 잠긴 버튼과 사유를 보인다.
        public StackConfirmDialog() : this("MD-261130-0007", 11, 1, 4.6m) { }

        public StackConfirmDialog(string moduleSerial, int okCellCount, int rejectedCellCount, decimal maxDeviationMv)
        {
            SetupDialog("모듈 적층 확정", 520);
            _serial = moduleSerial;
            _blockReason = rejectedCellCount > 0 ? "거부 셀 남음 · 확정 불가"
                         : okCellCount < CellJudge.SlotCount ? "적층 " + okCellCount + "/" + CellJudge.SlotCount + " · 확정 불가" : "";
            OkCellCount = okCellCount;
            MaxDeviationMv = maxDeviationMv;

            AddContent(SectionTitle("모듈"));
            AddFieldRow("모듈 시리얼", ReadOnlyBox(moduleSerial));
            AddFieldRow("셀 수 (장)", ReadOnlyBox(okCellCount.ToString()));
            AddFieldRow("최대 전압 편차 (mV)", ReadOnlyBox(maxDeviationMv.ToString("0.0")));
            AddContent(SectionTitle("확인"));
            AddFieldRow("작업자 사원증", _badge);

            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            _note = SetFooterNote(_blockReason.Length > 0 ? _blockReason : "사원증을 스캔하세요");
            _confirm.Enabled = false;
            _confirm.Click += (s, e) => Commit();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter 기본 버튼 없음(스캔 Enter로 확정되지 않게)
            _badge.Scanned += (s, e) => e.Accepted = OnBadge(e.Code);
        }

        public string EmployeeId { get; private set; }
        public int OkCellCount { get; }
        public decimal MaxDeviationMv { get; }

        private static ApcTextBox ReadOnlyBox(string text) { return new ApcTextBox { ReadOnly = true, Text = text }; }

        private bool OnBadge(string code)
        {
            if (!CellJudge.IsEmployeeId(code))
            {
                BeginInvoke(new Action(() => ApcDialog.Warn(this, "사원증이 아닙니다 · " + code)));
                return false;
            }
            EmployeeId = code;
            bool blocked = _blockReason.Length > 0;
            _confirm.Enabled = !blocked;
            _note.Text = blocked ? _blockReason : "";
            return true;
        }

        private void Commit()
        {
            if (_blockReason.Length > 0 || EmployeeId == null) return;
            if (!ApcDialog.Confirm(this, "모듈 " + _serial + " 적층을 확정할까요?", "확정", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
