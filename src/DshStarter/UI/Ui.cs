using System;
using System.Drawing;
using System.Windows.Forms;

namespace DshStarter.UI
{
    public static class Ui
    {
        public static Label Label(string text, float size, bool bold, Color color, Color background)
        {
            Label label = new Label
            {
                Text = text ?? string.Empty,
                Font = Theme.Font(size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = color,
                BackColor = background,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0)
            };
            return label;
        }

        public static Label Title(string text)
        {
            return Label(text, 11f, true, Theme.Text, Color.White);
        }

        public static Label Subtitle(string text)
        {
            return Label(text, 8.5f, false, Theme.Muted, Color.White);
        }

        public static Label Body(string text)
        {
            return Label(text, 9f, false, Theme.Text, Color.White);
        }

        public static Label CardLabel(string text)
        {
            return Label(text, 9f, false, Theme.Text, Color.White);
        }

        public static Label CardMuted(string text)
        {
            return Label(text, 8.5f, false, Theme.Muted, Color.White);
        }

        public static RButton Button(string text, ButtonKind kind, int width, Color? surface = null, int height = 34)
        {
            RButton button = new RButton(text, kind);
            button.AutoSize = false;
            button.FitWidth(width > 0 ? width : 72);
            button.Height = height;
            button.SurfaceColor = surface ?? Color.White;
            button.Margin = new Padding(0, 0, 8, 0);
            return button;
        }

        public static FlowLayoutPanel Row(Color? background = null)
        {
            FlowLayoutPanel panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = background ?? Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            return panel;
        }

        public static TableLayoutPanel Column(Color? background = null)
        {
            TableLayoutPanel panel = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = background ?? Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            return panel;
        }

        public static Panel LogHost(LogBox log)
        {
            Panel host = new Panel
            {
                BackColor = Theme.LogBackground,
                Padding = new Padding(12),
                Dock = DockStyle.Fill,
                Margin = new Padding(0)
            };
            log.Dock = DockStyle.Fill;
            host.Controls.Add(log);
            return host;
        }

        public static string Elide(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.Length <= maxLength) return text;
            int keep = Math.Max(0, maxLength - 3);
            return text.Substring(0, keep) + "...";
        }
    }
}
