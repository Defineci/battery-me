// Pil Göstergesi - base class of every custom-drawn surface: painting, hover and click areas,
// scrolling, the grow-in animation and the small widgets (buttons, switches, choices, steppers).
// A page draws itself from top to bottom in Render and registers what can be clicked as it goes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal enum Look { Primary, Normal, Quiet, Danger }

    internal abstract class Page : Control
    {
        private class Area
        {
            public RectangleF Rect;
            public string Key;
            public MethodInvoker Click;
            public bool Fixed;        // drawn in the footer: does not scroll
        }

        protected readonly Palette p;
        protected readonly float s;

        private readonly List<Area> areas = new List<Area>();
        private readonly Timer frames = new Timer();
        private readonly ToolTip tip = new ToolTip();
        private readonly Stopwatch since = new Stopwatch();
        private bool inFooter;
        private string hover, pressed;
        private float scroll, content;
        private bool dragging;
        private float dragFrom, scrollFrom;
        private Point mouse = new Point(-1, -1);

        protected Page(Palette palette, float scale)
        {
            p = palette;
            s = scale;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = p.Bg;
            ForeColor = p.Fg;
            frames.Interval = 15;
            frames.Tick += delegate
            {
                if (since.ElapsedMilliseconds > 600) frames.Stop();
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                frames.Dispose();
                tip.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---- what a page implements
        protected abstract float Render(Graphics g, float width);           // returns the content height
        protected virtual float FooterHeight { get { return 0; } }
        protected virtual void RenderFooter(Graphics g, RectangleF area) { }
        protected virtual bool FollowsMouse(PointF at) { return false; }     // repaint on every move there
        protected virtual string TipFor(string key) { return ""; }           // hint for a button without text

        // 0..1 with a soft landing; runs once when the page first appears
        protected float Grow
        {
            get
            {
                float t = since.IsRunning ? Math.Min(1f, since.ElapsedMilliseconds / 550f) : 0f;
                float u = 1f - t;
                return 1f - u * u * u;
            }
        }

        // mouse position in content coordinates
        protected PointF Mouse
        {
            get { return mouse.X < 0 ? new PointF(-1, -1) : new PointF(mouse.X, mouse.Y + scroll); }
        }

        protected bool IsHover(string key)
        {
            return hover == key;
        }

        protected void Clickable(RectangleF r, string key, MethodInvoker click)
        {
            Area a = new Area();
            a.Rect = r;
            a.Key = key;
            a.Click = click;
            a.Fixed = inFooter;
            areas.Add(a);
        }

        public void ScrollToEnd()
        {
            scroll = Math.Max(0, content - (ClientSize.Height - FooterHeight));
            Invalidate();
        }

        public void ScrollToTop()
        {
            scroll = 0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!since.IsRunning)
            {
                since.Start();
                frames.Start();
            }
            Graphics g = e.Graphics;
            Draw.Quality(g);
            g.Clear(BackColor);
            areas.Clear();

            float foot = FooterHeight;
            float view = ClientSize.Height - foot;
            GraphicsState state = g.Save();
            if (foot > 0) g.SetClip(new RectangleF(0, 0, ClientSize.Width, view));
            g.TranslateTransform(0, -scroll);
            content = Render(g, ClientSize.Width);
            g.Restore(state);

            float max = Math.Max(0, content - view);
            if (scroll > max)
            {
                scroll = max;
                Invalidate();
            }
            if (max > 0)
            {
                RectangleF thumb = Thumb(view);
                Draw.FillRound(g, thumb, thumb.Width / 2, Draw.Alpha(p.Sub, dragging ? 170 : 90));
            }
            if (foot > 0)
            {
                inFooter = true;
                RenderFooter(g, new RectangleF(0, view, ClientSize.Width, foot));
                inFooter = false;
            }
        }

        private RectangleF Thumb(float view)
        {
            float h = Math.Max(36 * s, view * view / content);
            float max = content - view;
            float y = max > 0 ? scroll / max * (view - h - 8 * s) : 0;
            return new RectangleF(ClientSize.Width - 9 * s, 4 * s + y, 5 * s, h);
        }

        private void ScrollBy(float delta)
        {
            float max = Math.Max(0, content - (ClientSize.Height - FooterHeight));
            float next = Math.Max(0, Math.Min(max, scroll + delta));
            if (next == scroll) return;
            scroll = next;
            Invalidate();
        }

        private Area Find(Point at)
        {
            float view = ClientSize.Height - FooterHeight;
            for (int i = areas.Count - 1; i >= 0; i--)    // drawn later = on top
            {
                Area a = areas[i];
                if (!a.Fixed && at.Y >= view) continue;
                if (a.Rect.Contains(at.X, a.Fixed ? at.Y : at.Y + scroll)) return a;
            }
            return null;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollBy(-e.Delta * 0.5f * s);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            // so the mouse wheel scrolls; never take the focus away from a text field being typed in
            Form f = FindForm();
            if (f != null && !(f.ActiveControl is TextBox) && content > ClientSize.Height) Focus();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool moved = e.Location != mouse;
            mouse = e.Location;
            if (dragging)
            {
                float view = ClientSize.Height - FooterHeight;
                float span = view - Thumb(view).Height - 8 * s;
                if (span > 0) ScrollBy(scrollFrom + (e.Y - dragFrom) * (content - view) / span - scroll);
                return;
            }
            Area a = Find(e.Location);
            string key = a != null ? a.Key : null;
            Cursor = a != null && a.Click != null ? Cursors.Hand : Cursors.Default;
            if (key != hover)
            {
                hover = key;
                tip.SetToolTip(this, key == null ? "" : TipFor(key));
                Invalidate();
            }
            else if (moved && FollowsMouse(Mouse)) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = null;
            mouse = new Point(-1, -1);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            float view = ClientSize.Height - FooterHeight;
            if (content > view)
            {
                RectangleF thumb = Thumb(view);
                if (e.X >= thumb.X - 6 * s && e.Y >= thumb.Top && e.Y <= thumb.Bottom)
                {
                    dragging = true;
                    dragFrom = e.Y;
                    scrollFrom = scroll;
                    return;
                }
            }
            Area a = Find(e.Location);
            pressed = a != null ? a.Key : null;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging)
            {
                dragging = false;
                Invalidate();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            Area a = Find(e.Location);
            bool same = a != null && a.Key == pressed && a.Click != null;
            pressed = null;
            // run after the mouse event: a click may replace or close this very page
            if (same && IsHandleCreated) BeginInvoke(a.Click);
        }

        // ---- widgets

        protected float ButtonWidth(Graphics g, string text, bool icon)
        {
            return Draw.Width(g, text, Draw.Bold(9.5f)) + (icon ? 52 : 30) * s;
        }

        protected void PushButton(Graphics g, RectangleF r, string key, string text, string icon, Look look, MethodInvoker click)
        {
            bool over = IsHover(key);
            Color fore = p.Fg;
            float radius = Draw.Control * s;
            if (look == Look.Primary)
            {
                Draw.FillRound(g, r, radius, over ? Theme.Mix(p.Button, Color.White, 0.12f) : p.Button);
                fore = p.OnAccent;
            }
            else if (look == Look.Quiet)
            {
                if (over) Draw.FillRound(g, r, radius, p.Light ? p.Track : p.CardHover);
                fore = over ? p.Fg : p.Sub;
            }
            else
            {
                if (look == Look.Danger) fore = p.Danger;
                Draw.FillRound(g, r, radius, over ? (look == Look.Danger ? Draw.Alpha(p.Danger, 28) : p.CardHover) : p.Card);
                Draw.Outline(g, r, radius, over ? (look == Look.Danger ? p.Danger : p.Accent) : p.Border, 1f);
            }

            Font f = Draw.Bold(9.5f);
            float textW = text.Length > 0 ? Draw.Width(g, text, f) : 0;
            float iconW = icon != null ? 17 * s : 0;
            float gap = icon != null && text.Length > 0 ? 7 * s : 0;
            float x = r.X + (r.Width - textW - iconW - gap) / 2;
            if (icon != null) Icons.Paint(g, icon, new RectangleF(x, r.Y + (r.Height - iconW) / 2, iconW, iconW), fore);
            if (text.Length > 0) Draw.Text(g, text, f, fore, new RectangleF(x + iconW + gap, r.Y, textW + 4, r.Height), StringAlignment.Near);
            Clickable(r, key, click);
        }

        // a square button with only an icon; `angle` turns the icon (busy refresh)
        protected void IconButton(Graphics g, RectangleF r, string key, string icon, float angle, MethodInvoker click)
        {
            bool over = IsHover(key);
            Draw.FillRound(g, r, Draw.Control * s, over ? p.Track : p.CardHover);
            Draw.Outline(g, r, Draw.Control * s, p.Border, 1f);
            float side = 18 * s;
            Icons.Paint(g, icon, new RectangleF(r.X + (r.Width - side) / 2, r.Y + (r.Height - side) / 2, side, side), over ? p.Fg : p.Sub, angle);
            Clickable(r, key, click);
        }

        // on/off switch, 42 x 24
        protected void Switch(Graphics g, float right, float middle, string key, bool on, MethodInvoker flip)
        {
            RectangleF r = new RectangleF(right - 42 * s, middle - 12 * s, 42 * s, 24 * s);
            if (on) Draw.FillRound(g, r, 12 * s, p.Button);
            else Draw.FillRound(g, r, 12 * s, p.Light ? Color.FromArgb(200, 206, 222) : Color.FromArgb(58, 64, 86));
            if (IsHover(key)) Draw.Outline(g, new RectangleF(r.X - 2 * s, r.Y - 2 * s, r.Width + 4 * s, r.Height + 4 * s), 14 * s, Draw.Alpha(p.Accent, 110), 1.5f * s);
            float knob = 18 * s;
            using (SolidBrush b = new SolidBrush(Color.White))
            {
                g.FillEllipse(b, on ? r.Right - knob - 3 * s : r.X + 3 * s, r.Y + 3 * s, knob, knob);
            }
            Clickable(r, key, flip);
        }

        protected float ChoiceWidth(Graphics g, string[] items)
        {
            float w = 6 * s;
            foreach (string item in items) w += Draw.Width(g, item, Draw.Bold(9f)) + 20 * s;
            return w;
        }

        // segmented control: all options visible, one selected
        protected void Choice(Graphics g, float x, float y, string key, string[] items, int selected, Action<int> choose)
        {
            RectangleF all = new RectangleF(x, y, ChoiceWidth(g, items), 32 * s);
            Draw.FillRound(g, all, 10 * s, p.Track);
            float at = x + 3 * s;
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                RectangleF one = new RectangleF(at, y + 3 * s, Draw.Width(g, items[i], Draw.Bold(9f)) + 20 * s, 26 * s);
                string id = key + i;
                if (i == selected)
                {
                    Draw.FillRound(g, one, 8 * s, p.Light ? Color.White : Color.FromArgb(62, 69, 95));
                    Draw.Outline(g, one, 8 * s, Draw.Alpha(p.Accent, 120), 1f);
                }
                Color fore = i == selected || IsHover(id) ? p.Fg : p.Sub;
                Draw.Text(g, items[i], Draw.Bold(9f), fore, one, StringAlignment.Center);
                Clickable(one, id, delegate { choose(index); });
                at += one.Width;
            }
        }

        // [-] value [+], 116 x 32
        protected void Stepper(Graphics g, float right, float y, string key, string value, MethodInvoker minus, MethodInvoker plus)
        {
            RectangleF all = new RectangleF(right - 116 * s, y, 116 * s, 32 * s);
            Draw.FillRound(g, all, 10 * s, p.Track);
            RectangleF less = new RectangleF(all.X + 3 * s, y + 3 * s, 28 * s, 26 * s);
            RectangleF more = new RectangleF(all.Right - 31 * s, y + 3 * s, 28 * s, 26 * s);
            if (IsHover(key + "-")) Draw.FillRound(g, less, 8 * s, p.Card);
            if (IsHover(key + "+")) Draw.FillRound(g, more, 8 * s, p.Card);
            Icons.Paint(g, "minus", new RectangleF(less.X + 7 * s, less.Y + 6 * s, 14 * s, 14 * s), p.Fg);
            Icons.Paint(g, "plus", new RectangleF(more.X + 7 * s, more.Y + 6 * s, 14 * s, 14 * s), p.Fg);
            Draw.Text(g, value, Draw.Bold(10f), p.Fg, new RectangleF(less.Right, y, more.Left - less.Right, 32 * s), StringAlignment.Center);
            Clickable(less, key + "-", minus);
            Clickable(more, key + "+", plus);
        }

        // rounded frame behind a borderless text box; also keeps the box in place while scrolling
        protected void Field(Graphics g, RectangleF r, TextBox box)
        {
            Draw.FillRound(g, r, 9 * s, p.Field);
            Draw.Outline(g, r, 9 * s, box.Focused ? p.Accent : p.Border, box.Focused ? 1.5f : 1f);
            Rectangle want = new Rectangle((int)(r.X + 10 * s), (int)(r.Y + (r.Height - box.PreferredHeight) / 2 - scroll),
                                           (int)(r.Width - 20 * s), box.PreferredHeight);
            if (box.Bounds != want) box.Bounds = want;
            // a field scrolled under the footer would be painted over it
            bool visible = want.Bottom <= ClientSize.Height - FooterHeight;
            if (box.Visible != visible) box.Visible = visible;
        }

        protected TextBox NewTextBox(string text, int maxLength)
        {
            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = p.Field;
            box.ForeColor = p.Fg;
            box.Font = Draw.Font(10f);
            box.MaxLength = maxLength;
            box.Text = text;
            box.Bounds = new Rectangle(-500, -500, 100, box.PreferredHeight);   // placed by the first paint
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
            Controls.Add(box);
            return box;
        }
    }
}
