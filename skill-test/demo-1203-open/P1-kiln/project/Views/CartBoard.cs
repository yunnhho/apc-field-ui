using System.Drawing;
using System.Windows.Forms;
using APC.UI.Theming;

namespace KilnCarLoader.Views
{
    /// <summary>
    /// 대차 옆모습 적재 도식: 3열 x 2단 자리(순번 1~6) + 아래 대차 바닥 막대. Label만 배치한다(그리기 없음).
    /// 자리 색 = 빈 자리 Stop / 적재 Run / 다음 놓을 자리 Warn. 상태 글자(빈 자리·다음)도 함께 적는다.
    /// </summary>
    internal sealed class CartBoard : Panel
    {
        private const int Columns = 3, Rows = 2, BaseHeight = 20;
        private const double Fill = 0.94;

        private readonly Panel[] _slots = new Panel[Columns * Rows];
        private readonly Label[] _numbers = new Label[Columns * Rows];
        private readonly Label[] _codes = new Label[Columns * Rows];
        private readonly Label _base = new Label { AutoSize = false };

        public CartBoard()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _numbers[i] = new Label { AutoSize = false, Dock = DockStyle.Top, TextAlign = ContentAlignment.BottomCenter,
                    Font = ApcTheme.GetFont(FontStyle.Bold), Text = (i + 1).ToString() };
                _codes[i] = new Label { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopCenter,
                    Font = ApcTheme.GetFont() };
                _slots[i] = new Panel();
                _slots[i].Controls.Add(_codes[i]);
                _slots[i].Controls.Add(_numbers[i]);
                Controls.Add(_slots[i]);
            }
            _base.BackColor = ApcTheme.C(ApcTheme.Current.Colors.TextMuted);
            Controls.Add(_base);
        }

        /// <summary>codes[i] = 자리 i+1에 올린 제품 코드(빈 자리 null). 적재 순서대로 채워지므로 첫 빈 자리가 다음 자리.</summary>
        public void SetSlots(string[] codes)
        {
            bool nextMarked = false;
            for (int i = 0; i < _slots.Length; i++)
            {
                StatusKind kind;
                string text;
                if (codes[i] != null) { kind = StatusKind.Run; text = codes[i]; }
                else if (!nextMarked) { kind = StatusKind.Warn; text = "다음 자리"; nextMarked = true; }
                else { kind = StatusKind.Stop; text = "빈 자리"; }
                _slots[i].BackColor = ApcTheme.Status(kind);
                _numbers[i].ForeColor = _codes[i].ForeColor = ApcTheme.TextOn(kind);
                _codes[i].Text = text;
            }
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            int baseH = ApcTheme.Px(BaseHeight);
            var area = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height - baseH);
            // Slots는 위 단부터 한 줄씩: 위 단 = 4·5·6, 아래 단 = 1·2·3
            Rectangle[] b = ApcLayout.Slots(area, Columns, Rows, Fill, false);
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    int slotIndex = (Rows - 1 - row) * Columns + col;
                    _slots[slotIndex].Bounds = b[row * Columns + col];
                    _numbers[slotIndex].Height = _slots[slotIndex].Height * 55 / 100;
                }
            }
            _base.SetBounds(0, ClientSize.Height - baseH, ClientSize.Width, baseH);
        }
    }
}
