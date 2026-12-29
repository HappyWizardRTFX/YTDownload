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
        public bool DrawChevron;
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
                Cursor = Cursors.Hand;
                TabStop = true;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (Enabled && mevent.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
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
                if (!Enabled) {
                    Color disBg = Variant == ButtonVariant.Ghost ? Color.Transparent : Theme.SecondaryDisabledBg;
                    if (disBg != Color.Transparent)
                        using (var fill = new SolidBrush(disBg)) e.Graphics.FillPath(fill, path);
                    if (Variant != ButtonVariant.Ghost)
                        using (var pen = new Pen(Theme.SecondaryDisabledBorder, 1F)) e.Graphics.DrawPath(pen, path);
                    textCol = Theme.TextDisabled;
                } else if (visualMuted) {
                    Color mutedBg = Variant == ButtonVariant.Ghost ? Color.Transparent
                        : (pressed ? Theme.InputBg : hovered ? Theme.SecondaryHover : Theme.SecondaryDisabledBg);
                    Color mutedBorder = hovered ? Theme.InputBorderHover : Theme.SecondaryDisabledBorder;
                    if (mutedBg != Color.Transparent)
                        using (var fill = new SolidBrush(mutedBg)) e.Graphics.FillPath(fill, path);
                    if (Variant != ButtonVariant.Ghost)
                        using (var pen = new Pen(mutedBorder, 1F)) e.Graphics.DrawPath(pen, path);
                    textCol = hovered ? Theme.TextPrimary : Theme.TextMuted;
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
                bool hasText = !String.IsNullOrEmpty(Text);
                Size textSize = hasText ? TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, TextFormatFlags.NoPadding) : Size.Empty;
                int iconSize = UiScale.S(12), gap = hasText ? UiScale.S(7) : 0;
                int totalW = iconSize + gap + textSize.Width;
                int startX = Math.Max(UiScale.S(6), (Width - totalW) / 2);
                int cy = Height / 2;
                using (var pen = new Pen(textCol, Math.Max(1.45F, 1.45F * UiScale.Factor))) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    int ix = startX + iconSize / 2;
                    e.Graphics.DrawLine(pen, ix, cy - UiScale.S(5), ix, cy + UiScale.S(2));
                    e.Graphics.DrawLines(pen, new[] { new Point(ix - UiScale.S(3), cy - UiScale.S(1)), new Point(ix, cy + UiScale.S(2)), new Point(ix + UiScale.S(3), cy - UiScale.S(1)) });
                    e.Graphics.DrawLine(pen, ix - UiScale.S(4), cy + UiScale.S(5), ix + UiScale.S(4), cy + UiScale.S(5));
                }
                if (hasText) {
                    var textRect = new Rectangle(startX + iconSize + gap, 0, Math.Max(0, Width - (startX + iconSize + gap) - UiScale.S(6)), Height);
                    TextRenderer.DrawText(e.Graphics, Text, Font, textRect, textCol,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            } else if (DrawFolderIcon) {
                bool hasText = !String.IsNullOrEmpty(Text);
                Size textSize = hasText ? TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, TextFormatFlags.NoPadding) : Size.Empty;
                int iconW = UiScale.S(13), gap = hasText ? UiScale.S(7) : 0;
                int totalW = iconW + gap + textSize.Width;
                int startX = hasText ? Math.Max(UiScale.S(10), (Width - totalW) / 2) : (Width - iconW) / 2;
                int cy = Height / 2;
                Color folderStroke = !Enabled ? Theme.TextDisabled
                    : Variant == ButtonVariant.SoftAccent ? Theme.Accent
                    : Color.FromArgb(147, 197, 253);
                using (var pen = new Pen(folderStroke, Math.Max(1.4F, 1.35F * UiScale.Factor))) {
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
                if (hasText) {
                    var textRect = new Rectangle(startX + iconW + gap, 0, Math.Max(0, Width - (startX + iconW + gap) - UiScale.S(6)), Height);
                    TextRenderer.DrawText(e.Graphics, Text, Font, textRect, textCol,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            } else if (DrawChevron) {
                var textRect = new Rectangle(UiScale.S(9), 0, Math.Max(0, Width - UiScale.S(26)), Height);
                TextRenderer.DrawText(e.Graphics, Text, Font, textRect, textCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                float cx = Width - UiScale.S(12), cy = Height / 2F;
                float arm = 2.8F * UiScale.Factor, drop = 1.5F * UiScale.Factor;
                Color chevCol = !Enabled ? Theme.TextDisabled : (Variant == ButtonVariant.SoftAccent ? Theme.Accent : Theme.TextSecondary);
                using (var pen = new Pen(chevCol, Math.Max(1.3F, 1.25F * UiScale.Factor))) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(pen, new[] { new PointF(cx - arm, cy - drop), new PointF(cx, cy + drop), new PointF(cx + arm, cy - drop) });
                }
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

    internal sealed class DarkMenuPopup : Form
    {
        readonly int rowH = UiScale.S(32);
        readonly int pad = UiScale.S(5);
        readonly IList<string> items;
        readonly int selectedIdx;
        readonly Action<int> onPick;
        int hoverIdx;
        bool closing;

        DarkMenuPopup(IList<string> options, int selectedIndex, Font font, int minWidth, Action<int> callback)
        {
            items = options;
            selectedIdx = selectedIndex;
            hoverIdx = selectedIndex;
            onPick = callback;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.ComboPopupBg;
            Font = font;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            int maxTextW = Math.Max(UiScale.S(140), minWidth);
            for (int i = 0; i < items.Count; i++) {
                Size sz = TextRenderer.MeasureText(items[i], Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                maxTextW = Math.Max(maxTextW, sz.Width + UiScale.S(46));
            }
            Size = new Size(maxTextW, pad * 2 + items.Count * rowH);
        }

        public static void Show(Control anchor, Rectangle anchorBounds, IList<string> options, int selectedIndex, Action<int> onSelected)
        {
            if (anchor == null || anchor.IsDisposed || options == null || options.Count == 0) return;
            var popup = new DarkMenuPopup(options, selectedIndex, UiScale.Font(9.2F), anchorBounds.Width, onSelected);
            Point screenBelow = anchor.PointToScreen(new Point(anchorBounds.Left, anchorBounds.Bottom + UiScale.S(3)));
            Point screenAbove = anchor.PointToScreen(new Point(anchorBounds.Left, anchorBounds.Top - popup.Height - UiScale.S(3)));
            Rectangle area = Screen.FromControl(anchor).WorkingArea;
            Point pos = screenBelow;
            if (pos.Y + popup.Height > area.Bottom && screenAbove.Y >= area.Top) pos.Y = screenAbove.Y;
            if (pos.X + popup.Width > area.Right) pos.X = Math.Max(area.Left, area.Right - popup.Width);
            popup.Location = pos;
            popup.Show();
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
            if (idx < 0 || idx >= items.Count) idx = -1;
            if (hoverIdx != idx) { hoverIdx = idx; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = (e.Y - pad) / rowH;
            if (idx >= 0 && idx < items.Count) {
                var cb = onPick;
                SafeClose();
                if (cb != null) cb(idx);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { SafeClose(); e.Handled = true; }
            else if (e.KeyCode == Keys.Up && hoverIdx > 0) { hoverIdx--; Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down && hoverIdx < items.Count - 1) { hoverIdx++; Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) {
                int picked = hoverIdx;
                var cb = onPick;
                SafeClose();
                if (picked >= 0 && picked < items.Count && cb != null) cb(picked);
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Theme.ComboPopupBg)) e.Graphics.FillRectangle(bg, ClientRectangle);

            for (int i = 0; i < items.Count; i++) {
                var rowRect = new Rectangle(pad, pad + i * rowH, Width - pad * 2, rowH);
                bool isHover = i == hoverIdx;
                bool isSelected = i == selectedIdx;
                if (isHover || isSelected) {
                    using (var path = Theme.RoundedRect(rowRect, UiScale.S(6)))
                    using (var fill = new SolidBrush(isHover ? Theme.ComboPopupHover : Theme.ComboPopupSelected))
                        e.Graphics.FillPath(fill, path);
                }
                var textRect = new Rectangle(rowRect.X + UiScale.S(10), rowRect.Y, rowRect.Width - UiScale.S(32), rowRect.Height);
                TextRenderer.DrawText(e.Graphics, items[i], Font, textRect,
                    isSelected || isHover ? Color.White : Theme.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                if (isSelected) {
                    int cx = rowRect.Right - UiScale.S(14), cy = rowRect.Y + rowRect.Height / 2;
                    using (var pen = new Pen(Theme.Accent, Math.Max(1.8F, 1.75F * UiScale.Factor))) {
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

    internal enum QueueItemState
    {
        Pending,
        Downloading,
        Completed,
        Failed,
        Cancelled
    }

    internal sealed class QueuedDownloadItem
    {
        public string Id;
        public string Url;
        public string DisplayTitle;
        public string Folder;
        public int QualityIndex; // 0=Best 4K/8K, 1=1080p, 2=720p, 3=480p, 4=Audio only
        public ExportFormat VideoFormat;
        public ExportFormat AudioFormat;
        public bool NoAudio;
        public bool ForResolve;
        public CompressionMode Compression;
        public ChannelTabScope ChannelScope;
        public string CustomName;
        public bool ReplaceTitle;
        public QueueItemState State;
        public int ProgressPercent = -1;
        public string SavedFile;
        public string ErrorText;

        public ExportFormat EffectiveFormat
        {
            get { return QualityIndex == 4 ? AudioFormat : VideoFormat; }
        }

        public int EffectiveHeight
        {
            get { return new[] { 0, 1080, 720, 480, 0 }[Math.Max(0, Math.Min(4, QualityIndex))]; }
        }

        public bool EffectiveNoAudio
        {
            get { return !Engine.IsAudio(EffectiveFormat) && NoAudio; }
        }

        public CompressionMode EffectiveCompression
        {
            get { return Engine.IsAudio(EffectiveFormat) ? CompressionMode.None : Compression; }
        }
    }

    internal sealed class DownloadQueueView : Control
    {
        public static int RowStepHeight { get { return UiScale.S(34); } }
        readonly int rowH = UiScale.S(30);
        readonly int rowGap = UiScale.S(4);

        readonly List<QueuedDownloadItem> items = new List<QueuedDownloadItem>();
        readonly Font titleFont = UiScale.Font(8.7F, FontStyle.Bold);
        readonly Font pillFont = UiScale.Font(7.6F, FontStyle.Bold);
        readonly Font btnFont = UiScale.Font(8.0F, FontStyle.Bold);
        readonly ToolTip tip = new ToolTip { InitialDelay = 220, AutoPopDelay = 10000 };

        int scrollY;
        int hoverRow = -1;
        int hoverZone = 0; // 0=row, 1=quality, 2=folder, 3=remove, 4=retry-pill
        string defaultFolder = "";
        string lastTip = "";

        public event Action<QueuedDownloadItem, Rectangle> QualityClicked;
        public event Action<QueuedDownloadItem, Rectangle> FolderClicked;
        public event Action<QueuedDownloadItem> RemoveClicked;
        public event Action<QueuedDownloadItem> RetryClicked;

        public DownloadQueueView()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { titleFont.Dispose(); pillFont.Dispose(); btnFont.Dispose(); tip.Dispose(); }
            base.Dispose(disposing);
        }

        public void SetItems(IList<QueuedDownloadItem> source, string currentDefaultFolder)
        {
            defaultFolder = currentDefaultFolder ?? "";
            items.Clear();
            if (source != null) items.AddRange(source);
            ClampScroll();
            Invalidate();
        }

        int MaxScroll
        {
            get {
                int contentH = items.Count * (rowH + rowGap);
                return Math.Max(0, contentH - Height);
            }
        }

        void ClampScroll()
        {
            if (scrollY > MaxScroll) scrollY = MaxScroll;
            if (scrollY < 0) scrollY = 0;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScroll <= 0) return;
            scrollY -= Math.Sign(e.Delta) * (rowH + rowGap);
            ClampScroll();
            Invalidate();
        }

        Rectangle RowRect(int idx)
        {
            return new Rectangle(0, idx * (rowH + rowGap) - scrollY, Math.Max(40, Width - 1), rowH);
        }

        static Rectangle RemoveRect(Rectangle row)
        {
            int s = UiScale.S(22);
            return new Rectangle(row.Right - s - UiScale.S(5), row.Y + (row.Height - s) / 2, s, s);
        }

        static Rectangle FolderRect(Rectangle row)
        {
            var rem = RemoveRect(row);
            int w = UiScale.S(122), h = UiScale.S(22);
            return new Rectangle(rem.Left - w - UiScale.S(5), row.Y + (row.Height - h) / 2, w, h);
        }

        static Rectangle PillRect(Rectangle row)
        {
            int pillW = UiScale.S(78), pillH = UiScale.S(20);
            return new Rectangle(row.X + UiScale.S(6), row.Y + (row.Height - pillH) / 2, pillW, pillH);
        }

        static Rectangle QualityRect(Rectangle row)
        {
            var fld = FolderRect(row);
            int w = UiScale.S(68), h = UiScale.S(22);
            return new Rectangle(fld.Left - w - UiScale.S(5), row.Y + (row.Height - h) / 2, w, h);
        }

        static string FolderLeaf(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return "Folder";
            string trimmed = path.TrimEnd('\\', '/');
            int slash = trimmed.LastIndexOfAny(new[] { '\\', '/' });
            string leaf = slash >= 0 ? trimmed.Substring(slash + 1) : trimmed;
            return leaf.Length > 0 ? leaf : trimmed;
        }

        bool IsCustomFolder(QueuedDownloadItem it)
        {
            if (String.IsNullOrWhiteSpace(it.Folder) || String.IsNullOrWhiteSpace(defaultFolder)) return false;
            return !String.Equals(it.Folder.TrimEnd('\\', '/'), defaultFolder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int rIdx = -1, zone = 0;
            for (int i = 0; i < items.Count; i++) {
                var rr = RowRect(i);
                if (rr.Contains(e.Location)) {
                    rIdx = i;
                    var it = items[i];
                    bool editable = it.State == QueueItemState.Pending || it.State == QueueItemState.Failed;
                    if (RemoveRect(rr).Contains(e.Location)) zone = 3;
                    else if ((editable || it.State == QueueItemState.Completed) && FolderRect(rr).Contains(e.Location)) zone = 2;
                    else if (editable && QualityRect(rr).Contains(e.Location)) zone = 1;
                    else if (it.State == QueueItemState.Failed && PillRect(rr).Contains(e.Location)) zone = 4;
                    break;
                }
            }
            if (rIdx != hoverRow || zone != hoverZone) {
                hoverRow = rIdx;
                hoverZone = zone;
                Cursor = zone > 0 ? Cursors.Hand : Cursors.Default;
                string nextTip = "";
                if (rIdx >= 0) {
                    var it = items[rIdx];
                    if (zone == 1) nextTip = Loc.T("tip.queue_quality");
                    else if (zone == 2) nextTip = Loc.F(it.State == QueueItemState.Completed ? "tip.queue_folder_open" : "tip.queue_folder", it.Folder);
                    else if (zone == 3) nextTip = Loc.T(it.State == QueueItemState.Downloading ? "tip.queue_skip" : "tip.queue_remove");
                    else if (zone == 4) nextTip = Loc.F("tip.queue_retry", String.IsNullOrWhiteSpace(it.ErrorText) ? Loc.T("queue.state_failed") : it.ErrorText);
                    else {
                        nextTip = (String.IsNullOrEmpty(it.DisplayTitle) ? it.Url : it.DisplayTitle + "\r\n" + it.Url) + "\r\n→ " + it.Folder;
                        if (it.State == QueueItemState.Failed && !String.IsNullOrWhiteSpace(it.ErrorText))
                            nextTip += "\r\n! " + it.ErrorText;
                    }
                }
                if (nextTip != lastTip) {
                    lastTip = nextTip;
                    tip.SetToolTip(this, nextTip);
                }
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverRow >= 0 || hoverZone != 0) {
                hoverRow = -1;
                hoverZone = 0;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || hoverRow < 0 || hoverRow >= items.Count) return;
            var it = items[hoverRow];
            var rr = RowRect(hoverRow);
            bool editable = it.State == QueueItemState.Pending || it.State == QueueItemState.Failed;
            if (hoverZone == 1 && editable) {
                if (QualityClicked != null) QualityClicked(it, QualityRect(rr));
            } else if (hoverZone == 2 && (editable || it.State == QueueItemState.Completed)) {
                if (FolderClicked != null) FolderClicked(it, FolderRect(rr));
            } else if (hoverZone == 3) {
                if (RemoveClicked != null) RemoveClicked(it);
            } else if (hoverZone == 4 && it.State == QueueItemState.Failed) {
                if (RetryClicked != null) RetryClicked(it);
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

            for (int i = 0; i < items.Count; i++) {
                var row = RowRect(i);
                if (row.Bottom < 0 || row.Top > Height) continue;
                var it = items[i];
                bool isRowHover = i == hoverRow;

                Color rowFill = it.State == QueueItemState.Downloading ? Color.FromArgb(18, 30, 52)
                    : isRowHover ? Color.FromArgb(17, 23, 37)
                    : Theme.InputBg;
                Color rowBorder = it.State == QueueItemState.Downloading ? Theme.SoftAccentBorder
                    : isRowHover ? Theme.InputBorderHover
                    : Theme.InputBorder;

                using (var path = Theme.RoundedRect(row, UiScale.S(7))) {
                    using (var fill = new SolidBrush(rowFill)) e.Graphics.FillPath(fill, path);
                    using (var pen = new Pen(rowBorder, 1F)) e.Graphics.DrawPath(pen, path);
                }

                // 1. Left Status Badge
                var pillRect = PillRect(row);
                int pillH = pillRect.Height;
                Color pBg, pBorder, pText;
                string pLabel;
                switch (it.State) {
                    case QueueItemState.Downloading:
                        pBg = Theme.SoftAccentBg; pBorder = Theme.SoftAccentBorder; pText = Theme.Accent;
                        pLabel = it.ProgressPercent >= 0 ? ("● " + it.ProgressPercent + "%") : ("● " + Loc.T("queue.state_active"));
                        break;
                    case QueueItemState.Completed:
                        pBg = Theme.SuccessBg; pBorder = Theme.SuccessBorder; pText = Theme.SuccessText;
                        pLabel = "✓ " + Loc.T("queue.state_done");
                        break;
                    case QueueItemState.Failed:
                        bool retryHover = isRowHover && hoverZone == 4;
                        pBg = retryHover ? Theme.SoftAccentBg : Theme.DangerHoverBg;
                        pBorder = retryHover ? Theme.InputBorderFocus : Theme.DangerHoverBorder;
                        pText = retryHover ? Theme.Accent : Theme.DangerText;
                        pLabel = retryHover ? ("↻ " + Loc.T("queue.state_retry")) : ("! " + Loc.T("queue.state_failed"));
                        break;
                    case QueueItemState.Cancelled:
                        pBg = Theme.NeutralPillBg; pBorder = Theme.NeutralPillBorder; pText = Theme.TextMuted;
                        pLabel = Loc.T("queue.state_cancelled");
                        break;
                    default:
                        pBg = Theme.NeutralPillBg; pBorder = Theme.NeutralPillBorder; pText = Theme.TextSecondary;
                        pLabel = "#" + (i + 1) + " · " + Loc.T("queue.state_waiting");
                        break;
                }
                using (var pp = Theme.RoundedRect(pillRect, pillH / 2)) {
                    using (var pf = new SolidBrush(pBg)) e.Graphics.FillPath(pf, pp);
                    using (var pPen = new Pen(pBorder, 1F)) e.Graphics.DrawPath(pPen, pp);
                }
                TextRenderer.DrawText(e.Graphics, pLabel, pillFont, pillRect, pText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                // 2. Three Right-Side Compact Buttons: [Quality ▾] [📁 Folder] [×]
                var qRect = QualityRect(row);
                var fRect = FolderRect(row);
                var rRect = RemoveRect(row);
                bool editable = it.State == QueueItemState.Pending || it.State == QueueItemState.Failed;

                // Mini-Button 1: Quality
                bool qHover = isRowHover && hoverZone == 1 && editable;
                Color qBg = !editable ? Theme.SecondaryDisabledBg : (qHover ? Theme.SoftAccentHover : Theme.SecondaryBg);
                Color qBorder = !editable ? Theme.SecondaryDisabledBorder : (qHover ? Theme.InputBorderFocus : Theme.SecondaryBorder);
                Color qTextCol = !editable ? Theme.TextSecondary : Theme.TextPrimary;
                using (var qp = Theme.RoundedRect(qRect, UiScale.S(5))) {
                    using (var qf = new SolidBrush(qBg)) e.Graphics.FillPath(qf, qp);
                    using (var qPen = new Pen(qBorder, 1F)) e.Graphics.DrawPath(qPen, qp);
                }
                string qLabel = Loc.ShortQualityLabel(it.QualityIndex);
                if (editable) {
                    var qtRect = new Rectangle(qRect.X + UiScale.S(7), qRect.Y, qRect.Width - UiScale.S(20), qRect.Height);
                    TextRenderer.DrawText(e.Graphics, qLabel, btnFont, qtRect, qTextCol,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    float cx = qRect.Right - UiScale.S(9), cy = qRect.Y + qRect.Height / 2F;
                    using (var cPen = new Pen(qHover ? Theme.Accent : Theme.TextSecondary, Math.Max(1.2F, 1.2F * UiScale.Factor))) {
                        cPen.StartCap = cPen.EndCap = LineCap.Round;
                        e.Graphics.DrawLines(cPen, new[] { new PointF(cx - 2.5F * UiScale.Factor, cy - 1.2F * UiScale.Factor), new PointF(cx, cy + 1.4F * UiScale.Factor), new PointF(cx + 2.5F * UiScale.Factor, cy - 1.2F * UiScale.Factor) });
                    }
                } else {
                    TextRenderer.DrawText(e.Graphics, qLabel, btnFont, qRect, qTextCol,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }

                // Mini-Button 2: Folder
                bool canClickFolder = editable || it.State == QueueItemState.Completed;
                bool fHover = isRowHover && hoverZone == 2 && canClickFolder;
                bool customFld = IsCustomFolder(it);
                Color fBg = !canClickFolder ? Theme.SecondaryDisabledBg
                    : customFld ? (fHover ? Theme.SoftAccentHover : Theme.SoftAccentBg)
                    : (fHover ? Theme.SecondaryHover : Theme.SecondaryBg);
                Color fBorder = !canClickFolder ? Theme.SecondaryDisabledBorder
                    : customFld ? (fHover ? Theme.InputBorderFocus : Theme.SoftAccentBorder)
                    : (fHover ? Theme.InputBorderHover : Theme.SecondaryBorder);
                Color fTextCol = !canClickFolder ? Theme.TextSecondary : (customFld ? Theme.Accent : Theme.TextPrimary);
                using (var fp = Theme.RoundedRect(fRect, UiScale.S(5))) {
                    using (var ff = new SolidBrush(fBg)) e.Graphics.FillPath(ff, fp);
                    using (var fPen = new Pen(fBorder, 1F)) e.Graphics.DrawPath(fPen, fp);
                }
                int fx0 = fRect.X + UiScale.S(7), fy0 = fRect.Y + fRect.Height / 2 - UiScale.S(4);
                using (var fIconPen = new Pen(customFld ? Theme.Accent : Color.FromArgb(147, 197, 253), Math.Max(1.2F, 1.2F * UiScale.Factor))) {
                    int fw = UiScale.S(11), fh = UiScale.S(8);
                    e.Graphics.DrawLines(fIconPen, new[] {
                        new Point(fx0, fy0 + UiScale.S(2)), new Point(fx0, fy0), new Point(fx0 + UiScale.S(4), fy0),
                        new Point(fx0 + UiScale.S(5), fy0 + UiScale.S(2)), new Point(fx0 + fw, fy0 + UiScale.S(2)),
                        new Point(fx0 + fw, fy0 + fh), new Point(fx0, fy0 + fh), new Point(fx0, fy0 + UiScale.S(2))
                    });
                }
                var ftRect = new Rectangle(fx0 + UiScale.S(15), fRect.Y, Math.Max(10, fRect.Right - (fx0 + UiScale.S(15)) - UiScale.S(5)), fRect.Height);
                TextRenderer.DrawText(e.Graphics, FolderLeaf(it.Folder), btnFont, ftRect, fTextCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // Mini-Button 3: Remove / Skip (×)
                bool rHover = isRowHover && hoverZone == 3;
                using (var rp = Theme.RoundedRect(rRect, UiScale.S(5))) {
                    using (var rf = new SolidBrush(rHover ? Theme.DangerHoverBg : Theme.SecondaryBg)) e.Graphics.FillPath(rf, rp);
                    using (var rPen = new Pen(rHover ? Theme.DangerHoverBorder : Theme.SecondaryBorder, 1F)) e.Graphics.DrawPath(rPen, rp);
                }
                using (var xPen = new Pen(rHover ? Theme.DangerText : Theme.TextSecondary, Math.Max(1.45F, 1.4F * UiScale.Factor))) {
                    xPen.StartCap = xPen.EndCap = LineCap.Round;
                    int xcx = rRect.X + rRect.Width / 2, xcy = rRect.Y + rRect.Height / 2, d = UiScale.S(3);
                    e.Graphics.DrawLine(xPen, xcx - d, xcy - d, xcx + d, xcy + d);
                    e.Graphics.DrawLine(xPen, xcx + d, xcy - d, xcx - d, xcy + d);
                }

                // 3. Title / URL in middle
                int titleX = pillRect.Right + UiScale.S(9);
                int titleW = Math.Max(UiScale.S(30), qRect.Left - titleX - UiScale.S(8));
                var tRect = new Rectangle(titleX, row.Y, titleW, row.Height);
                string disp = !String.IsNullOrWhiteSpace(it.DisplayTitle) ? it.DisplayTitle : it.Url;
                TextRenderer.DrawText(e.Graphics, disp, titleFont, tRect,
                    it.State == QueueItemState.Completed ? Theme.TextSecondary : Theme.TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
