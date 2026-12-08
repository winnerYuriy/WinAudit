using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinAudit.Core;
using Microsoft.Win32;

namespace WinAudit
{
    /// <summary>Main window: choose sections and report types, run the scan, open the reports.</summary>
    internal sealed class MainForm : Form
    {
        private static readonly Color CriticalColor = Color.FromArgb(198, 40, 40);
        private static readonly Color RiskColor = Color.FromArgb(230, 126, 0);
        private static readonly Color GoodColor = Color.FromArgb(46, 125, 50);

        private readonly Dictionary<string, CheckBox> _sections = new Dictionary<string, CheckBox>();
        private readonly CheckBox _searchUpdates = new CheckBox { Text = "шукати доступні оновлення (довго)", AutoSize = true };
        private const string ProTip = "Детальний звіт з інструкціями «Як виправити» — у WinAudit Pro. Ліцензія: ⚙ Налаштування.";
        private readonly CheckBox _clientReport = new CheckBox { Text = "Короткий", Checked = true, AutoSize = true };
        private readonly CheckBox _techReport = new CheckBox { Text = "Детальний", Checked = true, AutoSize = true };
        private readonly CheckBox _desktopCopy = new CheckBox { Text = "Зберегти короткий звіт на робочий стіл", AutoSize = true };
        private readonly AccentButton _start = new AccentButton { Text = "▶  Почати перевірку", Anchor = AnchorStyles.Right };
        private readonly Button _cancel = new Button { Text = "Скасувати", AutoSize = true, Visible = false, Anchor = AnchorStyles.Right };
        private readonly GradientProgressBar _progress = new GradientProgressBar { Anchor = AnchorStyles.Left | AnchorStyles.Right, Visible = false, Margin = new Padding(0, 3, 12, 3) };
        private readonly Label _progressText = new Label { AutoSize = true, Visible = false, Anchor = AnchorStyles.Left };
        private readonly TableLayoutPanel _resultPanel = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Visible = false, Margin = new Padding(0, 8, 0, 0) };
        private readonly Label _rating = new Label { AutoSize = false, Height = 44, Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White, Padding = new Padding(10, 0, 0, 0), Name = Theme.KeepColors };
        private readonly Label _counts = new Label { AutoSize = true, MaximumSize = new Size(660, 0) };
        private readonly ToolTip _tips = new ToolTip { AutoPopDelay = 20000, InitialDelay = 400, ReshowDelay = 200, ShowAlways = true };
        private readonly Button _openClient = new Button { Text = "Відкрити короткий звіт", AutoSize = true };
        private readonly Button _openTech = new Button { Text = "Відкрити детальний звіт", AutoSize = true };
        private readonly Button _openFolder = new Button { Text = "Відкрити папку", AutoSize = true };
        private readonly List<Control> _inputs = new List<Control>();

        private CancellationTokenSource _cts;
        private ScanOutcome _outcome;
        private string _themeChoice = ThemeChoice.System;
        private bool _pro;

        public MainForm()
        {
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;   // the window is not meant to be full screen
            MinimumSize = new Size(640, 520);
            Size = new Size(720, 640);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14), AutoScroll = true };
            Controls.Add(root);

            if (!IsElevated())
                root.Controls.Add(new Label
                {
                    Text = "Програма запущена без прав адміністратора — частина перевірок буде неповною. Запустіть її від імені адміністратора.",
                    BackColor = Color.FromArgb(255, 243, 205), ForeColor = Color.Black, Name = Theme.KeepColors, AutoSize = true, Padding = new Padding(8), Margin = new Padding(0, 0, 0, 10),
                    MaximumSize = new Size(660, 0)
                });

            var settings = new Button { Text = "⚙ Налаштування", AutoSize = true, Anchor = AnchorStyles.Right };
            settings.Click += (s, e) =>
            {
                using (var f = new SettingsForm())
                {
                    if (f.ShowDialog(this) == DialogResult.OK) ApplyTheme(f.SavedTheme);
                    RefreshEdition();   // a license may have been loaded even if the dialog was cancelled
                }
            };

            // Sections
            var first = Heading("Що перевіряти:");
            first.Margin = new Padding(0, 0, 0, 4);
            root.Controls.Add(first);
            var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            foreach (var s in SectionCatalog.All)
            {
                _sections[s.Id] = new CheckBox { Text = s.Title, AutoSize = true, Checked = s.Quick, Tag = s.Id };
                _tips.SetToolTip(_sections[s.Id], s.Description);
            }
            _tips.SetToolTip(_searchUpdates, "Запитати Windows Update, які оновлення доступні. Потрібен інтернет; може тривати кілька хвилин.");

            var left = Column(_sections["license"], _sections["protection"], _sections["updates"], Indent(_searchUpdates), _sections["firewall"]);
            var right = Column(_sections["network"], _sections["accounts"], _sections["system"], _sections["autostart"]);
            grid.Controls.Add(left, 0, 0);
            grid.Controls.Add(right, 1, 0);
            var extra = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top };
            extra.Controls.AddRange(new Control[] { _sections["software"], _sections["browsers"], _sections["policies"] });
            grid.Controls.Add(extra, 0, 1);
            grid.SetColumnSpan(extra, 2);
            root.Controls.Add(grid);

            var presets = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            var all = new Button { Text = "Вибрати все", AutoSize = true };
            var quick = new Button { Text = "Швидка перевірка", AutoSize = true };
            var none = new Button { Text = "Зняти все", AutoSize = true };
            all.Click += (s, e) => SetSections(SectionCatalog.All.Select(x => x.Id));
            quick.Click += (s, e) => { SetSections(SectionCatalog.QuickIds); _searchUpdates.Checked = false; };
            none.Click += (s, e) => { SetSections(new string[0]); _searchUpdates.Checked = false; };
            presets.Controls.AddRange(new Control[] { all, quick, none });
            // Preset buttons on the left, settings on the right of the same row.
            var buttonsRow = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
            buttonsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttonsRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsRow.Controls.Add(presets, 0, 0);
            buttonsRow.Controls.Add(settings, 1, 0);
            root.Controls.Add(buttonsRow);

            // Reports
            root.Controls.Add(Heading("Звіти:"));
            var reports = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top };
            reports.Controls.AddRange(new Control[] { _clientReport, _techReport });
            root.Controls.Add(reports);
            root.Controls.Add(Indent(_desktopCopy));

            // Progress + start/cancel
            var run = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 12, 0, 0) };
            run.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            run.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            run.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            run.Controls.Add(_progress, 0, 0);
            run.Controls.Add(_cancel, 1, 0);
            run.Controls.Add(_start, 2, 0);
            run.Controls.Add(_progressText, 0, 1);
            run.SetColumnSpan(_progressText, 3);
            root.Controls.Add(run);

            // Result
            BuildResultPanel();
            root.Controls.Add(_resultPanel);

            // Every row takes only the height it needs; spare height goes to an empty last row,
            // so there are no gaps between the blocks.
            root.RowCount = root.Controls.Count + 1;
            root.RowStyles.Clear();
            for (int i = 0; i < root.Controls.Count; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _inputs.AddRange(new Control[] { settings, grid, presets, reports, _desktopCopy });
            foreach (var cb in _sections.Values) cb.CheckedChanged += (s, e) => UpdateState();
            _sections["updates"].CheckedChanged += (s, e) => { _searchUpdates.Enabled = _sections["updates"].Checked; if (!_searchUpdates.Enabled) _searchUpdates.Checked = false; };
            _clientReport.CheckedChanged += (s, e) => { _desktopCopy.Enabled = _clientReport.Checked; UpdateState(); };
            _techReport.CheckedChanged += (s, e) =>
            {
                // Lite: the box stays clickable so its tooltip shows; ticking it explains where to get Pro.
                if (_techReport.Checked && !_pro)
                {
                    _techReport.Checked = false;
                    MessageBox.Show(this, ProTip + "\n\n" + ProductInfo.PurchaseContacts, ProductInfo.ProName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                UpdateState();
            };
            RefreshEdition();
            _start.Click += async (s, e) => await StartScan();
            _cancel.Click += (s, e) =>
            {
                if (_cts != null) _cts.Cancel();
                _cancel.Enabled = false;
                _progressText.Text = "Зупиняю після поточного розділу…";
            };
            AcceptButton = _start;
            FormClosing += (s, e) =>
            {
                if (_cts == null) return;
                var answer = MessageBox.Show(this, "Перевірка ще триває. Зупинити її й закрити програму?", Text,
                                             MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) { e.Cancel = true; return; }
                _cts.Cancel();   // Program.Main ends the process, background sections included
            };
            UpdateState();

            ApplyTheme(SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir).Theme);
            // "Як у Windows": follow the Windows light/dark switch while the program is open.
            UserPreferenceChangedEventHandler onPrefs = (s, e) =>
            {
                if (_themeChoice == ThemeChoice.System && IsHandleCreated)
                    BeginInvoke((Action)(() => ApplyTheme(_themeChoice)));
            };
            SystemEvents.UserPreferenceChanged += onPrefs;
            FormClosed += (s, e) => SystemEvents.UserPreferenceChanged -= onPrefs;
        }

        private void ApplyTheme(string choice)
        {
            _themeChoice = ThemeChoice.Normalize(choice);
            Theme.Apply(this, Theme.IsDark(_themeChoice));
        }

        private void BuildResultPanel()
        {
            var t = _resultPanel;
            _rating.Font = new Font(Font.FontFamily, 16F, FontStyle.Bold);
            t.Controls.Add(_rating);
            t.Controls.Add(_counts);
            var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Left, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
            buttons.Controls.AddRange(new Control[] { _openClient, _openTech, _openFolder });
            t.Controls.Add(buttons);
            _rating.Dock = DockStyle.Fill;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _openClient.Click += (s, e) => Open(_outcome != null ? _outcome.ClientReportPath : null);
            _openTech.Click += (s, e) => Open(_outcome != null ? _outcome.TechReportPath : null);
            _openFolder.Click += (s, e) => Open(_outcome != null ? _outcome.ReportFolder : null);
        }

        private async Task StartScan()
        {
            var options = new ScanOptions { SearchPendingUpdates = _searchUpdates.Checked && _sections["updates"].Checked };
            foreach (var kv in _sections) if (kv.Value.Checked) options.Sections.Add(kv.Key);
            if (options.Sections.Count == 0 || !(_clientReport.Checked || (_techReport.Checked && _pro))) return;

            var problem = ReportsLocation.Problem(SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir).ReportsFolder);
            if (problem != null)
            {
                MessageBox.Show(this, problem, "Шлях збереження звітів", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetRunning(true);
            _cts = new CancellationTokenSource();
            var progress = new Progress<ScanProgress>(p =>
            {
                _progress.Maximum = p.Total;
                _progress.Value = Math.Max(0, Math.Min(p.Total, p.Index - 1));
                if (_cancel.Enabled) _progressText.Text = p.Index + " / " + p.Total + " · " + p.Title + "…";
            });
            var client = _clientReport.Checked;
            var tech = _techReport.Checked && _pro;
            var desktop = _desktopCopy.Checked && client;
            var token = _cts.Token;
            try
            {
                _outcome = await Task.Run(() => ScanService.Run(options, client, tech, null, desktop, progress, token));
                ShowResult(_outcome);
            }
            catch (Exception ex)
            {
                ShowError("Перевірку не вдалося завершити", ex);
            }
            finally
            {
                var done = _cts;
                _cts = null;
                done.Dispose();
                SetRunning(false);
            }
        }

        private void ShowResult(ScanOutcome o)
        {
            var crit = o.Findings.Count(f => f.Severity == Severity.Critical);
            var warn = o.Findings.Count(f => f.Severity == Severity.Warning);
            var failed = o.Scan.Sections.Count(s => !s.Ok);
            _rating.Text = "Оцінка: " + o.Rating;
            _rating.BackColor = o.Rating == "Критично" ? CriticalColor : o.Rating == "Є ризики" ? RiskColor : GoodColor;
            _counts.Text = "Критичних: " + crit + " · Попереджень: " + warn +
                           (failed > 0 ? " · Не вдалося перевірити: " + failed : "") +
                           (o.Scan.Cancelled ? " · перевірку зупинено" : "") +
                           "\nЗвіти збережено: " + ShortFolder(o.ReportFolder);
            _openClient.Enabled = o.ClientReportPath != null;
            _openTech.Visible = o.TechReportPath != null;
            _resultPanel.Visible = true;
            _progress.Value = _progress.Maximum;
            _progressText.Text = "Готово.";
        }

        /// <summary>"Звіти\PC_2026-12-04_1530" instead of the full path (the full path is one click away).</summary>
        private static string ShortFolder(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            var name = System.IO.Path.GetFileName(path.TrimEnd('\\'));
            var parent = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path.TrimEnd('\\')) ?? "");
            return string.IsNullOrEmpty(parent) ? name : parent + "\\" + name;
        }

        private void SetRunning(bool running)
        {
            foreach (var c in _inputs) c.Enabled = !running;
            _start.Enabled = !running;
            _cancel.Visible = running;
            _cancel.Enabled = running;
            _progress.Visible = true;
            _progressText.Visible = true;
            if (running)
            {
                _resultPanel.Visible = false;
                _progress.Value = 0;
                _progressText.Text = "Підготовка…";
                UseWaitCursor = true;
            }
            else
            {
                UseWaitCursor = false;
                UpdateState();
            }
        }

        private void UpdateState()
        {
            _start.Enabled = _cts == null && _sections.Values.Any(c => c.Checked) && (_clientReport.Checked || (_techReport.Checked && _pro));
        }

        /// <summary>Lite: the detailed report is locked; Pro: available. Also updates the window title.</summary>
        private void RefreshEdition()
        {
            bool pro = _pro = LicenseService.Current.IsPro;
            Text = "WinAudit" + (pro ? " Pro " : " ") + AppInfo.Version + " — утиліта перевірки безпеки ОС Windows 10/11";
            _techReport.Text = pro ? "Детальний" : "Детальний 🔒 Pro";
            _techReport.Checked = pro;
            _tips.SetToolTip(_techReport, pro ? "Усі знахідки з технічними деталями та інструкціями «Як виправити»." : ProTip);
            UpdateState();
        }

        private void SetSections(IEnumerable<string> ids)
        {
            var set = new HashSet<string>(ids);
            foreach (var kv in _sections) kv.Value.Checked = set.Contains(kv.Key);
        }

        private void Open(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { ShowError("Не вдалося відкрити", ex); }
        }

        private void ShowError(string title, Exception ex)
        {
            MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static Label Heading(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Margin = new Padding(0, 12, 0, 4) };
        }

        private static Control Indent(Control c)
        {
            c.Margin = new Padding(22, 0, 0, 4);
            return c;
        }

        private static FlowLayoutPanel Column(params Control[] items)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
            p.Controls.AddRange(items);
            return p;
        }

        private static bool IsElevated()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch (Exception) { return false; }
        }
    }
}
