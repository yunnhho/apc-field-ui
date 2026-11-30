using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BumperPaintBoothMonitor.Data;

namespace BumperPaintBoothMonitor.Views
{
    /// <summary>
    /// 이탈 조치 등록. 부스·항목·이탈 구간·영향 행거는 읽기 전용(메인 화면이 넘김).
    /// 이탈이 끝나지 않았으면(Ongoing) "영향 없음"으로 저장할 수 없다 — 진행 여부는 데이터에서 오며 이 dialog에서 바꿀 수 없다.
    /// </summary>
    internal sealed class ActionDialog : ApcForm
    {
        private const string Repaint = "재도장", Inspect = "추가 검사", NoEffect = "영향 없음";
        private const int RemarkMaxLength = 100;

        private readonly bool _ongoing;
        private readonly ApcComboBox _action = new ApcComboBox();
        private readonly ApcTextBox _remark = new ApcTextBox { MaxLength = RemarkMaxLength };
        private readonly ApcButton _save = new ApcButton { Text = "저장", Variant = ApcButtonVariant.Primary };
        private readonly Label _reason;

        /// <summary>render용 샘플: 이탈 진행 중 + "영향 없음" 선택 = 저장이 막힌 상태.</summary>
        public ActionDialog() : this(new SampleMainViewSource().GetDeviations()[0], NoEffect) { }

        public ActionDialog(Deviation deviation, string initialAction = null)
        {
            _ongoing = deviation.Ongoing;
            SetupDialog("이탈 조치 등록", 600);

            _action.Items.AddRange(new object[] { Repaint, Inspect, NoEffect });
            if (initialAction != null) _action.SelectedItem = initialAction;
            _remark.Text = deviation.Remark;

            AddContent(SectionTitle("이탈 내용"));
            AddFieldRow("부스", ReadOnlyBox(deviation.BoothName));
            AddFieldRow("항목", ReadOnlyBox(deviation.ItemLabel));
            AddFieldRow("이탈 구간", ReadOnlyBox(Period(deviation)));
            AddFieldRow("영향 행거", ReadOnlyBox(deviation.HangerText));

            AddContent(SectionTitle("조치"));
            AddFieldRow("조치 구분", _action);
            AddFieldRow("비고", _remark);

            _reason = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _save);   // Enter 기본 버튼 없음
            UpdateSaveState();

            _action.SelectedIndexChanged += (s, e) => UpdateSaveState();
            _save.Click += (s, e) => Save();
        }

        public string Action { get { return _action.SelectedItem as string ?? ""; } }
        public string Remark { get { return _remark.Text.Trim(); } }

        private static ApcTextBox ReadOnlyBox(string text) { return new ApcTextBox { Text = text, ReadOnly = true }; }

        private static string Period(Deviation d)
        {
            const string Time = "HH:mm:ss";
            string duration = d.End.HasValue ? "  (" + (d.End.Value - d.Start).ToString(@"hh\:mm\:ss") + ")" : "";
            return d.Start.ToString(Time) + " ~ " + (d.End.HasValue ? d.End.Value.ToString(Time) : "진행 중") + duration;
        }

        // 막힘 판정은 한 곳: 선택 전, 이탈 진행 중 + 영향 없음
        private string BlockReason()
        {
            if (_action.SelectedIndex < 0) return "조치 구분 선택 필요";
            if (_ongoing && Action == NoEffect) return "이탈 진행 중 · 영향 없음 불가";
            return "";
        }

        private void UpdateSaveState()
        {
            string reason = BlockReason();
            _save.Enabled = reason.Length == 0;
            _reason.Text = reason;
        }

        private void Save()
        {
            if (BlockReason().Length > 0) return;
            if (!ApcDialog.Confirm(this, "이탈 조치를 저장할까요? · 조치 구분: " + Action, "저장", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
