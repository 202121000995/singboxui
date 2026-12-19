using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SboxUi
{
    /// <summary>Custom-drawn node list (clean look, dark theme, per-row action buttons).</summary>
    public class NodeListPanel : Panel
    {
        public List<Node> Nodes = new List<Node>();
        public string ActiveId;
        public bool Running;

        public event Action<string> SelectRequested;
        public event Action<string> TestRequested;
        public event Action<string> DeleteRequested;

        struct Hit
        {
            public int Index;
            public Rectangle Row;
            public Rectangle BtnUse;
            public Rectangle BtnTest;
            public Rectangle BtnDel;
        }

        int hoverRow = -1;
        int hoverBtn = -1;
        const int BtnUseIndex = 0, BtnTestIndex = 1, BtnDelIndex = 2;
        ToolTip tip = new ToolTip();

        public NodeListPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AutoScroll = true;
            BackColor = Theme.Panel;
            TabStop = false;
            Font = Ui.FontRegular(9f, false);
        }

        int HeaderH { get { return Theme.S(32); } }
        int RowH { get { return Theme.S(46); } }

        void UpdateScrollSize()
        {
            int need = HeaderH + Nodes.Count * RowH + Theme.S(8);
            if (AutoScrollMinSize.Height != need) AutoScrollMinSize = new Size(0, need);
        }

        public void SetData(List<Node> nodes, string activeId, bool running)
        {
            Nodes = nodes ?? new List<Node>();
            ActiveId = activeId;
            Running = running;
            UpdateScrollSize();
            Invalidate();
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateScrollSize();
            Invalidate();
        }

        int ContentWidth
        {
            get
            {
                int w = ClientSize.Width;
                if (VerticalScroll.Visible) w -= SystemInformation.VerticalScrollBarWidth;
                return w;
            }
        }

        List<Hit> BuildHits()
        {
            List<Hit> hits = new List<Hit>();
            int w = ContentWidth;
            int rowH = RowH;
            int headerH = HeaderH;
            int scrollY = AutoScrollPosition.Y;
            int gap = Theme.S(6);
            int bwUse = Theme.S(56), bwSmall = Theme.S(50);
            int delX = w - Theme.S(14) - bwSmall;
            int testX = delX - gap - bwSmall;
            int useX = testX - gap - bwUse;
            int byOff = (rowH - Theme.S(24)) / 2;
            for (int i = 0; i < Nodes.Count; i++)
            {
                int y = headerH + i * rowH + scrollY;
                Hit h = new Hit();
                h.Index = i;
                h.Row = new Rectangle(0, y, w, rowH);
                int by = y + byOff;
                h.BtnUse = new Rectangle(useX, by, bwUse, Theme.S(24));
                h.BtnTest = new Rectangle(testX, by, bwSmall, Theme.S(24));
                h.BtnDel = new Rectangle(delX, by, bwSmall, Theme.S(24));
                hits.Add(h);
            }
            return hits;
        }

        void ColumnX(out int nameX, out int typeX, out int serverX, out int delayX, out int useX)
        {
            int w = ContentWidth;
            int gap = Theme.S(6);
            int bwUse = Theme.S(56), bwSmall = Theme.S(50);
            int delX = w - Theme.S(14) - bwSmall;
            int testX = delX - gap - bwSmall;
            nameX = Theme.S(30);
            typeX = (int)(w * 0.36);
            serverX = (int)(w * 0.60);
            delayX = testX - Theme.S(86);
            useX = testX - gap - bwUse;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = ClientSize.Width;
            int cw = ContentWidth;
            int h = ClientSize.Height;
            int headerH = HeaderH;
            int rowH = RowH;

            Font fName = Ui.FontRegular(9.5f, false);
            Font fBadge = Ui.FontRegular(8f, false);
            Font fSmall = Ui.FontRegular(8f, false);
            Font fBtn = Ui.FontRegular(8f, false);
            Font fMono = Ui.FontMono(8.5f);
            Font fHead = Ui.FontRegular(8f, false);

            if (Nodes.Count == 0)
            {
                TextRenderer.DrawText(g, "还没有节点，点击上方「导入节点」开始",
                    Ui.FontRegular(10f, false), new Rectangle(0, headerH, cw, h - headerH),
                    Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                DrawHeader(g, cw, fHead);
                return;
            }

            int nameX, typeX, serverX, delayX, useX;
            ColumnX(out nameX, out typeX, out serverX, out delayX, out useX);
            int streamStart = serverX + Theme.S(8);

            List<Hit> hits = BuildHits();
            g.SetClip(new Rectangle(0, headerH, w, Math.Max(0, h - headerH)));
            int scrollY = AutoScrollPosition.Y;

            for (int i = 0; i < hits.Count; i++)
            {
                Hit hit = hits[i];
                int y = hit.Row.Y;
                if (y + rowH < headerH || y > h) continue;
                Node n = Nodes[hit.Index];
                bool active = n.Id == ActiveId;
                bool hover = hit.Index == hoverRow;

                if (active)
                {
                    using (SolidBrush b = new SolidBrush(Theme.RowActive)) g.FillRectangle(b, 0, y, w, rowH);
                    using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, y, Theme.S(3), rowH);
                }
                else if (hover)
                {
                    using (SolidBrush b = new SolidBrush(Theme.PanelHover)) g.FillRectangle(b, 0, y, w - (VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0), rowH);
                }

                // active dot
                if (active)
                {
                    int d = Theme.S(7);
                    int dx = Theme.S(14);
                    int dy = y + (rowH - d) / 2;
                    using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, dx, dy, d, d);
                }

                // name
                Rectangle nameRect = new Rectangle(nameX, y, Math.Max(10, typeX - nameX - Theme.S(8)), rowH);
                TextRenderer.DrawText(g, n.Name, fName, nameRect, Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

                // type badge
                string typeText = string.IsNullOrEmpty(n.Type) ? (Jx.Str(n.Outbound, "type") ?? "") : n.Type;
                Size ts = TextRenderer.MeasureText(g, typeText, fBadge, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                int badgeW = ts.Width + Theme.S(14);
                int badgeH = Theme.S(20);
                Rectangle badge = new Rectangle(typeX, y + (rowH - badgeH) / 2, badgeW, badgeH);
                Ui.DrawRound(g, badge, Theme.S(9), Theme.Panel2, Theme.Border);
                TextRenderer.DrawText(g, typeText, fBadge, badge, Color.FromArgb(0x9f, 0xb3, 0xc8),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                // transport / tls info after badge
                string fields = n.Fields;
                int fieldsX = badge.Right + Theme.S(6);
                int fieldsW = serverX - fieldsX - Theme.S(8);
                if (fieldsW > Theme.S(24))
                {
                    Rectangle fr = new Rectangle(fieldsX, y, fieldsW, rowH);
                    TextRenderer.DrawText(g, fields, fSmall, fr, Theme.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }

                // server:port
                string serverText = n.Server + ":" + n.Port;
                Rectangle sr = new Rectangle(serverX, y, Math.Max(10, delayX - serverX - Theme.S(6)), rowH);
                TextRenderer.DrawText(g, serverText, fMono, sr, Color.FromArgb(0xb8, 0xc4, 0xd0),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

                // delay
                string delayText = "—";
                Color delayColor = Theme.Muted;
                if (n.Delay.HasValue)
                {
                    int d = n.Delay.Value;
                    delayText = d + " ms";
                    delayColor = d < 200 ? Theme.Ok : (d < 600 ? Theme.Warn : Theme.Err);
                }
                Rectangle dr = new Rectangle(delayX, y, Theme.S(84), rowH);
                TextRenderer.DrawText(g, delayText, fMono, dr, delayColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                // buttons
                DrawRowButton(g, hit.BtnUse, active ? "当前" : "使用", !active, hover && hoverBtn == BtnUseIndex, active, fBtn);
                DrawRowButton(g, hit.BtnTest, "测速", false, hover && hoverBtn == BtnTestIndex, !Running, fBtn);
                DrawRowButton(g, hit.BtnDel, "删除", false, hover && hoverBtn == BtnDelIndex, false, fBtn);

                // separator
                using (Pen p = new Pen(Color.FromArgb(0x1f, 0x29, 0x37)))
                {
                    g.DrawLine(p, Theme.S(14), y + rowH - 1, w - Theme.S(14), y + rowH - 1);
                }
            }
            g.ResetClip();
            DrawHeader(g, cw, fHead);
            fName.Dispose(); fBadge.Dispose(); fSmall.Dispose(); fBtn.Dispose(); fMono.Dispose(); fHead.Dispose();
        }

        void DrawHeader(Graphics g, int cw, Font fHead)
        {
            int headerH = HeaderH;
            using (SolidBrush b = new SolidBrush(Theme.Panel)) g.FillRectangle(b, 0, 0, ClientSize.Width, headerH);
            int nameX, typeX, serverX, delayX, useX;
            ColumnX(out nameX, out typeX, out serverX, out delayX, out useX);
            TextRenderer.DrawText(g, "名称", fHead, new Rectangle(Theme.S(14), 0, typeX - Theme.S(14), headerH), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "类型", fHead, new Rectangle(typeX, 0, serverX - typeX, headerH), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "服务器", fHead, new Rectangle(serverX, 0, Math.Max(10, delayX - serverX - Theme.S(6)), headerH), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "延迟", fHead, new Rectangle(delayX, 0, Theme.S(84), headerH), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "操作", fHead, new Rectangle(useX, 0, cw - useX - Theme.S(10), headerH), Theme.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (Pen p = new Pen(Theme.Border))
            {
                g.DrawLine(p, 0, headerH - 1, ClientSize.Width, headerH - 1);
            }
        }

        void DrawRowButton(Graphics g, Rectangle r, string text, bool primary, bool hover, bool disabled, Font f)
        {
            Color fill, border, fore;
            if (primary && !disabled)
            {
                fill = hover ? Theme.Accent2 : Theme.Accent;
                border = fill;
                fore = Color.White;
            }
            else if (disabled)
            {
                fill = Theme.Panel2;
                border = Theme.Border;
                fore = Color.FromArgb(0x5c, 0x6b, 0x7d);
            }
            else
            {
                fill = hover ? Theme.PanelHover : Theme.Panel2;
                border = hover ? Color.FromArgb(0x3a, 0x4c, 0x63) : Theme.Border;
                fore = text == "删除" ? Color.FromArgb(0xff, 0x9d, 0x96) : Theme.Text;
            }
            Ui.DrawRound(g, r, Theme.S(6), fill, border);
            TextRenderer.DrawText(g, text, f, r, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        int HitButton(Hit h, Point p, out int btn)
        {
            btn = -1;
            if (p.Y < HeaderH) return -1;
            if (h.BtnUse.Contains(p)) { btn = BtnUseIndex; return h.Index; }
            if (h.BtnTest.Contains(p)) { btn = BtnTestIndex; return h.Index; }
            if (h.BtnDel.Contains(p)) { btn = BtnDelIndex; return h.Index; }
            return h.Row.Contains(p) ? h.Index : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            List<Hit> hits = BuildHits();
            int newRow = -1, newBtn = -1;
            for (int i = 0; i < hits.Count; i++)
            {
                int b;
                int row = HitButton(hits[i], e.Location, out b);
                if (row >= 0) { newRow = row; newBtn = b; break; }
            }
            if (newRow != hoverRow || newBtn != hoverBtn)
            {
                hoverRow = newRow;
                hoverBtn = newBtn;
                Cursor = newBtn >= 0 ? Cursors.Hand : Cursors.Default;
                if (newRow >= 0 && newRow < Nodes.Count)
                {
                    Node n = Nodes[newRow];
                    string f = n.Fields;
                    tip.SetToolTip(this, n.Name + "\r\n" + (n.Type ?? "") + (f.Length > 0 ? "  ·  " + f : "") + "\r\n" + n.Server + ":" + n.Port);
                }
                else
                {
                    tip.SetToolTip(this, "");
                }
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverRow >= 0 || hoverBtn >= 0)
            {
                hoverRow = -1; hoverBtn = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            List<Hit> hits = BuildHits();
            foreach (Hit h in hits)
            {
                int b;
                int row = HitButton(h, e.Location, out b);
                if (row < 0) continue;
                if (row >= Nodes.Count) return;
                Node n = Nodes[row];
                if (b == BtnUseIndex)
                {
                    if (n.Id != ActiveId) { Action<string> hd = SelectRequested; if (hd != null) hd(n.Id); }
                    return;
                }
                if (b == BtnTestIndex)
                {
                    if (Running) { Action<string> hd = TestRequested; if (hd != null) hd(n.Id); }
                    return;
                }
                if (b == BtnDelIndex)
                {
                    Action<string> hd = DeleteRequested;
                    if (hd != null) hd(n.Id);
                    return;
                }
                // click on row = select
                if (n.Id != ActiveId)
                {
                    Action<string> hd = SelectRequested;
                    if (hd != null) hd(n.Id);
                }
                return;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int cur = -AutoScrollPosition.Y;
            int max = Math.Max(0, AutoScrollMinSize.Height - ClientSize.Height);
            int next = Math.Max(0, Math.Min(max, cur - Math.Sign(e.Delta) * Theme.S(60)));
            AutoScrollPosition = new Point(0, next);
            hoverRow = -1; hoverBtn = -1;
            Invalidate();
        }
    }
}
