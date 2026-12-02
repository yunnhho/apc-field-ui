using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 적층 지그 도식: 자리 1~12를 아래→위로 쌓는다. 자리마다 상태색 Label(글자로도 상태를 말함) + 같은 줄에 전압 편차 막대.
    /// 막대 눈금은 매칭 범위의 2배(±10 mV), 범위는 막대가 띠로 보인다.
    /// </summary>
    internal sealed class StackBoard : Panel
    {
        private const double LabelShare = 0.34;
        private readonly Label[] _slots = new Label[StackSpec.SlotCount];
        private readonly ApcBar[] _bars = new ApcBar[StackSpec.SlotCount];

        public StackBoard()
        {
            BackColor = Color.Transparent;
            double limit = (double)StackSpec.VoltageDevMaxMv;
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(),
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text) };
                _bars[i] = new ApcBar { Minimum = -2 * limit, Maximum = 2 * limit, BandLow = -limit, BandHigh = limit, Reference = 0, Value = double.NaN };
                Controls.Add(_slots[i]);
                Controls.Add(_bars[i]);
            }
        }

        /// <summary>index는 0부터(자리 1 = 0). deviationMv가 NaN이면 막대는 빈 트랙.</summary>
        public void SetSlot(int index, string text, StatusKind kind, double deviationMv, string deviationText, StatusKind barKind)
        {
            _slots[index].Text = text;
            _slots[index].BackColor = ApcTheme.Status(kind);
            _slots[index].Font = ApcTheme.GetFont(kind == StatusKind.Run || kind == StatusKind.Stop ? FontStyle.Regular : FontStyle.Bold);
            _bars[index].Value = deviationMv;
            _bars[index].Text = deviationText;
            _bars[index].Status = barKind;
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            var all = ClientRectangle;
            int labelWidth = (int)(all.Width * LabelShare);
            int gap = ApcTheme.Px(ApcLayout.ItemGap);
            var labelArea = new Rectangle(all.X, all.Y, labelWidth, all.Height);
            var barArea = new Rectangle(all.X + labelWidth + gap, all.Y, all.Width - labelWidth - gap, all.Height);
            var labels = ApcLayout.Slots(labelArea, 1, _slots.Length, 0.82, false);
            var bars = ApcLayout.Slots(barArea, 1, _bars.Length, 0.82, false);
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Bounds = labels[_slots.Length - 1 - i];   // 1번이 맨 아래
                _bars[i].Bounds = bars[_bars.Length - 1 - i];
            }
        }
    }
}
