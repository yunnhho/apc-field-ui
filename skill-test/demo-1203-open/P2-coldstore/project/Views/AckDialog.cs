using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using ColdStoreWatch.Data;

namespace ColdStoreWatch.Views
{
    /// <summary>
    /// 알람 확인 처리 dialog: 알람 정보(읽기 전용) + 조치 선택 + (기타면) 내용 + 확인자 → [확인 처리].
    /// 조건이 다 차기 전에는 확인 처리 버튼이 막히고, 빠진 조건을 버튼 왼쪽 글로 모두 보인다.
    /// 메인 화면은 OK일 때 Action·Note·Confirmer를 읽어 데이터 인터페이스에 넘긴다.
    /// </summary>
    internal sealed class AckDialog : ApcForm
    {
        private readonly ApcComboBox _action = new ApcComboBox();
        private readonly ApcTextBox _note = new ApcTextBox();
        private readonly ApcComboBox _confirmer = new ApcComboBox();
        private readonly ApcButton _ok = new ApcButton { Text = "확인 처리", Variant = ApcButtonVariant.Primary };
        private readonly Label _reason;

        // render용 샘플: 아무것도 고르지 않은 막힌 상태로 시작
        public AckDialog() : this(new DateTime(2026, 12, 3, 14, 50, 0), 3, "문 열림 알람 (10분 이상 열림)", 2) { }

        public AckDialog(DateTime time, int room, string text, int elapsedMinutes)
        {
            SetupDialog("알람 확인 처리", 600);

            AddContent(SectionTitle("알람 정보"));
            AddFieldRow("발생 시각", ReadOnlyBox(time.ToString("HH:mm")));
            AddFieldRow("실", ReadOnlyBox(room + "실"));
            AddFieldRow("내용", ReadOnlyBox(text));
            AddFieldRow("경과 시간", ReadOnlyBox(elapsedMinutes + "분"));

            AddContent(SectionTitle("조치 기록"));
            _action.DropDownStyle = ComboBoxStyle.DropDownList;
            _action.Items.AddRange(RoomJudge.Actions);
            _action.SelectedIndex = -1;   // 조치는 작업자가 정한다 — 미리 고르지 않는다
            _note.MaxLength = 100;
            _confirmer.DropDownStyle = ComboBoxStyle.DropDownList;
            _confirmer.Items.AddRange(RoomJudge.Confirmers);
            _confirmer.SelectedIndex = -1;
            AddFieldRow("조치", _action);
            AddFieldRow("기타 내용", _note);
            AddFieldRow("확인자", _confirmer);

            _ok.Click += (s, e) => DialogResult = DialogResult.OK;
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);
            _reason = SetFooterNote();

            // 이벤트는 마지막에 연결
            _action.SelectedIndexChanged += (s, e) => Refresh2();
            _confirmer.SelectedIndexChanged += (s, e) => Refresh2();
            _note.TextChanged += (s, e) => Refresh2();
            Refresh2();
        }

        public string Action { get { return _action.SelectedItem as string ?? ""; } }
        public string Note { get { return IsOther ? _note.Text.Trim() : ""; } }
        public string Confirmer { get { return _confirmer.SelectedItem as string ?? ""; } }

        private bool IsOther { get { return Action == RoomJudge.OtherAction; } }

        private static ApcTextBox ReadOnlyBox(string value) { return new ApcTextBox { Text = value, ReadOnly = true }; }

        // 빠진 조건을 모두 모아 글로 보이고, 하나라도 있으면 확인 처리를 막는다
        private void Refresh2()
        {
            _note.Enabled = IsOther;
            if (!IsOther && _note.Text.Length > 0) _note.Text = "";
            var missing = new List<string>();
            if (Action.Length == 0) missing.Add("조치 선택 필요");
            else if (IsOther && _note.Text.Trim().Length == 0) missing.Add("기타 내용 입력 필요");
            if (Confirmer.Length == 0) missing.Add("확인자 선택 필요");
            _ok.Enabled = missing.Count == 0;
            _reason.Text = string.Join(" · ", missing.ToArray());
        }
    }
}
