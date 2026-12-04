using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AuditCore;

namespace AuditApp
{
    /// <summary>Technician details shown in reports, logo, report folder, anonymisation.</summary>
    internal sealed class SettingsForm : Form
    {
        private const int MaxLogoBytes = 512 * 1024;

        private readonly TextBox _service = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox _technician = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox _phone = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox _email = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox _website = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox _folder = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly CheckBox _anonymize = new CheckBox { Text = "Приховувати ім'я комп'ютера у звітах", AutoSize = true };
        private readonly PictureBox _logo = new PictureBox { Size = new Size(160, 64), SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
        private readonly ComboBox _theme = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        private static readonly string[] ThemeValues = { ThemeChoice.System, ThemeChoice.Light, ThemeChoice.Dark };
        private string _logoBase64 = "";

        /// <summary>Theme saved by the last successful "Зберегти".</summary>
        public string SavedTheme { get; private set; }
        private string _logoMime = "";

        public SettingsForm()
        {
            Text = "Налаштування";
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var t = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Padding = new Padding(14), Dock = DockStyle.Fill };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Row(t, "Назва сервісу:", _service);
            Row(t, "Ім'я майстра:", _technician);
            Row(t, "Телефон:", _phone);
            Row(t, "E-mail:", _email);
            Row(t, "Сайт:", _website);

            var logoButtons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown };
            var pick = new Button { Text = "Вибрати…", AutoSize = true };
            var clear = new Button { Text = "Прибрати", AutoSize = true };
            pick.Click += (s, e) => PickLogo();
            clear.Click += (s, e) => { _logoBase64 = ""; _logoMime = ""; SetPreview(); };
            logoButtons.Controls.AddRange(new Control[] { pick, clear });
            t.Controls.Add(Lbl("Логотип (PNG/JPG, до 512 КБ):"));
            t.Controls.Add(_logo);
            t.Controls.Add(logoButtons);

            var folderButtons = new FlowLayoutPanel { AutoSize = true };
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
            t.Controls.Add(new Label());

            t.Controls.Add(new Label());
            t.Controls.Add(_anonymize);
            t.SetColumnSpan(_anonymize, 2);

            var ok = new Button { Text = "Зберегти", AutoSize = true, DialogResult = DialogResult.None };
            var cancel = new Button { Text = "Скасувати", AutoSize = true, DialogResult = DialogResult.Cancel };
            ok.Click += (s, e) => SaveAndClose();
            var bottom = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
            bottom.Controls.AddRange(new Control[] { cancel, ok });
            t.Controls.Add(bottom);
            t.SetColumnSpan(bottom, 3);
            Controls.Add(t);
            AcceptButton = ok;
            CancelButton = cancel;

            var st = SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir);
            _service.Text = st.ServiceName;
            _technician.Text = st.TechnicianName;
            _phone.Text = st.Phone;
            _email.Text = st.Email;
            _website.Text = st.Website;
            _folder.Text = st.ReportsFolder;
            _anonymize.Checked = st.AnonymizeMachineName;
            _theme.SelectedIndex = Math.Max(0, Array.IndexOf(ThemeValues, ThemeChoice.Normalize(st.Theme)));
            _logoBase64 = st.LogoBase64 ?? "";
            _logoMime = st.LogoMime ?? "";
            SetPreview();
        }

        private void PickLogo()
        {
            using (var d = new OpenFileDialog { Filter = "Зображення (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var info = new FileInfo(d.FileName);
                if (info.Length > MaxLogoBytes)
                {
                    MessageBox.Show(this, "Файл завеликий: максимум 512 КБ.", "Логотип", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var bytes = File.ReadAllBytes(d.FileName);
                _logoBase64 = Convert.ToBase64String(bytes);
                _logoMime = info.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
                SetPreview();
            }
        }

        private void SetPreview()
        {
            var old = _logo.Image;
            _logo.Image = null;
            if (old != null) old.Dispose();
            if (string.IsNullOrEmpty(_logoBase64)) return;
            try
            {
                using (var ms = new MemoryStream(Convert.FromBase64String(_logoBase64)))
                using (var img = Image.FromStream(ms))
                    _logo.Image = new Bitmap(img);
            }
            catch (Exception) { _logoBase64 = ""; _logoMime = ""; }
        }

        private void SaveAndClose()
        {
            var s = new AppSettings
            {
                ServiceName = _service.Text.Trim(),
                TechnicianName = _technician.Text.Trim(),
                Phone = _phone.Text.Trim(),
                Email = _email.Text.Trim(),
                Website = _website.Text.Trim(),
                LogoBase64 = _logoBase64,
                LogoMime = _logoMime,
                ReportsFolder = _folder.Text.Trim(),
                AnonymizeMachineName = _anonymize.Checked,
                Theme = SelectedTheme()
            };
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

        private static void Row(TableLayoutPanel t, string label, Control c)
        {
            t.Controls.Add(Lbl(label));
            t.Controls.Add(c);
            t.Controls.Add(new Label());
        }

        private static Label Lbl(string text)
        {
            return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 6) };
        }
    }
}
