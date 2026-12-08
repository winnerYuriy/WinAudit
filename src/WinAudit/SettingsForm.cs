using System;
using System.Drawing;
using System.Windows.Forms;
using WinAudit.Core;

namespace WinAudit
{
    /// <summary>Report folder, window theme, anonymisation and the license (status, machine code, loading the file).</summary>
    internal sealed class SettingsForm : Form
    {
        private readonly TextBox _folder = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly CheckBox _anonymize = new CheckBox { Text = "Приховувати ім'я комп'ютера у звітах", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
        private readonly ComboBox _theme = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        private static readonly string[] ThemeValues = { ThemeChoice.System, ThemeChoice.Light, ThemeChoice.Dark };
        private readonly AppSettings _loaded;
        private readonly Label _licenseStatus = new Label { AutoSize = true, MaximumSize = new Size(420, 0), Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 0, 6) };
        private readonly TextBox _machineCode = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Label _licenseHint = new Label { AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(0, 4, 0, 4) };
        private readonly Button _saveCopy = new Button { Text = "Зберегти копію…", AutoSize = true };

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

            // License: status, this PC's code for the seller, loading the license file.
            var licHeading = new Label { Text = "Ліцензія", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 14, 0, 4) };
            t.Controls.Add(licHeading);
            t.SetColumnSpan(licHeading, 3);
            var stateLabel = Lbl("Стан:");
            stateLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            t.Controls.Add(stateLabel);
            t.Controls.Add(_licenseStatus);
            t.SetColumnSpan(_licenseStatus, 2);
            var copy = new Button { Text = "Копіювати", AutoSize = true };
            copy.Click += (s, e) =>
            {
                if (!LicenseService.MachineCodeAvailable) return;
                try { Clipboard.SetText(_machineCode.Text); copy.Text = "Скопійовано"; }
                catch (System.Runtime.InteropServices.ExternalException) { }
            };
            t.Controls.Add(Lbl("Код комп'ютера:"));
            t.Controls.Add(_machineCode);
            t.Controls.Add(copy);
            var load = new Button { Text = "Завантажити файл ліцензії…", AutoSize = true };
            load.Click += (s, e) => LoadLicense();
            _saveCopy.Click += (s, e) => SaveLicenseCopy();
            var licButtons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0), WrapContents = false };
            licButtons.Controls.AddRange(new Control[] { load, _saveCopy });
            t.Controls.Add(new Label { AutoSize = true });
            t.Controls.Add(licButtons);
            t.SetColumnSpan(licButtons, 2);
            t.Controls.Add(new Label { AutoSize = true });
            t.Controls.Add(_licenseHint);
            t.SetColumnSpan(_licenseHint, 2);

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
            _machineCode.Text = LicenseService.MachineCodeText;
            ShowLicense();
        }

        private void ShowLicense()
        {
            var c = LicenseService.Current;
            var path = LicenseStore.Find(AppInfo.AppDataDir, AppInfo.ExeDir);
            _licenseStatus.Text = c.Message;
            _licenseHint.Text = LicenseHelp.SettingsHint(c.IsPro, path);
            _saveCopy.Enabled = c.IsPro && path != null;
        }

        /// <summary>A backup of the license file wherever the user wants it (flash drive, cloud folder).</summary>
        private void SaveLicenseCopy()
        {
            var path = LicenseStore.Find(AppInfo.AppDataDir, AppInfo.ExeDir);
            if (path == null) return;
            using (var d = new SaveFileDialog { Title = "Копія файлу ліцензії", FileName = LicenseStore.FileName, Filter = "Ліцензія WinAudit (*.key)|*.key", OverwritePrompt = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (!string.Equals(System.IO.Path.GetFullPath(d.FileName), System.IO.Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                        System.IO.File.Copy(path, d.FileName, true);
                    MessageBox.Show(this, "Копію збережено:\n" + d.FileName, "Ліцензія", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show(this, ex.Message, "Не вдалося зберегти копію", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void LoadLicense()
        {
            using (var d = new OpenFileDialog { Title = "Файл ліцензії WinAudit", Filter = "Ліцензія WinAudit (*.key)|*.key|Усі файли (*.*)|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var candidate = LicenseService.Check(System.IO.File.ReadAllText(d.FileName));
                    if (!LicenseStore.ShouldInstall(LicenseService.Current, candidate))
                    {
                        MessageBox.Show(this, candidate.Message + "\n\nПоточну ліцензію залишено без змін.", "Ліцензія", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    LicenseStore.Install(d.FileName, AppInfo.AppDataDir);
                    LicenseService.Reload();
                    ShowLicense();
                    var c = LicenseService.Current;
                    MessageBox.Show(this, c.Message, "Ліцензія", MessageBoxButtons.OK, c.IsPro ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show(this, ex.Message, "Не вдалося завантажити ліцензію", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void SaveAndClose()
        {
            var s = _loaded;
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
