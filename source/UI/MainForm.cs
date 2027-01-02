using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CameraMonitor.Core;
using CameraMonitor.Sys;
using WUH.Shared;

namespace CameraMonitor.UI
{
    public sealed class MainForm : UtilityForm
    {
        private const string AppName = Tool.AppName;
        private readonly bool _sample = Environment.GetEnvironmentVariable("WUH_SAMPLE") != null;
        private readonly ConsentStore _store = new ConsentStore();
        private readonly Timer _timer = new Timer { Interval = 2000 };
        private readonly StatusPanel _status;
        private readonly CheckBox _notify;
        private readonly AppListView _list;
        private readonly TextBox _path;
        private readonly Button _open;
        private readonly NotifyIcon _tray;
        private List<AppUse> _all;
        private List<AppUse> _shown = new List<AppUse>();
        private bool _reading;
        private string _statusShown;

        public MainForm() : base(AppName, Tool.Subtitle, 860, true, false)
        {
            _status = NewStatusPanel();
            Root.Controls.Add(_status);

            _notify = Option("Notify me when an app starts using the " + Tool.Device);
            Root.Controls.Add(_notify);

            _list = new AppListView(Theme, Font)
            {
                Size = new Size(ContentWidth, S(270)),
                Margin = new Padding(0, S(6), 0, S(6)),
                AccessibleName = "Apps that used the " + Tool.Device,
                ShowItemToolTips = true,
            };
            var columns = new[] { "App", "Status", "Last started", "Last stopped", "Duration", "Path or package" };
            var widths = new[] { 180, 120, 128, 128, 90, 200 };
            for (var i = 0; i < columns.Length; i++) _list.Columns.Add(columns[i], Px(widths[i]));
            _list.ClientSizeChanged += (s, e) => FitLastColumn();
            _list.SelectedIndexChanged += (s, e) => ShowSelected();
            Root.Controls.Add(_list);

            _path = new TextBox
            {
                ReadOnly = true, Width = ContentWidth, BorderStyle = BorderStyle.None,
                BackColor = Theme.Background, ForeColor = Theme.MutedText, Font = new Font("Segoe UI", 8.75f),
                Margin = new Padding(0, 0, 0, S(12)), AccessibleName = "Path of the selected app",
            };
            Root.Controls.Add(_path);

            _open = SecondaryButton("Open file location", 150);
            var settings = SecondaryButton(Tool.SettingsButton, 210);
            var close = SecondaryButton("Close");
            Root.Controls.Add(ActionRow(new[] { _open, settings }, close));
            Root.Controls.Add(FooterLabel(
                "Version " + Version + "  \u00B7  Read-only: it shows the record Windows keeps and changes nothing. It only watches while " +
                "it is open. Nothing is saved or sent over the internet."));

            var menu = new ContextMenuStrip();
            menu.Items.Add("Show " + AppName, null, (s, e) => RestoreFromTray());
            menu.Items.Add("Close", null, (s, e) => Close());
            _tray = new NotifyIcon { Icon = LoadAppIcon(), Text = AppName, ContextMenuStrip = menu, Visible = false };
            _tray.DoubleClick += (s, e) => RestoreFromTray();
            _tray.BalloonTipClicked += (s, e) => RestoreFromTray();

            _notify.CheckedChanged += (s, e) =>
            {
                _tray.Visible = _notify.Checked;
                if (_notify.Checked)
                    _tray.ShowBalloonTip(4000, "Notifications are on", "While this window is open or minimised, you are told when an app starts using the " + Tool.Device + ".", ToolTipIcon.Info);
            };
            _open.Click += (s, e) => OpenLocation();
            settings.Click += (s, e) => OpenSettings(Tool.SettingsUri);
            close.Click += (s, e) => Close();
            CancelButton = close;
            _timer.Tick += (s, e) => Refresh(false);
            _open.Enabled = false;
            FinishLayout();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _status.Show(StatusKind.Progress, "Loading the usage record\u2026");
            Refresh(true);
            _timer.Start();
            _list.Focus();
        }

        private async void Refresh(bool first)
        {
            if (_reading) return;
            _reading = true;
            try
            {
                var apps = await Task.Run(() => _sample ? SampleData.Rows(DateTime.UtcNow) : _store.Load(ConsentStore.BootTimeUtc()));
                if (IsDisposed) return;
                var started = _sample ? new List<AppUse>() : Usage.Started(_all, apps);
                _all = apps;
                Apply();
                if (_notify.Checked && started.Count > 0) Notify(started);
            }
            finally { _reading = false; }
        }

        private void Notify(List<AppUse> started)
        {
            var lines = started.Select(a => a.Name).Distinct().ToList();
            var text = string.Join("\n", lines.Take(3)) + (lines.Count > 3 ? "\nand " + (lines.Count - 3) + " more" : "");
            _tray.ShowBalloonTip(6000, Tool.DeviceTitle + " in use", text, ToolTipIcon.Warning);
        }

        private string[] Row(AppUse a, DateTime now) => new[]
        {
            a.Name, a.StatusText, Usage.TimeText(a.Start, now),
            a.InUse ? "\u2014" : Usage.TimeText(a.Stop, now), Usage.DurationText(a.Duration(now)), a.Path,
        };

        private void Apply()
        {
            if (_all == null) return;
            var now = DateTime.UtcNow;
            var shown = _all;
            var sameOrder = shown.Select(a => a.Id).SequenceEqual(_shown.Select(a => a.Id));
            var selected = _list.SelectedIndices.Count > 0 ? _shown[_list.SelectedIndices[0]].Id : null;
            _shown = shown;

            // Update cells in place when the rows are the same, so the list does not flicker or scroll away.
            _list.BeginUpdate();
            if (!sameOrder) _list.Items.Clear();
            for (var r = 0; r < shown.Count; r++)
            {
                var cells = Row(shown[r], now);
                if (!sameOrder)
                {
                    var item = new ListViewItem(cells) { ToolTipText = shown[r].Name + "\n" + shown[r].Path };
                    _list.Items.Add(item);
                    if (shown[r].Id == selected) item.Selected = item.Focused = true;
                }
                else
                {
                    var subs = _list.Items[r].SubItems;
                    for (var i = 0; i < cells.Length; i++)
                        if (subs[i].Text != cells[i]) subs[i].Text = cells[i];
                }
            }
            _list.EndUpdate();
            if (!sameOrder) FitLastColumn();
            ShowSelected();
            ShowSummary();
        }

        private void ShowSummary()
        {
            var live = Usage.Summary(_all, Tool.DeviceTitle);
            string message;
            StatusKind kind;
            if (live.Length > 0) { kind = StatusKind.Warning; message = live + "."; }
            else if (!_sample && !_store.Available) { kind = StatusKind.Warning; message = "Windows has no " + Tool.Device + " usage record on this PC that this tool can read."; }
            else { kind = StatusKind.Success; message = "Windows shows no app using the " + Tool.Device + " right now."; }
            if (message != _statusShown) _status.Show(kind, _statusShown = message);
            var tip = live.Length > 0 ? Tool.DeviceTitle + " in use" : AppName;
            if (_tray.Text != tip) _tray.Text = tip;
        }

        private AppUse Selected => _list.SelectedIndices.Count > 0 && _list.SelectedIndices[0] < _shown.Count ? _shown[_list.SelectedIndices[0]] : null;

        private void ShowSelected()
        {
            var a = Selected;
            var text = a == null ? (_shown.Count == 0 ? "Windows has not recorded any app using the " + Tool.Device + "." : "Select a row to see its full path.") : a.Path;
            if (_path.Text != text) _path.Text = text;
            var canOpen = !_sample && a != null && a.Desktop && ConsentStore.IsLocal(a.Path);
            if (_open.Enabled != canOpen) _open.Enabled = canOpen;
        }

        private void FitLastColumn()
        {
            if (!_list.IsHandleCreated) return;
            var used = 0;
            for (var i = 0; i < _list.Columns.Count - 1; i++) used += _list.Columns[i].Width;
            var width = Math.Max(Px(80), _list.ClientSize.Width - used - 1);
            var last = _list.Columns[_list.Columns.Count - 1];
            if (last.Width != width) last.Width = width;
        }

        private void OpenLocation()
        {
            var a = Selected;
            if (a == null || !a.Desktop) return;
            if (!File.Exists(a.Path))
            {
                _status.Show(StatusKind.Error, _statusShown = "That file is no longer there. The app may have been updated or removed.", a.Path);
                return;
            }
            try { Process.Start("explorer.exe", "/select,\"" + a.Path + "\""); }
            catch (Win32Exception) { _status.Show(StatusKind.Error, _statusShown = "File Explorer could not be opened."); }
        }

        private void OpenSettings(string page)
        {
            try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true }); }
            catch (Win32Exception) { _status.Show(StatusKind.Error, _statusShown = "Windows Settings could not be opened. Open Settings, then Privacy & security."); }
        }

        // Minimising goes to the tray only while notifications are on (the tray icon is then visible).
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_tray != null && _tray.Visible && WindowState == FormWindowState.Minimized)
            {
                Hide();
                _tray.ShowBalloonTip(4000, "Still watching", "It is here in the notification area. Double-click to open it.", ToolTipIcon.Info);
            }
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            base.OnFormClosed(e);
        }
    }
}
