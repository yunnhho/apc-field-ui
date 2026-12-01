using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>적층 도식: 자리 12~1을 위→아래로(아래에서 위로 쌓는다). Label만 배치한다.</summary>
    internal sealed class StackBoard : Panel
    {
        private readonly Label[] _slots = new Label[StackRules.SlotCount];

        public StackBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = new Label { TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont() };
                Controls.Add(_slots[i]);
            }
        }

        public void SetStack(IList<StackedCell> stack)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                StatusKind kind = StatusKind.Stop;
                string word = "빈 자리";
                if (i < stack.Count) { kind = stack[i].Accepted ? StatusKind.Run : StatusKind.Alarm; word = stack[i].Accepted ? "OK" : "거부 · 다음"; }
                else if (i == stack.Count && !StackRules.HasRejected(stack)) { kind = StatusKind.Warn; word = "다음"; }
                _slots[i].Text = (i + 1) + "   " + word;
                _slots[i].BackColor = ApcTheme.Status(kind);
                _slots[i].ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Rectangle[] r = ApcLayout.Slots(ClientRectangle, 1, _slots.Length, 0.85, false);
            for (int row = 0; row < r.Length; row++)
                _slots[_slots.Length - 1 - row].SetBounds(r[row].X, r[row].Y, r[row].Width, r[row].Height);
        }
    }

    /// <summary>자리별 전압 편차 막대(눈금 0 ~ 10 mV, 띠 = 매칭 범위). 자리 12~1 위→아래, 도식과 같은 줄.</summary>
    internal sealed class BarBoard : Panel
    {
        private const double LabelShare = 0.12;
        private readonly Label[] _labels = new Label[StackRules.SlotCount];
        private readonly ApcBar[] _bars = new ApcBar[StackRules.SlotCount];

        public BarBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < _bars.Length; i++)
            {
                _labels[i] = new Label { Text = (i + 1).ToString(), TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(),
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text), BackColor = Color.Transparent };
                _bars[i] = new ApcBar { Minimum = 0, Maximum = (double)StackRules.BarMaxMv, BandLow = 0, BandHigh = (double)StackRules.VoltageTolMv, Value = double.NaN };
                Controls.Add(_labels[i]);
                Controls.Add(_bars[i]);
            }
        }

        public void SetStack(IList<StackedCell> stack)
        {
            for (int i = 0; i < _bars.Length; i++)
            {
                _bars[i].Visible = i < stack.Count;
                if (i >= stack.Count) continue;
                StackedCell c = stack[i];
                _bars[i].Value = (double)Math.Abs(c.VoltageDevMv);
                _bars[i].Text = StackRules.DevMv(c.VoltageDevMv);
                _bars[i].Status = Math.Abs(c.VoltageDevMv) > StackRules.VoltageTolMv ? StatusKind.Alarm : StatusKind.Run;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int labelW = (int)(ClientSize.Width * LabelShare);
            var left = new Rectangle(0, 0, labelW, ClientSize.Height);
            var right = new Rectangle(labelW, 0, ClientSize.Width - labelW, ClientSize.Height);
            Rectangle[] l = ApcLayout.Slots(left, 1, _bars.Length, 0.85, false);
            Rectangle[] b = ApcLayout.Slots(right, 1, _bars.Length, 0.85, false);
            for (int row = 0; row < b.Length; row++)
            {
                int i = _bars.Length - 1 - row;
                _labels[i].SetBounds(l[row].X, l[row].Y, l[row].Width, l[row].Height);
                _bars[i].SetBounds(b[row].X, b[row].Y, b[row].Width, b[row].Height);
            }
        }
    }
}
