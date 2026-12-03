using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using FinalTestYieldMonitor.Data;

namespace FinalTestYieldMonitor.Views
{
    /// <summary>
    /// 수율 기준 미달 Lot 처리(OCAP). Lot·수율·주요 Soft Bin·선행 단계는 읽기 전용이고,
    /// 이 dialog가 하는 일은 판정 선택과 사유 입력뿐이다. 선행 단계가 끝나지 않으면 Release는 확정할 수 없다.
    /// </summary>
    internal sealed class OcapDialog : ApcForm
    {
        private static readonly string[] Decisions = { Disposition.Hold, Disposition.Retest, Disposition.Release, Disposition.Scrap };

        private readonly OcapCase _case;
        private readonly ApcComboBox _decision = new ApcComboBox();
        private readonly ApcTextBox _reason = new ApcTextBox();
        private readonly ApcButton _confirm = new ApcButton { Text = "판정 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        /// <summary>render용: 선행 단계가 끝나지 않은 상태에서 Release를 고른 막힌 화면.</summary>
        public OcapDialog() : this(new SampleMainViewSource().GetOcapCase("FT2611-0415"), Disposition.Release) { }

        public OcapDialog(OcapCase ocap) : this(ocap, Disposition.Hold) { }

        private OcapDialog(OcapCase ocap, string initialDecision)
        {
            _case = ocap;
            SetupDialog("수율 기준 미달 Lot 처리", 720);

            var head = new ApcInfoStrip();
            head.SetItems("Lot ID", "고객", "테스터", "최종(%)");
            head.SetValue("Lot ID", ocap.LotId);
            head.SetValue("고객", ocap.Customer);
            head.SetValue("테스터", ocap.Tester);
            head.SetValue("최종(%)", YieldRule.Fmt(ocap.FinalYield));
            AddContent(head);

            var detail = new ApcInfoStrip();
            detail.SetItems("최초(%)", "기준(%)", "주요 Soft Bin", "비율(%)");
            detail.SetValue("최초(%)", YieldRule.Fmt(ocap.FirstYield));
            detail.SetValue("기준(%)", YieldRule.Fmt(YieldRule.MinFinalYield));
            detail.SetValue("주요 Soft Bin", ocap.SoftBin);
            detail.SetValue("비율(%)", YieldRule.Fmt(ocap.SoftBinPct));
            AddContent(detail);

            AddContent(SectionTitle("OCAP 진행"));
            AddContent(StepGrid(ocap));

            AddContent(SectionTitle("판정"));
            _decision.Items.AddRange(Decisions);
            _decision.SelectedIndex = System.Array.IndexOf(Decisions, initialDecision);
            AddFieldRow("판정", _decision);
            AddFieldRow("사유", _reason);

            _note = SetFooterNote("");
            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Esc = 취소, Enter 기본 버튼 없음
            _decision.SelectedIndexChanged += (s, e) => UpdateBlock();
            UpdateBlock();
        }

        public string Decision { get; private set; }
        public string Reason { get; private set; }

        private static ApcGrid StepGrid(OcapCase ocap)
        {
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(ocap.Steps.Length) };
            grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            grid.Columns.Add("step", "단계");
            grid.Columns["step"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var s in ocap.Steps) grid.Rows.Add(new ApcLampValue(s.Status, s.Word), s.Name);
            return grid;
        }

        private bool ReleaseBlocked { get { return Decisions[_decision.SelectedIndex] == Disposition.Release && _case.FirstOpenStep() != null; } }

        // 막힘은 데이터(선행 단계)가 정한다. 판정 콤보를 바꿔도 Release는 풀리지 않는다.
        private void UpdateBlock()
        {
            bool blocked = ReleaseBlocked;
            _confirm.Enabled = !blocked;
            _note.Text = blocked ? _case.FirstOpenStep() + " 전 · Release 불가" : "";
            _note.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
        }

        private void Confirm()
        {
            if (ReleaseBlocked) return;
            string decision = Decisions[_decision.SelectedIndex];
            if (_reason.Text.Trim().Length == 0)
            {
                ApcDialog.Warn(this, "사유를 입력하세요.");
                _reason.Focus();
                return;
            }
            string message = "Lot " + _case.LotId + " 판정 '" + decision + "'을 확정할까요?";
            bool ok = decision == Disposition.Scrap
                ? ApcDialog.Confirm(this, message)   // 되돌릴 수 없는 판정은 빨간 확인
                : ApcDialog.Confirm(this, message, "확정", ApcButtonVariant.Primary);
            if (!ok) return;
            Decision = decision;
            Reason = _reason.Text.Trim();
            DialogResult = DialogResult.OK;
        }
    }
}
