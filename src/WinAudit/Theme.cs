using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WinAudit.Core;
using Microsoft.Win32;

namespace WinAudit
{
    /// <summary>Light / dark colours for the app windows. Reports are not affected (they stay printable).</summary>
    internal static class Theme
    {
        /// <summary>Controls with this Name keep their own colours (warning strip, rating badge).</summary>
        public const string KeepColors = "keepColors";

        private static readonly Color DarkBack = Color.FromArgb(32, 32, 32);
        private static readonly Color DarkText = Color.FromArgb(240, 240, 240);
        private static readonly Color DarkInput = Color.FromArgb(45, 45, 45);
        private static readonly Color DarkButton = Color.FromArgb(55, 55, 55);
        private static readonly Color DarkButtonHover = Color.FromArgb(70, 70, 70);
        private static readonly Color DarkBorder = Color.FromArgb(95, 95, 95);

        /// <summary>Resolves the saved choice against the Windows "app mode" setting.</summary>
        public static bool IsDark(string choice)
        {
            return ThemeChoice.IsDark(choice, ReadAppsUseLightTheme());
        }

        private static int? ReadAppsUseLightTheme()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k != null ? k.GetValue("AppsUseLightTheme") : null;
                    return v is int ? (int?)(int)v : null;
                }
            }
            catch (Exception) { return null; }
        }

        public static void Apply(Form form, bool dark)
        {
            form.SuspendLayout();
            Paint(form, dark);
            form.ResumeLayout(true);
            if (form.IsHandleCreated) SetTitleBar(form, dark);
            else
            {
                form.HandleCreated += (s, e) => SetTitleBar(form, dark);
                // DWM sometimes ignores the attribute set before the first show: set it again once shown.
                EventHandler onShown = null;
                onShown = (s, e) => { form.Shown -= onShown; SetTitleBar(form, dark); };
                form.Shown += onShown;
            }
            form.Invalidate(true);
        }

        private static void Paint(Control c, bool dark)
        {
            if (c.Name != KeepColors)
            {
                var button = c as Button;
                var text = c as TextBox;
                var combo = c as ComboBox;
                var check = c as CheckBox;
                if (button != null)
                {
                    if (dark)
                    {
                        button.FlatStyle = FlatStyle.Flat;
                        button.BackColor = DarkButton;
                        button.ForeColor = DarkText;
                        button.FlatAppearance.BorderColor = DarkBorder;
                        button.FlatAppearance.MouseOverBackColor = DarkButtonHover;
                    }
                    else
                    {
                        button.FlatStyle = FlatStyle.Standard;
                        button.BackColor = SystemColors.Control;
                        button.ForeColor = SystemColors.ControlText;
                        button.UseVisualStyleBackColor = true;
                    }
                }
                else if (text != null)
                {
                    text.BackColor = dark ? DarkInput : SystemColors.Window;
                    text.ForeColor = dark ? DarkText : SystemColors.WindowText;
                    text.BorderStyle = dark ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
                }
                else if (combo != null)
                {
                    combo.FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
                    combo.BackColor = dark ? DarkInput : SystemColors.Window;
                    combo.ForeColor = dark ? DarkText : SystemColors.WindowText;
                }
                else if (check != null)
                {
                    check.FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
                    check.BackColor = dark ? DarkBack : SystemColors.Control;
                    check.ForeColor = dark ? DarkText : SystemColors.ControlText;
                    check.FlatAppearance.BorderColor = DarkBorder;
                }
                else if (c is PictureBox)
                {
                    c.BackColor = dark ? DarkInput : SystemColors.Control;
                }
                else if (!(c is ProgressBar))
                {
                    c.BackColor = dark ? DarkBack : SystemColors.Control;
                    c.ForeColor = dark ? DarkText : SystemColors.ControlText;
                }
            }
            foreach (Control child in c.Controls) Paint(child, dark);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>Dark title bar: attribute 20 on Windows 10 20H1+ and 11, 19 on older Windows 10 builds.</summary>
        private static void SetTitleBar(Form form, bool dark)
        {
            try
            {
                int on = dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, 20, ref on, 4) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref on, 4);
                // SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED: redraw the frame now
                SetWindowPos(form.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
            }
            catch (Exception) { }
        }
    }
}
