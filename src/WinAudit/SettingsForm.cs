using System;
using System.Drawing;
using System.Windows.Forms;
using WinAudit.Core;

namespace WinAudit
{
    /// <summary>Report folder, window theme, anonymisation. Contacts and logo are not edited here for now:
    /// values already in settings.json are kept as they are.</summary>
    internal sealed class SettingsForm : Form
    {
        private readonly TextBox _folder = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly CheckBox _anonymize = new CheckBox { Text = "Приховувати ім'я комп'ютера у звітах", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
        private readonly ComboBox _theme = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        private static readonly string[] ThemeValues = { ThemeChoice.System, ThemeChoice.Light, ThemeChoice.Dark };
        private readonly AppSettings _loaded;

        /// <summary>Theme saved by the last successful "Зберегти".</summary>
        public string SavedTheme { get; private set; }

        public SettingsForm()
        {
            Text = "Налаштування";
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var t = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Padding = new Padding(12), Dock = DockStyle.Fill };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var folderButtons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0), WrapContents = false };
            var browse = new Button { Text = "Вибрати…", AutoSize = true };
            var reset = new Button { Text = "Поруч з програмою", AutoSize = true };
            browse.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Куди зберігати звіти" })
                    if (d.ShowDialog(this) == DialogResult.OK) _folder.Text = d.SelectedPath;
            };
            reset.Click += (s, e) => _folder.Text = "";
            folderButtons.Controls.AddRange(new Control[] { browse, reset });
            t.Controls.Add(Lbl("Папка звітів:"));
            t.Controls.Add(_folder);
            t.Controls.Add(folderButtons);

            _theme.Items.AddRange(new object[] { "Як у Windows", "Світла", "Темна" });
            // Preview: the dialog repaints at once; the main window changes after "Зберегти".
            _theme.SelectedIndexChanged += (s, e) => Theme.Apply(this, Theme.IsDark(SelectedTheme()));
            t.Controls.Add(Lbl("Тема вікна:"));
            t.Controls.Add(_theme);
            t.Controls.Add(new Label { AutoSize = true });

            t.Controls.Add(new Label { AutoSize = true });
            t.Controls.Add(_anonymize);
            t.SetColumnSpan(_anonymize, 2);

            var ok = new Button { Text = "Зберегти", AutoSize = true, DialogResult = DialogResult.None };
            var cancel = new Button { Text = "Скасувати", AutoSize = true, DialogResult = DialogResult.Cancel };
            ok.Click += (s, e) => SaveAndClose();
            var bottom = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
            bottom.Controls.AddRange(new Control[] { cancel, ok });
            t.Controls.Add(bottom);
            t.SetColumnSpan(bottom, 3);
            Controls.Add(t);
            AcceptButton = ok;
            CancelButton = cancel;

            _loaded = SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir);
            _folder.Text = _loaded.ReportsFolder;
            _anonymize.Checked = _loaded.AnonymizeMachineName;
            _theme.SelectedIndex = Math.Max(0, Array.IndexOf(ThemeValues, ThemeChoice.Normalize(_loaded.Theme)));
        }

        private void SaveAndClose()
        {
            var s = _loaded;   // contacts and logo stay as loaded
            s.ReportsFolder = _folder.Text.Trim();
            s.AnonymizeMachineName = _anonymize.Checked;
            s.Theme = SelectedTheme();
            try
            {
                var path = SettingsStore.Save(s, AppInfo.ExeDir, AppInfo.AppDataDir);
                if (!path.StartsWith(AppInfo.ExeDir, StringComparison.OrdinalIgnoreCase))
                    MessageBox.Show(this, "Папка програми лише для читання, тому налаштування збережено в:\n" + path, "Налаштування", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SavedTheme = s.Theme;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Не вдалося зберегти налаштування", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string SelectedTheme()
        {
            return ThemeValues[Math.Max(0, _theme.SelectedIndex)];
        }

        private static Label Lbl(string text)
        {
            return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 6) };
        }
    }
}
