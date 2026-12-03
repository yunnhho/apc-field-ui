using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>dialog 공통 도우미: 스캔 전용 사원증 칸, 빈 상태로 시작하는 콤보, 이름-값 줄, 막힌 이유 문구.</summary>
    internal abstract class MesDialog : ApcForm
    {
        /// <summary>사원증 칸: 스캔 또는 사번 입력 + Enter. Attach는 호출한 dialog 생성자에서.</summary>
        protected ApcScanBox BadgeBox(Predicate<string> accepts)
        {
            var box = new ApcScanBox { Accepts = accepts };
            box.Attach(this);
            box.Scanned += OnBadgeScanned;   // 먼저 연결 → 다른 Scanned 처리(거부)가 끝난 뒤 결과를 본다
            return box;
        }

        /// <summary>사번 → 이름 조회(데이터 소스). 호출한 화면이 넘긴다. 없으면 사번만 보인다.</summary>
        public Func<string, string> WorkerName { get; set; }

        private readonly System.Collections.Generic.Dictionary<ApcScanBox, string> _badgeCodes = new System.Collections.Generic.Dictionary<ApcScanBox, string>();

        /// <summary>사원증 칸에 받아들인 사번("EMP-xxxxx"), 아직 없으면 "". 칸 글자는 "이름 (EMP-xxxxx)"라 비교에는 이것을 쓴다.</summary>
        protected string CodeOf(ApcScanBox box)
        {
            string code;
            if (!_badgeCodes.TryGetValue(box, out code)) return "";
            // 받은 뒤 손으로 고쳤으면(Enter 전) 받은 사번이 아니다
            return box.Text == code || box.Text.EndsWith("(" + code + ")") ? code : "";
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            var box = (ApcScanBox)sender;
            string code = e.Code;
            BeginInvoke((MethodInvoker)(() =>
            {
                if (!e.Accepted || !Rules.IsBadge(code)) { _badgeCodes.Remove(box); return; }
                string name = WorkerName == null ? "" : WorkerName(code);
                _badgeCodes[box] = code;
                box.Text = name.Length == 0 ? code : name + " (" + code + ")";
            }));
        }

        /// <summary>선택해야 하는 콤보: 비어 있는 상태로 시작.</summary>
        protected static ApcComboBox ChoiceBox(params string[] items)
        {
            var combo = new ApcComboBox();
            combo.Items.AddRange(items);
            combo.SelectedIndex = -1;
            return combo;
        }

        protected static ApcInfoStrip Strip(string[] names, string[] values)
        {
            var strip = new ApcInfoStrip();
            strip.SetItems(names);
            for (int i = 0; i < names.Length; i++) strip.SetValue(names[i], values[i]);
            return strip;
        }

        protected static ApcButton Primary(string text) { return new ApcButton { Text = text, Variant = ApcButtonVariant.Primary }; }

        protected static ApcButton NewCancel() { return new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }; }

        /// <summary>안 맞는 조건을 모두 " · "로 잇는다(막힌 확정 버튼 옆 문구). 모두 맞으면 "".</summary>
        protected static string Unmet(params string[] reasons)
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var r in reasons) if (!string.IsNullOrEmpty(r)) list.Add(r);
            return string.Join(" · ", list.ToArray());
        }

        /// <summary>스캔 처리가 끝난 뒤 경고창(스캔 이벤트 안에서 모달을 열지 않는다).</summary>
        protected void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, message)));
        }

        /// <summary>반장 사원증만 받는 칸의 Scanned 처리: 사원증이 아니거나 반장이 아니면 거부.</summary>
        protected void AcceptSupervisor(object sender, ScanEventArgs e)
        {
            if (!Rules.IsSupervisor(e.Code)) { e.Accepted = false; WarnAfterScan("반장 사원증이 아닙니다 · " + e.Code); }
        }

        protected static Label Hint(string text)
        {
            var label = FieldCaption(text);
            label.ForeColor = ApcTheme.C(ApcTheme.Current.Colors.TextMuted);
            return label;
        }
    }
}
