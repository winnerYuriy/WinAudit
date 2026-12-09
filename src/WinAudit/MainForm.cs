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
        private readonly CheckBox _searchUpdates = new CheckBox { AutoSize = true };
        private static string ProTip { get { return AppInfo.T("ui.main.protip"); } }
        private readonly CheckBox _clientReport = new CheckBox { Checked = true, AutoSize = true };
        private readonly CheckBox _techReport = new CheckBox { Checked = true, AutoSize = true };
        private readonly CheckBox _desktopCopy = new CheckBox { AutoSize = true };
        private readonly AccentButton _start = new AccentButton { Anchor = AnchorStyles.Right };
        private readonly Button _cancel = new Button { AutoSize = true, Visible = false, Anchor = AnchorStyles.Right };
        private readonly GradientProgressBar _progress = new GradientProgressBar { Anchor = AnchorStyles.Left | AnchorStyles.Right, Visible = false, Margin = new Padding(0, 3, 12, 3) };
        private readonly Label _progressText = new Label { AutoSize = true, Visible = false, Anchor = AnchorStyles.Left };
        private readonly TableLayoutPanel _resultPanel = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Visible = false, Margin = new Padding(0, 8, 0, 0) };
        private readonly Label _rating = new Label { AutoSize = false, Height = 44, Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White, Padding = new Padding(10, 0, 0, 0), Name = Theme.KeepColors };
        private readonly Label _counts = new Label { AutoSize = true, MaximumSize = new Size(660, 0) };
        private readonly ToolTip _tips = new ToolTip { AutoPopDelay = 20000, InitialDelay = 400, ReshowDelay = 200, ShowAlways = true };
        private readonly Button _openClient = new Button { AutoSize = true };
        private readonly Button _openTech = new Button { AutoSize = true };
        private readonly Button _openFolder = new Button { AutoSize = true };
        private readonly Button _settings = new Button { AutoSize = true, Anchor = AnchorStyles.Right };
        private readonly Button _all = new Button { AutoSize = true };
        private readonly Button _quick = new Button { AutoSize = true };
        private readonly Button _none = new Button { AutoSize = true };
        private readonly Label _whatHeading = Heading();
        private readonly Label _reportsHeading = Heading();
        private Label _noAdmin;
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
                root.Controls.Add(_noAdmin = new Label
                {
                    BackColor = Color.FromArgb(255, 243, 205), ForeColor = Color.Black, Name = Theme.KeepColors, AutoSize = true, Padding = new Padding(8), Margin = new Padding(0, 0, 0, 10),
                    MaximumSize = new Size(660, 0)
                });

            var settings = _settings;
            settings.Click += (s, e) =>
            {
                var lang = AppInfo.Lang;
                using (var f = new SettingsForm())
                {
                    if (f.ShowDialog(this) == DialogResult.OK) ApplyTheme(f.SavedTheme);
                    if (AppInfo.Lang != lang) { LicenseService.Reload(); ApplyTexts(); }
                    RefreshEdition();   // a license may have been loaded even if the dialog was cancelled
                }
            };

            // Sections
            _whatHeading.Margin = new Padding(0, 0, 0, 4);
            root.Controls.Add(_whatHeading);
            var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            foreach (var s in SectionCatalog.All)
                _sections[s.Id] = new CheckBox { AutoSize = true, Checked = s.Quick, Tag = s.Id };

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
            Button all = _all, quick = _quick, none = _none;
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
            root.Controls.Add(_reportsHeading);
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
                    MessageBox.Show(this, ProTip + "\n\n" + ProductInfo.Contacts(AppInfo.Lang), ProductInfo.ProName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                UpdateState();
            };
            ApplyTexts();
            RefreshEdition();
            _start.Click += async (s, e) => await StartScan();
            _cancel.Click += (s, e) =>
            {
                if (_cts != null) _cts.Cancel();
                _cancel.Enabled = false;
                _progressText.Text = AppInfo.T("ui.main.stopping");
            };
            AcceptButton = _start;
            FormClosing += (s, e) =>
            {
                if (_cts == null) return;
                var answer = MessageBox.Show(this, AppInfo.T("ui.main.closeconfirm"), Text,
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

        /// <summary>Every caption in the current language; called at start and after the language changes in the settings.
        /// Ticks, the edition and the last result stay as they are.</summary>
        private void ApplyTexts()
        {
            if (_noAdmin != null) _noAdmin.Text = AppInfo.T("ui.main.noadmin");
            _settings.Text = AppInfo.T("ui.main.settings");
            _whatHeading.Text = AppInfo.T("ui.main.what");
            foreach (var s in SectionCatalog.All)
            {
                _sections[s.Id].Text = s.TitleIn(AppInfo.Lang);
                _tips.SetToolTip(_sections[s.Id], s.DescriptionIn(AppInfo.Lang));
            }
            _searchUpdates.Text = AppInfo.T("ui.main.searchupdates");
            _tips.SetToolTip(_searchUpdates, AppInfo.T("ui.main.searchupdates.tip"));
            _all.Text = AppInfo.T("ui.main.all");
            _quick.Text = AppInfo.T("ui.main.quick");
            _none.Text = AppInfo.T("ui.main.none");
            _reportsHeading.Text = AppInfo.T("ui.main.reports");
            _clientReport.Text = AppInfo.T("ui.main.client");
            _desktopCopy.Text = AppInfo.T("ui.main.desktop");
            _start.Text = AppInfo.T("ui.main.start");
            _cancel.Text = AppInfo.T("ui.main.cancel");
            _openClient.Text = AppInfo.T("ui.main.openclient");
            _openTech.Text = AppInfo.T("ui.main.opentech");
            _openFolder.Text = AppInfo.T("ui.main.openfolder");
            EditionTexts();
            if (_outcome != null) ResultTexts(_outcome);
            if (_progressText.Visible && _cts == null) _progressText.Text = AppInfo.T(_outcome != null ? "ui.main.done" : "ui.main.preparing");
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

            var problem = ReportsLocation.Problem(SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir).ReportsFolder, AppInfo.Lang);
            if (problem != null)
            {
                MessageBox.Show(this, problem, AppInfo.T("ui.main.reportspath"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                ShowError(AppInfo.T("ui.main.scanfailed"), ex);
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
            ResultTexts(o);
            var cls = Html.RatingClass(o.Rating);
            _rating.BackColor = cls == "critical" ? CriticalColor : cls == "risk" ? RiskColor : GoodColor;
            _openClient.Enabled = o.ClientReportPath != null;
            _openTech.Visible = o.TechReportPath != null;
            _resultPanel.Visible = true;
            _progress.Value = _progress.Maximum;
            _progressText.Text = AppInfo.T("ui.main.done");
        }

        private void ResultTexts(ScanOutcome o)
        {
            var crit = o.Findings.Count(f => f.Severity == Severity.Critical);
            var warn = o.Findings.Count(f => f.Severity == Severity.Warning);
            var failed = o.Scan.Sections.Count(s => !s.Ok);
            _rating.Text = AppInfo.T("ui.main.rating", Html.RatingLabel(o.Rating, AppInfo.Lang));
            _counts.Text = AppInfo.T("ui.main.counts", crit, warn) +
                           (failed > 0 ? AppInfo.T("ui.main.counts.failed", failed) : "") +
                           (o.Scan.Cancelled ? AppInfo.T("ui.main.counts.stopped") : "") +
                           "\n" + AppInfo.T("ui.main.saved", ShortFolder(o.ReportFolder));
        }

        /// <summary>"Reports\PC_2026-12-04_1530" instead of the full path (the full path is one click away).</summary>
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
                _progressText.Text = AppInfo.T("ui.main.preparing");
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
            EditionTexts();
            _techReport.Checked = pro;
            UpdateState();
        }

        private void EditionTexts()
        {
            Text = AppInfo.T("ui.main.title", "WinAudit" + (_pro ? " Pro " : " ") + AppInfo.Version);
            _techReport.Text = AppInfo.T(_pro ? "ui.main.tech" : "ui.main.tech.locked");
            _tips.SetToolTip(_techReport, _pro ? AppInfo.T("ui.main.tech.tip") : ProTip);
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
            catch (Exception ex) { ShowError(AppInfo.T("ui.main.openfailed"), ex); }
        }

        private void ShowError(string title, Exception ex)
        {
            MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static Label Heading()
        {
            return new Label { AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Margin = new Padding(0, 12, 0, 4) };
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
