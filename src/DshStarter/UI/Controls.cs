using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI
{
    public class CardPanel : Panel
    {
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public int CornerRadius { get; set; }

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            FillColor = Theme.Card;
            BorderColor = Theme.Border;
            CornerRadius = 12;
            Padding = new Padding(18);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(BackColor);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width <= 0 || rect.Height <= 0) return;
            using (GraphicsPath path = Theme.RoundedRect(rect, CornerRadius))
            {
                using (SolidBrush brush = new SolidBrush(FillColor))
                {
                    e.Graphics.FillPath(brush, path);
                }
                if (BorderColor != Color.Empty)
                {
                    using (Pen pen = new Pen(BorderColor, 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }
        }
    }

    public enum ButtonKind
    {
        Primary,
        Secondary,
        Danger,
        Quiet,
        Sidebar
    }

    public sealed class RButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public ButtonKind Kind { get; set; }
        public Color SurfaceColor { get; set; }

        public RButton(string text, ButtonKind kind)
        {
            Kind = kind;
            SurfaceColor = Color.White;
            Text = text;
            Font = Theme.Font(9f);
            Height = 34;
            Width = 88;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FitWidth();
        }

        public void FitWidth(int minimum = 72)
        {
            int measured = TextRenderer.MeasureText(Text ?? string.Empty, Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 26;
            Width = Math.Max(minimum, measured);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SurfaceColor);

            Color background;
            Color foreground;
            Color border = Color.Empty;
            bool fill = true;

            switch (Kind)
            {
                case ButtonKind.Primary:
                    background = !Enabled ? Color.FromArgb(165, 180, 252) : (_pressed ? Color.FromArgb(52, 76, 199) : (_hover ? Theme.AccentDark : Theme.Accent));
                    foreground = Color.White;
                    break;
                case ButtonKind.Danger:
                    background = !Enabled ? Color.FromArgb(252, 165, 165) : (_pressed ? Color.FromArgb(153, 27, 27) : (_hover ? Color.FromArgb(185, 28, 28) : Theme.Danger));
                    foreground = Color.White;
                    break;
                case ButtonKind.Secondary:
                    background = !Enabled ? Color.FromArgb(241, 245, 249) : (_pressed ? Color.FromArgb(226, 232, 240) : (_hover ? Color.FromArgb(248, 250, 252) : Color.White));
                    foreground = !Enabled ? Theme.Subtle : Theme.Text;
                    border = Enabled ? Color.FromArgb(203, 213, 225) : Theme.Border;
                    break;
                case ButtonKind.Quiet:
                    fill = _hover || _pressed;
                    background = _pressed ? Color.FromArgb(224, 231, 255) : Theme.AccentSoft;
                    foreground = !Enabled ? Theme.Subtle : Theme.Accent;
                    break;
                default:
                    fill = _hover || _pressed;
                    background = _pressed ? Color.FromArgb(51, 65, 85) : Theme.SidebarHover;
                    foreground = Enabled ? Color.FromArgb(226, 232, 240) : Theme.Muted;
                    break;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (fill)
            {
                using (GraphicsPath path = Theme.RoundedRect(rect, Kind == ButtonKind.Sidebar ? 8 : 8))
                {
                    using (SolidBrush brush = new SolidBrush(background)) g.FillPath(brush, path);
                    if (border != Color.Empty)
                    {
                        using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                    }
                }
            }
            else if (border != Color.Empty)
            {
                using (GraphicsPath path = Theme.RoundedRect(rect, 8))
                using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }

            TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            switch (TextAlign)
            {
                case ContentAlignment.MiddleLeft:
                case ContentAlignment.TopLeft:
                case ContentAlignment.BottomLeft:
                    flags |= TextFormatFlags.Left;
                    break;
                case ContentAlignment.MiddleRight:
                case ContentAlignment.TopRight:
                case ContentAlignment.BottomRight:
                    flags |= TextFormatFlags.Right;
                    break;
                default:
                    flags |= TextFormatFlags.HorizontalCenter;
                    break;
            }

            Rectangle textRect = new Rectangle(0, 0, Width, Height);
            if (TextAlign == ContentAlignment.MiddleLeft) textRect.X += 14;
            if (TextAlign == ContentAlignment.MiddleRight) textRect.Width -= 14;
            TextRenderer.DrawText(g, Text ?? string.Empty, Font, textRect, foreground, flags);

            if (Focused && ShowFocusCues)
            {
                Rectangle focus = new Rectangle(3, 3, Width - 7, Height - 7);
                ControlPaint.DrawFocusRectangle(g, focus);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }

    public sealed class NavButton : Button
    {
        private bool _hover;
        private bool _active;

        public bool Active
        {
            get { return _active; }
            set { _active = value; Invalidate(); }
        }

        public NavButton(string text)
        {
            Text = text;
            Font = Theme.Font(10f);
            Height = 42;
            Width = 186;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Sidebar);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (_active || _hover)
            {
                using (GraphicsPath path = Theme.RoundedRect(rect, 8))
                using (SolidBrush brush = new SolidBrush(_active ? Theme.SidebarActive : Theme.SidebarHover))
                {
                    g.FillPath(brush, path);
                }
            }
            if (_active)
            {
                using (SolidBrush bar = new SolidBrush(Color.FromArgb(129, 140, 248)))
                {
                    g.FillRectangle(bar, 0, Height / 2 - 9, 3, 18);
                }
            }
            Color color = _active ? Color.White : (_hover ? Color.FromArgb(226, 232, 240) : Theme.SidebarText);
            Rectangle textRect = new Rectangle(18, 0, Width - 26, Height);
            TextRenderer.DrawText(g, Text ?? string.Empty, Font, textRect, color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }
    }

    public sealed class PillLabel : Control
    {
        private Color _pillColor;

        public Color SurfaceColor { get; set; }

        public PillLabel()
        {
            SurfaceColor = Color.White;
            _pillColor = Theme.Muted;
            Font = Theme.Font(8.5f, FontStyle.Bold);
            Height = 24;
            Width = 80;
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetStatus(string text, Color color)
        {
            Text = text ?? string.Empty;
            _pillColor = color;
            Width = TextRenderer.MeasureText(Text, Font).Width + 24;
            Height = 24;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SurfaceColor);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, Height / 2))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(26, _pillColor)))
            {
                g.FillPath(fill, path);
            }
            TextRenderer.DrawText(g, Text ?? string.Empty, Font, rect, _pillColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    public sealed class WebServiceChoice
    {
        public int Port;
        public string Url;

        public WebServiceChoice(WebServiceInfo service)
        {
            Port = service.Port;
            Url = service.Url;
        }

        public override string ToString()
        {
            string endpoint = null;
            try
            {
                if (!string.IsNullOrEmpty(Url))
                {
                    Uri uri = new Uri(Url);
                    if (!string.IsNullOrEmpty(uri.Host)) endpoint = uri.Host + ":" + uri.Port;
                }
            }
            catch
            {
            }
            return string.IsNullOrEmpty(endpoint) ? "端口 " + Port : "端口 " + Port + "  ·  " + endpoint;
        }
    }

    public sealed class WebServiceComboBox : ComboBox
    {
        public const string EmptyText = "无已启动的 Web 服务";

        private bool _updating;
        private int _preferredPort = -1;

        public event Action PortSelectionChanged;

        public WebServiceComboBox()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            Font = Theme.Font(9f);
            Width = 220;
            IntegralHeight = false;
            MaxDropDownItems = 12;
            BackColor = Color.White;
            FlatStyle = FlatStyle.Standard;
        }

        public WebServiceInfo SelectedService
        {
            get
            {
                WebServiceChoice choice = SelectedItem as WebServiceChoice;
                return choice == null ? null : new WebServiceInfo { Port = choice.Port, State = WebState.Running, Url = choice.Url, IsManaged = true };
            }
        }

        public void UpdateServices(IList<WebServiceInfo> running)
        {
            int keep = _preferredPort;
            WebServiceChoice current = SelectedItem as WebServiceChoice;
            if (current != null) keep = current.Port;
            int count = running == null ? 0 : running.Count;

            bool same = true;
            if (count == 0)
            {
                if (!(Items.Count == 1 && string.Equals(Items[0] as string, EmptyText, StringComparison.Ordinal))) same = false;
            }
            else
            {
                if (Items.Count != count)
                {
                    same = false;
                }
                else
                {
                    for (int i = 0; i < count; i++)
                    {
                        WebServiceChoice existing = Items[i] as WebServiceChoice;
                        if (existing == null || existing.Port != running[i].Port ||
                            !string.Equals(existing.Url, running[i].Url, StringComparison.Ordinal))
                        {
                            same = false;
                            break;
                        }
                    }
                }
            }

            if (same)
            {
                if (count == 0)
                {
                    Enabled = false;
                    return;
                }
                Enabled = true;
                int desired = 0;
                for (int i = 0; i < count; i++)
                {
                    if (running[i].Port == keep)
                    {
                        desired = i;
                        break;
                    }
                }
                if (SelectedIndex != desired)
                {
                    _updating = true;
                    try { SelectedIndex = desired; }
                    finally { _updating = false; }
                }
                return;
            }

            _updating = true;
            try
            {
                Items.Clear();
                if (count == 0)
                {
                    Items.Add(EmptyText);
                    SelectedIndex = 0;
                    Enabled = false;
                    return;
                }

                int selected = 0;
                for (int i = 0; i < count; i++)
                {
                    Items.Add(new WebServiceChoice(running[i]));
                    if (running[i].Port == keep) selected = i;
                }
                SelectedIndex = selected;
                Enabled = true;
            }
            finally
            {
                _updating = false;
            }
        }

        public void SelectPort(int port)
        {
            _preferredPort = port;
            _updating = true;
            try
            {
                for (int i = 0; i < Items.Count; i++)
                {
                    WebServiceChoice choice = Items[i] as WebServiceChoice;
                    if (choice != null && choice.Port == port)
                    {
                        SelectedIndex = i;
                        return;
                    }
                }
            }
            finally
            {
                _updating = false;
            }
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            if (_updating) return;
            WebServiceChoice choice = SelectedItem as WebServiceChoice;
            if (choice != null) _preferredPort = choice.Port;
            Action handler = PortSelectionChanged;
            if (handler != null) handler();
        }
    }

    public sealed class LogBox : RichTextBox
    {
        private const int MaxCharacters = 220000;

        public LogBox()
        {
            ReadOnly = true;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.LogBackground;
            ForeColor = Theme.LogText;
            Font = Theme.Mono(9.5f);
            DetectUrls = false;
            WordWrap = true;
            ScrollBars = RichTextBoxScrollBars.Vertical;
            HideSelection = false;
            TabStop = false;
            ShortcutsEnabled = true;
        }

        public void ScrollToHome()
        {
            if (IsDisposed || TextLength == 0) return;
            try
            {
                SelectionStart = 0;
                SelectionLength = 0;
                ScrollToCaret();
            }
            catch
            {
            }
        }

        public void AppendOutput(string text)
        {
            Append(text, Theme.LogText, false);
        }

        public void AppendInfo(string text)
        {
            Append("[ " + DateTime.Now.ToString("HH:mm:ss") + " ]  " + text, Theme.LogInfo, true);
        }

        public void AppendMuted(string text)
        {
            Append(text, Theme.LogMuted, false);
        }

        public void AppendSuccess(string text)
        {
            Append("[ " + DateTime.Now.ToString("HH:mm:ss") + " ]  " + text, Theme.LogSuccess, true);
        }

        public void AppendError(string text)
        {
            Append("[ " + DateTime.Now.ToString("HH:mm:ss") + " ]  " + text, Theme.LogError, true);
        }

        private void Append(string text, Color color, bool blankLineBefore)
        {
            if (IsDisposed) return;
            string value = text ?? string.Empty;
            try
            {
                if (TextLength > MaxCharacters)
                {
                    Select(0, TextLength - MaxCharacters);
                    SelectedText = string.Empty;
                }
                SelectionStart = TextLength;
                SelectionLength = 0;
                SelectionColor = color;
                if (blankLineBefore && TextLength > 0) AppendText("\r\n");
                AppendText(value + "\r\n");
                SelectionStart = TextLength;
                SelectionLength = 0;
                ScrollToCaret();
            }
            catch
            {
            }
        }
    }

    public sealed class BrandMark : Control
    {
        public BrandMark()
        {
            Size = new Size(38, 38);
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Sidebar);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, 10))
            using (SolidBrush brush = new SolidBrush(Theme.Accent))
            {
                g.FillPath(brush, path);
            }
            TextRenderer.DrawText(g, "DS", Theme.Font(10f, FontStyle.Bold), rect, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
