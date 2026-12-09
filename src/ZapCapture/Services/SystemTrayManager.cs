using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of system tray management service
/// </summary>
public class SystemTrayManager : ISystemTrayManager
{
    private readonly ILogger<SystemTrayManager> _logger;
    private readonly ISettingsManager _settingsManager;
    private NotifyIcon? _notifyIcon;
    private ContextMenuStrip? _contextMenu;
    private ToolStripMenuItem? _startStopMenuItem;
    private ToolStripMenuItem? _recentFilesMenuItem;
    private bool _isRecording;
    private bool _disposed;

    // Events
    public event EventHandler? StartRecordingRequested;
    public event EventHandler? StopRecordingRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler<RecentFileClickedEventArgs>? RecentFileClicked;
    public event EventHandler? OpenFolderRequested;

    public SystemTrayManager(ILogger<SystemTrayManager> logger, ISettingsManager settingsManager)
    {
        _logger = logger;
        _settingsManager = settingsManager;
    }

    public void Initialize()
    {
        try
        {
            _logger.LogInformation("Initializing system tray interface");

            // Create the NotifyIcon
            _notifyIcon = new NotifyIcon
            {
                Text = "ZapCapture MVP - Ready",
                Visible = true,
                Icon = CreateDefaultIcon()
            };

            // Create context menu
            CreateContextMenu();
            _notifyIcon.ContextMenuStrip = _contextMenu;

            // Handle double-click to start/stop recording
            _notifyIcon.DoubleClick += OnNotifyIconDoubleClick;

            // Handle balloon tip clicks
            _notifyIcon.BalloonTipClicked += OnBalloonTipClicked;

            _logger.LogInformation("System tray interface initialized successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize system tray interface");
            throw;
        }
    }

    public void ShowRecordingStatus(bool isRecording)
    {
        if (_notifyIcon == null) return;

        _isRecording = isRecording;

        try
        {
            if (isRecording)
            {
                _notifyIcon.Text = "ZapCapture MVP - Recording...";
                _notifyIcon.Icon = CreateRecordingIcon();
                _startStopMenuItem!.Text = "⏹ Stop Recording";
                _startStopMenuItem.Image = CreateStopImage();
            }
            else
            {
                _notifyIcon.Text = "ZapCapture MVP - Ready";
                _notifyIcon.Icon = CreateDefaultIcon();
                _startStopMenuItem!.Text = "⏺ Start Recording";
                _startStopMenuItem.Image = CreateStartImage();
            }

            _logger.LogDebug("Recording status updated: {IsRecording}", isRecording);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update recording status");
        }
    }

    public void ShowNotification(string title, string message, int timeout = 3000)
    {
        if (_notifyIcon == null) return;

        try
        {
            var settings = _settingsManager.LoadSettings();
            if (!settings.ShowNotifications) return;

            _notifyIcon.ShowBalloonTip(timeout, title, message, ToolTipIcon.Info);
            _logger.LogDebug("Notification shown: {Title} - {Message}", title, message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to show notification");
        }
    }

    public void UpdateRecentFiles(List<string> recentFiles)
    {
        if (_recentFilesMenuItem == null) return;

        try
        {
            // Clear existing items
            _recentFilesMenuItem.DropDownItems.Clear();

            if (recentFiles.Count == 0)
            {
                var noFilesItem = new ToolStripMenuItem("No recent files")
                {
                    Enabled = false
                };
                _recentFilesMenuItem.DropDownItems.Add(noFilesItem);
            }
            else
            {
                // Add recent files (limit to 10)
                var filesToShow = recentFiles.Take(10).ToList();
                foreach (var filePath in filesToShow)
                {
                    if (File.Exists(filePath))
                    {
                        var fileName = Path.GetFileName(filePath);
                        var fileItem = new ToolStripMenuItem(fileName)
                        {
                            Tag = filePath,
                            ToolTipText = filePath
                        };

                        // Add sub-menu for file actions
                        var openItem = new ToolStripMenuItem("▶ Open", null, (s, e) =>
                            RecentFileClicked?.Invoke(this, new RecentFileClickedEventArgs(filePath, RecentFileAction.Open)));

                        var showInExplorerItem = new ToolStripMenuItem("📁 Show in Explorer", null, (s, e) =>
                            RecentFileClicked?.Invoke(this, new RecentFileClickedEventArgs(filePath, RecentFileAction.ShowInExplorer)));

                        var copyPathItem = new ToolStripMenuItem("📋 Copy Path", null, (s, e) =>
                            RecentFileClicked?.Invoke(this, new RecentFileClickedEventArgs(filePath, RecentFileAction.CopyPath)));

                        fileItem.DropDownItems.AddRange(new[] { openItem, showInExplorerItem, copyPathItem });
                        _recentFilesMenuItem.DropDownItems.Add(fileItem);
                    }
                }

                // Add separator and "Open Folder" option
                if (filesToShow.Count > 0)
                {
                    _recentFilesMenuItem.DropDownItems.Add(new ToolStripSeparator());
                    var openFolderItem = new ToolStripMenuItem("📂 Open Output Folder", null, (s, e) =>
                        OpenFolderRequested?.Invoke(this, EventArgs.Empty));
                    _recentFilesMenuItem.DropDownItems.Add(openFolderItem);
                }
            }

            _logger.LogDebug("Recent files menu updated with {Count} files", recentFiles.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update recent files menu");
        }
    }

    private void CreateContextMenu()
    {
        _contextMenu = new ContextMenuStrip();

        // Start/Stop Recording
        _startStopMenuItem = new ToolStripMenuItem("⏺ Start Recording", CreateStartImage(), OnStartStopClicked)
        {
            Font = new Font(_contextMenu.Font, System.Drawing.FontStyle.Bold)
        };
        _contextMenu.Items.Add(_startStopMenuItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // Recent Files
        _recentFilesMenuItem = new ToolStripMenuItem("📁 Recent Files");
        _contextMenu.Items.Add(_recentFilesMenuItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // Settings
        var settingsItem = new ToolStripMenuItem("⚙ Settings", null, OnSettingsClicked);
        _contextMenu.Items.Add(settingsItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // Exit
        var exitItem = new ToolStripMenuItem("❌ Exit", null, OnExitClicked);
        _contextMenu.Items.Add(exitItem);

        // Initialize recent files menu
        UpdateRecentFiles(new List<string>());
    }

    private void OnNotifyIconDoubleClick(object? sender, EventArgs e)
    {
        if (_isRecording)
            StopRecordingRequested?.Invoke(this, EventArgs.Empty);
        else
            StartRecordingRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnStartStopClicked(object? sender, EventArgs e)
    {
        if (_isRecording)
            StopRecordingRequested?.Invoke(this, EventArgs.Empty);
        else
            StartRecordingRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnSettingsClicked(object? sender, EventArgs e)
    {
        SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnExitClicked(object? sender, EventArgs e)
    {
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnBalloonTipClicked(object? sender, EventArgs e)
    {
        // Open output folder when notification is clicked
        OpenFolderRequested?.Invoke(this, EventArgs.Empty);
    }

    private Icon CreateDefaultIcon()
    {
        // Create a simple blue circle icon
        var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.FillEllipse(new SolidBrush(Color.FromArgb(74, 144, 226)), 2, 2, 12, 12);
            g.DrawEllipse(new Pen(Color.White, 1), 2, 2, 12, 12);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private Icon CreateRecordingIcon()
    {
        // Create a red circle icon for recording
        var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.FillEllipse(new SolidBrush(Color.FromArgb(220, 53, 69)), 2, 2, 12, 12);
            g.DrawEllipse(new Pen(Color.White, 1), 2, 2, 12, 12);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private System.Drawing.Image CreateStartImage()
    {
        var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.FillEllipse(new SolidBrush(Color.FromArgb(40, 167, 69)), 2, 2, 12, 12);
        }
        return bitmap;
    }

    private System.Drawing.Image CreateStopImage()
    {
        var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.FillRectangle(new SolidBrush(Color.FromArgb(220, 53, 69)), 4, 4, 8, 8);
        }
        return bitmap;
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                try
                {
                    _notifyIcon?.Dispose();
                    _contextMenu?.Dispose();
                    _logger.LogInformation("System tray interface disposed");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error disposing system tray interface");
                }
            }
            _disposed = true;
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}