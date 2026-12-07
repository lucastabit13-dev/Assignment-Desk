using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Security;
using System.Windows.Forms;

internal static class PaperTheme
{
    internal static readonly Color Paper = Color.FromArgb(251, 248, 242);
    internal static readonly Color Rail = Color.FromArgb(246, 240, 231);
    internal static readonly Color Field = Color.FromArgb(255, 253, 249);
    internal static readonly Color Ink = Color.FromArgb(30, 22, 19);
    internal static readonly Color Muted = Color.FromArgb(98, 86, 77);
    internal static readonly Color Line = Color.FromArgb(215, 204, 191);
    internal static readonly Color Accent = Color.FromArgb(153, 58, 30);
    internal static readonly Color AccentDark = Color.FromArgb(124, 44, 22);
    internal static readonly Color Selection = Color.FromArgb(244, 227, 212);

    private static readonly Dictionary<Tuple<string, float, FontStyle>, Font> Fonts =
        new Dictionary<Tuple<string, float, FontStyle>, Font>();

    internal static Font Serif(float points, FontStyle style)
    {
        return SharedFont("Georgia", points, style);
    }

    internal static Font Sans(float points, FontStyle style)
    {
        return SharedFont("Segoe UI", points, style);
    }

    internal static Font SharedFont(string family, float points, FontStyle style)
    {
        var key = Tuple.Create(family, points, style);
        lock (Fonts)
        {
            Font font;
            if (!Fonts.TryGetValue(key, out font))
            {
                font = new Font(family, points, style, GraphicsUnit.Point);
                Fonts.Add(key, font);
            }
            return font;
        }
    }

    internal static int Pixels(int logicalPixels, float dpi)
    {
        return (int)Math.Round(logicalPixels * dpi / 96f);
    }

    internal static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter < 1)
        {
            path.AddRectangle(bounds);
            return path;
        }

        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal enum PaperIcon
{
    None,
    Check,
    Computer,
    Document,
    Pencil,
    Play,
    Gear,
    Bookmark,
    Clip,
    Minimize,
    Maximize,
    Restore,
    ArrowRight,
    Close
}

internal static class PaperGlyph
{
    internal static void Draw(Graphics graphics, Rectangle bounds, PaperIcon icon, Color color)
    {
        int size = Math.Min(bounds.Width, bounds.Height);
        if (icon == PaperIcon.None || size <= 0)
            return;

        GraphicsState state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform(bounds.Left + (bounds.Width - size) / 2f,
                bounds.Top + (bounds.Height - size) / 2f);
            graphics.ScaleTransform(size / 24f, size / 24f);
            using (var pen = new Pen(color, icon == PaperIcon.Check ? 2.35f : 1.7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (icon)
                {
                    case PaperIcon.Check:
                        graphics.DrawLines(pen, new[] { new PointF(2, 12), new PointF(9, 19), new PointF(22, 4) });
                        break;
                    case PaperIcon.Computer:
                        graphics.DrawRectangle(pen, 2.0f, 3.7f, 20, 13);
                        graphics.DrawLine(pen, 12, 17, 12, 21);
                        graphics.DrawLine(pen, 8.3f, 21, 15.7f, 21);
                        break;
                    case PaperIcon.Document:
                        graphics.DrawPolygon(pen, new[] {
                            new PointF(4, 1.8f), new PointF(15, 1.8f), new PointF(21, 7.8f),
                            new PointF(21, 22), new PointF(4, 22)
                        });
                        graphics.DrawLines(pen, new[] { new PointF(15, 2), new PointF(15, 8), new PointF(21, 8) });
                        graphics.DrawLine(pen, 8, 12.5f, 17, 12.5f);
                        graphics.DrawLine(pen, 8, 16.7f, 15, 16.7f);
                        break;
                    case PaperIcon.Pencil:
                        graphics.DrawPolygon(pen, new[] {
                            new PointF(2.7f, 16.9f), new PointF(17.4f, 2.2f), new PointF(21.8f, 6.6f),
                            new PointF(7.1f, 21.3f), new PointF(2, 22)
                        });
                        graphics.DrawLine(pen, 14.9f, 4.7f, 19.3f, 9.1f);
                        break;
                    case PaperIcon.Play:
                        graphics.DrawPolygon(pen, new[] {
                            new PointF(6, 2.8f), new PointF(20.5f, 12), new PointF(6, 21.2f)
                        });
                        break;
                    case PaperIcon.Gear:
                        DrawGear(graphics, pen);
                        break;
                    case PaperIcon.Bookmark:
                        graphics.DrawPolygon(pen, new[] {
                            new PointF(5, 3), new PointF(19, 3), new PointF(19, 21),
                            new PointF(12, 16), new PointF(5, 21)
                        });
                        break;
                    case PaperIcon.Clip:
                        DrawClip(graphics, pen);
                        break;
                    case PaperIcon.Minimize:
                        graphics.DrawLine(pen, 4, 12, 20, 12);
                        break;
                    case PaperIcon.Maximize:
                        graphics.DrawRectangle(pen, 5, 5, 14, 14);
                        break;
                    case PaperIcon.Restore:
                        graphics.DrawLines(pen, new[] { new PointF(8, 7), new PointF(8, 4),
                            new PointF(20, 4), new PointF(20, 16), new PointF(17, 16) });
                        graphics.DrawRectangle(pen, 4, 8, 12, 12);
                        break;
                    case PaperIcon.ArrowRight:
                        graphics.DrawLine(pen, 4, 12, 19, 12);
                        graphics.DrawLines(pen, new[] { new PointF(13, 6), new PointF(19, 12), new PointF(13, 18) });
                        break;
                    case PaperIcon.Close:
                        graphics.DrawLine(pen, 5, 5, 19, 19);
                        graphics.DrawLine(pen, 19, 5, 5, 19);
                        break;
                }
            }
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    private static void DrawClip(Graphics graphics, Pen pen)
    {
        using (var path = new GraphicsPath())
        {
            path.AddLine(21, 11, 12.1f, 19.9f);
            path.AddBezier(12.1f, 19.9f, 9.8f, 22.2f, 6.1f, 22.2f, 3.8f, 19.9f);
            path.AddBezier(3.8f, 19.9f, 1.5f, 17.6f, 1.5f, 13.9f, 3.8f, 11.6f);
            path.AddLine(3.8f, 11.6f, 13, 2.6f);
            path.AddBezier(13, 2.6f, 14.6f, 1, 17.1f, 1, 18.7f, 2.6f);
            path.AddBezier(18.7f, 2.6f, 20.3f, 4.2f, 20.3f, 6.7f, 18.7f, 8.3f);
            path.AddLine(18.7f, 8.3f, 9.7f, 17.3f);
            path.AddBezier(9.7f, 17.3f, 9, 18, 7.7f, 18, 7, 17.3f);
            path.AddBezier(7, 17.3f, 6.2f, 16.5f, 6.2f, 15.3f, 7, 14.5f);
            path.AddLine(7, 14.5f, 14.8f, 6.6f);
            graphics.DrawPath(pen, path);
        }
    }

    private static void DrawGear(Graphics graphics, Pen pen)
    {
        var points = new PointF[32];
        for (int tooth = 0; tooth < 8; tooth++)
        {
            double angle = tooth * Math.PI / 4 - Math.PI / 2;
            int first = tooth * 4;
            points[first] = GearPoint(angle - 0.26, 8.4f);
            points[first + 1] = GearPoint(angle - 0.17, 10.7f);
            points[first + 2] = GearPoint(angle + 0.17, 10.7f);
            points[first + 3] = GearPoint(angle + 0.26, 8.4f);
        }
        graphics.DrawPolygon(pen, points);
        graphics.DrawEllipse(pen, 8.1f, 8.1f, 7.8f, 7.8f);
    }

    private static PointF GearPoint(double angle, float radius)
    {
        return new PointF(12 + radius * (float)Math.Cos(angle), 12 + radius * (float)Math.Sin(angle));
    }
}

internal enum PaperButtonStyle
{
    Primary,
    Outline,
    Quiet,
    Nav,
    Choice
}

internal sealed class PaperButton : Button
{
    private static readonly Color HoverFill = Color.FromArgb(246, 234, 221);
    private static readonly Color PressedFill = Color.FromArgb(236, 215, 194);
    private static readonly Color PressedAccent = Color.FromArgb(122, 39, 10);
    private static readonly Color DisabledFill = Color.FromArgb(231, 220, 207);
    private static readonly Color DisabledText = Color.FromArgb(119, 103, 90);
    private static readonly Color Outline = Color.FromArgb(166, 145, 126);
    private readonly PaperButtonStyle style;
    private PaperIcon icon;
    private bool selected;
    private bool hovering;
    private bool mousePressed;
    private bool keyPressed;
    private Font selectedFont;

    internal PaperButton(string text, PaperButtonStyle style, PaperIcon icon)
    {
        this.style = style;
        this.icon = icon;
        Text = text;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        UseMnemonic = false;
        // ButtonBase can skip OnPaintBackground on screen. Paint one complete opaque frame.
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.DoubleBuffer, false);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque |
            ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = PaperTheme.Paper;
        ForeColor = style == PaperButtonStyle.Primary ? PaperTheme.Field
            : icon == PaperIcon.Clip ? PaperTheme.Accent : PaperTheme.Ink;
        Font = PaperTheme.Serif(12.5f, FontStyle.Regular);
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
    }

    internal bool Selected
    {
        get { return selected; }
        set
        {
            if (selected == value)
                return;
            selected = value;
            Invalidate();
        }
    }

    internal PaperIcon Glyph
    {
        get { return icon; }
        set
        {
            if (icon == value)
                return;
            icon = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 1 || Height <= 1)
            return;

        Graphics graphics = e.Graphics;
        Color backdrop = Parent == null ? BackColor : Parent.BackColor;
        using (var background = new SolidBrush(backdrop))
            graphics.FillRectangle(background, ClientRectangle);

        int ruleWidth = Math.Max(1, PaperTheme.Pixels(1, graphics.DpiX));
        float inset = ruleWidth / 2f;
        var bounds = new RectangleF(inset, inset, ClientSize.Width - ruleWidth, ClientSize.Height - ruleWidth);
        if (bounds.Width < 1 || bounds.Height < 1)
            return;

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int radius = PaperTheme.Pixels(6, graphics.DpiX);
        using (GraphicsPath body = PaperTheme.RoundedRectangle(bounds, radius))
        {
            Color fill = SurfaceColor();
            if (fill.A != 0)
            {
                using (var brush = new SolidBrush(fill))
                    graphics.FillPath(brush, body);
            }
            if (style == PaperButtonStyle.Outline)
            {
                Color edge = !Enabled ? PaperTheme.Line : Selected || hovering ? PaperTheme.Accent : Outline;
                using (var pen = new Pen(edge, ruleWidth))
                    graphics.DrawPath(pen, body);
            }
            if (style == PaperButtonStyle.Choice)
            {
                Color edge = Enabled && (Selected || hovering) ? PaperTheme.Accent : PaperTheme.Line;
                using (var pen = new Pen(edge, ruleWidth))
                    graphics.DrawPath(pen, body);
            }
        }

        if (style == PaperButtonStyle.Choice)
            PaintChoice(graphics);
        else
            PaintContent(graphics);
        if (Focused && ShowFocusCues)
            PaintFocus(graphics);
    }

    private Color SurfaceColor()
    {
        bool pressed = keyPressed || (mousePressed && hovering);
        if (style == PaperButtonStyle.Primary)
        {
            if (!Enabled)
                return DisabledFill;
            if (pressed)
                return PressedAccent;
            return hovering ? PaperTheme.AccentDark : PaperTheme.Accent;
        }

        if (style == PaperButtonStyle.Choice)
            return pressed ? PressedFill : Selected ? PaperTheme.Selection : hovering ? HoverFill : PaperTheme.Field;

        if (style == PaperButtonStyle.Nav && Selected)
            return pressed ? PressedFill : PaperTheme.Selection;
        if (style == PaperButtonStyle.Outline && Selected)
            return pressed ? PressedFill : PaperTheme.Selection;
        if (!Enabled)
            return Color.Transparent;
        if (pressed)
            return PressedFill;
        return hovering ? HoverFill : Color.Transparent;
    }

    private void PaintContent(Graphics graphics)
    {
        bool hasText = !string.IsNullOrEmpty(Text);
        bool nav = style == PaperButtonStyle.Nav;
        bool hasIcon = icon != PaperIcon.None;
        int padding = PaperTheme.Pixels(nav ? 13 : 9, graphics.DpiX);
        int leftPadding = Padding.Left == 0 ? padding : Padding.Left;
        int rightPadding = Padding.Right == 0 ? padding : Padding.Right;
        int contentHeight = Math.Max(0, ClientSize.Height - Padding.Vertical);
        int iconSize = hasIcon ? PaperTheme.Pixels(nav ? 18 : 16, graphics.DpiX) : 0;
        int gap = hasText && hasIcon ? PaperTheme.Pixels(nav ? 12 : 8, graphics.DpiX) : 0;
        Font textFont = Font;
        if (nav && Selected && !Font.Bold)
        {
            if (selectedFont == null)
                selectedFont = new Font(Font, Font.Style | FontStyle.Bold);
            textFont = selectedFont;
        }

        int available = Math.Max(0, ClientSize.Width - leftPadding - rightPadding);
        int textWidth = 0;
        if (hasText)
        {
            int availableText = Math.Max(0, available - iconSize - gap);
            textFont = FitText(graphics, textFont, availableText, out textWidth);
        }
        int spare = Math.Max(0, available - iconSize - gap - textWidth);
        int left = leftPadding;
        if (!nav)
        {
            if (TextAlign == ContentAlignment.MiddleRight || TextAlign == ContentAlignment.TopRight ||
                TextAlign == ContentAlignment.BottomRight)
                left += spare;
            else if (TextAlign == ContentAlignment.MiddleCenter || TextAlign == ContentAlignment.TopCenter ||
                TextAlign == ContentAlignment.BottomCenter)
                left += spare / 2;
        }
        Color ink = Enabled ? ForeColor : DisabledText;
        if (hasIcon)
        {
            Color glyphColor = Enabled && (nav || style == PaperButtonStyle.Quiet)
                ? Selected || hovering ? PaperTheme.AccentDark : PaperTheme.Muted : ink;
            int iconTop = Padding.Top + (contentHeight - iconSize) / 2;
            PaperGlyph.Draw(graphics, new Rectangle(left, iconTop, iconSize, iconSize), icon, glyphColor);
        }
        if (textWidth > 0 && contentHeight > 0)
            TextRenderer.DrawText(graphics, Text, textFont,
                new Rectangle(left + iconSize + gap, Padding.Top, textWidth, contentHeight), ink,
                TitleFlags | TextFormatFlags.VerticalCenter);
    }

    private const TextFormatFlags TitleFlags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
        TextFormatFlags.SingleLine;

    private Font FitText(Graphics graphics, Font preferred, int width, out int measuredWidth)
    {
        var unbounded = new Size(int.MaxValue, int.MaxValue);
        int padding = PaperTheme.Pixels(2, graphics.DpiX);
        Font fitted = preferred;
        measuredWidth = TextRenderer.MeasureText(graphics, Text, fitted, unbounded, TitleFlags).Width + padding;
        for (float points = preferred.SizeInPoints - 0.5f; measuredWidth > width && points >= 9f; points -= 0.5f)
        {
            fitted = PaperTheme.SharedFont(preferred.FontFamily.Name, points, preferred.Style);
            measuredWidth = TextRenderer.MeasureText(graphics, Text, fitted, unbounded, TitleFlags).Width + padding;
        }
        measuredWidth = Math.Min(width, measuredWidth);
        return fitted;
    }

    private void PaintChoice(Graphics graphics)
    {
        float dpi = graphics.DpiX;
        int inset = PaperTheme.Pixels(18, dpi);
        int glyph = PaperTheme.Pixels(22, dpi);
        int gap = PaperTheme.Pixels(14, dpi);
        int marker = PaperTheme.Pixels(18, dpi);
        int markerX = Width - inset - marker;
        int textX = inset + glyph + gap;
        int titleHeight = PaperTheme.Pixels(28, dpi);
        int textWidth = Math.Max(1, markerX - gap - textX);
        var descriptionFont = PaperTheme.Sans(10.5f, FontStyle.Regular);
        const TextFormatFlags descriptionFlags = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak |
            TextFormatFlags.NoPadding;
        int descriptionHeight = TextRenderer.MeasureText(graphics, AccessibleDescription, descriptionFont,
            new Size(textWidth, Height), descriptionFlags).Height;
        int textY = Math.Max(0, (Height - titleHeight - descriptionHeight) / 2);
        PaperGlyph.Draw(graphics, new Rectangle(inset, (Height - glyph) / 2, glyph, glyph), icon, PaperTheme.AccentDark);
        int fittedWidth;
        Font titleFont = FitText(graphics, Font, textWidth, out fittedWidth);
        TextRenderer.DrawText(graphics, Text, titleFont, new Rectangle(textX, textY, fittedWidth, titleHeight),
            PaperTheme.Ink, TitleFlags | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(graphics, AccessibleDescription, descriptionFont,
            new Rectangle(textX, textY + titleHeight, textWidth, descriptionHeight), PaperTheme.Muted, descriptionFlags);
        PaperGlyph.Draw(graphics, new Rectangle(markerX, (Height - marker) / 2, marker, marker),
            Selected ? PaperIcon.Check : PaperIcon.ArrowRight, Selected || hovering ? PaperTheme.AccentDark : PaperTheme.Muted);
    }

    private void PaintFocus(Graphics graphics)
    {
        int padding = PaperTheme.Pixels(4, graphics.DpiX);
        if (Width <= padding * 2 || Height <= padding * 2)
            return;

        var inset = new RectangleF(padding, padding, Width - padding * 2 - 1, Height - padding * 2 - 1);
        Color focusInk = style == PaperButtonStyle.Primary ? PaperTheme.Field : PaperTheme.Accent;
        using (GraphicsPath path = PaperTheme.RoundedRectangle(inset, PaperTheme.Pixels(4, graphics.DpiX)))
        using (var pen = new Pen(focusInk, Math.Max(1f, graphics.DpiX / 96f)))
        {
            pen.DashStyle = DashStyle.Dot;
            graphics.DrawPath(pen, path);
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hovering = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovering = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            mousePressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (mousePressed && !Capture)
        {
            mousePressed = false;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        mousePressed = false;
        base.OnMouseUp(e);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space && !keyPressed)
        {
            keyPressed = true;
            Invalidate();
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        keyPressed = false;
        base.OnKeyUp(e);
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        keyPressed = false;
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        DisposeSelectedFont();
        base.OnFontChanged(e);
    }

    private void DisposeSelectedFont()
    {
        if (selectedFont == null)
            return;
        selectedFont.Dispose();
        selectedFont = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DisposeSelectedFont();
        base.Dispose(disposing);
    }
}

internal sealed class BufferedPaperPanel : Panel
{
    internal BufferedPaperPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.ResizeRedraw, true);
    }
}

internal sealed class AnimationPaperPanel : Panel
{
    internal AnimationPaperPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }
}

internal sealed class PaperFrame : Panel
{
    private readonly Color fill;
    private readonly Color border;
    private bool active;

    internal PaperFrame(Color fill, Color border)
    {
        this.fill = fill;
        this.border = border;
        SetStyle(ControlStyles.Opaque | ControlStyles.ResizeRedraw |
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = fill;
        TabStop = false;
    }

    internal bool Active
    {
        set
        {
            if (active == value)
                return;
            active = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        using (var backdrop = new SolidBrush(Parent == null ? PaperTheme.Paper : Parent.BackColor))
            graphics.FillRectangle(backdrop, ClientRectangle);
        int rule = Math.Max(1, PaperTheme.Pixels(1, graphics.DpiX));
        if (Width <= rule || Height <= rule)
            return;

        GraphicsState state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(rule / 2f, rule / 2f, Width - rule, Height - rule);
            int radius = PaperTheme.Pixels(6, graphics.DpiX);
            using (GraphicsPath path = PaperTheme.RoundedRectangle(bounds, radius))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(active ? PaperTheme.Accent : border, rule))
            {
                graphics.FillPath(brush, path);
                graphics.DrawPath(pen, path);
            }
        }
        finally
        {
            graphics.Restore(state);
        }
    }
}

internal sealed class PaperAttachmentRow : Panel
{
    private readonly Label nameLabel;
    private readonly Label detailsLabel;
    private readonly FileMark fileMark;
    private readonly PaperButton removeButton;
    private readonly ToolTip tooltip = new ToolTip();
    private readonly float dpi;

    internal PaperAttachmentRow(string path, Action remove, float dpi)
    {
        this.dpi = dpi;
        string name = Path.GetFileName(path);
        if (string.IsNullOrEmpty(name))
            name = path;
        string extension = Path.GetExtension(name).TrimStart('.');
        string type = extension.Length == 0 ? "File" : extension.ToUpperInvariant();
        string details = type + "  ·  " + SizeLabel(path);

        AccessibleName = name;
        AccessibleDescription = details;
        BackColor = PaperTheme.Field;
        TabStop = false;
        nameLabel = CreateLabel(name, PaperTheme.Serif(13f, FontStyle.Regular), PaperTheme.Ink);
        detailsLabel = CreateLabel(details, PaperTheme.Sans(9.75f, FontStyle.Regular), PaperTheme.Muted);
        fileMark = new FileMark(type);
        removeButton = new PaperButton("", PaperButtonStyle.Quiet, PaperIcon.Close)
        {
            AccessibleName = "Remove " + name
        };
        removeButton.Click += (sender, e) => remove();

        tooltip.SetToolTip(nameLabel, path);
        tooltip.SetToolTip(detailsLabel, path);
        tooltip.SetToolTip(fileMark, path);
        tooltip.SetToolTip(removeButton, "Remove " + name);

        SuspendLayout();
        Controls.Add(fileMark);
        Controls.Add(nameLabel);
        Controls.Add(detailsLabel);
        Controls.Add(removeButton);
        ResumeLayout(true);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (removeButton == null)
            return;

        int markWidth = PaperTheme.Pixels(35, dpi);
        int markHeight = PaperTheme.Pixels(41, dpi);
        int removeSize = PaperTheme.Pixels(38, dpi);
        int nameHeight = PaperTheme.Pixels(25, dpi);
        int detailsHeight = PaperTheme.Pixels(19, dpi);
        int nameLeft = markWidth + PaperTheme.Pixels(18, dpi);
        int textTop = (Height - nameHeight - detailsHeight) / 2;
        int removeLeft = Math.Max(0, Width - removeSize - PaperTheme.Pixels(2, dpi));
        int textWidth = Math.Max(0, removeLeft - nameLeft - PaperTheme.Pixels(10, dpi));

        fileMark.SetBounds(0, Math.Max(0, (Height - markHeight) / 2), markWidth, markHeight);
        nameLabel.SetBounds(nameLeft, Math.Max(0, textTop), textWidth, nameHeight);
        detailsLabel.SetBounds(nameLeft, Math.Max(0, textTop) + nameHeight, textWidth, detailsHeight);
        removeButton.SetBounds(removeLeft, Math.Max(0, (Height - removeSize) / 2), removeSize, removeSize);
    }

    private static Label CreateLabel(string text, Font font, Color color)
    {
        return new Label
        {
            Text = text,
            AutoEllipsis = true,
            AutoSize = false,
            BackColor = Color.Transparent,
            ForeColor = color,
            Font = font,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
    }

    private static string SizeLabel(string path)
    {
        long bytes;
        try
        {
            bytes = new FileInfo(path).Length;
        }
        catch (IOException)
        {
            return "File unavailable";
        }
        catch (UnauthorizedAccessException)
        {
            return "File unavailable";
        }
        catch (SecurityException)
        {
            return "File unavailable";
        }

        string[] units = { "B", "KB", "MB", "GB", "TB" };
        int unit = 0;
        double amount = bytes;
        while (amount >= 1024 && unit < units.Length - 1)
        {
            amount /= 1024;
            unit++;
        }
        string format = unit == 0 || amount >= 10 ? "N0" : "0.#";
        return amount.ToString(format, CultureInfo.CurrentCulture) + " " + units[unit];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            tooltip.Dispose();
        base.Dispose(disposing);
    }

    private sealed class FileMark : Control
    {
        private static readonly Color PdfFill = Color.FromArgb(175, 66, 40);
        private static readonly Color PdfFold = Color.FromArgb(133, 42, 26);
        private static readonly Color FileFill = Color.FromArgb(113, 90, 68);
        private static readonly Color FileFold = Color.FromArgb(82, 62, 46);
        private readonly bool pdf;
        private readonly string caption;

        internal FileMark(string type)
        {
            pdf = type == "PDF";
            caption = type.Length <= 4 ? type.ToUpperInvariant() : "FILE";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque |
                ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = PaperTheme.Field;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            using (var backdrop = new SolidBrush(BackColor))
                graphics.FillRectangle(backdrop, ClientRectangle);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float right = Width - 1;
            float bottom = Height - 1;
            float fold = PaperTheme.Pixels(11, graphics.DpiX);
            float corner = PaperTheme.Pixels(4, graphics.DpiX);
            if (right <= fold + corner || bottom <= fold + corner)
                return;

            using (var shape = new GraphicsPath())
            using (var surface = new SolidBrush(pdf ? PdfFill : FileFill))
            using (var flap = new SolidBrush(pdf ? PdfFold : FileFold))
            {
                shape.AddArc(0.5f, 0.5f, corner * 2, corner * 2, 180, 90);
                shape.AddLine(corner + 0.5f, 0.5f, right - fold, 0.5f);
                shape.AddLine(right - fold, 0.5f, right, fold + 0.5f);
                shape.AddArc(right - corner * 2, bottom - corner * 2, corner * 2, corner * 2, 0, 90);
                shape.AddArc(0.5f, bottom - corner * 2, corner * 2, corner * 2, 90, 90);
                shape.CloseFigure();
                graphics.FillPath(surface, shape);
                graphics.FillPolygon(flap, new[] { new PointF(right - fold, 0.5f),
                    new PointF(right, fold + 0.5f), new PointF(right - fold, fold + 0.5f) });
            }
            var bounds = new Rectangle(0, (int)fold + 1, Width, Height - (int)fold - 1);
            TextRenderer.DrawText(graphics, caption, PaperTheme.Sans(8.25f, FontStyle.Bold), bounds, PaperTheme.Field,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }
}
