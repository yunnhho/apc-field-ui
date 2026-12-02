using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace LineBalanceBoard.Views
{
    /// <summary>
    /// 공정별 사이클 타임 막대 8개: 같은 눈금 + 택트 기준선(ApcBar.Reference), 막대 색 = 판정. 막대 아래 공정 번호.
    /// 막대는 ApcLayout.Slots 칸에 놓고, 눌린 공정은 번호를 굵게 + 선택 이벤트로 알린다.
    /// </summary>
    internal sealed class CycleBarChart : Panel
    {
        private ApcBar[] _bars = new ApcBar[0];
        private Label[] _labels = new Label[0];

        public CycleBarChart()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.Transparent;
        }

        /// <summary>눌린 막대의 공정 위치.</summary>
        public event Action<int> BarClicked;

        public int Count { get { return _bars.Length; } }

        /// <summary>막대를 만든다(공정 수가 바뀔 때만). scaleMax = 눈금 끝, takt = 기준선.</summary>
        public void Build(string[] ids, double scaleMax, double takt)
        {
            Controls.Clear();
            _bars = new ApcBar[ids.Length];
            _labels = new Label[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                int index = i;
                _bars[i] = new ApcBar { Vertical = true, Maximum = scaleMax, Reference = takt };
                _bars[i].Click += (s, e) => { if (BarClicked != null) BarClicked(index); };
                _labels[i] = new Label { Text = ids[i], AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent,
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text), Font = ApcTheme.GetFont() };
                Controls.Add(_bars[i]);
                Controls.Add(_labels[i]);
            }
            PlaceItems();
        }

        public void SetBar(int index, double value, StatusKind status, string text)
        {
            _bars[index].Value = value;
            _bars[index].Status = status;
            _bars[index].Text = text;
        }

        public void Mark(int selectedIndex)
        {
            for (int i = 0; i < _labels.Length; i++)
                _labels[i].Font = ApcTheme.GetFont(i == selectedIndex ? FontStyle.Bold : FontStyle.Regular);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            PlaceItems();
        }

        private void PlaceItems()
        {
            if (_bars.Length == 0) return;
            int labelHeight = ApcTheme.Px(ApcLayout.FieldHeight);
            var area = new Rectangle(0, 0, ClientSize.Width, Math.Max(0, ClientSize.Height - labelHeight));
            // Slots의 fill은 가로·세로를 함께 줄인다 → 칸 전체를 받고 막대 폭만 1/3로
            var slots = ApcLayout.Slots(area, _bars.Length, 1, 1.0, false);
            for (int i = 0; i < _bars.Length; i++)
            {
                _bars[i].Bounds = new Rectangle(slots[i].X + slots[i].Width / 3, slots[i].Y, slots[i].Width / 3, slots[i].Height);
                _labels[i].Bounds = new Rectangle(slots[i].X, area.Bottom, slots[i].Width, labelHeight);
            }
        }
    }
}
