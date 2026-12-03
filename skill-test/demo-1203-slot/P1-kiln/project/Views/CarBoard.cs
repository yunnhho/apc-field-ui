using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace KilnCarLoader.Views
{
    /// <summary>대차 옆면 적재 도식: 3열 x 2단 = 6자리. 위 단 4·5·6, 아래 단 1·2·3. 자리 위치는 ApcLayout.Slots로만 정한다.</summary>
    internal sealed class CarBoard : Panel
    {
        public const int Cols = 3, Rows = 2, SlotCount = Cols * Rows;
        private const double CellFill = 0.94;
        private readonly ApcSlotCell[] _cells = new ApcSlotCell[SlotCount];   // 인덱스 = 적재 순번 - 1

        public CarBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < SlotCount; i++)
            {
                _cells[i] = new ApcSlotCell { Text = (i + 1).ToString() };
                Controls.Add(_cells[i]);
            }
        }

        /// <summary>자리 순번(1~6)의 표시를 바꾼다.</summary>
        public void SetSlot(int order, StatusKind status, string subText)
        {
            var cell = _cells[order - 1];
            cell.Status = status;
            cell.SubText = subText;
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            if (_cells[0] == null) return;
            Rectangle[] slots = ApcLayout.Slots(ClientRectangle, Cols, Rows, CellFill, false);
            for (int i = 0; i < slots.Length; i++)
            {
                int order = (Rows - 1 - i / Cols) * Cols + i % Cols + 1;   // 첫 줄 = 위 단(4·5·6)
                Rectangle r = slots[i];
                _cells[order - 1].SetBounds(r.X, r.Y, r.Width, r.Height);
            }
        }
    }
}
