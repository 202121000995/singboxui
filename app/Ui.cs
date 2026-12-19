using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SboxUi
{
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(0x0f, 0x14, 0x19);
        public static readonly Color Panel = Color.FromArgb(0x16, 0x1d, 0x26);
        public static readonly Color Panel2 = Color.FromArgb(0x1c, 0x25, 0x31);
        public static readonly Color PanelHover = Color.FromArgb(0x24, 0x30, 0x41);
        public static readonly Color Border = Color.FromArgb(0x26, 0x32, 0x43);
        public static readonly Color Text = Color.FromArgb(0xe6, 0xed, 0xf3);
        public static readonly Color Muted = Color.FromArgb(0x8b, 0x98, 0xa9);
        public static readonly Color Accent = Color.FromArgb(0x4f, 0x8c, 0xff);
        public static readonly Color Accent2 = Color.FromArgb(0x2f, 0x6f, 0xdd);
        public static readonly Color Ok = Color.FromArgb(0x3f, 0xb9, 0x50);
        public static readonly Color Warn = Color.FromArgb(0xd2, 0x99, 0x22);
        public static readonly Color Err = Color.FromArgb(0xf8, 0x51, 0x49);
        public static readonly Color RowActive = Color.FromArgb(0x1b, 0x2a, 0x44);

        public static float Scale = 1f;

        public static int S(int px)
        {
            return (int)Math.Round(px * Scale);
        }

        public static float S(float px)
        {
            return px * Scale;
        }
    }

    public static class Ui
    {
        public static Font FontRegular(float size)
        {
            return FontRegular(size, false);
        }

        public static Font FontRegular(float size, bool bold)
        {
            return new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        public static Font FontMono(float size)
        {
            try
            {
                return new Font("Consolas", size, FontStyle.Regular, GraphicsUnit.Point);
            }
            catch
            {
                return new Font("Courier New", size, FontStyle.Regular, GraphicsUnit.Point);
            }
        }

        public static Button MakeBtn(string text, bool primary, int height)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = FontRegular(9f, false);
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.TabStop = false;
            b.Height = Theme.S(height);
            b.AutoSize = false;
            b.Width = TextRenderer.MeasureText(text, b.Font).Width + Theme.S(24);
            b.Cursor = Cursors.Hand;
            if (primary)
            {
                b.BackColor = Theme.Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Theme.Accent2;
                b.FlatAppearance.MouseDownBackColor = Theme.Accent2;
            }
            else
            {
                b.BackColor = Theme.Panel2;
                b.ForeColor = Theme.Text;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = Theme.Border;
                b.FlatAppearance.MouseOverBackColor = Theme.PanelHover;
                b.FlatAppearance.MouseDownBackColor = Theme.PanelHover;
            }
            return b;
        }

        public static Button MakeSmallBtn(string text, Color foreColor)
        {
            Button b = MakeBtn(text, false, 24);
            b.Font = FontRegular(8.5f, false);
            b.Width = TextRenderer.MeasureText(text, b.Font).Width + Theme.S(18);
            b.ForeColor = foreColor;
            return b;
        }

        public static TextBox MakeTextBox(bool multiline, bool mono)
        {
            TextBox t = new TextBox();
            t.Multiline = multiline;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = Color.FromArgb(0x0d, 0x12, 0x19);
            t.ForeColor = Theme.Text;
            t.Font = mono ? FontMono(9f) : FontRegular(9f);
            if (multiline) t.ScrollBars = ScrollBars.Vertical;
            return t;
        }

        public static Label MakeLabel(string text, Color color, float size, bool bold)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.Font = FontRegular(size, bold);
            return l;
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath gp = new GraphicsPath();
            if (radius <= 0) { gp.AddRectangle(r); return gp; }
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color fill)
        {
            using (GraphicsPath gp = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(fill))
            {
                g.FillPath(b, gp);
            }
        }

        public static void DrawRound(Graphics g, Rectangle r, int radius, Color fill, Color border)
        {
            using (GraphicsPath gp = RoundRect(r, radius))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, gp);
                using (Pen p = new Pen(border)) g.DrawPath(p, gp);
            }
        }

        public static string Ellipsize(Graphics g, string text, Font font, int maxWidth)
        {
            if (maxWidth <= 0 || string.IsNullOrEmpty(text)) return "";
            if (TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width <= maxWidth) return text;
            string t = text;
            while (t.Length > 1)
            {
                t = t.Substring(0, t.Length - 1);
                if (TextRenderer.MeasureText(g, t + "…", font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width <= maxWidth)
                    return t + "…";
            }
            return "…";
        }
    }
}
