using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace YTDownload
{
    // Unified explicit DPI scaler so AutoScaleMode.None keeps every TableLayoutPanel cell, font, icon, and border 100% proportional at 100%/125%/150%/200% DPI.
    internal static class UiScale
    {
        static float factor = 1F;
        static float fontFactor = 1F;
        public static float Factor { get { return factor; } }

        public static void Initialize(Control probe, int simulatedPercent)
        {
            float systemDpi = 96F;
            try {
                using (var g = probe.CreateGraphics()) systemDpi = g.DpiX;
            } catch { }
            if (simulatedPercent > 0) {
                factor = simulatedPercent / 100F;
                // When simulating 125%/150% DPI on a 96-DPI screen, scale point sizes too so preview matches a real High-DPI monitor.
                fontFactor = (simulatedPercent / 100F) / Math.Max(0.5F, systemDpi / 96F);
            } else {
                factor = Math.Max(1F, systemDpi / 96F);
                fontFactor = 1F;
            }
        }

        public static int S(int px) { return (int)Math.Round(px * factor); }
        public static Font Font(float pt, FontStyle style = FontStyle.Regular) { return new Font("Segoe UI", pt * fontFactor, style); }
        public static Font MonoFont(float pt) { return new Font("Consolas", pt * fontFactor, FontStyle.Regular); }
    }

    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(11, 15, 23);
        public static readonly Color Card = Color.FromArgb(18, 24, 38);
        public static readonly Color CardBorder = Color.FromArgb(32, 43, 64);
        public static readonly Color Divider = Color.FromArgb(28, 38, 56);
        public static readonly Color InputBg = Color.FromArgb(13, 18, 29);
        public static readonly Color InputDisabledBg = Color.FromArgb(15, 20, 31);
        public static readonly Color InputBorder = Color.FromArgb(37, 50, 74);
        public static readonly Color InputBorderHover = Color.FromArgb(62, 84, 122);
        public static readonly Color InputBorderFocus = Color.FromArgb(79, 140, 255);

        public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        public static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        public static readonly Color TextDisabled = Color.FromArgb(78, 93, 120);

        public static readonly Color Accent = Color.FromArgb(96, 165, 250);
        public static readonly Color PrimaryTop = Color.FromArgb(59, 130, 246);
        public static readonly Color PrimaryBottom = Color.FromArgb(37, 99, 235);
        public static readonly Color PrimaryHoverTop = Color.FromArgb(96, 165, 250);
        public static readonly Color PrimaryHoverBottom = Color.FromArgb(59, 130, 246);

        public static readonly Color SoftAccentBg = Color.FromArgb(22, 37, 64);
        public static readonly Color SoftAccentHover = Color.FromArgb(30, 50, 86);
        public static readonly Color SoftAccentBorder = Color.FromArgb(44, 74, 124);

        public static readonly Color SecondaryBg = Color.FromArgb(26, 34, 52);
        public static readonly Color SecondaryHover = Color.FromArgb(36, 47, 71);
        public static readonly Color SecondaryBorder = Color.FromArgb(42, 56, 82);
        public static readonly Color SecondaryDisabledBg = Color.FromArgb(19, 25, 38);
        public static readonly Color SecondaryDisabledBorder = Color.FromArgb(27, 36, 54);

        public static readonly Color DangerHoverBg = Color.FromArgb(62, 29, 41);
        public static readonly Color DangerHoverBorder = Color.FromArgb(118, 46, 66);
        public static readonly Color DangerText = Color.FromArgb(248, 113, 113);

        public static readonly Color SuccessBg = Color.FromArgb(15, 42, 34);
        public static readonly Color SuccessBorder = Color.FromArgb(29, 77, 61);
        public static readonly Color SuccessText = Color.FromArgb(52, 211, 153);

        public static readonly Color WarnBg = Color.FromArgb(44, 34, 17);
        public static readonly Color WarnBorder = Color.FromArgb(92, 66, 24);
        public static readonly Color WarnText = Color.FromArgb(251, 191, 36);

        public static readonly Color NeutralPillBg = Color.FromArgb(22, 29, 44);
        public static readonly Color NeutralPillBorder = Color.FromArgb(36, 48, 70);

        public static readonly Color ComboPopupBg = Color.FromArgb(20, 27, 42);
        public static readonly Color ComboPopupBorder = Color.FromArgb(48, 66, 98);
        public static readonly Color ComboPopupHover = Color.FromArgb(37, 63, 107);
        public static readonly Color ComboPopupSelected = Color.FromArgb(28, 48, 82);

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
            if (bounds.Width <= 1 || bounds.Height <= 1) { path.AddRectangle(bounds); return path; }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal static class DwmHelper
    {
        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try {
                int dark = 1;
                if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
            } catch { }
        }

        public static void ApplyDarkScrollbar(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try { SetWindowTheme(handle, "DarkMode_Explorer", null); } catch { }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);
    }

    internal sealed class RoundedCard : Panel
    {
        public int CornerRadius = 12;
        public Color FillColor = Theme.Card;
        public Color BorderColor = Theme.CardBorder;

        public RoundedCard()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            using (var bg = new SolidBrush(parentBg)) e.Graphics.FillRectangle(bg, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundedRect(rect, UiScale.S(CornerRadius))) {
                using (var fill = new SolidBrush(FillColor)) e.Graphics.FillPath(fill, path);
                using (var pen = new Pen(BorderColor, 1F)) e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal sealed class RoundedInputFrame : Panel
    {
        readonly TextBox inner;
        bool hovered, focused;
        public int CornerRadius = 8;

        public TextBox Inner { get { return inner; } }

        public RoundedInputFrame(TextBox textBox)
        {
            inner = textBox;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.InputBg;
            Height = UiScale.S(36);
            Margin = Padding.Empty;
            Cursor = Cursors.IBeam;

            inner.BorderStyle = BorderStyle.None;
            inner.BackColor = Theme.InputBg;
            inner.ForeColor = Theme.TextPrimary;
            inner.Font = UiScale.Font(10F);
            inner.GotFocus += delegate { focused = true; Invalidate(); };
            inner.LostFocus += delegate { focused = false; Invalidate(); };
            inner.MouseEnter += delegate { hovered = true; Invalidate(); };
            inner.MouseLeave += delegate { hovered = false; Invalidate(); };
            Controls.Add(inner);

            Click += delegate { if (!inner.ReadOnly) inner.Focus(); };
            MouseEnter += delegate { hovered = true; Invalidate(); };
            MouseLeave += delegate { hovered = false; Invalidate(); };
            Resize += delegate { PositionInner(); };
            inner.SizeChanged += delegate { PositionInner(); };
            PositionInner();
        }

        public void SetLocked(bool locked)
        {
            inner.ReadOnly = locked;
            inner.TabStop = !locked;
            Color bg = locked ? Theme.InputDisabledBg : Theme.InputBg;
            BackColor = bg;
            inner.BackColor = bg;
            inner.ForeColor = locked ? Theme.TextMuted : Theme.TextPrimary;
            Invalidate();
        }

        void PositionInner()
        {
            int padX = UiScale.S(11);
            int h = inner.Height > 0 ? inner.Height : inner.Font.Height;
            int y = Math.Max(UiScale.S(3), (Height - h) / 2);
            int targetW = Math.Max(UiScale.S(20), Width - padX * 2);
            if (inner.Left != padX || inner.Top != y || inner.Width != targetW)
                inner.SetBounds(padX, y, targetW, h);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Card;
            using (var bg = new SolidBrush(parentBg)) e.Graphics.FillRectangle(bg, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fillCol = inner.ReadOnly ? Theme.InputDisabledBg : Theme.InputBg;
            Color borderCol = focused && !inner.ReadOnly ? Theme.InputBorderFocus
                : hovered && !inner.ReadOnly ? Theme.InputBorderHover
                : Theme.InputBorder;
            float borderWidth = focused && !inner.ReadOnly ? 1.5F : 1F;
            using (var path = Theme.RoundedRect(rect, UiScale.S(CornerRadius))) {
                using (var fill = new SolidBrush(fillCol)) e.Graphics.FillPath(fill, path);
                using (var pen = new Pen(borderCol, borderWidth)) e.Graphics.DrawPath(pen, path);
            }
        }
    }

    // Sleek dark studio checkbox pill matching ModernSelect height to the pixel (used for "No audio" right next to Export Format).
    internal sealed class ModernCheckBox : Control
    {
        bool isChecked;
        bool hovered;
        public int CornerRadius = 8;
        public event EventHandler CheckedChanged;

        public ModernCheckBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Height = UiScale.S(36);
            Font = UiScale.Font(9.5F, FontStyle.Bold);
            BackColor = Theme.InputBg;
            ForeColor = Theme.TextPrimary;
        }

        public bool Checked
        {
            get { return isChecked; }
            set {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public void ResizeToFit()
        {
            Size sz = TextRenderer.MeasureText(Text ?? "", Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Width = Math.Max(UiScale.S(110), sz.Width + UiScale.S(48));
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            Focus();
            Checked = !Checked;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Space) {
                Checked = !Checked;
                e.Handled = true;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Card;
            using (var bg = new SolidBrush(parentBg)) pevent.Graphics.FillRectangle(bg, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintBackground(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            bool active = Enabled && isChecked;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fillCol = !Enabled ? Theme.InputDisabledBg
                : active ? (hovered ? Theme.SoftAccentHover : Theme.SoftAccentBg)
                : (hovered ? Color.FromArgb(20, 28, 44) : Theme.InputBg);
            Color borderCol = !Enabled ? Theme.SecondaryDisabledBorder
                : Focused ? Theme.InputBorderFocus
                : active ? Theme.SoftAccentBorder
                : hovered ? Theme.InputBorderHover
                : Theme.InputBorder;

            using (var path = Theme.RoundedRect(rect, UiScale.S(CornerRadius))) {
                using (var fill = new SolidBrush(fillCol)) e.Graphics.FillPath(fill, path);
                using (var pen = new Pen(borderCol, Focused ? 1.5F : 1F)) e.Graphics.DrawPath(pen, path);
            }

            int boxSize = UiScale.S(16);
            int boxX = UiScale.S(12);
            int boxY = (Height - boxSize) / 2;
            var boxRect = new Rectangle(boxX, boxY, boxSize, boxSize);

            using (var boxPath = Theme.RoundedRect(boxRect, UiScale.S(4))) {
                if (active) {
                    using (var fill = new SolidBrush(Theme.PrimaryTop)) e.Graphics.FillPath(fill, boxPath);
                    using (var pen = new Pen(Color.White, Math.Max(1.55F, 1.55F * UiScale.Factor))) {
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        e.Graphics.DrawLines(pen, new[] {
                            new Point(boxX + UiScale.S(3), boxY + boxSize / 2),
                            new Point(boxX + UiScale.S(7), boxY + boxSize - UiScale.S(4)),
                            new Point(boxX + boxSize - UiScale.S(3), boxY + UiScale.S(4))
                        });
                    }
                } else {
                    using (var fill = new SolidBrush(!Enabled ? Theme.SecondaryDisabledBg : Color.FromArgb(18, 25, 40)))
                        e.Graphics.FillPath(fill, boxPath);
                    using (var pen = new Pen(!Enabled ? Theme.SecondaryDisabledBorder : Theme.SecondaryBorder, 1.2F))
                        e.Graphics.DrawPath(pen, boxPath);
                }
            }

            int textX = boxRect.Right + UiScale.S(9);
            var textRect = new Rectangle(textX, 0, Math.Max(0, Width - textX - UiScale.S(8)), Height);
            Color textCol = !Enabled ? Theme.TextDisabled : active ? Theme.TextPrimary : Theme.TextSecondary;
            TextRenderer.DrawText(e.Graphics, Text ?? "", Font, textRect, textCol,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal enum ButtonVariant { Secondary, Primary, SoftAccent, HighContrastAccent, HighContrastNeutral, DangerIcon, Ghost }

    internal sealed class ModernButton : Button
    {
        public ButtonVariant Variant = ButtonVariant.Secondary;
        public int CornerRadius = 8;
        public bool DrawDownloadIcon;
        public bool DrawFolderIcon;
        public bool DrawCheckWhenMuted;
        bool visualMuted;
        bool hovered, pressed;

        public ModernButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public bool VisualMuted
        {
            get { return visualMuted; }
            set {
                if (visualMuted == value) return;
                visualMuted = value;
                Cursor = visualMuted ? Cursors.Default : Cursors.Hand;
                TabStop = !visualMuted;
                Invalidate();
            }
        }

        protected override void OnClick(EventArgs e)
        {
            if (visualMuted) return;
            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (!visualMuted && mevent.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
            base.OnMouseDown(mevent);
        }
        protected override void OnMouseUp(MouseEventArgs mevent) { pressed = false; Invalidate(); base.OnMouseUp(mevent); }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Card;
            using (var bg = new SolidBrush(parentBg)) pevent.Graphics.FillRectangle(bg, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintBackground(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            Color borderCol = Theme.SecondaryBorder;
            Color textCol = Theme.TextPrimary;

            using (var path = Theme.RoundedRect(rect, UiScale.S(CornerRadius))) {
                if (!Enabled || visualMuted) {
                    Color disBg = Variant == ButtonVariant.Ghost ? Color.Transparent : Theme.SecondaryDisabledBg;
                    Color disBorder = visualMuted && hovered ? Theme.InputBorder : Theme.SecondaryDisabledBorder;
                    if (disBg != Color.Transparent)
                        using (var fill = new SolidBrush(disBg)) e.Graphics.FillPath(fill, path);
                    if (Variant != ButtonVariant.Ghost)
                        using (var pen = new Pen(disBorder, 1F)) e.Graphics.DrawPath(pen, path);
                    textCol = visualMuted && hovered ? Theme.TextMuted : Theme.TextDisabled;
                } else if (Variant == ButtonVariant.Primary) {
                    Color top = pressed ? Theme.PrimaryBottom : hovered ? Theme.PrimaryHoverTop : Theme.PrimaryTop;
                    Color bot = pressed ? Color.FromArgb(29, 78, 216) : hovered ? Theme.PrimaryHoverBottom : Theme.PrimaryBottom;
                    using (var grad = new LinearGradientBrush(rect, top, bot, LinearGradientMode.Vertical))
                        e.Graphics.FillPath(grad, path);
                    using (var sheen = new Pen(Color.FromArgb(65, 255, 255, 255), 1F))
                        e.Graphics.DrawPath(sheen, path);
                    textCol = Color.White;
                } else if (Variant == ButtonVariant.SoftAccent) {
                    Color fillCol = pressed ? Theme.SoftAccentBg : hovered ? Theme.SoftAccentHover : Theme.SoftAccentBg;
                    borderCol = hovered ? Theme.InputBorderFocus : Theme.SoftAccentBorder;
                    using (var fill = new SolidBrush(fillCol)) e.Graphics.FillPath(fill, path);
                    using (var pen = new Pen(borderCol, 1F)) e.Graphics.DrawPath(pen, path);
                    textCol = Theme.Accent;
                } else if (Variant == ButtonVariant.HighContrastAccent) {
                    Color top = pressed ? Color.FromArgb(30, 56, 98) : hovered ? Color.FromArgb(50, 90, 154) : Color.FromArgb(38, 70, 122);
                    Color bot = pressed ? Color.FromArgb(24, 46, 82) : hovered ? Color.FromArgb(38, 72, 128) : Color.FromArgb(29, 55, 98);
                    borderCol = hovered ? Color.FromArgb(125, 178, 255) : Color.FromArgb(88, 146, 238);
                    using (var grad = new LinearGradientBrush(rect, top, bot, LinearGradientMode.Vertical))
                        e.Graphics.FillPath(grad, path);
                    using (var pen = new Pen(borderCol, 1.3F)) e.Graphics.DrawPath(pen, path);
                    textCol = Color.FromArgb(245, 250, 255);
                } else if (Variant == ButtonVariant.HighContrastNeutral) {
                    Color fillCol = pressed ? Color.FromArgb(32, 42, 64) : hovered ? Color.FromArgb(54, 70, 102) : Color.FromArgb(41, 54, 80);
                    borderCol = hovered ? Color.FromArgb(118, 146, 196) : Color.FromArgb(84, 106, 146);
                    using (var fill = new SolidBrush(fillCol)) e.Graphics.FillPath(fill, path);
                    using (var pen = new Pen(borderCol, 1.25F)) e.Graphics.DrawPath(pen, path);
                    textCol = Color.FromArgb(244, 247, 252);
                } else if (Variant == ButtonVariant.DangerIcon) {
                    Color fillCol = hovered ? Theme.DangerHoverBg : Theme.SecondaryBg;
                    borderCol = hovered ? Theme.DangerHoverBorder : Theme.SecondaryBorder;
                    using (var fill = new SolidBrush(fillCol)) e.Graphics.FillPath(fill, path);
                    using (var pen = new Pen(borderCol, 1F)) e.Graphics.DrawPath(pen, path);
                    textCol = hovered ? Theme.DangerText : Theme.TextSecondary;
                } else if (Variant == ButtonVariant.Ghost) {
                    if (hovered) {
                        using (var fill = new SolidBrush(Theme.SecondaryBg)) e.Graphics.FillPath(fill, path);
                        using (var pen = new Pen(Theme.SecondaryBorder, 1F)) e.Graphics.DrawPath(pen, path);
                    }
                    textCol = hovered ? Theme.TextPrimary : Theme.TextSecondary;
                } else {
                    Color fillCol = pressed ? Theme.InputBg : hovered ? Theme.SecondaryHover : Theme.SecondaryBg;
                    borderCol = hovered ? Theme.InputBorderHover : Theme.SecondaryBorder;
                    using (var fill = new SolidBrush(fillCol)) e.Graphics.FillPath(fill, path);
                    using (var pen = new Pen(borderCol, 1F)) e.Graphics.DrawPath(pen, path);
                    textCol = Theme.TextPrimary;
                }
            }

            if (DrawDownloadIcon) {
                Size textSize = TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, TextFormatFlags.NoPadding);
                int iconSize = UiScale.S(12), gap = UiScale.S(7);
                int totalW = iconSize + gap + textSize.Width;
                int startX = Math.Max(UiScale.S(10), (Width - totalW) / 2);
                int cy = Height / 2;
                using (var pen = new Pen(textCol, Math.Max(1.45F, 1.45F * UiScale.Factor))) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    int ix = startX + iconSize / 2;
                    e.Graphics.DrawLine(pen, ix, cy - UiScale.S(5), ix, cy + UiScale.S(2));
                    e.Graphics.DrawLines(pen, new[] { new Point(ix - UiScale.S(3), cy - UiScale.S(1)), new Point(ix, cy + UiScale.S(2)), new Point(ix + UiScale.S(3), cy - UiScale.S(1)) });
                    e.Graphics.DrawLine(pen, ix - UiScale.S(4), cy + UiScale.S(5), ix + UiScale.S(4), cy + UiScale.S(5));
                }
                var textRect = new Rectangle(startX + iconSize + gap, 0, Math.Max(0, Width - (startX + iconSize + gap) - UiScale.S(6)), Height);
                TextRenderer.DrawText(e.Graphics, Text, Font, textRect, textCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            } else if (DrawFolderIcon) {
                Size textSize = TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, TextFormatFlags.NoPadding);
                int iconW = UiScale.S(14), gap = UiScale.S(7);
                int totalW = iconW + gap + textSize.Width;
                int startX = Math.Max(UiScale.S(10), (Width - totalW) / 2);
                int cy = Height / 2;
                using (var pen = new Pen(Color.FromArgb(147, 197, 253), Math.Max(1.4F, 1.35F * UiScale.Factor))) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    int x0 = startX, y0 = cy - UiScale.S(4), w = UiScale.S(13), h = UiScale.S(9);
                    e.Graphics.DrawLines(pen, new[] {
                        new Point(x0, y0 + UiScale.S(2)),
                        new Point(x0, y0),
                        new Point(x0 + UiScale.S(5), y0),
                        new Point(x0 + UiScale.S(6), y0 + UiScale.S(2)),
                        new Point(x0 + w, y0 + UiScale.S(2)),
                        new Point(x0 + w, y0 + h),
                        new Point(x0, y0 + h),
                        new Point(x0, y0 + UiScale.S(2))
                    });
                }
                var textRect = new Rectangle(startX + iconW + gap, 0, Math.Max(0, Width - (startX + iconW + gap) - UiScale.S(6)), Height);
                TextRenderer.DrawText(e.Graphics, Text, Font, textRect, textCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            } else if (visualMuted && DrawCheckWhenMuted) {
                Size textSize = TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, TextFormatFlags.NoPadding);
                int iconW = UiScale.S(12), gap = UiScale.S(6);
                int totalW = iconW + gap + textSize.Width;
                int startX = Math.Max(UiScale.S(8), (Width - totalW) / 2);
                int cy = Height / 2;
                using (var pen = new Pen(Color.FromArgb(64, 150, 118), Math.Max(1.7F, 1.6F * UiScale.Factor))) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(pen, new[] {
                        new Point(startX + UiScale.S(1), cy),
                        new Point(startX + UiScale.S(4), cy + UiScale.S(3)),
                        new Point(startX + UiScale.S(10), cy - UiScale.S(3))
                    });
                }
                var textRect = new Rectangle(startX + iconW + gap, 0, Math.Max(0, Width - (startX + iconW + gap) - UiScale.S(6)), Height);
                TextRenderer.DrawText(e.Graphics, Text, Font, textRect, textCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            } else {
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    internal sealed class ModernSelect : Control
    {
        public sealed class ItemCollection
        {
            readonly ModernSelect owner;
            readonly List<object> list = new List<object>();

            internal ItemCollection(ModernSelect owner) { this.owner = owner; }
            public int Count { get { return list.Count; } }
            public object this[int index] { get { return list[index]; } }

            public void Clear()
            {
                list.Clear();
                owner.selectedIndex = -1;
                if (!owner.updating) owner.Invalidate();
            }

            public void Add(object item)
            {
                list.Add(item);
                if (!owner.updating) owner.Invalidate();
            }

            public void AddRange(object[] items)
            {
                if (items != null) list.AddRange(items);
                if (!owner.updating) owner.Invalidate();
            }
        }

        readonly ItemCollection items;
        int selectedIndex = -1;
        bool hovered, updating;
        SelectPopup popup;
        DateTime lastPopupCloseUtc = DateTime.MinValue;

        public bool ShowGlobeIcon;
        public int CornerRadius = 8;
        public event EventHandler SelectedIndexChanged;

        public ModernSelect()
        {
            items = new ItemCollection(this);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Height = UiScale.S(36);
            Font = UiScale.Font(10F);
            Cursor = Cursors.Hand;
            BackColor = Theme.InputBg;
            ForeColor = Theme.TextPrimary;
        }

        public ItemCollection Items { get { return items; } }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set {
                int clamped = value < 0 ? -1 : Math.Min(items.Count - 1, value);
                if (selectedIndex == clamped) return;
                selectedIndex = clamped;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex] : null; }
        }

        public bool DroppedDown
        {
            get { return popup != null && !popup.IsDisposed && popup.Visible; }
            set {
                if (value) OpenPopup();
                else ClosePopup();
            }
        }

        public void BeginUpdate() { updating = true; }
        public void EndUpdate() { updating = false; Invalidate(); }

        void OpenPopup()
        {
            if (!Enabled || items.Count == 0 || DroppedDown) return;
            ClosePopup();
            popup = new SelectPopup(this);
            Point screenPos = PointToScreen(new Point(0, Height + UiScale.S(3)));
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (screenPos.Y + popup.Height > area.Bottom && PointToScreen(Point.Empty).Y - popup.Height - UiScale.S(3) >= area.Top)
                screenPos.Y = PointToScreen(Point.Empty).Y - popup.Height - UiScale.S(3);
            if (screenPos.X + popup.Width > area.Right)
                screenPos.X = Math.Max(area.Left, area.Right - popup.Width);
            popup.Location = screenPos;
            popup.Show();
            Invalidate();
        }

        internal void NotifyPopupClosed()
        {
            lastPopupCloseUtc = DateTime.UtcNow;
            if (!IsDisposed) Invalidate();
        }

        void ClosePopup()
        {
            if (popup != null) {
                var p = popup;
                popup = null;
                if (!p.IsDisposed) {
                    try { p.Hide(); p.Dispose(); } catch { }
                }
                lastPopupCloseUtc = DateTime.UtcNow;
                if (!IsDisposed) Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ClosePopup();
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) ClosePopup(); Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            Focus();
            if (DroppedDown) { ClosePopup(); return; }
            if ((DateTime.UtcNow - lastPopupCloseUtc).TotalMilliseconds < 180) return;
            OpenPopup();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!Enabled || items.Count == 0 || DroppedDown) return;
            int next = selectedIndex + (e.Delta < 0 ? 1 : -1);
            if (next >= 0 && next < items.Count) SelectedIndex = next;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode) {
                case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right:
                    return true;
                default:
                    return base.IsInputKey(keyData);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || items.Count == 0) return;
            if (e.KeyCode == Keys.Space || (e.Alt && e.KeyCode == Keys.Down) || e.KeyCode == Keys.F4) {
                DroppedDown = !DroppedDown;
                e.Handled = true;
            } else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Left) {
                if (selectedIndex > 0) SelectedIndex = selectedIndex - 1;
                e.Handled = true;
            } else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Right) {
                if (selectedIndex < items.Count - 1) SelectedIndex = selectedIndex + 1;
                e.Handled = true;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Card;
            using (var bg = new SolidBrush(parentBg)) pevent.Graphics.FillRectangle(bg, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintBackground(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            bool open = DroppedDown;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fillCol = !Enabled ? Theme.InputDisabledBg
                : open ? Theme.SecondaryBg
                : hovered ? Color.FromArgb(20, 28, 44)
                : Theme.InputBg;
            Color borderCol = !Enabled ? Theme.SecondaryDisabledBorder
                : open || Focused ? Theme.InputBorderFocus
                : hovered ? Theme.InputBorderHover
                : Theme.InputBorder;

            using (var path = Theme.RoundedRect(rect, UiScale.S(CornerRadius))) {
                using (var fill = new SolidBrush(fillCol)) e.Graphics.FillPath(fill, path);
                using (var pen = new Pen(borderCol, open || Focused ? 1.5F : 1F)) e.Graphics.DrawPath(pen, path);
            }

            int textLeft = UiScale.S(12);
            if (ShowGlobeIcon) {
                int gs = UiScale.S(15);
                DrawGlobe(e.Graphics, UiScale.S(12), (Height - gs) / 2, gs, Enabled ? Theme.Accent : Theme.TextDisabled);
                textLeft = UiScale.S(34);
            }

            string text = selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex].ToString() : "";
            var textRect = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft - UiScale.S(28)), Height);
            TextRenderer.DrawText(e.Graphics, text, Font, textRect, Enabled ? Theme.TextPrimary : Theme.TextDisabled,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            float cx = Width - UiScale.S(15), cy = Height / 2F;
            float arm = 3.2F * UiScale.Factor, drop = 1.7F * UiScale.Factor;
            using (var pen = new Pen(Enabled ? (open ? Theme.Accent : Theme.TextSecondary) : Theme.TextDisabled, Math.Max(1.3F, 1.3F * UiScale.Factor))) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (open)
                    e.Graphics.DrawLines(pen, new[] { new PointF(cx - arm, cy + drop), new PointF(cx, cy - drop), new PointF(cx + arm, cy + drop) });
                else
                    e.Graphics.DrawLines(pen, new[] { new PointF(cx - arm, cy - drop), new PointF(cx, cy + drop), new PointF(cx + arm, cy - drop) });
            }
        }

        static void DrawGlobe(Graphics g, int x, int y, int size, Color color)
        {
            using (var pen = new Pen(color, Math.Max(1.3F, 1.25F * UiScale.Factor))) {
                g.DrawEllipse(pen, x, y, size, size);
                g.DrawEllipse(pen, x + size / 4, y, size / 2, size);
                g.DrawLine(pen, x + 1, y + size / 2, x + size - 1, y + size / 2);
            }
        }

        sealed class SelectPopup : Form
        {
            readonly int rowH = UiScale.S(34);
            readonly int pad = UiScale.S(5);
            readonly ModernSelect owner;
            int hoverIdx;
            bool closing;

            public SelectPopup(ModernSelect owner)
            {
                this.owner = owner;
                hoverIdx = owner.SelectedIndex;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                BackColor = Theme.ComboPopupBg;
                Font = owner.Font;
                DoubleBuffered = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

                int maxTextW = owner.Width;
                for (int i = 0; i < owner.Items.Count; i++) {
                    Size sz = TextRenderer.MeasureText(owner.Items[i].ToString(), Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    maxTextW = Math.Max(maxTextW, sz.Width + UiScale.S(48));
                }
                Size = new Size(maxTextW, pad * 2 + owner.Items.Count * rowH);
            }

            protected override CreateParams CreateParams
            {
                get {
                    var cp = base.CreateParams;
                    cp.ClassStyle |= 0x00020000;
                    return cp;
                }
            }

            void SafeClose()
            {
                if (closing) return;
                closing = true;
                owner.NotifyPopupClosed();
                try { Hide(); Dispose(); } catch { }
            }

            protected override void OnDeactivate(EventArgs e)
            {
                base.OnDeactivate(e);
                SafeClose();
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int idx = (e.Y - pad) / rowH;
                if (idx < 0 || idx >= owner.Items.Count) idx = -1;
                if (hoverIdx != idx) { hoverIdx = idx; Invalidate(); }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                int idx = (e.Y - pad) / rowH;
                if (idx >= 0 && idx < owner.Items.Count) {
                    owner.SelectedIndex = idx;
                    SafeClose();
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Escape) { SafeClose(); e.Handled = true; }
                else if (e.KeyCode == Keys.Up && hoverIdx > 0) { hoverIdx--; Invalidate(); e.Handled = true; }
                else if (e.KeyCode == Keys.Down && hoverIdx < owner.Items.Count - 1) { hoverIdx++; Invalidate(); e.Handled = true; }
                else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) {
                    if (hoverIdx >= 0 && hoverIdx < owner.Items.Count) owner.SelectedIndex = hoverIdx;
                    SafeClose();
                    e.Handled = true;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bg = new SolidBrush(Theme.ComboPopupBg)) e.Graphics.FillRectangle(bg, ClientRectangle);

                for (int i = 0; i < owner.Items.Count; i++) {
                    var rowRect = new Rectangle(pad, pad + i * rowH, Width - pad * 2, rowH);
                    bool isHover = i == hoverIdx;
                    bool isSelected = i == owner.SelectedIndex;
                    if (isHover || isSelected) {
                        using (var path = Theme.RoundedRect(rowRect, UiScale.S(6)))
                        using (var fill = new SolidBrush(isHover ? Theme.ComboPopupHover : Theme.ComboPopupSelected))
                            e.Graphics.FillPath(fill, path);
                    }
                    var textRect = new Rectangle(rowRect.X + UiScale.S(10), rowRect.Y, rowRect.Width - UiScale.S(34), rowRect.Height);
                    TextRenderer.DrawText(e.Graphics, owner.Items[i].ToString(), Font, textRect,
                        isSelected || isHover ? Color.White : Theme.TextPrimary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                    if (isSelected) {
                        int cx = rowRect.Right - UiScale.S(15), cy = rowRect.Y + rowRect.Height / 2;
                        using (var pen = new Pen(Theme.Accent, Math.Max(1.9F, 1.8F * UiScale.Factor))) {
                            pen.StartCap = pen.EndCap = LineCap.Round;
                            pen.LineJoin = LineJoin.Round;
                            e.Graphics.DrawLines(pen, new[] {
                                new Point(cx - UiScale.S(4), cy),
                                new Point(cx - UiScale.S(1), cy + UiScale.S(3)),
                                new Point(cx + UiScale.S(5), cy - UiScale.S(3))
                            });
                        }
                    }
                }

                using (var border = new Pen(Theme.ComboPopupBorder, 1F))
                    e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    internal sealed class ModernProgressBar : Control
    {
        readonly Timer marqueeTimer;
        int val;
        bool indeterminate;
        float marqueePos;

        public ModernProgressBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = UiScale.S(8);
            marqueeTimer = new Timer { Interval = 28 };
            marqueeTimer.Tick += delegate {
                marqueePos += 0.032F;
                if (marqueePos > 1.35F) marqueePos = -0.35F;
                Invalidate();
            };
        }

        public int Value
        {
            get { return val; }
            set {
                int clamped = Math.Min(100, Math.Max(0, value));
                if (val == clamped && !indeterminate) return;
                val = clamped;
                Invalidate();
            }
        }

        public bool Indeterminate
        {
            get { return indeterminate; }
            set {
                if (indeterminate == value) return;
                indeterminate = value;
                if (indeterminate) { marqueePos = -0.35F; marqueeTimer.Start(); }
                else marqueeTimer.Stop();
                Invalidate();
            }
        }

        public Color BarColorStart = Theme.PrimaryTop;
        public Color BarColorEnd = Theme.Accent;

        protected override void Dispose(bool disposing)
        {
            if (disposing) marqueeTimer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Card;
            using (var bg = new SolidBrush(parentBg)) e.Graphics.FillRectangle(bg, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            int h = Math.Min(Height, UiScale.S(8));
            int y = (Height - h) / 2;
            var track = new Rectangle(0, y, Math.Max(2, Width - 1), h);
            int rad = Math.Max(1, h / 2);

            using (var trackPath = Theme.RoundedRect(track, rad)) {
                using (var trackFill = new SolidBrush(Color.FromArgb(26, 35, 54)))
                    e.Graphics.FillPath(trackFill, trackPath);

                e.Graphics.SetClip(trackPath);
                if (indeterminate) {
                    int segW = Math.Max(UiScale.S(48), Width / 3);
                    int segX = (int)(marqueePos * Width);
                    var seg = new Rectangle(segX, y, segW, h);
                    using (var segPath = Theme.RoundedRect(seg, rad))
                    using (var grad = new LinearGradientBrush(seg, BarColorStart, BarColorEnd, LinearGradientMode.Horizontal))
                        e.Graphics.FillPath(grad, segPath);
                } else if (val > 0) {
                    int fillW = Math.Max(h, (int)Math.Round(track.Width * (val / 100.0)));
                    var barRect = new Rectangle(0, y, Math.Min(track.Width, fillW), h);
                    using (var barPath = Theme.RoundedRect(barRect, rad))
                    using (var grad = new LinearGradientBrush(new Rectangle(0, y, Math.Max(2, track.Width), h), BarColorStart, BarColorEnd, LinearGradientMode.Horizontal))
                        e.Graphics.FillPath(grad, barPath);
                }
                e.Graphics.ResetClip();
            }
        }
    }

    internal sealed class PillBadge : Control
    {
        public Color FillColor = Theme.NeutralPillBg;
        public Color BorderColor = Theme.NeutralPillBorder;
        public Color TextColor = Theme.TextSecondary;
        public int HorizontalPadding = 11;

        public PillBadge()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = UiScale.Font(8.5F, FontStyle.Bold);
            Height = UiScale.S(24);
        }

        public void SetStyle(string text, Color fill, Color border, Color textColor)
        {
            Text = text ?? "";
            FillColor = fill;
            BorderColor = border;
            TextColor = textColor;
            ResizeToFit();
            Invalidate();
        }

        public void ResizeToFit()
        {
            Size measured = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Width = Math.Max(UiScale.S(28), measured.Width + UiScale.S(HorizontalPadding) * 2 + UiScale.S(4));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Card;
            using (var bg = new SolidBrush(parentBg)) e.Graphics.FillRectangle(bg, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Math.Max(2, Width - 1), Math.Max(2, Height - 1));
            using (var path = Theme.RoundedRect(rect, Height / 2)) {
                using (var fill = new SolidBrush(FillColor)) e.Graphics.FillPath(fill, path);
                using (var pen = new Pen(BorderColor, 1F)) e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class AppLogoBadge : Control
    {
        public AppLogoBadge()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new Size(UiScale.S(46), UiScale.S(46));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            using (var bg = new SolidBrush(parentBg)) e.Graphics.FillRectangle(bg, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = Theme.RoundedRect(rect, UiScale.S(12))) {
                using (var grad = new LinearGradientBrush(rect, Color.FromArgb(79, 140, 255), Color.FromArgb(79, 70, 229), 45F))
                    e.Graphics.FillPath(grad, path);
                using (var sheen = new Pen(Color.FromArgb(80, 255, 255, 255), 1F))
                    e.Graphics.DrawPath(sheen, path);
            }
            float cx = Width / 2F;
            using (var pen = new Pen(Color.White, Math.Max(1.8F, 1.8F * UiScale.Factor))) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float arm = 4.2F * UiScale.Factor;
                float tray = 7.0F * UiScale.Factor;
                e.Graphics.DrawLine(pen, cx, UiScale.S(14), cx, UiScale.S(25));
                e.Graphics.DrawLines(pen, new[] { new PointF(cx - arm, UiScale.S(21)), new PointF(cx, UiScale.S(25.5F > 0 ? 25 : 25)), new PointF(cx + arm, UiScale.S(21)) });
                e.Graphics.DrawLines(pen, new[] { new PointF(cx - tray, UiScale.S(29)), new PointF(cx - tray, UiScale.S(32)), new PointF(cx + tray, UiScale.S(32)), new PointF(cx + tray, UiScale.S(29)) });
            }
        }
    }

    internal sealed class SmartUrlBox : TextBox
    {
        const int WM_PAINT = 0x000F;
        const int WM_PASTE = 0x0302;
        const int WM_PRINTCLIENT = 0x0318;
        const int EM_SETLIMITTEXT = 0x00C5;
        static readonly Regex LineBreakRegex = new Regex(@"[\r\n\t]+", RegexOptions.Compiled);
        static readonly Regex InvisibleRegex = new Regex(@"[\u200B-\u200D\uFEFF]", RegexOptions.Compiled);

        string placeholder = "";

        public SmartUrlBox()
        {
            MaxLength = 0;
            AllowDrop = true;
        }

        public string Placeholder
        {
            get { return placeholder; }
            set { placeholder = value ?? ""; Invalidate(); }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SendMessage(Handle, EM_SETLIMITTEXT, (IntPtr)262144, IntPtr.Zero);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        public static string NormalizePastedText(string raw)
        {
            if (String.IsNullOrEmpty(raw)) return "";
            string cleaned = InvisibleRegex.Replace(raw, "");
            return LineBreakRegex.Replace(cleaned, " ").Trim();
        }

        public void PasteNormalized(string raw, bool replaceAll)
        {
            string clean = NormalizePastedText(raw);
            if (clean.Length == 0) return;
            if (replaceAll) {
                Text = clean;
                SelectionStart = TextLength;
                return;
            }
            int start = SelectionStart;
            string current = Text;
            string before = current.Substring(0, start);
            string after = current.Substring(start + SelectionLength);
            Text = before + clean + after;
            SelectionStart = before.Length + clean.Length;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_PASTE && Enabled && !ReadOnly) {
                try {
                    if (Clipboard.ContainsText()) {
                        PasteNormalized(Clipboard.GetText(), false);
                        return;
                    }
                } catch { }
            }
            base.WndProc(ref m);
            if ((m.Msg == WM_PAINT || m.Msg == WM_PRINTCLIENT) && TextLength == 0 && !Focused && placeholder.Length > 0) {
                try {
                    if (m.Msg == WM_PRINTCLIENT && m.WParam != IntPtr.Zero) {
                        using (var g = Graphics.FromHdc(m.WParam)) DrawPlaceholder(g);
                    } else {
                        using (var g = Graphics.FromHwnd(Handle)) DrawPlaceholder(g);
                    }
                } catch { }
            }
        }

        void DrawPlaceholder(Graphics g)
        {
            var rect = new Rectangle(0, 0, Width, Height);
            TextRenderer.DrawText(g, placeholder, Font, rect, Color.FromArgb(124, 141, 166), BackColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        protected override void OnDragEnter(DragEventArgs drgevent)
        {
            if (Enabled && !ReadOnly && drgevent.Data != null &&
                (drgevent.Data.GetDataPresent(DataFormats.UnicodeText) || drgevent.Data.GetDataPresent(DataFormats.Text)))
                drgevent.Effect = DragDropEffects.Copy;
            else
                drgevent.Effect = DragDropEffects.None;
            base.OnDragEnter(drgevent);
        }

        protected override void OnDragDrop(DragEventArgs drgevent)
        {
            if (Enabled && !ReadOnly && drgevent.Data != null) {
                try {
                    string text = drgevent.Data.GetDataPresent(DataFormats.UnicodeText)
                        ? drgevent.Data.GetData(DataFormats.UnicodeText) as string
                        : drgevent.Data.GetData(DataFormats.Text) as string;
                    if (!String.IsNullOrWhiteSpace(text)) {
                        if (String.IsNullOrWhiteSpace(Text)) PasteNormalized(text, true);
                        else {
                            SelectionStart = TextLength;
                            SelectionLength = 0;
                            PasteNormalized(" " + text, false);
                        }
                    }
                } catch { }
            }
            base.OnDragDrop(drgevent);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }

    internal enum TaskbarProgressState
    {
        NoProgress = 0,
        Indeterminate = 1,
        Normal = 2,
        Error = 4,
        Paused = 8
    }

    internal sealed class TaskbarProgress
    {
        readonly ITaskbarList3 instance;

        public TaskbarProgress()
        {
            try {
                instance = (ITaskbarList3)new TaskbarInstance();
                instance.HrInit();
            } catch {
                instance = null;
            }
        }

        public void SetState(Form form, TaskbarProgressState state)
        {
            if (instance == null || form == null || !form.IsHandleCreated || form.IsDisposed) return;
            try { instance.SetProgressState(form.Handle, state); } catch { }
        }

        public void SetValue(Form form, ulong value, ulong max)
        {
            if (instance == null || form == null || !form.IsHandleCreated || form.IsDisposed) return;
            try { instance.SetProgressValue(form.Handle, value, max); } catch { }
        }

        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
        class TaskbarInstance { }

        [ComImport, Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList3
        {
            [PreserveSig] void HrInit();
            [PreserveSig] void AddTab(IntPtr hwnd);
            [PreserveSig] void DeleteTab(IntPtr hwnd);
            [PreserveSig] void ActivateTab(IntPtr hwnd);
            [PreserveSig] void SetActiveAlt(IntPtr hwnd);
            [PreserveSig] void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fFullscreen);
            [PreserveSig] void SetProgressValue(IntPtr hwnd, ulong ullCompleted, ulong ullTotal);
            [PreserveSig] void SetProgressState(IntPtr hwnd, TaskbarProgressState tbpFlags);
        }
    }
}
