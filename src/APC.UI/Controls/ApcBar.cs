using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Drawing;
using APC.UI.Theming;

namespace APC.UI.Controls
{
    /// <summary>
    /// One value bar on a fixed scale (Minimum ~ Maximum): weighing progress, cycle time per process, fill level.
    /// Optional tolerance band (BandLow ~ BandHigh, light green with dark edges that stay visible over the fill) and one reference line (takt, target).
    /// The fill is the status color and half the bar thickness, so the band stays readable around it. Text (the value) sits past the far end (right / top).
    /// Several bars on one scale: give each the same Minimum/Maximum and TextWidth and place them with ApcLayout.Slots. Click works as on any control.
    /// A band narrower than MinBandShare of the scale is widened to it (the rest shrinks), so a 0 ~ target scale still shows a readable band.
    /// NaN = not shown. Value NaN = an empty slot: no fill, and no band or reference line either, so it does not read as a value.
    /// </summary>
    public class ApcBar : Control
    {
        private const double FillFrom = 0.25, FillTo = 0.75;   // 채움은 굵기의 가운데 절반 — 허용 띠가 위아래로 보인다
        private double _min, _max = 100, _value = double.NaN, _bandLow = double.NaN, _bandHigh = double.NaN, _reference = double.NaN;
        private StatusKind _status = StatusKind.Run;
        private bool _vertical;

        public ApcBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(S(300), S(40));
            ApcTheme.Changed += OnThemeChanged;
        }

        [DefaultValue(0d)] public double Minimum { get { return _min; } set { _min = value; Invalidate(); } }
        [DefaultValue(100d)] public double Maximum { get { return _max; } set { _max = value; Invalidate(); } }

        /// <summary>Current value. NaN = no fill. Values outside the scale stop at its ends.</summary>
        [DefaultValue(double.NaN)] public double Value { get { return _value; } set { _value = value; Invalidate(); } }

        /// <summary>Tolerance band low/high. NaN on either = no band.</summary>
        [DefaultValue(double.NaN)] public double BandLow { get { return _bandLow; } set { _bandLow = value; Invalidate(); } }
        [DefaultValue(double.NaN)] public double BandHigh { get { return _bandHigh; } set { _bandHigh = value; Invalidate(); } }

        /// <summary>Reference line (takt, target) across the bar in the text color. NaN = none.</summary>
        [DefaultValue(double.NaN)] public double Reference { get { return _reference; } set { _reference = value; Invalidate(); } }

        /// <summary>Fill color = the value's verdict (Run in band, Alarm over, Stop while filling).</summary>
        [DefaultValue(StatusKind.Run)] public StatusKind Status { get { return _status; } set { _status = value; Invalidate(); } }

        /// <summary>true = grows upward (bars side by side), false = grows to the right.</summary>
        [DefaultValue(false)] public bool Vertical { get { return _vertical; } set { _vertical = value; Invalidate(); } }

        /// <summary>Value text past the far end of the bar (right, or top when Vertical), e.g. "63.6". Empty = none.</summary>
        public override string Text { get { return base.Text; } set { base.Text = value; } }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        private int _textWidth;

        /// <summary>
        /// Room kept for Text past the bar end, in px (0 = just wide enough for the current Text). Bars stacked on one scale with texts of
        /// different lengths ("+8.0", "-2.0", "기준") end at different points; give them all the same TextWidth so their ends line up. Ignored when Vertical.
        /// </summary>
        [DefaultValue(0)] public int TextWidth { get { return _textWidth; } set { _textWidth = Math.Max(0, value); Invalidate(); } }

        /// <summary>Smallest share of the bar the tolerance band takes. A narrower band (±0.5 % on a 0 ~ target scale) is widened to this, and the parts below/above it shrink in proportion.</summary>
        public const double MinBandShare = 0.1;

        /// <summary>
        /// Position of v on the bar, 0 ~ 1 (clamped). NaN when the scale or v is invalid.
        /// Linear, except when the band is narrower than MinBandShare: then the band gets MinBandShare and the rest is scaled down, so order is kept
        /// (below the band stays below, a value inside stays inside) and the scale ends stay at the bar ends.
        /// </summary>
        internal double Fraction(double v)
        {
            double f = Linear(v), lo = Linear(_bandLow), hi = Linear(_bandHigh);
            if (double.IsNaN(f) || double.IsNaN(lo) || double.IsNaN(hi) || !(hi > lo) || hi - lo >= MinBandShare) return f;
            double k = (1 - MinBandShare) / (1 - (hi - lo));   // 띠 밖 구간을 줄이는 비율
            if (f <= lo) return f * k;
            if (f >= hi) return lo * k + MinBandShare + (f - hi) * k;
            return lo * k + (f - lo) / (hi - lo) * MinBandShare;
        }

        private double Linear(double v)
        {
            if (double.IsNaN(v) || !(_max > _min)) return double.NaN;
            return Math.Max(0, Math.Min(1, (v - _min) / (_max - _min)));
        }

        /// <summary>The bar area: the client area minus the room the value text needs at the far end.</summary>
        internal Rectangle Track()
        {
            var r = ClientRectangle;
            if (!_vertical && _textWidth > 0) return Rectangle.FromLTRB(r.Left, r.Top, r.Right - _textWidth - S(8), r.Bottom);
            if (string.IsNullOrEmpty(Text)) return r;
            var need = TextRenderer.MeasureText(Text, ApcTheme.GetFont(FontStyle.Bold));
            return _vertical
                ? Rectangle.FromLTRB(r.Left, r.Top + need.Height + S(4), r.Right, r.Bottom)
                : Rectangle.FromLTRB(r.Left, r.Top, r.Right - need.Width - S(8), r.Bottom);
        }

        /// <summary>Rectangle of the scale span from..to (fractions) across thickness c1..c2 (fractions).</summary>
        internal Rectangle Part(Rectangle track, double from, double to, double c1, double c2)
        {
            if (_vertical)
                return Rectangle.FromLTRB(track.Left + R(c1 * track.Width), track.Bottom - R(to * track.Height),
                                          track.Left + R(c2 * track.Width), track.Bottom - R(from * track.Height));
            return Rectangle.FromLTRB(track.Left + R(from * track.Width), track.Top + R(c1 * track.Height),
                                      track.Left + R(to * track.Width), track.Top + R(c2 * track.Height));
        }

        /// <summary>Band and reference line are drawn only with a value: an empty slot shows the bare track.</summary>
        internal bool ShowsGuides { get { return !double.IsNaN(_value); } }

        /// <summary>Fill rectangle, or Rectangle.Empty when Value is NaN.</summary>
        internal Rectangle FillBounds()
        {
            double f = Fraction(_value);
            return double.IsNaN(f) ? Rectangle.Empty : Part(Track(), 0, f, FillFrom, FillTo);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (ApcTheme.Current == null) { g.Clear(SystemColors.Control); return; }
            var colors = ApcTheme.Current.Colors;
            var track = Track();
            if (track.Width <= 0 || track.Height <= 0) return;
            using (var b = new SolidBrush(ApcTheme.C(colors.GridLine))) g.FillRectangle(b, track);

            double lo = Fraction(_bandLow), hi = Fraction(_bandHigh);
            bool band = ShowsGuides && !double.IsNaN(lo) && !double.IsNaN(hi);
            var run = ApcTheme.Status(StatusKind.Run);
            if (band)
                using (var b = new SolidBrush(ControlPaint.Light(run, 0.8f))) g.FillRectangle(b, Part(track, lo, hi, 0, 1));

            var fill = FillBounds();
            if (!fill.IsEmpty)
                using (var b = new SolidBrush(ApcTheme.Status(_status))) g.FillRectangle(b, fill);

            if (band)   // 띠 경계는 채움 위에 — 채움과 같은 초록이어도 경계가 묻히지 않는다
                using (var b = new SolidBrush(ControlPaint.Dark(run, 0.2f)))
                    foreach (double f in new[] { lo, hi }) g.FillRectangle(b, Line(track, f, S(2)));

            double rf = Fraction(_reference);
            if (ShowsGuides && !double.IsNaN(rf))
                using (var b = new SolidBrush(ApcTheme.C(colors.Text))) g.FillRectangle(b, Line(track, rf, S(3)));

            using (var pen = new Pen(ApcTheme.C(colors.Border))) g.DrawRectangle(pen, track.X, track.Y, track.Width - 1, track.Height - 1);
            DrawValueText(g, track);
        }

        private Rectangle Line(Rectangle track, double f, int thickness)
        {
            var at = Part(track, f, f, 0, 1);
            return _vertical
                ? new Rectangle(at.X, Math.Min(track.Bottom - thickness, Math.Max(track.Top, at.Y - thickness / 2)), at.Width, thickness)
                : new Rectangle(Math.Min(track.Right - thickness, Math.Max(track.Left, at.X - thickness / 2)), at.Y, thickness, at.Height);
        }

        private void DrawValueText(Graphics g, Rectangle track)
        {
            if (string.IsNullOrEmpty(Text)) return;
            var font = ApcTheme.GetFont(FontStyle.Bold);
            var need = TextRenderer.MeasureText(Text, font);
            // 막대 끝 바깥의 비워 둔 자리 — 띠 경계·기준선과 겹치지 않는다
            var rect = _vertical
                ? new Rectangle(0, 0, Width, track.Top - S(2))
                : new Rectangle(track.Right + S(6), 0, need.Width + S(2), Height);
            TextClip.Draw(g, this, Text, font, rect, ApcTheme.C(ApcTheme.Current.Colors.Text),
                (_vertical ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private void OnThemeChanged(object sender, EventArgs e) { Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ApcTheme.Changed -= OnThemeChanged;
            base.Dispose(disposing);
        }

        private static int R(double v) { return (int)Math.Round(v); }
        private static int S(int px) { return (int)Math.Round(px * ApcTheme.Scale); }
    }
}
