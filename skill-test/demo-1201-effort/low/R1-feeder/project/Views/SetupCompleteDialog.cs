using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace SmtFeederVerify.Views
{
    /// <summary>
    /// 셋업 완료 확인(반장 승인). 작업 지시·슬롯 현황은 메인 화면이 넘긴 값을 읽기 전용으로 보여 준다.
    /// 사용 슬롯이 전부 OK가 아니거나 반장 사원증이 스캔되지 않으면 확인 버튼은 막힌다.
    /// </summary>
    internal sealed class SetupCompleteDialog : ApcForm
    {
        private readonly ApcScanBox _foremanBox = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "셋업 완료", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly Predicate<string> _isForeman;
        private readonly bool _allOk;
        private string _foremanId = "";
        private string _deniedId = "";

        // 샘플: 전부 OK(잔량 경고 2건)인데 반장 사원증이 아직 — 막힌 상태로 시작
        public SetupCompleteDialog() : this("WO-261130-014", "MB-A720", 16, 16, 2, c => c == "EMP-91202") { }

        public SetupCompleteDialog(string wo, string model, int usedSlots, int okSlots, int warnSlots, Predicate<string> isForeman)
        {
            _isForeman = isForeman;
            _allOk = okSlots == usedSlots;
            SetupDialog("셋업 완료 확인", 640);

            var head = new ApcInfoStrip();
            head.SetItems("작업 지시", "모델");
            head.SetValue("작업 지시", wo);
            head.SetValue("모델", model);
            AddContent(head);
            var counts = new ApcInfoStrip();
            counts.SetItems("사용 슬롯", "OK", "잔량 경고");
            counts.SetValue("사용 슬롯", usedSlots + "개");
            counts.SetValue("OK", okSlots + "개");
            counts.SetValue("잔량 경고", warnSlots + "개");
            AddContent(counts);

            _foremanBox.Attach(this);
            _foremanBox.Accepts = c => c.StartsWith("EMP-");
            _foremanBox.Scanned += OnScanned;
            AddFieldRow("반장 사원증", _foremanBox);

            _confirm.Click += (s, e) => Complete();
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            UpdateConfirm();
        }

        /// <summary>승인한 반장 사원증.</summary>
        public string ForemanId { get { return _foremanId; } }

        private bool ForemanOk { get { return _foremanId.Length > 0; } }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            if (!_isForeman(e.Code))
            {
                e.Accepted = false;
                _foremanId = "";
                _deniedId = e.Code;
                UpdateConfirm();
                return;
            }
            e.Accepted = true;
            _deniedId = "";
            _foremanId = e.Code;
            _foremanBox.Text = e.Code;
            UpdateConfirm();
        }

        private void UpdateConfirm()
        {
            _confirm.Enabled = _allOk && ForemanOk;
            _note.Text = !_allOk ? "미완료 슬롯 있음 · 완료 불가" : _deniedId.Length > 0 ? "반장 권한 없음 · " + _deniedId + " · 완료 불가" : !ForemanOk ? "반장 사원증 스캔 필요" : "";
        }

        private void Complete()
        {
            if (!_confirm.Enabled) return;
            if (!ApcDialog.Confirm(this, "셋업을 완료하고 생산 시작을 허가합니다.", "셋업 완료", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
