using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>박스 12칸: 칸마다 ApcSlotCell(번호 + 시리얼 끝 4자리). 위치만 계산하고 그리지 않는다(칸 위치는 ApcLayout.Slots).</summary>
    internal sealed class SlotBoard : Panel
    {
        private const int Columns = 6, Rows = 2;
        private const double FillShare = 0.88;
        private readonly ApcSlotCell[] _cells = new ApcSlotCell[Columns * Rows];

        public SlotBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new ApcSlotCell { Text = (i + 1).ToString() };
                Controls.Add(_cells[i]);
            }
        }

        /// <summary>담긴 시리얼(앞 칸부터)을 칸에 보인다: 채운 칸 Run, 다음 칸 Warn, 나머지 Stop.</summary>
        public void ShowSerials(string[] serials)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                bool filled = i < serials.Length;
                _cells[i].Status = filled ? StatusKind.Run : i == serials.Length ? StatusKind.Warn : StatusKind.Stop;
                _cells[i].SubText = filled ? serials[i].Substring(serials[i].Length - 4) : i == serials.Length ? "다음 칸" : "빈 칸";
            }
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            var rects = ApcLayout.Slots(ClientRectangle, Columns, Rows, FillShare, false);
            for (int i = 0; i < _cells.Length && i < rects.Length; i++)
                _cells[i].SetBounds(rects[i].X, rects[i].Y, rects[i].Width, rects[i].Height);
        }
    }
}
