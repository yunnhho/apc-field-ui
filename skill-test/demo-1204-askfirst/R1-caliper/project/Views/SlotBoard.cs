using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>포장 박스 12칸(6×2). 채운 칸 = Run, 다음 칸 = Warn, 빈 칸 = Stop. 칸 위치는 ApcLayout.Slots가 정한다.</summary>
    internal sealed class SlotBoard : Panel
    {
        private const int Cols = 4, Rows = 3;
        private const double CellFill = 0.96;
        private readonly ApcSlotCell[] _cells = new ApcSlotCell[Spec.BoxSize];

        public SlotBoard()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new ApcSlotCell { Text = (i + 1).ToString() };
                Controls.Add(_cells[i]);
            }
        }

        public void Show(BoxState box)
        {
            bool nextMarked = false;
            for (int i = 0; i < _cells.Length; i++)
            {
                bool filled = box.Serials[i].Length > 0;
                bool next = !filled && !nextMarked;
                nextMarked |= next;
                _cells[i].Status = filled ? StatusKind.Run : next ? StatusKind.Warn : StatusKind.Stop;
                _cells[i].SubText = filled ? box.Serials[i].Substring(box.Serials[i].Length - 11) : next ? "다음 자리" : "빈 자리";
            }
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            Rectangle[] slots = ApcLayout.Slots(ClientRectangle, Cols, Rows, CellFill, false);
            for (int i = 0; i < _cells.Length; i++) _cells[i].SetBounds(slots[i].X, slots[i].Y, slots[i].Width, slots[i].Height);
        }
    }
}
