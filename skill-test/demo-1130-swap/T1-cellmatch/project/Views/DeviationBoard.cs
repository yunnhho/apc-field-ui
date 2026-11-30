using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>자리별 전압 편차 막대(같은 눈금 ±10 mV, 매칭 범위 ±5 mV 띠, 기준선 0). 아래에 자리 번호.</summary>
    internal sealed class DeviationBoard : Panel
    {
        private const double ScaleMv = 10.0, BandMv = VoltBandMv;
        private const double VoltBandMv = MatchRules.VoltTolDmv / 10.0;
        private readonly ApcBar[] _bars = new ApcBar[ModuleStack.SlotCount];
        private readonly Label[] _captions = new Label[ModuleStack.SlotCount];

        public DeviationBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < _bars.Length; i++)
            {
                _bars[i] = new ApcBar { Vertical = true, Minimum = -ScaleMv, Maximum = ScaleMv, BandLow = -BandMv, BandHigh = BandMv,
                    Reference = 0, Value = double.NaN, Status = StatusKind.Run };
                _captions[i] = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(),
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text), BackColor = Color.Transparent, Text = (i + 1).ToString() };
                Controls.Add(_bars[i]);
                Controls.Add(_captions[i]);
            }
        }

        public void SetSlots(StackSlot[] slots)
        {
            for (int i = 0; i < _bars.Length; i++)
            {
                var s = slots[i];
                bool filled = s.State != SlotState.Empty;
                _bars[i].Value = filled ? s.VoltDevDmv / 10.0 : double.NaN;
                _bars[i].Text = filled ? Fmt.VoltDev(s.VoltDevDmv) : "";
                _bars[i].Visible = filled;   // 빈 자리는 막대·띠·기준선 없이 자리 번호만
                _bars[i].Status = s.State == SlotState.Reject ? StatusKind.Alarm : StatusKind.Run;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int capH = ApcTheme.Px(ApcLayout.FieldHeight);
            var barsArea = new Rectangle(0, 0, ClientSize.Width, Math.Max(0, ClientSize.Height - capH));
            var capsArea = new Rectangle(0, barsArea.Bottom, ClientSize.Width, capH);
            var bars = ApcLayout.Slots(barsArea, _bars.Length, 1, 0.9, false);
            var caps = ApcLayout.Slots(capsArea, _bars.Length, 1, 1.0, false);
            for (int i = 0; i < _bars.Length; i++)
            {
                _bars[i].Bounds = bars[i];
                _captions[i].Bounds = caps[i];
            }
        }
    }
}
