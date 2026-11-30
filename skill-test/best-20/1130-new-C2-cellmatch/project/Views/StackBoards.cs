using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>적층 도식: 지그 자리 12칸을 위(12)→아래(1)로 놓는다. Label만 배치(그리기 없음).</summary>
    internal sealed class SeatBoard : Panel
    {
        private const double SeatFill = 0.88;
        private readonly Label[] _seat = new Label[CellJudge.SlotCount];

        public SeatBoard()
        {
            for (int i = 0; i < _seat.Length; i++)
            {
                _seat[i] = new Label { TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(), AutoSize = false };
                Controls.Add(_seat[i]);
            }
        }

        public void SetSeat(int seat, StatusKind kind, string word)
        {
            Label l = _seat[seat - 1];
            l.Text = seat + "  " + word;
            l.BackColor = ApcTheme.Status(kind);
            l.ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Rectangle[] slots = ApcLayout.Slots(ClientRectangle, 1, _seat.Length, SeatFill, false);
            for (int r = 0; r < slots.Length; r++) _seat[_seat.Length - 1 - r].Bounds = slots[r];
        }
    }

    /// <summary>자리별 전압 편차 막대(-10 ~ +10 mV, 매칭 범위 ±5 mV). 위(12)→아래(1). ApcBar·Label만 배치.</summary>
    internal sealed class DeviationBoard : Panel
    {
        private const double BarFill = 0.7, NameShare = 0.12, ValueShare = 0.16;
        private readonly Label[] _name = new Label[CellJudge.SlotCount];
        private readonly Label[] _value = new Label[CellJudge.SlotCount];
        private readonly ApcBar[] _bar = new ApcBar[CellJudge.SlotCount];

        public DeviationBoard()
        {
            double band = (double)CellJudge.VoltageDevLimitMv;
            for (int i = 0; i < _bar.Length; i++)
            {
                _name[i] = new Label { Text = (i + 1).ToString(), TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(), AutoSize = false };
                _bar[i] = new ApcBar { Minimum = -2 * band, Maximum = 2 * band, BandLow = -band, BandHigh = band, Reference = 0, Value = double.NaN, Status = StatusKind.Stop };
                _value[i] = new Label { TextAlign = ContentAlignment.MiddleLeft, Font = ApcTheme.GetFont(FontStyle.Bold), AutoSize = false };
                _bar[i].Visible = false;
                Controls.Add(_name[i]);
                Controls.Add(_bar[i]);
                Controls.Add(_value[i]);
            }
        }

        /// <summary>deviationMv가 null이면 빈 막대(기준 셀이 없거나 빈 자리).</summary>
        public void SetBar(int seat, decimal? deviationMv, StatusKind kind)
        {
            ApcBar b = _bar[seat - 1];
            b.Value = deviationMv.HasValue ? (double)deviationMv.Value : double.NaN;
            b.Visible = deviationMv.HasValue;   // 빈 자리는 막대를 그리지 않는다
            _value[seat - 1].Text = deviationMv.HasValue ? CellJudge.Signed(deviationMv.Value, "0.0") : "";   // 값 글자는 막대 밖 열 → 모든 막대의 길이·시작이 같다
            b.Status = kind;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int nameW = (int)(ClientSize.Width * NameShare);
            Rectangle[] names = ApcLayout.Slots(new Rectangle(0, 0, nameW, ClientSize.Height), 1, _bar.Length, BarFill, false);
            int valueW = (int)(ClientSize.Width * ValueShare);
            Rectangle[] bars = ApcLayout.Slots(new Rectangle(nameW, 0, ClientSize.Width - nameW - valueW, ClientSize.Height), 1, _bar.Length, BarFill, false);
            Rectangle[] values = ApcLayout.Slots(new Rectangle(ClientSize.Width - valueW, 0, valueW, ClientSize.Height), 1, _bar.Length, BarFill, false);
            for (int r = 0; r < bars.Length; r++)
            {
                int i = _bar.Length - 1 - r;
                _name[i].Bounds = names[r];
                _bar[i].Bounds = bars[r];
                _value[i].Bounds = values[r];
            }
        }
    }
}
