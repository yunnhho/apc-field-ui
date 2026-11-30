using System.Drawing;
using System.Windows.Forms;
using APC.UI.Theming;

namespace PalletPacker.Views
{
    /// <summary>팔레트를 위에서 본 한 층 도식: Label 8개(4열 x 2행)를 ApcLayout.Slots로 배치한다.</summary>
    internal sealed class PalletBoard : Panel
    {
        private const int Columns = 4, Rows = 2, CellFillShare = 90;
        private readonly Label[] _cells = new Label[Columns * Rows];

        public PalletBoard()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new Label
                {
                    Text = (i + 1).ToString(),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = ApcTheme.GetFont(FontStyle.Bold),
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text)
                };
                Controls.Add(_cells[i]);
            }
            SetFilled(0);
        }

        /// <summary>filled칸까지 적재(Run), 다음 칸 Warn, 나머지 빈칸 Stop. filled가 가득이면 다음 칸 없음.</summary>
        public void SetFilled(int filled)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                StatusKind kind = i < filled ? StatusKind.Run : (i == filled ? StatusKind.Warn : StatusKind.Stop);
                _cells[i].BackColor = ApcTheme.Status(kind);
            }
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            var slots = ApcLayout.Slots(ClientRectangle, Columns, Rows, CellFillShare / 100.0, false);
            for (int i = 0; i < _cells.Length && i < slots.Length; i++)
                _cells[i].SetBounds(slots[i].X, slots[i].Y, slots[i].Width, slots[i].Height);
        }
    }
}
