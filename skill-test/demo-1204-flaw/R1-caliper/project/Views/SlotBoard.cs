using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace CaliperMES.Views
{
    /// <summary>포장 박스 12칸 판: ApcSlotCell만 두고 ApcLayout.Slots로 자리를 정한다(그리기 없음). 채운 칸 Run, 다음 칸 Warn, 빈 칸 Stop.</summary>
    internal sealed class SlotBoard : Panel
    {
        private const int Columns = 4, Rows = 3;
        private const double FillShare = 0.9;
        private readonly ApcSlotCell[] _cells;

        public SlotBoard(int capacity)
        {
            _cells = new ApcSlotCell[capacity];
            for (int i = 0; i < capacity; i++)
            {
                _cells[i] = new ApcSlotCell { Text = (i + 1).ToString() };
                Controls.Add(_cells[i]);
            }
            BackColor = Color.Transparent;
            Dock = DockStyle.Fill;
        }

        /// <summary>채운 칸의 시리얼을 순서대로 준다. 다음 칸은 "다음 자리".</summary>
        public void SetSerials(string[] serials)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                bool filled = i < serials.Length;
                _cells[i].Status = filled ? StatusKind.Run : i == serials.Length ? StatusKind.Warn : StatusKind.Stop;
                _cells[i].SubText = filled ? serials[i] : i == serials.Length ? "다음 자리" : "빈 자리";
            }
        }

        protected override void OnResize(System.EventArgs eventargs)
        {
            base.OnResize(eventargs);
            PlaceCells();
        }

        private void PlaceCells()
        {
            if (_cells == null || ClientRectangle.Width <= 0) return;
            var slots = ApcLayout.Slots(ClientRectangle, Columns, Rows, FillShare, false);
            for (int i = 0; i < _cells.Length && i < slots.Length; i++) _cells[i].SetBounds(slots[i].X, slots[i].Y, slots[i].Width, slots[i].Height);
        }
    }
}
