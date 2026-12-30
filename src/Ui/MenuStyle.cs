// Pil Göstergesi - the tray menu in the same colours as the windows.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal class MenuStyle : ToolStripProfessionalRenderer
    {
        private readonly Palette p;

        public MenuStyle(Palette palette) : base(new Colors(palette))
        {
            p = palette;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? p.Fg : p.Sub;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = p.Sub;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Draw.Quality(e.Graphics);
            Rectangle r = e.ImageRectangle;
            float side = Math.Min(r.Width, r.Height);
            Icons.Paint(e.Graphics, "check", new RectangleF(r.X + (r.Width - side) / 2f, r.Y + (r.Height - side) / 2f, side, side), p.Accent);
        }

        private class Colors : ProfessionalColorTable
        {
            private readonly Palette p;
            public Colors(Palette palette) { p = palette; }

            private Color Selected { get { return p.Light ? p.Track : p.CardHover; } }

            public override Color ToolStripDropDownBackground { get { return p.Card; } }
            public override Color MenuBorder { get { return p.Border; } }
            public override Color MenuItemBorder { get { return Selected; } }
            public override Color MenuItemSelected { get { return Selected; } }
            public override Color MenuItemSelectedGradientBegin { get { return Selected; } }
            public override Color MenuItemSelectedGradientEnd { get { return Selected; } }
            public override Color MenuItemPressedGradientBegin { get { return Selected; } }
            public override Color MenuItemPressedGradientMiddle { get { return Selected; } }
            public override Color MenuItemPressedGradientEnd { get { return Selected; } }
            public override Color ImageMarginGradientBegin { get { return p.Card; } }
            public override Color ImageMarginGradientMiddle { get { return p.Card; } }
            public override Color ImageMarginGradientEnd { get { return p.Card; } }
            public override Color SeparatorDark { get { return p.Border; } }
            public override Color SeparatorLight { get { return p.Card; } }
            public override Color CheckBackground { get { return p.Card; } }
            public override Color CheckSelectedBackground { get { return Selected; } }
            public override Color CheckPressedBackground { get { return Selected; } }
        }
    }
}
