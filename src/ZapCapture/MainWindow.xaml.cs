using Microsoft.Extensions.Logging;
using System.ComponentModel;
using System.Windows;
using ZapCapture.Services;
using MessageBox = System.Windows.MessageBox;

namespace ZapCapture;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// This window is hidden and serves as the main application host
/// The actual UI is provided through the system tray
/// </summary>
public partial class MainWindow : Window
{
    private readonly ILogger<MainWindow>? _logger;
    private readonly ISystemTrayManager? _systemTrayManager;
    private readonly IRecordingService? _recordingService;

    public MainWindow()
    {
        InitializeComponent();
        InitializeWindow();
    }

    public MainWindow(ILogger<MainWindow> logger, ISystemTrayManager systemTrayManager, IRecordingService recordingService)
    {
        InitializeComponent();
        
        _logger = logger;
        _systemTrayManager = systemTrayManager;
        _recordingService = recordingService;
        
        InitializeWindow();
        
        _logger.LogInformation("MainWindow initialized with dependency injection");
    }

    private void InitializeWindow()
    {
        // Configure window for system tray operation
        this.WindowState = WindowState.Minimized;
        this.ShowInTaskbar = false;
        this.Visibility = Visibility.Hidden;
        
        // Handle window state changes
        this.StateChanged += MainWindow_StateChanged;
        
        // Handle window closing to minimize to tray instead
        this.Closing += MainWindow_Closing;
        
        _logger?.LogDebug("MainWindow configured for system tray operation");
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        try
        {
            // Always keep the window hidden for system tray apps
            if (this.WindowState != WindowState.Minimized)
            {
                this.WindowState = WindowState.Minimized;
            }
            
            if (this.Visibility != Visibility.Hidden)
            {
                this.Visibility = Visibility.Hidden;
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error handling window state change");
        }
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        try
        {
            _logger?.LogInformation("MainWindow closing event triggered");
            
            // Check if recording is in progress
            if (_recordingService?.IsRecording == true)
            {
                var result = MessageBox.Show(
                    "Recording is in progress. Do you want to stop recording and exit?",
                    "ZapCapture - Exit Confirmation",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.No)
                {
                    e.Cancel = true;
                    return;
                }
                
                // Stop recording before closing
                _ = Task.Run(async () => await _recordingService.StopRecordingAsync());
            }
            
            // Perform cleanup
            PerformCleanup();
            
            _logger?.LogInformation("MainWindow cleanup completed, allowing application shutdown");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error during MainWindow closing");
        }
    }

    private void PerformCleanup()
    {
        try
        {
            _logger?.LogInformation("Performing application cleanup");
            
            // Cleanup system tray
            _systemTrayManager?.Dispose();
            
            _logger?.LogInformation("Application cleanup completed");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error during application cleanup");
        }
    }

    /// <summary>
    /// Shows the main window (for debugging or special cases)
    /// </summary>
    public void ShowMainWindow()
    {
        try
        {
            this.WindowState = WindowState.Normal;
            this.Visibility = Visibility.Visible;
            this.ShowInTaskbar = true;
            this.Activate();
            
            _logger?.LogInformation("Main window shown");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error showing main window");
        }
    }

    /// <summary>
    /// Hides the main window back to system tray
    /// </summary>
    public void HideMainWindow()
    {
        try
        {
            this.WindowState = WindowState.Minimized;
            this.Visibility = Visibility.Hidden;
            this.ShowInTaskbar = false;
            
            _logger?.LogInformation("Main window hidden");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error hiding main window");
        }
    }
}