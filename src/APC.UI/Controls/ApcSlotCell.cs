using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Drawing;
using APC.UI.Theming;

namespace APC.UI.Controls
{
    /// <summary>
    /// One cell of a slot diagram (pallet layer, kiln car, jig, rack): status-color fill, a big number or short label (Text) that grows with the cell,
    /// and one line below (SubText: product code, "다음 자리", "빈 자리"). Place cells with ApcLayout.Slots in OnResize.
    /// Empty = Stop, filled = Run, next = Warn, rejected = Alarm. Text color follows ApcTheme.TextOn.
    /// </summary>
    public class ApcSlotCell : Control
    {
        private StatusKind _status = StatusKind.Stop;
        private string _subText = "";

        public ApcSlotCell()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(S(160), S(120));
            ApcTheme.Changed += OnThemeChanged;
        }

        [DefaultValue(StatusKind.Stop)] public StatusKind Status { get { return _status; } set { _status = value; Invalidate(); } }

        /// <summary>Line below the number (product code, "다음 자리"). Empty = the number fills the cell.</summary>
        [DefaultValue("")] public string SubText { get { return _subText; } set { _subText = value ?? ""; Invalidate(); } }

        /// <summary>Big number or short label (slot order "1"~"6", bolt "B3").</summary>
        public override string Text { get { return base.Text; } set { base.Text = value; } }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        /// <summary>Number size in px: 45 % of the number area, narrowed to fit the width, never below the body font.</summary>
        internal static float NumberPx(int areaHeight, int width, int length, float bodyPx)
        {
            return Math.Max(bodyPx, Math.Min(areaHeight * 0.45f, width / Math.Max(2f, length * 0.75f)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (ApcTheme.Current == null) { g.Clear(SystemColors.Control); return; }
            var fill = ApcTheme.Status(_status);
            g.Clear(fill);
            using (var pen = new Pen(ControlPaint.Dark(fill, 0.1f))) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            var fore = ApcTheme.TextOn(_status);
            var body = ApcTheme.GetFont(FontStyle.Bold);
            float bodyPx = body.SizeInPoints * g.DpiY / 72f;
            int subH = _subText.Length > 0 ? ApcJudgePanel.SubTextHeight(Height) : 0;
            var main = new Rectangle(0, 0, Width, Height - subH);
            using (var big = new Font(ApcTheme.Current.FontFamily, NumberPx(main.Height, Width, Text.Length, bodyPx), FontStyle.Bold, GraphicsUnit.Pixel))
                TextRenderer.DrawText(g, Text, big, main, fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (subH == 0) return;
            using (var sub = new Font(ApcTheme.Current.FontFamily, ApcJudgePanel.SubTextPx(subH, bodyPx), FontStyle.Bold, GraphicsUnit.Pixel))
                TextClip.Draw(g, this, _subText, sub, new Rectangle(S(6), Height - subH, Width - S(12), subH - S(6)), fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        private void OnThemeChanged(object sender, EventArgs e) { Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ApcTheme.Changed -= OnThemeChanged;
            base.Dispose(disposing);
        }

        private static int S(int px) { return (int)Math.Round(px * ApcTheme.Scale); }
    }
}
