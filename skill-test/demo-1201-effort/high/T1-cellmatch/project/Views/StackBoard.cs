using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 적층 도식: 지그의 셀 자리 12칸을 아래(1번)에서 위(12번)로 쌓은 모양. 자리마다 상태 Label(빈 자리/OK/거부), 같은 줄 전압 편차 막대, 막대 오른쪽 편차 값.
    /// 막대는 모두 같은 눈금(기준 셀 전압 ±10 mV)이고 매칭 범위(±5 mV)가 띠로 보인다. 위치는 ApcLayout.Slots로만 정한다.
    /// 편차 값은 막대 Text를 쓰지 않고 따로 둔다 — 글자 폭이 다르면 막대 길이(눈금)가 줄마다 달라지기 때문이다.
    /// </summary>
    internal sealed class StackBoard : Panel
    {
        private const double LabelAreaShare = 0.32, ValueAreaShare = 0.13;   // 너비 중 자리 상태 칸·편차 값 칸이 쓰는 몫(나머지는 막대)
        private const double LabelFill = 0.86, BarFill = 0.9, ValueFill = 0.9;

        private readonly Label[] _slots = new Label[CellJudge.SlotCount];
        private readonly ApcBar[] _bars = new ApcBar[CellJudge.SlotCount];
        private readonly Label[] _values = new Label[CellJudge.SlotCount];

        public StackBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < CellJudge.SlotCount; i++)
            {
                _slots[i] = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(FontStyle.Bold),
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text) };
                _bars[i] = new ApcBar { Value = double.NaN };
                _values[i] = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent,
                    Font = ApcTheme.GetFont(), ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text) };
                Controls.Add(_slots[i]);
                Controls.Add(_bars[i]);
                Controls.Add(_values[i]);
            }
        }

        /// <summary>slot은 1~12(1이 맨 아래).</summary>
        public void SetSlot(int slot, StatusKind kind, string text)
        {
            var label = _slots[slot - 1];
            label.BackColor = ApcTheme.Status(kind);   // 채움색 = 상태색, 글자는 테마 글자색
            label.Text = text;
        }

        /// <summary>눈금(전압, V)을 한 번에 바꾼다. reference가 NaN이면 매칭 범위·기준선 없음.</summary>
        public void SetScale(double minimum, double maximum, double reference, double bandLow, double bandHigh)
        {
            foreach (var bar in _bars)
            {
                bar.Minimum = minimum;
                bar.Maximum = maximum;
                bar.Reference = reference;
                bar.BandLow = bandLow;
                bar.BandHigh = bandHigh;
            }
        }

        /// <summary>막대 값(V)과 오른쪽 편차 값. 빈 자리는 NaN(막대 숨김)과 빈 글자.</summary>
        public void SetBar(int slot, double voltageV, StatusKind kind, string deviationText)
        {
            var bar = _bars[slot - 1];
            bar.Visible = !double.IsNaN(voltageV);   // 빈 자리(값 없음)는 막대·매칭 띠·기준선을 그리지 않는다 — 자리 칸만 남는다
            bar.Value = voltageV;
            bar.Status = kind;
            var value = _values[slot - 1];
            value.Text = deviationText;
            bool ng = kind == StatusKind.Alarm;
            value.ForeColor = ng ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
            value.Font = ApcTheme.GetFont(ng ? FontStyle.Bold : FontStyle.Regular);
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            Arrange();
        }

        private void Arrange()
        {
            int labelWidth = (int)(ClientSize.Width * LabelAreaShare);
            int valueWidth = (int)(ClientSize.Width * ValueAreaShare);
            int barWidth = ClientSize.Width - labelWidth - valueWidth;
            var labelCells = ApcLayout.Slots(new Rectangle(0, 0, labelWidth, ClientSize.Height), 1, CellJudge.SlotCount, LabelFill, false);
            var barCells = ApcLayout.Slots(new Rectangle(labelWidth, 0, barWidth, ClientSize.Height), 1, CellJudge.SlotCount, BarFill, false);
            var valueCells = ApcLayout.Slots(new Rectangle(labelWidth + barWidth, 0, valueWidth, ClientSize.Height), 1, CellJudge.SlotCount, ValueFill, false);
            for (int i = 0; i < CellJudge.SlotCount; i++)
            {
                int row = CellJudge.SlotCount - 1 - i;   // Slots는 위에서 아래로, 1번 자리는 맨 아래 줄
                _slots[i].Bounds = labelCells[row];
                _bars[i].Bounds = barCells[row];
                _values[i].Bounds = valueCells[row];
            }
        }
    }
}
