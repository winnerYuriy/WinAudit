using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WinAudit
{
    /// <summary>Compact filled button with rounded corners for the main action.</summary>
    internal sealed class AccentButton : Button
    {
        private static readonly Color Fill = Color.FromArgb(46, 125, 50);
        private static readonly Color FillHover = Color.FromArgb(56, 142, 60);
        private static readonly Color FillPressed = Color.FromArgb(27, 94, 32);
        private static readonly Color FillDisabled = Color.FromArgb(158, 158, 158);
        private bool _hover, _pressed;

        public AccentButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Name = Theme.KeepColors;
            AutoSize = true;
            Cursor = Cursors.Hand;
            Padding = new Padding(14, 5, 14, 5);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var t = TextRenderer.MeasureText(Text, Font);
            return new Size(t.Width + Padding.Horizontal, t.Height + Padding.Vertical);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : SystemColors.Control);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var fill = !Enabled ? FillDisabled : _pressed ? FillPressed : _hover ? FillHover : Fill;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Rounded(r, Math.Min(8, Height / 2)))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Color.FromArgb(160, Color.White)) { DashStyle = DashStyle.Dot })
                    g.DrawPath(pen, Rounded(Rectangle.Inflate(r, -3, -3), Math.Min(6, Height / 2)));
        }

        internal static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>Thin progress bar: the fill moves smoothly and its colour runs
    /// red → orange → yellow → lime → green → dark green across the width.</summary>
    internal sealed class GradientProgressBar : Control
    {
        private static readonly Color[] Stops =
        {
            Color.FromArgb(211, 47, 47),    // red
            Color.FromArgb(245, 124, 0),    // orange
            Color.FromArgb(251, 192, 45),   // yellow
            Color.FromArgb(156, 204, 101),  // lime (салатовий)
            Color.FromArgb(67, 160, 71),    // green
            Color.FromArgb(27, 94, 32),     // dark green
        };

        private readonly Timer _timer = new Timer { Interval = 15 };
        private int _maximum = 100, _value;
        private float _shown;   // animated value

        public GradientProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            _timer.Tick += (s, e) =>
            {
                var diff = _value - _shown;
                if (Math.Abs(diff) < 0.01f) { _shown = _value; _timer.Stop(); }
                else _shown += diff * 0.15f + Math.Sign(diff) * 0.005f * _maximum;
                if ((diff > 0 && _shown > _value) || (diff < 0 && _shown < _value)) _shown = _value;
                Invalidate();
            };
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = Math.Max(1, value); if (_value > _maximum) _value = _maximum; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                var v = Math.Max(0, Math.Min(_maximum, value));
                if (v < _value) _shown = v;   // reset (new scan) jumps back at once
                _value = v;
                _timer.Start();
            }
        }

        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); FitHeight(); }
        protected override void OnParentFontChanged(EventArgs e) { base.OnParentFontChanged(e); FitHeight(); }
        private void FitHeight() { Height = Math.Max(6, Font.Height / 2); }

        public override Size GetPreferredSize(Size proposedSize)
        {
            return new Size(Math.Max(100, proposedSize.Width), Math.Max(6, Font.Height / 2));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var back = Parent != null ? Parent.BackColor : SystemColors.Control;
            g.Clear(back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new Rectangle(0, 0, Width - 1, Height - 1);
            if (track.Width < 2 || track.Height < 2) return;
            int radius = track.Height / 2;
            bool darkBack = back.GetBrightness() < 0.5f;
            using (var path = AccentButton.Rounded(track, radius))
            using (var b = new SolidBrush(darkBack ? Color.FromArgb(62, 62, 62) : Color.FromArgb(224, 224, 224)))
                g.FillPath(b, path);

            int w = (int)Math.Round(track.Width * (_shown / _maximum));
            if (w < 1) return;
            var fillRect = new Rectangle(track.X, track.Y, Math.Max(w, track.Height), track.Height);
            using (var brush = new LinearGradientBrush(new Rectangle(track.X - 1, track.Y, track.Width + 2, track.Height), Color.Red, Color.Green, LinearGradientMode.Horizontal))
            using (var path = AccentButton.Rounded(fillRect, radius))
            {
                var blend = new ColorBlend(Stops.Length) { Colors = Stops, Positions = new float[Stops.Length] };
                for (int i = 0; i < Stops.Length; i++) blend.Positions[i] = (float)i / (Stops.Length - 1);
                brush.InterpolationColors = blend;
                g.FillPath(brush, path);
            }
        }
    }
}
