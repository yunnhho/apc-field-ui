using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>단계별 진행 막대(투입·OP10·OP20·양품·포장): 같은 눈금(0 ~ 지시 수량)의 ApcBar를 줄마다 놓는다. 위치만 계산하고 그리지 않는다.</summary>
    internal sealed class StageBars : Panel
    {
        private const int LineHeight = 34;            // 한 줄 높이(96dpi px)
        private const double RowFill = 0.9, TextShareOfBar = 0.08;
        private readonly Label[] _names;
        private readonly ApcBar[] _bars;
        private readonly int _nameWidth;

        public StageBars(string[] names, int[] values, int max)
        {
            BackColor = Color.Transparent;
            _names = new Label[names.Length];
            _bars = new ApcBar[names.Length];
            var font = ApcTheme.GetFont();
            for (int i = 0; i < names.Length; i++)
            {
                _names[i] = new Label { Text = names[i], AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent,
                    Font = font, ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text) };
                _bars[i] = new ApcBar { Minimum = 0, Maximum = max, Value = values[i], Status = StatusKind.Run, Text = Rules.Count(values[i]) + " / " + Rules.Count(max) };
                Controls.Add(_names[i]);
                Controls.Add(_bars[i]);
                _nameWidth = Math.Max(_nameWidth, TextRenderer.MeasureText(names[i], font).Width);   // 이름 열 폭 = 가장 긴 이름
            }
            _nameWidth += ApcTheme.Px(ApcLayout.ItemGap);
        }

        public int RowCount { get { return _bars.Length; } }

        /// <summary>줄 수만큼 필요한 높이(scaled px).</summary>
        public static int HeightFor(int rows) { return ApcTheme.Px(LineHeight) * rows; }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            var rows = ApcLayout.Slots(ClientRectangle, 1, _bars.Length, RowFill, false);   // 세로 위치만 쓰고 가로는 전체 폭
            int barW = Math.Max(ClientRectangle.Width - _nameWidth, 0);
            for (int i = 0; i < rows.Length && i < _bars.Length; i++)
            {
                _names[i].SetBounds(ClientRectangle.X, rows[i].Y, _nameWidth, rows[i].Height);
                _bars[i].TextWidth = (int)(barW * TextShareOfBar);
                _bars[i].SetBounds(ClientRectangle.X + _nameWidth, rows[i].Y, barW, rows[i].Height);
            }
        }
    }
}
