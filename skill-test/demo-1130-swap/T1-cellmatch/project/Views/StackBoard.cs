using System.Drawing;
using System.Windows.Forms;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>적층 지그 도식: 자리 1~12를 아래→위로 쌓는다. 자리마다 상태색 Label(글자로도 상태를 말한다).</summary>
    internal sealed class StackBoard : Panel
    {
        private readonly Label[] _slots = new Label[ModuleStack.SlotCount];

        public StackBoard()
        {
            BackColor = Color.Transparent;
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = ApcTheme.GetFont(),
                    ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text) };
                Controls.Add(_slots[i]);
            }
        }

        /// <summary>texts·kinds·bold는 자리 순서(1번부터).</summary>
        public void SetSlots(string[] texts, StatusKind[] kinds, bool[] bold)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Text = texts[i];
                _slots[i].BackColor = ApcTheme.Status(kinds[i]);
                _slots[i].Font = ApcTheme.GetFont(bold[i] ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        protected override void OnResize(System.EventArgs e)
        {
            base.OnResize(e);
            var rects = ApcLayout.Slots(ClientRectangle, 1, _slots.Length, 0.82, false);
            for (int i = 0; i < _slots.Length; i++)
                _slots[i].Bounds = rects[_slots.Length - 1 - i];   // 1번이 맨 아래
        }
    }
}
