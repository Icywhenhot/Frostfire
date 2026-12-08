using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Frostfire
{
    static class Theme
    {
        public static readonly Color Bg = Hex(0x1B2027);
        public static readonly Color Side = Hex(0x222932);
        public static readonly Color Raised = Hex(0x2C3540);
        public static readonly Color Line = Hex(0x3A4552);
        public static readonly Color Text = Hex(0xE8ECF1);
        public static readonly Color Muted = Hex(0x8D99A8);
        public static readonly Color Ice = Hex(0x8FD3FF);
        public static Color Accent = Hex(0xFF3344);
        public static float K = 1f;

        public static readonly Font Title = new Font("Bahnschrift SemiBold", 18f);
        public static readonly Font Head = new Font("Bahnschrift SemiBold", 11.5f);
        public static readonly Font Body = new Font("Segoe UI Variable Text", 9.75f);
        public static readonly Font Small = new Font("Segoe UI Variable Text", 8.75f);
        public static readonly Font Num = new Font("Bahnschrift", 10f);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public static Color Hex(int v)
        {
            return Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255);
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static float Lum(Color c)
        {
            return (0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B) / 255f;
        }

        public static Color Lift(Color c)
        {
            float l = Lum(c);
            return l < 0.42f ? Mix(c, Color.White, 0.5f - l) : c;
        }

        public static int P(float v)
        {
            return (int)Math.Round(v * K);
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var path = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Prep(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static void DarkFrame(IntPtr hwnd, Color caption)
        {
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20, ref on, 4);
            int c = caption.R | (caption.G << 8) | (caption.B << 16);
            DwmSetWindowAttribute(hwnd, 35, ref c, 4);
            int round = 2;
            DwmSetWindowAttribute(hwnd, 33, ref round, 4);
        }
    }

    class Painted : Control
    {
        protected bool hover;

        public Painted()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
        }

        protected Color Under
        {
            get { return Parent != null ? Parent.BackColor : Theme.Bg; }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected Graphics Begin(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Under);
            Theme.Prep(g);
            return g;
        }

        protected void FocusRing(Graphics g, RectangleF r, float rad)
        {
            if (!Focused || !ShowFocusCues) return;
            r.Inflate(-1, -1);
            using (var path = Theme.Round(r, rad))
            using (var pen = new Pen(Color.FromArgb(160, Theme.Text), Math.Max(1f, Theme.K)))
                g.DrawPath(pen, path);
        }
    }

    class Toggle : Painted
    {
        bool on;
        float pos;
        Timer anim = new Timer { Interval = 15 };

        public event EventHandler Changed;

        public Toggle()
        {
            Size = new Size(Theme.P(42), Theme.P(24));
            TabStop = true;
            anim.Tick += delegate
            {
                float target = on ? 1f : 0f;
                pos += (target - pos) * 0.35f;
                if (Math.Abs(target - pos) < 0.02f)
                {
                    pos = target;
                    anim.Stop();
                }
                Invalidate();
            };
        }

        public bool On
        {
            get { return on; }
            set
            {
                on = value;
                pos = on ? 1f : 0f;
                Invalidate();
            }
        }

        void Flip()
        {
            on = !on;
            anim.Start();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            Flip();
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Flip();
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Color offTrack = hover ? Theme.Mix(Theme.Line, Theme.Text, 0.12f) : Theme.Line;
            Color track = Theme.Mix(offTrack, Theme.Lift(Theme.Accent), pos);
            if (!Enabled) track = Theme.Mix(Under, Theme.Line, 0.5f);
            using (var path = Theme.Round(r, r.Height / 2))
            using (var b = new SolidBrush(track))
                g.FillPath(b, path);

            float pad = Theme.K * 3;
            float d = r.Height - pad * 2;
            float x = r.X + pad + (r.Width - pad * 2 - d) * pos;
            Color knob = Enabled ? Theme.Mix(Theme.Muted, Color.White, pos) : Theme.Line;
            using (var b = new SolidBrush(knob))
                g.FillEllipse(b, x, r.Y + pad, d, d);
            FocusRing(g, RectangleF.Inflate(r, 0, 0), r.Height / 2);
        }
    }

    class Segments : Painted
    {
        string[] items;
        int sel;
        int hot = -1;

        public Color Fill = Color.Empty;
        public event EventHandler Changed;

        public Segments(params string[] labels)
        {
            items = labels;
            TabStop = true;
            Font = Theme.Body;
        }

        public int Selected
        {
            get { return sel; }
            set { sel = value; Invalidate(); }
        }

        void Pick(int i)
        {
            i = Math.Max(0, Math.Min(items.Length - 1, i));
            if (i == sel) return;
            sel = i;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        int At(int x)
        {
            return Math.Max(0, Math.Min(items.Length - 1, x * items.Length / Math.Max(1, Width)));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = At(e.X);
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = -1;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left) Pick(At(e.X));
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Pick(sel - 1);
            if (e.KeyCode == Keys.Right) Pick(sel + 1);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Theme.Round(r, r.Height / 2))
            using (var b = new SolidBrush(Theme.Raised))
                g.FillPath(b, path);

            float w = r.Width / items.Length;
            float pad = Theme.K * 3;
            Color fill = Fill.IsEmpty ? Theme.Lift(Theme.Accent) : Fill;
            if (!Enabled) fill = Theme.Line;

            for (int i = 0; i < items.Length; i++)
            {
                var cell = new RectangleF(r.X + w * i, r.Y, w, r.Height);
                Color fg = Theme.Muted;
                if (i == sel)
                {
                    var pill = RectangleF.Inflate(cell, -pad, -pad);
                    using (var path = Theme.Round(pill, pill.Height / 2))
                    using (var b = new SolidBrush(fill))
                        g.FillPath(b, path);
                    fg = Theme.Lum(fill) > 0.6f ? Theme.Bg : Color.White;
                }
                else if (i == hot && Enabled)
                {
                    fg = Theme.Text;
                }
                TextRenderer.DrawText(g, items[i], Font, Rectangle.Round(cell), fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            FocusRing(g, r, r.Height / 2);
        }
    }

    class Slider : Painted
    {
        int min = 1, max = 60, val = 10;
        bool dragging;

        public event EventHandler Changed;

        public Slider()
        {
            TabStop = true;
            Height = Theme.P(24);
        }

        public Slider(int lo, int hi) : this()
        {
            min = lo;
            max = hi;
            val = lo;
        }

        public int Value
        {
            get { return val; }
            set { val = Math.Max(min, Math.Min(max, value)); Invalidate(); }
        }

        float Knob { get { return Theme.K * 8; } }

        void SetFrom(int x)
        {
            float span = Width - Knob * 2;
            int v = min + (int)Math.Round((x - Knob) / span * (max - min));
            v = Math.Max(min, Math.Min(max, v));
            if (v == val) return;
            val = v;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            dragging = true;
            SetFrom(e.X);
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) SetFrom(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            base.OnMouseUp(e);
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : 0;
            if (step != 0 && val + step >= min && val + step <= max)
            {
                val += step;
                Invalidate();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float k = Knob;
            float cy = Height / 2f;
            float th = Theme.K * 4;
            float x = k + (Width - k * 2) * (val - min) / (float)(max - min);
            Color fill = Enabled ? Theme.Lift(Theme.Accent) : Theme.Line;

            using (var path = Theme.Round(new RectangleF(k, cy - th / 2, Width - k * 2, th), th / 2))
            using (var b = new SolidBrush(Theme.Raised))
                g.FillPath(b, path);
            using (var path = Theme.Round(new RectangleF(k, cy - th / 2, Math.Max(th, x - k), th), th / 2))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, path);

            float d = k * 2;
            using (var b = new SolidBrush(Enabled ? (hover || dragging ? Color.White : Theme.Text) : Theme.Line))
                g.FillEllipse(b, x - k, cy - k, d, d);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Color.FromArgb(120, Theme.Text), Theme.K))
                    g.DrawEllipse(pen, x - k - 3 * Theme.K, cy - k - 3 * Theme.K, d + 6 * Theme.K, d + 6 * Theme.K);
        }
    }

    class Band : Painted
    {
        const int Range = 20;
        int val;
        bool dragging;
        string freq;

        public event EventHandler Changed;

        public Band(string hz)
        {
            freq = hz;
            TabStop = true;
            Font = Theme.Num;
        }

        public int Value
        {
            get { return val; }
            set { val = Math.Max(-Range, Math.Min(Range, value)); Invalidate(); }
        }

        float TrackTop { get { return Theme.K * 30; } }
        float TrackEnd { get { return Height - Theme.K * 30; } }

        void Nudge(int v)
        {
            v = Math.Max(-Range, Math.Min(Range, v));
            if (v == val) return;
            val = v;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        void SetFrom(int y)
        {
            float t = (y - TrackTop) / (TrackEnd - TrackTop);
            Nudge((int)Math.Round(Range - t * Range * 2));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            dragging = true;
            SetFrom(e.Y);
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) SetFrom(e.Y);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            Nudge(0);
            base.OnDoubleClick(e);
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) Nudge(val + 1);
            if (e.KeyCode == Keys.Down) Nudge(val - 1);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float cx = Width / 2f;
            float top = TrackTop, bot = TrackEnd;
            float mid = (top + bot) / 2f;
            float y = mid - (bot - top) / 2f * val / Range;
            float tw = Theme.K * 4;
            Color fill = Enabled ? Theme.Lift(Theme.Accent) : Theme.Line;

            using (var path = Theme.Round(new RectangleF(cx - tw / 2, top, tw, bot - top), tw / 2))
            using (var b = new SolidBrush(Theme.Raised))
                g.FillPath(b, path);
            using (var pen = new Pen(Theme.Line, Theme.K))
                g.DrawLine(pen, cx - Theme.K * 7, mid, cx + Theme.K * 7, mid);
            if (val != 0)
                using (var path = Theme.Round(new RectangleF(cx - tw / 2, Math.Min(y, mid), tw, Math.Abs(y - mid)), tw / 2))
                using (var b = new SolidBrush(fill))
                    g.FillPath(b, path);

            float k = Theme.K * 8;
            using (var b = new SolidBrush(Enabled ? (hover || dragging ? Color.White : Theme.Text) : Theme.Line))
                g.FillEllipse(b, cx - k, y - k, k * 2, k * 2);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Color.FromArgb(120, Theme.Text), Theme.K))
                    g.DrawEllipse(pen, cx - k - 3 * Theme.K, y - k - 3 * Theme.K, k * 2 + 6 * Theme.K, k * 2 + 6 * Theme.K);

            string db = val > 0 ? "+" + val : val.ToString();
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, db, Theme.Num, new Rectangle(0, 0, Width, (int)(Theme.K * 22)), val == 0 ? Theme.Muted : Theme.Text, flags);
            TextRenderer.DrawText(g, freq, Theme.Small, new Rectangle(0, Height - (int)(Theme.K * 22), Width, (int)(Theme.K * 22)), Theme.Muted, flags);
        }
    }

    class Swatches : Painted
    {
        public List<int> Colors = new List<int>();
        public int Shown = 1;
        public bool CanAdd;
        public int Mark = -1;
        int hot = -1;

        public event Action<int, Point> Picked;

        float D { get { return Theme.K * 30; } }
        float Gap { get { return Theme.K * 10; } }

        public Swatches()
        {
            Height = Theme.P(34);
        }

        int Count { get { return Shown + (CanAdd ? 1 : 0); } }

        int At(Point p)
        {
            int i = (int)(p.X / (D + Gap));
            if (i < 0 || i >= Count) return -1;
            return p.X - i * (D + Gap) <= D ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = At(e.Location);
            if (h != hot) { hot = h; Invalidate(); }
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = -1;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            int i = At(e.Location);
            if (i >= 0 && Picked != null)
            {
                var anchor = PointToScreen(new Point((int)(i * (D + Gap)), Height + Theme.P(6)));
                Picked(i, anchor);
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float y = (Height - D) / 2f;
            for (int i = 0; i < Count; i++)
            {
                float x = i * (D + Gap);
                var r = new RectangleF(x + 1, y + 1, D - 2, D - 2);
                if (i < Shown)
                {
                    using (var b = new SolidBrush(Theme.Hex(Colors[i])))
                        g.FillEllipse(b, r);
                    if (i == hot || i == Mark)
                        using (var pen = new Pen(i == Mark ? Color.White : Theme.Text, Theme.K * 2))
                            g.DrawEllipse(pen, RectangleF.Inflate(r, Theme.K * 2.5f, Theme.K * 2.5f));
                }
                else
                {
                    using (var pen = new Pen(i == hot ? Theme.Text : Theme.Muted, Theme.K * 1.5f) { DashStyle = DashStyle.Dash })
                        g.DrawEllipse(pen, RectangleF.Inflate(r, -Theme.K, -Theme.K));
                    float c = D / 2, arm = D * 0.18f;
                    using (var pen = new Pen(i == hot ? Theme.Text : Theme.Muted, Theme.K * 1.6f))
                    {
                        g.DrawLine(pen, x + c - arm, y + c, x + c + arm, y + c);
                        g.DrawLine(pen, x + c, y + c - arm, x + c, y + c + arm);
                    }
                }
            }
        }
    }

    class Earcup : Painted
    {
        public LedMode Mode;
        public List<int> Colors = new List<int> { 0xFF0000 };
        public int Interval = 500;
        public bool Lit = true;
        public bool Live = true;

        Stopwatch clock = Stopwatch.StartNew();
        Timer tick = new Timer { Interval = 33 };

        public Earcup()
        {
            Cursor = Cursors.Default;
            tick.Tick += delegate
            {
                var f = FindForm();
                if (f != null && f.Visible && Lit && Mode != LedMode.Static) Invalidate();
            };
            tick.Start();
        }

        Color At(int i)
        {
            int n = Colors.Count;
            return Theme.Hex(Colors[((i % n) + n) % n]);
        }

        Color Current()
        {
            double t = clock.Elapsed.TotalMilliseconds;
            if (Mode == LedMode.Audio)
            {
                double beat = Math.Abs(Math.Sin(t / 170.0) * Math.Sin(t / 610.0));
                Color c = Theme.Mix(At((int)(t / 900)), At((int)(t / 900) + 1), (float)(t % 900 / 900));
                return Theme.Mix(Theme.Mix(c, Theme.Bg, 0.75f), c, (float)(0.3 + beat * 0.7));
            }
            return Theme.Hex(Glow.At(Mode, Colors, Interval, t));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float size = Math.Min(Width, Height);
            float cx = Width / 2f, cy = Height / 2f;
            Color led = Lit && Live ? Current() : Theme.Line;

            float ringR = size * 0.36f;
            float ringW = size * 0.055f;

            if (Lit && Live)
            {
                for (int i = 6; i >= 1; i--)
                {
                    float w = ringW + size * 0.028f * i;
                    using (var pen = new Pen(Color.FromArgb(9 + (6 - i) * 5, led), w))
                        g.DrawEllipse(pen, cx - ringR, cy - ringR, ringR * 2, ringR * 2);
                }
            }

            float shellR = size * 0.42f;
            using (var b = new SolidBrush(Theme.Mix(Theme.Bg, Color.Black, 0.25f)))
                g.FillEllipse(b, cx - shellR, cy - shellR, shellR * 2, shellR * 2);
            using (var pen = new Pen(Theme.Raised, size * 0.012f))
                g.DrawEllipse(pen, cx - shellR, cy - shellR, shellR * 2, shellR * 2);

            using (var pen = new Pen(led, ringW))
                g.DrawEllipse(pen, cx - ringR, cy - ringR, ringR * 2, ringR * 2);

            float capR = size * 0.27f;
            var cap = new RectangleF(cx - capR, cy - capR, capR * 2, capR * 2);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cap);
                using (var b = new PathGradientBrush(path))
                {
                    b.CenterPoint = new PointF(cx - capR * 0.3f, cy - capR * 0.35f);
                    b.CenterColor = Theme.Raised;
                    b.SurroundColors = new[] { Theme.Mix(Theme.Bg, Color.Black, 0.1f) };
                    g.FillPath(b, path);
                }
            }

            float mark = capR * 0.32f;
            using (var pen = new Pen(Color.FromArgb(70, Theme.Text), size * 0.012f))
            {
                g.DrawArc(pen, cx - mark, cy - mark, mark * 2, mark * 2, 200, 140);
                g.DrawArc(pen, cx - mark * 0.55f, cy - mark * 0.55f, mark * 1.1f, mark * 1.1f, 200, 140);
            }
        }
    }

    class Link : Painted
    {
        public Link(string text)
        {
            Text = text;
            Font = Theme.Body;
            TabStop = true;
            Size = TextRenderer.MeasureText(text, Theme.Body) + new Size(Theme.P(4), Theme.P(8));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var f = hover ? new Font(Font, FontStyle.Underline) : Font;
            TextRenderer.DrawText(g, Text, f, ClientRectangle, hover ? Theme.Text : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            if (hover) f.Dispose();
            FocusRing(g, new RectangleF(0, 0, Width, Height), Theme.K * 4);
        }
    }

    class Chips : Painted
    {
        string[] items = new string[0];
        RectangleF[] boxes = new RectangleF[0];
        int sel = -1, hot = -1;

        public event EventHandler Changed;

        public Chips()
        {
            TabStop = true;
        }

        public string[] Items
        {
            get { return items; }
            set { items = value; Arrange(); Invalidate(); }
        }

        public int Selected
        {
            get { return sel; }
            set { sel = value; Invalidate(); }
        }

        float Pad { get { return Theme.K * 14; } }
        float Gap { get { return Theme.K * 8; } }
        float Tall { get { return Theme.K * 32; } }

        public int Rows { get; private set; }

        void Arrange()
        {
            boxes = new RectangleF[items.Length];
            float x = 0, y = 0;
            Rows = items.Length > 0 ? 1 : 0;
            for (int i = 0; i < items.Length; i++)
            {
                float w = TextRenderer.MeasureText(items[i], Theme.Small).Width + Pad * 2;
                if (x > 0 && x + w > Width)
                {
                    x = 0;
                    y += Tall + Gap;
                    Rows++;
                }
                boxes[i] = new RectangleF(x + 0.5f, y + 0.5f, w, Tall);
                x += w + Gap;
            }
        }

        public int HeightFor(int width)
        {
            Width = width;
            Arrange();
            return (int)(Rows * Tall + Math.Max(0, Rows - 1) * Gap) + 2;
        }

        protected override void OnResize(EventArgs e)
        {
            Arrange();
            base.OnResize(e);
        }

        int At(Point p)
        {
            for (int i = 0; i < boxes.Length; i++)
                if (boxes[i].Contains(p)) return i;
            return -1;
        }

        void Pick(int i)
        {
            if (i < 0 || i >= items.Length || i == sel) return;
            sel = i;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = At(e.Location);
            if (h != hot) { hot = h; Invalidate(); }
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = -1;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left) Pick(At(e.Location));
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Pick(Math.Max(0, sel - 1));
            if (e.KeyCode == Keys.Right) Pick(Math.Min(items.Length - 1, sel + 1));
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Color fill = Enabled ? Theme.Lift(Theme.Accent) : Theme.Line;
            for (int i = 0; i < items.Length; i++)
            {
                var r = boxes[i];
                Color bg = i == sel ? fill : (i == hot ? Theme.Line : Theme.Raised);
                using (var path = Theme.Round(r, r.Height / 2))
                using (var b = new SolidBrush(bg))
                    g.FillPath(b, path);
                Color fg = i == sel ? (Theme.Lum(fill) > 0.6f ? Theme.Bg : Color.White) : (i == hot ? Theme.Text : Theme.Muted);
                TextRenderer.DrawText(g, items[i], Theme.Small, Rectangle.Round(r), fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (i == sel && Focused && ShowFocusCues) FocusRing(g, r, r.Height / 2);
            }
        }
    }

    class Radio : Painted
    {
        bool on;
        public event EventHandler Picked;

        public Radio()
        {
            TabStop = true;
        }

        public bool On
        {
            get { return on; }
            set { on = value; Invalidate(); }
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            if (Picked != null) Picked(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float d = Math.Min(Width, Height) - Theme.K * 4;
            var r = new RectangleF((Width - d) / 2, (Height - d) / 2, d, d);
            Color c = Enabled ? Theme.Lift(Theme.Accent) : Theme.Line;
            using (var pen = new Pen(on ? c : (hover ? Theme.Text : Theme.Muted), Theme.K * 1.6f))
                g.DrawEllipse(pen, r);
            if (on)
                using (var b = new SolidBrush(c))
                    g.FillEllipse(b, RectangleF.Inflate(r, -d * 0.24f, -d * 0.24f));
            FocusRing(g, RectangleF.Inflate(r, Theme.K * 2, Theme.K * 2), d);
        }
    }

    class Logo : Painted
    {
        public bool Alive;
        Stopwatch clock = Stopwatch.StartNew();
        Timer tick = new Timer { Interval = 40 };

        public Logo()
        {
            Cursor = Cursors.Default;
            tick.Tick += delegate
            {
                var f = FindForm();
                if (Alive && f != null && f.Visible && Visible) Invalidate();
            };
            tick.Start();
        }

        static GraphicsPath Flame(float sway, float lift)
        {
            var p = new GraphicsPath();
            p.AddBezier(50, 92, 20, 92, 10, 62, 24, 40);
            p.AddBezier(24, 40, 28, 52, 34, 55, 37, 50 - lift * 0.4f);
            p.AddBezier(37, 50 - lift * 0.4f, 33, 30, 44 + sway, 16 - lift, 50 + sway, 2 - lift);
            p.AddBezier(50 + sway, 2 - lift, 58 + sway, 20, 72, 26, 66, 44);
            p.AddBezier(66, 44, 71, 41, 75, 34, 77 - sway * 0.5f, 26 - lift * 0.6f);
            p.AddBezier(77 - sway * 0.5f, 26 - lift * 0.6f, 92, 50, 88, 92, 50, 92);
            p.CloseFigure();
            return p;
        }

        public static void Draw(Graphics g, RectangleF r, Color fire, double t)
        {
            var state = g.Save();
            Theme.Prep(g);
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 100f, r.Height / 100f);

            float sway = (float)(Math.Sin(t / 260.0) * 2.2 + Math.Sin(t / 97.0) * 0.8);
            float lift = (float)(Math.Sin(t / 190.0) * 2.0 + 1.5);
            Color hot = Theme.Mix(fire, Color.White, 0.55f);
            Color deep = Theme.Mix(fire, Color.Black, 0.35f);

            using (var outer = Flame(sway, lift))
            using (var b = new LinearGradientBrush(new RectangleF(0, 0, 100, 94), Theme.Mix(fire, Color.White, 0.15f), deep, 90f))
                g.FillPath(b, outer);

            g.TranslateTransform(50, 92);
            g.ScaleTransform(0.62f, 0.68f);
            g.TranslateTransform(-50, -92);
            using (var inner = Flame(-sway * 0.7f, lift * 0.8f))
            using (var b = new LinearGradientBrush(new RectangleF(0, 0, 100, 94), Color.FromArgb(240, Color.White), hot, 90f))
                g.FillPath(b, inner);
            g.Restore(state);

            state = g.Save();
            Theme.Prep(g);
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 100f, r.Height / 100f);

            Color ice = Theme.Hex(0xE4F5FF);
            var top = new[] { new PointF(50, 50), new PointF(74, 61), new PointF(50, 72), new PointF(26, 61) };
            var left = new[] { new PointF(26, 61), new PointF(50, 72), new PointF(50, 97), new PointF(26, 86) };
            var right = new[] { new PointF(50, 72), new PointF(74, 61), new PointF(74, 86), new PointF(50, 97) };
            using (var b = new SolidBrush(Color.FromArgb(240, Theme.Mix(ice, fire, 0.12f))))
                g.FillPolygon(b, top);
            using (var b = new LinearGradientBrush(new RectangleF(26, 61, 24, 36), Theme.Mix(Theme.Hex(0xB8E2FA), fire, 0.18f), Theme.Mix(Theme.Hex(0x7FBFE6), fire, 0.3f), 90f))
                g.FillPolygon(b, left);
            using (var b = new LinearGradientBrush(new RectangleF(50, 61, 24, 36), Theme.Mix(Theme.Hex(0x8CC8EC), fire, 0.22f), Theme.Mix(Theme.Hex(0x4F93C2), fire, 0.35f), 90f))
                g.FillPolygon(b, right);

            using (var pen = new Pen(Color.FromArgb(200, Color.White), 1.6f) { LineJoin = LineJoin.Round })
            {
                g.DrawPolygon(pen, top);
                g.DrawLine(pen, 50, 72, 50, 97);
            }
            using (var pen = new Pen(Color.FromArgb(150, Color.White), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, 33, 61, 44, 56);
                g.DrawLine(pen, 30, 68, 30, 78);
            }
            using (var b = new SolidBrush(Color.FromArgb(90, hot)))
                g.FillEllipse(b, 56, 76, 7, 5);
            g.Restore(state);
        }

        public static Icon MakeIcon(Color fire, int size, out IntPtr handle)
        {
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    Draw(g, new RectangleF(0, 0, size, size), fire, 0);
                }
                handle = bmp.GetHicon();
                return Icon.FromHandle(handle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float s = Math.Min(Width, Height);
            Draw(g, new RectangleF((Width - s) / 2, (Height - s) / 2, s, s), Theme.Lift(Theme.Accent), Alive ? clock.Elapsed.TotalMilliseconds : 0);
        }
    }

    class NavItem : Painted
    {
        public string Title;
        public string Sub = "";
        public Color Dot = Color.Empty;
        public bool Active;

        public NavItem(string title)
        {
            Title = title;
            TabStop = true;
            Height = Theme.P(54);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var r = new RectangleF(Theme.K * 10, Theme.K * 3, Width - Theme.K * 20, Height - Theme.K * 6);
            if (Active || hover)
                using (var path = Theme.Round(r, Theme.K * 10))
                using (var b = new SolidBrush(Active ? Theme.Raised : Theme.Mix(Under, Theme.Raised, 0.5f)))
                    g.FillPath(b, path);
            if (Active)
                using (var path = Theme.Round(new RectangleF(r.X, r.Y + Theme.K * 12, Theme.K * 4, r.Height - Theme.K * 24), Theme.K * 2))
                using (var b = new SolidBrush(Theme.Lift(Theme.Accent)))
                    g.FillPath(b, path);

            int x = (int)(r.X + Theme.K * 18);
            TextRenderer.DrawText(g, Title, Theme.Body, new Point(x, (int)(r.Y + Theme.K * 7)), Active ? Color.White : Theme.Text, TextFormatFlags.NoPadding);
            int sx = x;
            if (!Dot.IsEmpty)
            {
                float d = Theme.K * 7;
                using (var b = new SolidBrush(Dot))
                    g.FillEllipse(b, x, r.Y + Theme.K * 29, d, d);
                sx += (int)(Theme.K * 12);
            }
            TextRenderer.DrawText(g, Sub, Theme.Small, new Point(sx, (int)(r.Y + Theme.K * 25)), Theme.Muted, TextFormatFlags.NoPadding);
            FocusRing(g, r, Theme.K * 10);
        }
    }

    class DeviceCard : Painted
    {
        public string Title;
        public string Status = "";
        public string Mode = "";
        public Color Swatch = Color.Empty;
        public bool Online;

        public DeviceCard(string title)
        {
            Title = title;
            TabStop = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Theme.Round(r, Theme.K * 12))
            {
                using (var b = new SolidBrush(hover ? Theme.Raised : Theme.Side))
                    g.FillPath(b, path);
                if (!Swatch.IsEmpty && Online)
                    using (var pen = new Pen(Color.FromArgb(hover ? 200 : 110, Swatch), Theme.K * 1.5f))
                        g.DrawPath(pen, path);
            }

            float d = Theme.K * 26;
            var dot = new RectangleF(Theme.K * 16, Theme.K * 16, d, d);
            using (var b = new SolidBrush(Online && !Swatch.IsEmpty ? Swatch : Theme.Line))
                g.FillEllipse(b, dot);

            int x = (int)(Theme.K * 16);
            TextRenderer.DrawText(g, Title, Theme.Head, new Point(x, (int)(Theme.K * 54)), Theme.Text, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Status, Theme.Small, new Point(x, (int)(Theme.K * 80)), Online ? Theme.Muted : Theme.Hex(0xF5A524), TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Mode, Theme.Small, new Point(x, (int)(Theme.K * 100)), Theme.Muted, TextFormatFlags.NoPadding);
            FocusRing(g, r, Theme.K * 12);
        }
    }

    class ColorPop : Form
    {
        static readonly int[] Presets =
        {
            0xFF2D2D, 0xFF6A00, 0xFFC400, 0xB6FF00, 0x00E676, 0x00E5C8,
            0x00B0FF, 0x2962FF, 0x7C4DFF, 0xD500F9, 0xFF2E9A, 0xFFFFFF,
        };

        Action<int> done;
        int current;
        bool canRemove;
        int hot = -1;
        Rectangle customBtn, removeBtn;

        float D { get { return Theme.K * 28; } }
        float Gap { get { return Theme.K * 10; } }
        float Pad { get { return Theme.K * 16; } }

        public ColorPop(int cur, bool removable, Action<int> picked)
        {
            current = cur;
            canRemove = removable;
            done = picked;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Side;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            int w = (int)(Pad * 2 + D * 6 + Gap * 5);
            int btnH = Theme.P(32);
            int gridH = (int)(D * 2 + Gap);
            ClientSize = new Size(w, (int)(Pad * 3) + gridH + btnH);
            int by = (int)(Pad * 2) + gridH;
            int half = (w - (int)Pad * 2 - Theme.P(8)) / 2;
            customBtn = new Rectangle((int)Pad, by, canRemove ? half : w - (int)Pad * 2, btnH);
            removeBtn = new Rectangle((int)Pad + half + Theme.P(8), by, half, btnH);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkFrame(Handle, Theme.Side);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        RectangleF Cell(int i)
        {
            int row = i / 6, col = i % 6;
            return new RectangleF(Pad + col * (D + Gap), Pad + row * (D + Gap), D, D);
        }

        int HitTest(Point p)
        {
            for (int i = 0; i < Presets.Length; i++)
                if (Cell(i).Contains(p)) return i;
            if (customBtn.Contains(p)) return 100;
            if (canRemove && removeBtn.Contains(p)) return 101;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hot) { hot = h; Invalidate(); }
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h < 0) return;
            if (h == 101)
            {
                done(-1);
                Close();
                return;
            }
            if (h == 100)
            {
                Hide();
                using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Theme.Hex(current) })
                    if (dlg.ShowDialog() == DialogResult.OK) done(dlg.Color.ToArgb() & 0xFFFFFF);
                Close();
                return;
            }
            done(Presets[h]);
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Side);
            Theme.Prep(g);
            using (var pen = new Pen(Theme.Line))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            for (int i = 0; i < Presets.Length; i++)
            {
                var r = Cell(i);
                using (var b = new SolidBrush(Theme.Hex(Presets[i])))
                    g.FillEllipse(b, r);
                if (i == hot || Presets[i] == current)
                    using (var pen = new Pen(i == hot ? Color.White : Theme.Muted, Theme.K * 2))
                        g.DrawEllipse(pen, RectangleF.Inflate(r, Theme.K * 3, Theme.K * 3));
            }

            Button(g, customBtn, "Custom color", hot == 100, false);
            if (canRemove) Button(g, removeBtn, "Remove", hot == 101, true);
        }

        void Button(Graphics g, Rectangle r, string text, bool hi, bool danger)
        {
            using (var path = Theme.Round(r, r.Height / 2f))
            using (var b = new SolidBrush(hi ? Theme.Line : Theme.Raised))
                g.FillPath(b, path);
            Color fg = danger ? Theme.Hex(0xFF8A8A) : Theme.Text;
            TextRenderer.DrawText(g, text, Theme.Body, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
