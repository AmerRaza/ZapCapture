using Microsoft.Extensions.Logging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using MessageBox = System.Windows.MessageBox;
using Brushes = System.Windows.Media.Brushes;

namespace ZapCapture.Views;

/// <summary>
/// Real-time debug console window for ZapCapture
/// </summary>
public partial class DebugConsoleWindow : Window
{
    private readonly object _lockObject = new();
    private int _logCount = 0;
    private readonly List<string> _logEntries = new();

    public DebugConsoleWindow()
    {
        InitializeComponent();
        
        // Set window properties
        Topmost = false;
        ShowInTaskbar = true;
        
        // Add initial welcome message
        AddLogEntry(LogLevel.Information, "ZapCapture Debug Console", "Debug console initialized - Ready to capture logs! 🚀");
        AddLogEntry(LogLevel.Information, "Instructions", "This window shows real-time logging from ZapCapture components");
        AddLogEntry(LogLevel.Debug, "Tip", "Try Ctrl + Left Click + Hold for 3 seconds to trigger area selection");
    }

    public void AddLogEntry(LogLevel level, string category, string message)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => AddLogEntry(level, category, message));
            return;
        }

        lock (_lockObject)
        {
            try
            {
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                var levelIcon = GetLevelIcon(level);
                var logText = $"[{timestamp}] {levelIcon} [{level.ToString().ToUpper()}] {category}: {message}";
                
                // Add to log entries list
                _logEntries.Add(logText);
                
                // Add to copyable text box
                LogTextBox.AppendText(logText + Environment.NewLine);
                _logCount++;

                // Update log count
                LogCountText.Text = $"{_logCount} log entries";

                // Auto-scroll if enabled
                if (AutoScrollButton.IsChecked == true)
                {
                    LogTextBox.ScrollToEnd();
                }

                // Limit log entries to prevent memory issues (keep last 1000)
                if (_logEntries.Count > 1000)
                {
                    _logEntries.RemoveAt(0);
                    // Rebuild text box content
                    LogTextBox.Text = string.Join(Environment.NewLine, _logEntries) + Environment.NewLine;
                }

                // Update status based on log level
                UpdateStatus(level);
            }
            catch (Exception ex)
            {
                // Fallback error handling
                System.Diagnostics.Debug.WriteLine($"Debug console error: {ex.Message}");
            }
        }
    }

    private string GetLevelIcon(LogLevel level)
    {
        return level switch
        {
            LogLevel.Critical => "🔥",
            LogLevel.Error => "🔴",
            LogLevel.Warning => "🟡",
            LogLevel.Information => "🟢",
            LogLevel.Debug => "🟣",
            LogLevel.Trace => "⚪",
            _ => "🟢"
        };
    }

    private Style GetLogStyle(LogLevel level)
    {
        return level switch
        {
            LogLevel.Critical => (Style)Resources["CriticalLogStyle"],
            LogLevel.Error => (Style)Resources["ErrorLogStyle"],
            LogLevel.Warning => (Style)Resources["WarningLogStyle"],
            LogLevel.Information => (Style)Resources["InfoLogStyle"],
            LogLevel.Debug => (Style)Resources["DebugLogStyle"],
            LogLevel.Trace => (Style)Resources["DebugLogStyle"],
            _ => (Style)Resources["InfoLogStyle"]
        };
    }

    private void UpdateStatus(LogLevel level)
    {
        var (text, color) = level switch
        {
            LogLevel.Critical => ("● Critical Error", Brushes.Red),
            LogLevel.Error => ("● Error", Brushes.OrangeRed),
            LogLevel.Warning => ("● Warning", Brushes.Orange),
            LogLevel.Information => ("● Running", Brushes.LightGreen),
            LogLevel.Debug => ("● Debug", Brushes.LightBlue),
            _ => ("● Running", Brushes.LightGreen)
        };

        StatusText.Text = text;
        StatusText.Foreground = color;
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        lock (_lockObject)
        {
            LogTextBox.Clear();
            _logEntries.Clear();
            _logCount = 0;
            LogCountText.Text = "0 log entries";
            
            // Add clear message
            AddLogEntry(LogLevel.Information, "Console", "Log cleared by user 🗑️");
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var filename = $"ZapCapture_Debug_{timestamp}.log";
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var fullPath = Path.Combine(desktopPath, filename);

            lock (_lockObject)
            {
                File.WriteAllLines(fullPath, _logEntries);
            }

            AddLogEntry(LogLevel.Information, "Console", $"Log saved to: {fullPath} 💾");
            
            // Show success message
            MessageBox.Show($"Debug log saved successfully!\n\nLocation: {fullPath}", 
                "Log Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AddLogEntry(LogLevel.Error, "Console", $"Failed to save log: {ex.Message}");
            MessageBox.Show($"Failed to save log: {ex.Message}", 
                "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Hide instead of close to keep logging active
        e.Cancel = true;
        Hide();
    }

    public void ShowConsole()
    {
        Show();
        Activate();
        Focus();
    }

    public void HideConsole()
    {
        Hide();
    }
}