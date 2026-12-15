using System;
using System.Drawing;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI
{
    public abstract class PageView : UserControl
    {
        protected LauncherContext Context { get; private set; }

        protected PageView(LauncherContext context)
        {
            Context = context;
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            Padding = new Padding(24);
            Font = Theme.Font(9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScroll = true;
            DoubleBuffered = true;
        }

        public virtual void OnActivated()
        {
            RefreshState();
        }

        public virtual void RefreshState()
        {
        }

        protected void Post(Action action)
        {
            if (action == null || IsDisposed) return;
            if (InvokeRequired)
            {
                try
                {
                    if (IsHandleCreated) BeginInvoke(action);
                }
                catch (InvalidOperationException)
                {
                    // 句柄已销毁或尚未创建，忽略。
                }
            }
            else
            {
                action();
            }
        }

        protected bool Confirm(string message, string caption)
        {
            return MessageBox.Show(this, message, caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        protected void ShowInfo(string message)
        {
            MessageBox.Show(this, message, LauncherOptions.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        protected void ShowError(string message)
        {
            MessageBox.Show(this, message, LauncherOptions.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        protected static string FormatCommandForConfirm(string display)
        {
            if (string.IsNullOrEmpty(display)) return string.Empty;
            if (display.Length > 500) return display.Substring(0, 497) + "...";
            return display;
        }
    }
}
