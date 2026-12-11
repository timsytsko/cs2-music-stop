using System.Drawing;
using Cs2MusicStop.Core;

namespace Cs2MusicStop;

internal sealed class DesktopApplication : ApplicationContext
{
    private const string AppName = "CS2 Music Stop";
    private readonly Form _window = new()
    {
        Text = AppName,
        Icon = SystemIcons.Application,
        StartPosition = FormStartPosition.CenterScreen,
        AutoScaleMode = AutoScaleMode.Font,
        ClientSize = new Size(420, 160),
        FormBorderStyle = FormBorderStyle.FixedDialog,
        MaximizeBox = false
    };
    private readonly Label _status = new() { AutoSize = true };
    private readonly Button _toggleButton = new() { AutoSize = true };
    private readonly TextBox _playbackMessage = new()
    {
        AccessibleName = "Last playback message",
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical
    };
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _toggleItem = new();
    private readonly ToolStripMenuItem _exitItem = new("Exit");
    private readonly NotifyIcon _tray;
    private WebApplication? _app;
    private RoundController? _controller;
    private bool _enabled = true;

    internal DesktopApplication()
    {
        var layout = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 3,
            Dock = DockStyle.Fill,
            Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(_status, 0, 0);
        layout.Controls.Add(_toggleButton, 0, 1);
        layout.Controls.Add(_playbackMessage, 0, 2);
        _window.Controls.Add(layout);

        _menu.Items.Add("Open", null, (_, _) => OpenWindow());
        _menu.Items.Add(_toggleItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_exitItem);
        _tray = new NotifyIcon { Icon = SystemIcons.Application, ContextMenuStrip = _menu };

        _window.Shown += async (_, _) => await StartAsync();
        _window.FormClosing += (_, e) =>
        {
            if (e.CloseReason != CloseReason.UserClosing)
                return;

            e.Cancel = true;
            _window.Hide();
        };
        _tray.DoubleClick += (_, _) => OpenWindow();
        _toggleButton.Click += async (_, _) => await ToggleAsync();
        _toggleItem.Click += async (_, _) => await ToggleAsync();
        _exitItem.Click += async (_, _) => await ExitAsync();

        SetControls("Starting…", allowActions: false);
        _tray.Visible = true;
        MainForm = _window;
    }

    internal int ExitCode { get; private set; }

    private async Task StartAsync()
    {
        try
        {
            IProgress<string> playbackMessages = new Progress<string>(message => _playbackMessage.Text = message);
            _app = Program.BuildHost(out _controller, playbackMessages.Report);
            await _app.StartAsync();
            SetControls("Enabled", allowActions: true);
        }
        catch (Exception error)
        {
            ShowError("Could not start the CS2 GSI listener.", error);
            await ExitAsync();
        }
    }

    private async Task ToggleAsync()
    {
        if (!_toggleButton.Enabled || _controller is not { } controller)
            return;

        bool enable = !_enabled;
        SetControls(enable ? "Enabling…" : "Disabling…", allowActions: false);
        var resumeFailure = await controller.SetEnabledAsync(enable);
        _enabled = enable;
        SetControls(_enabled ? "Enabled" : "Disabled", allowActions: true);
        if (resumeFailure is not null)
        {
            _playbackMessage.Text = resumeFailure;
            OpenWindow();
        }
    }

    private void SetControls(string status, bool allowActions)
    {
        _status.Text = status;
        _tray.Text = $"{AppName} — {status}";
        _toggleButton.Text = _toggleItem.Text = _enabled ? "Disable" : "Enable";
        _toggleButton.Enabled = _toggleItem.Enabled = _exitItem.Enabled = allowActions;
    }

    private void OpenWindow()
    {
        _window.Show();
        if (_window.WindowState == FormWindowState.Minimized)
            _window.WindowState = FormWindowState.Normal;
        _window.Activate();
    }

    private async Task ExitAsync()
    {
        SetControls("Exiting…", allowActions: false);
        try
        {
            await using var app = _app;
            if (_controller is not null)
                await _controller.SetEnabledAsync(false);
            if (app is not null)
                await app.StopAsync();
        }
        catch (Exception error)
        {
            ShowError("Could not shut down the CS2 GSI listener.", error);
        }
        finally
        {
            _tray.Visible = false;
            ExitThread();
        }
    }

    private void ShowError(string message, Exception error)
    {
        ExitCode = 1;
        MessageBox.Show($"{message}{Environment.NewLine}{Environment.NewLine}{error.Message}",
            AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Dispose();
            _menu.Dispose();
        }

        base.Dispose(disposing);
    }
}
