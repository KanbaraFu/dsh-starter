using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DshStarter.UI
{
    public static class Theme
    {
        public static readonly Color Background = Color.FromArgb(245, 247, 251);
        public static readonly Color Sidebar = Color.FromArgb(15, 23, 42);
        public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);
        public static readonly Color SidebarActive = Color.FromArgb(30, 41, 69);
        public static readonly Color SidebarText = Color.FromArgb(166, 180, 204);
        public static readonly Color Accent = Color.FromArgb(77, 107, 254);
        public static readonly Color AccentDark = Color.FromArgb(59, 85, 217);
        public static readonly Color AccentSoft = Color.FromArgb(238, 242, 255);
        public static readonly Color Card = Color.White;
        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Subtle = Color.FromArgb(148, 163, 184);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Success = Color.FromArgb(22, 163, 74);
        public static readonly Color Warning = Color.FromArgb(217, 119, 6);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color LogBackground = Color.FromArgb(11, 18, 32);
        public static readonly Color LogText = Color.FromArgb(226, 232, 240);
        public static readonly Color LogMuted = Color.FromArgb(148, 163, 184);
        public static readonly Color LogInfo = Color.FromArgb(147, 197, 253);
        public static readonly Color LogSuccess = Color.FromArgb(134, 239, 172);
        public static readonly Color LogError = Color.FromArgb(252, 165, 165);

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font("Microsoft YaHei UI", size, style, GraphicsUnit.Point);
        }

        public static Font Mono(float size = 9.5f, FontStyle style = FontStyle.Regular)
        {
            return new Font("Consolas", size, style, GraphicsUnit.Point);
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int effective = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);
            if (effective <= 1)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int diameter = effective * 2;
            Rectangle arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
