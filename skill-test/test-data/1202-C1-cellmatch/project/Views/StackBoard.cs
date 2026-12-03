using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace CellMatchStack.Views
{
    /// <summary>적층 지그 도식: 자리 12~1을 위→아래로(쌓인 순서 그대로 아래가 1번), 자리마다 상태 칸 + 전압 편차 막대. Label·ApcBar만 배치한다.</summary>
    internal sealed class StackBoard : Panel
    {
        public const int SlotCount = 12;
        public const double BarMax = 10.0, BandHigh = 5.0;   // 편차 막대 눈금 0~10 mV, 매칭 범위 0~5 mV(±5의 크기)
        private const double LabelShare = 0.38, SlotFill = 0.75, BarShare = 0.8;

        private readonly Label[] _labels = new Label[SlotCount];
        private readonly ApcBar[] _bars = new ApcBar[SlotCount];
        private readonly Label[] _texts = new Label[SlotCount];   // 편차 글자: 막대가 글자 폭만큼 줄지 않게 막대 밖 고정 칸

        public StackBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < SlotCount; i++)
            {
                _labels[i] = new Label { TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(FontStyle.Bold),
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text) };
                _bars[i] = new ApcBar { Minimum = 0, Maximum = BarMax, BandLow = 0, BandHigh = BandHigh, Reference = double.NaN, Value = double.NaN };
                Controls.Add(_labels[i]);
                Controls.Add(_bars[i]);
                _texts[i] = new Label { TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(FontStyle.Bold), ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text) };
                Controls.Add(_texts[i]);
            }
        }

        /// <param name="slot">1~12</param>
        /// <param name="word">상태 말(빈 자리/다음/OK/거부)</param>
        /// <param name="absDeviationMv">전압 편차 크기(mV). 없으면 NaN(빈 막대)</param>
        /// <param name="deviationText">막대 끝 글자(부호 있는 편차)</param>
        public void SetSlot(int slot, StatusKind kind, string word, double absDeviationMv, string deviationText, StatusKind barKind)
        {
            Label label = _labels[slot - 1];
            label.Text = slot + "번  " + word;
            label.BackColor = ApcTheme.Status(kind);
            label.ForeColor = ApcTheme.C(kind == StatusKind.Run || kind == StatusKind.Alarm ? ApcTheme.Current.Colors.TextInverse : ApcTheme.Current.Colors.Text);
            ApcBar bar = _bars[slot - 1];
            bar.Value = absDeviationMv;
            _texts[slot - 1].Text = deviationText;
            bar.Status = barKind;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Rectangle area = ClientRectangle;
            if (area.Width <= 0 || area.Height <= 0) return;
            int labelWidth = (int)(area.Width * LabelShare);
            Rectangle[] left = ApcLayout.Slots(new Rectangle(0, 0, labelWidth, area.Height), 1, SlotCount, SlotFill, false);
            Rectangle[] right = ApcLayout.Slots(new Rectangle(labelWidth, 0, area.Width - labelWidth, area.Height), 1, SlotCount, SlotFill, false);
            for (int row = 0; row < SlotCount; row++)
            {
                int index = SlotCount - 1 - row;   // 맨 위가 12번
                _labels[index].SetBounds(left[0].X, left[row].Y, left[0].Width, left[row].Height);
                int barWidth = (int)(right[0].Width * BarShare);
                _bars[index].SetBounds(right[0].X, right[row].Y, barWidth, right[row].Height);
                _texts[index].SetBounds(right[0].X + barWidth, right[row].Y, right[0].Width - barWidth, right[row].Height);
            }
        }
    }
}
