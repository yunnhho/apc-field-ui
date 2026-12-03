using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;

namespace ShipPalletCheck.Views
{
    /// <summary>
    /// 팔레트 적재 도식: 6칸 × 4단(24칸). 왼쪽 열에 단 표시(4단~1단), 위쪽 줄이 4단, 아래쪽 줄이 1단이고 번호는 적재 순서(1~24).
    /// 칸 크기는 영역의 일정 비율(ApcLayout.Slots)이라 화면과 같이 커진다.
    /// </summary>
    internal sealed class PalletBoard : Panel
    {
        private const double CellFill = 0.94;
        private readonly ApcSlotCell[] _cells = new ApcSlotCell[ShipRules.MaxBoxesPerPallet];

        private readonly Label[] _layerLabels = new Label[ShipRules.PalletLayers];

        public PalletBoard()
        {
            Dock = DockStyle.Fill;
            for (int row = 0; row < ShipRules.PalletLayers; row++)
            {
                _layerLabels[row] = new Label { Text = (ShipRules.PalletLayers - row) + "단", TextAlign = ContentAlignment.MiddleCenter,
                    Font = ApcTheme.GetFont(FontStyle.Bold), BackColor = Color.Transparent };
                Controls.Add(_layerLabels[row]);
            }
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new ApcSlotCell { Text = (i + 1).ToString() };
                Controls.Add(_cells[i]);
            }
        }

        /// <summary>적재한 박스의 품번(적재 순서). 다음 칸은 Warn, 나머지는 빈 칸.</summary>
        public void Show(PalletInfo pallet)
        {
            int filled = pallet == null ? 0 : pallet.BoxCount;
            for (int i = 0; i < _cells.Length; i++)
            {
                bool isFilled = i < filled, isNext = pallet != null && i == filled;
                _cells[i].Status = isFilled ? StatusKind.Run : isNext ? StatusKind.Warn : StatusKind.Stop;
                _cells[i].SubText = isFilled ? pallet.BoxPartNos[i] : isNext ? "다음 자리" : "";
            }
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            if (_cells == null || _layerLabels[ShipRules.PalletLayers - 1] == null) return;
            // 첫 열 = 단 표시, 나머지 6열 = 칸. Slots는 위 줄부터 → 위 줄 = 4단. 번호는 아래 줄(1단)부터 매긴다.
            int cols = ShipRules.PalletColumns + 1;
            Rectangle[] slots = ApcLayout.Slots(ClientRectangle, cols, ShipRules.PalletLayers, CellFill, false);
            for (int row = 0; row < ShipRules.PalletLayers; row++)
            {
                _layerLabels[row].Bounds = slots[row * cols];
                for (int col = 0; col < ShipRules.PalletColumns; col++)
                {
                    int slot = (ShipRules.PalletLayers - 1 - row) * ShipRules.PalletColumns + col;
                    _cells[slot].Bounds = slots[row * cols + col + 1];
                }
            }
        }
    }
}
