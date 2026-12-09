using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using ZapCapture.Services;
using ZapCapture.Views;

namespace ZapCapture;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private IHost? _host;
    private Views.SplashScreen? _splashScreen;
    private Views.DebugConsoleWindow? _debugConsole;
    private Views.FloatingRecordWidget? _floatingWidget;

    protected override async void OnStartup(StartupEventArgs e)
    {
        // Show splash screen
        _splashScreen = new Views.SplashScreen();
        _splashScreen.Show();

        try
        {
            // Update splash screen
            _splashScreen.UpdateLoadingMessage("Initializing services...");
            _splashScreen.UpdateProgress(20);

            // Configure dependency injection
            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((context, services) =>
                {
                    // Register core services
                    services.AddSingleton<ISettingsManager, SettingsManager>();
                    services.AddSingleton<IFileManager, FileManager>();
                    services.AddSingleton<IErrorHandler, ErrorHandler>();
                    services.AddSingleton<IScreenCaptureService, ScreenCaptureService>();
                    services.AddSingleton<IAudioCaptureService, AudioCaptureService>();
                    services.AddSingleton<IVideoEncodingService, VideoEncodingService>();
                    services.AddSingleton<IRecordingService, RecordingService>();
                    services.AddSingleton<ProfessionalRecordingService>(); // Add professional recording service
                    services.AddSingleton<SimpleRecordingService>(); // Add simple FFmpeg-based recording service
                    services.AddSingleton<IHotkeyManager, HotkeyManager>();
                    services.AddSingleton<ITriggerManager, TriggerManager>();
                    services.AddSingleton<ISystemTrayManager, SystemTrayManager>();
                    
                    // Register main window with dependencies
                    services.AddSingleton<MainWindow>();
                    
                    // Register settings window
                    services.AddTransient<Views.SettingsWindow>();
                    
                    // Add logging
                    services.AddLogging(builder =>
                    {
                        builder.AddConsole();
                        builder.AddDebug();
                        builder.SetMinimumLevel(LogLevel.Information);
                    });
                })
                .Build();

            // Update splash screen
            _splashScreen.UpdateLoadingMessage("Loading settings...");
            _splashScreen.UpdateProgress(50);

            // Initialize settings
            var settingsManager = GetService<ISettingsManager>();
            var settings = settingsManager.LoadSettings();

            // Update splash screen
            _splashScreen.UpdateLoadingMessage("Preparing interface...");
            _splashScreen.UpdateProgress(70);

            // Create and show debug console
            _debugConsole = new Views.DebugConsoleWindow();
            _debugConsole.Show();

            // Add debug console logger to the logging system
            var loggerFactory = _host.Services.GetRequiredService<ILoggerFactory>();
            loggerFactory.AddProvider(new Services.DebugConsoleLoggerProvider(_debugConsole));

            // Initialize system tray
            var systemTrayManager = GetService<ISystemTrayManager>();
            systemTrayManager.Initialize();

            // Initialize hotkey manager
            var hotkeyManager = GetService<IHotkeyManager>();
            InitializeHotkeys(hotkeyManager, settings);

            // Initialize trigger manager
            var triggerManager = GetService<ITriggerManager>();
            InitializeTriggers(triggerManager, settings);

            // Wire up system tray events
            WireUpSystemTrayEvents(systemTrayManager);

            // Wire up hotkey events
            WireUpHotkeyEvents(hotkeyManager);

            // Wire up trigger events
            WireUpTriggerEvents(triggerManager);

            // Update splash screen
            _splashScreen.UpdateLoadingMessage("Ready!");
            _splashScreen.UpdateProgress(100);

            // Small delay before closing splash
            await Task.Delay(800);

            // Close splash screen
            _splashScreen.ForceClose();
            _splashScreen = null;

            // Create main window (hidden for system tray app)
            var mainWindow = GetService<MainWindow>();
            MainWindow = mainWindow;

            // Create and show floating widget
            _floatingWidget = new Views.FloatingRecordWidget();
            WireUpFloatingWidgetEvents(_floatingWidget);
            _floatingWidget.Show();

            // Show welcome notification
            systemTrayManager.ShowNotification("ZapCapture MVP", "Application started successfully. Use the floating widget or system tray to start recording!");

            base.OnStartup(e);
        }
        catch (Exception ex)
        {
            // Log the error and show error message
            var logger = _host?.Services.GetService<ILogger<App>>();
            logger?.LogError(ex, "Failed to start application");

            System.Windows.MessageBox.Show($"Failed to start ZapCapture: {ex.Message}", "Startup Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);

            // Close splash screen and shutdown
            _splashScreen?.ForceClose();
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            var logger = _host?.Services.GetService<ILogger<App>>();
            logger?.LogInformation("Application shutdown initiated");
            
            // Close splash screen if still open
            _splashScreen?.ForceClose();
            
            // Perform graceful shutdown
            PerformGracefulShutdown();
            
            logger?.LogInformation("Application shutdown completed");
        }
        catch (Exception ex)
        {
            // Log error but don't prevent shutdown
            var logger = _host?.Services.GetService<ILogger<App>>();
            logger?.LogError(ex, "Error during application shutdown");
        }
        
        base.OnExit(e);
    }

    /// <summary>
    /// Performs graceful application shutdown with proper resource cleanup
    /// </summary>
    private void PerformGracefulShutdown()
    {
        try
        {
            var logger = _host?.Services.GetService<ILogger<App>>();
            logger?.LogInformation("Performing graceful shutdown");

            // Stop any active recording
            var recordingService = _host?.Services.GetService<IRecordingService>();
            if (recordingService?.IsRecording == true)
            {
                logger?.LogInformation("Stopping active recording during shutdown");
                _ = Task.Run(async () => await recordingService.StopRecordingAsync()).Wait(TimeSpan.FromSeconds(5));
            }

            // Cleanup system tray
            var systemTrayManager = _host?.Services.GetService<ISystemTrayManager>();
            systemTrayManager?.Dispose();

            // Cleanup hotkey manager
            var hotkeyManager = _host?.Services.GetService<IHotkeyManager>();
            hotkeyManager?.Dispose();

            // Cleanup trigger manager
            var triggerManager = _host?.Services.GetService<ITriggerManager>();
            triggerManager?.Dispose();

            // Cleanup other services
            var screenCaptureService = _host?.Services.GetService<IScreenCaptureService>();
            screenCaptureService?.Dispose();

            var audioCaptureService = _host?.Services.GetService<IAudioCaptureService>();
            audioCaptureService?.Dispose();

            var videoEncodingService = _host?.Services.GetService<IVideoEncodingService>();
            videoEncodingService?.Dispose();

            // Dispose host last
            _host?.Dispose();

            logger?.LogInformation("Graceful shutdown completed");
        }
        catch (Exception ex)
        {
            var logger = _host?.Services.GetService<ILogger<App>>();
            logger?.LogError(ex, "Error during graceful shutdown");
        }
    }

    /// <summary>
    /// Initiates application shutdown
    /// </summary>
    public void InitiateShutdown()
    {
        try
        {
            var logger = _host?.Services.GetService<ILogger<App>>();
            logger?.LogInformation("Application shutdown requested");
            
            Shutdown();
        }
        catch (Exception ex)
        {
            var logger = _host?.Services.GetService<ILogger<App>>();
            logger?.LogError(ex, "Error initiating shutdown");
            
            // Force shutdown if graceful shutdown fails
            Environment.Exit(1);
        }
    }

    public T GetService<T>() where T : class
    {
        return _host?.Services.GetRequiredService<T>() ?? throw new InvalidOperationException("Host not initialized");
    }

    private void WireUpSystemTrayEvents(ISystemTrayManager systemTrayManager)
    {
        var logger = _host?.Services.GetService<ILogger<App>>();
        var recordingService = GetService<IRecordingService>();
        var settingsManager = GetService<ISettingsManager>();
        var fileManager = GetService<IFileManager>();
        var errorHandler = GetService<IErrorHandler>();

        // Handle start/stop recording requests
        systemTrayManager.StartRecordingRequested += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Start recording requested from system tray");
                
                var settings = settingsManager.LoadSettings();
                var options = new Models.RecordingOptions
                {
                    OutputPath = fileManager.GenerateRecordingFilename(settings.OutputDirectory),
                    IncludeSystemAudio = settings.Audio.IncludeSystemAudio,
                    IncludeMicrophoneAudio = settings.Audio.IncludeMicrophoneAudio,
                    AudioQuality = settings.Audio.DefaultAudioQuality,
                    AudioSource = settings.Audio.DefaultAudioSource
                };

                var success = await recordingService.StartRecordingAsync(options);
                if (success)
                {
                    systemTrayManager.ShowRecordingStatus(true);
                    systemTrayManager.ShowNotification("Recording Started", 
                        "Screen recording has started. Double-click to stop.");
                }
                else
                {
                    systemTrayManager.ShowNotification("Recording Failed", 
                        "Failed to start recording. Please check your settings.");
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to start recording from system tray");
                errorHandler.HandleError(ex, "System Tray - Start Recording", true, ErrorSeverity.Error);
            }
        };

        systemTrayManager.StopRecordingRequested += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Stop recording requested from system tray");
                await recordingService.StopRecordingAsync();
                systemTrayManager.ShowRecordingStatus(false);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to stop recording from system tray");
                systemTrayManager.ShowNotification("Recording Error", 
                    "An error occurred while stopping recording.");
            }
        };

        // Handle settings requests
        systemTrayManager.SettingsRequested += (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Settings requested from system tray");
                
                // Verify all required services are available
                logger?.LogDebug("Checking service availability...");
                var settingsManager = GetService<ISettingsManager>();
                var audioService = GetService<IAudioCaptureService>();
                var hotkeyManager = GetService<IHotkeyManager>();
                logger?.LogDebug("All services verified successfully");
                
                // Open settings window
                logger?.LogDebug("Creating settings window...");
                var settingsWindow = GetService<Views.SettingsWindow>();
                logger?.LogDebug("Settings window created successfully");
                
                // Don't set Owner since this is a system tray application without a main window
                logger?.LogDebug("Opening settings dialog...");
                settingsWindow.ShowDialog();
                logger?.LogInformation("Settings dialog closed");
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to open settings from system tray. Error: {ErrorMessage}", ex.Message);
                logger?.LogError("Stack trace: {StackTrace}", ex.StackTrace);
                
                systemTrayManager.ShowNotification("Settings Error", 
                    $"Failed to open settings window: {ex.Message}");
            }
        };

        // Handle exit requests
        systemTrayManager.ExitRequested += (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Exit requested from system tray");
                
                // Stop recording if active
                if (recordingService.IsRecording)
                {
                    var result = System.Windows.MessageBox.Show(
                        "Recording is in progress. Do you want to stop recording and exit?",
                        "ZapCapture - Exit Confirmation",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        _ = Task.Run(async () => await recordingService.StopRecordingAsync());
                        Shutdown();
                    }
                }
                else
                {
                    Shutdown();
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error during exit from system tray");
                Shutdown(1);
            }
        };

        // Handle recent file clicks
        systemTrayManager.RecentFileClicked += (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Recent file clicked: {FilePath}, Action: {Action}", 
                    e.FilePath, e.Action);

                bool success = false;
                switch (e.Action)
                {
                    case Models.RecentFileAction.Open:
                        success = fileManager.OpenFile(e.FilePath);
                        if (!success)
                        {
                            systemTrayManager.ShowNotification("Error", 
                                "Failed to open file. It may have been moved or deleted.");
                        }
                        break;

                    case Models.RecentFileAction.ShowInExplorer:
                        success = fileManager.ShowFileInExplorer(e.FilePath);
                        if (!success)
                        {
                            systemTrayManager.ShowNotification("Error", 
                                "Failed to show file in explorer. It may have been moved or deleted.");
                        }
                        break;

                    case Models.RecentFileAction.CopyPath:
                        System.Windows.Clipboard.SetText(e.FilePath);
                        systemTrayManager.ShowNotification("Path Copied", 
                            "File path copied to clipboard.");
                        break;
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to handle recent file click");
                systemTrayManager.ShowNotification("Error", 
                    "Failed to perform the requested action.");
            }
        };

        // Handle open folder requests
        systemTrayManager.OpenFolderRequested += (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Open folder requested from system tray");
                
                var settings = settingsManager.LoadSettings();
                var success = fileManager.OpenDirectory(settings.OutputDirectory);
                
                if (!success)
                {
                    systemTrayManager.ShowNotification("Folder Not Found", 
                        "Output directory does not exist or cannot be opened.");
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to open output folder");
                systemTrayManager.ShowNotification("Error", 
                    "Failed to open output folder.");
            }
        };

        // Wire up recording service events to update system tray
        recordingService.RecordingCompleted += (sender, e) =>
        {
            try
            {
                systemTrayManager.ShowRecordingStatus(false);
                
                if (e.Success)
                {
                    // Add to recent files using FileManager
                    fileManager.AddToRecentFiles(e.FilePath);
                    
                    // Update system tray recent files menu
                    var recentFiles = fileManager.GetRecentFiles();
                    systemTrayManager.UpdateRecentFiles(recentFiles);
                    
                    // Get file information for enhanced notification
                    var fileInfo = fileManager.GetFileInformation(e.FilePath);
                    var fileName = Path.GetFileName(e.FilePath);
                    var fileSize = fileInfo?.FormattedSize ?? $"{e.FileSizeBytes / (1024 * 1024):F1} MB";
                    
                    systemTrayManager.ShowNotification("Recording Completed", 
                        $"Recording saved: {fileName}\nDuration: {e.Duration:mm\\:ss}\nSize: {fileSize}");
                }
                else
                {
                    systemTrayManager.ShowNotification("Recording Failed", 
                        e.ErrorMessage ?? "Recording failed due to an unknown error.");
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to handle recording completion");
            }
        };

        // Initialize recent files menu and cleanup old files
        fileManager.CleanupRecentFiles();
        var recentFiles = fileManager.GetRecentFiles();
        systemTrayManager.UpdateRecentFiles(recentFiles);
    }

    private void InitializeHotkeys(IHotkeyManager hotkeyManager, Models.AppSettings settings)
    {
        var logger = _host?.Services.GetService<ILogger<App>>();
        
        try
        {
            logger?.LogInformation("Initializing hotkeys");

            // Register the default start/stop recording hotkey
            if (settings.Hotkeys.HotkeysEnabled)
            {
                var success = hotkeyManager.RegisterHotkey(
                    1, // Hotkey ID for start/stop recording
                    settings.Hotkeys.StartStopModifiers,
                    settings.Hotkeys.StartStopKey);

                if (success)
                {
                    logger?.LogInformation("Successfully registered start/stop hotkey: {Modifiers}+{Key}", 
                        settings.Hotkeys.StartStopModifiers, settings.Hotkeys.StartStopKey);
                }
                else
                {
                    logger?.LogWarning("Failed to register start/stop hotkey: {Modifiers}+{Key}. It may be in use by another application.", 
                        settings.Hotkeys.StartStopModifiers, settings.Hotkeys.StartStopKey);
                    
                    // Try alternative hotkeys if the default fails
                    TryAlternativeHotkeys(hotkeyManager, logger);
                }
            }
            else
            {
                logger?.LogInformation("Hotkeys are disabled in settings");
            }
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to initialize hotkeys");
        }
    }

    private void WireUpHotkeyEvents(IHotkeyManager hotkeyManager)
    {
        var logger = _host?.Services.GetService<ILogger<App>>();
        var recordingService = GetService<IRecordingService>();
        var systemTrayManager = GetService<ISystemTrayManager>();
        var settingsManager = GetService<ISettingsManager>();

        // Handle hotkey press events
        hotkeyManager.HotkeyPressed += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Hotkey pressed: {HotkeyId}", e.HotkeyId);

                switch (e.HotkeyId)
                {
                    case 1: // Start/Stop recording hotkey
                        if (recordingService.IsRecording)
                        {
                            // Stop recording
                            logger?.LogInformation("Stopping recording via hotkey");
                            await recordingService.StopRecordingAsync();
                            systemTrayManager.ShowRecordingStatus(false);
                            systemTrayManager.ShowNotification("Recording Stopped", 
                                "Recording stopped via hotkey.");
                        }
                        else
                        {
                            // Start recording
                            logger?.LogInformation("Starting recording via hotkey");
                            
                            var settings = settingsManager.LoadSettings();
                            var fileManager = GetService<IFileManager>();
                            var options = new Models.RecordingOptions
                            {
                                OutputPath = fileManager.GenerateRecordingFilename(settings.OutputDirectory),
                                IncludeSystemAudio = settings.Audio.IncludeSystemAudio,
                                IncludeMicrophoneAudio = settings.Audio.IncludeMicrophoneAudio,
                                AudioQuality = settings.Audio.DefaultAudioQuality,
                                AudioSource = settings.Audio.DefaultAudioSource
                            };

                            var success = await recordingService.StartRecordingAsync(options);
                            if (success)
                            {
                                systemTrayManager.ShowRecordingStatus(true);
                                systemTrayManager.ShowNotification("Recording Started", 
                                    "Recording started via hotkey. Press the hotkey again to stop.");
                            }
                            else
                            {
                                systemTrayManager.ShowNotification("Recording Failed", 
                                    "Failed to start recording via hotkey.");
                            }
                        }
                        break;

                    default:
                        logger?.LogWarning("Unknown hotkey ID: {HotkeyId}", e.HotkeyId);
                        break;
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error handling hotkey press for ID: {HotkeyId}", e.HotkeyId);
                systemTrayManager.ShowNotification("Hotkey Error", 
                    "An error occurred while processing the hotkey.");
            }
        };
    }

    private void TryAlternativeHotkeys(IHotkeyManager hotkeyManager, ILogger<App>? logger)
    {
        // List of alternative hotkey combinations to try
        var alternatives = new[]
        {
            (ModifierKeys.Control | ModifierKeys.Shift, Key.F9),
            (ModifierKeys.Alt, Key.F9),
            (ModifierKeys.Control, Key.F10),
            (ModifierKeys.Control | ModifierKeys.Shift, Key.F10),
            (ModifierKeys.Alt, Key.F10),
            (ModifierKeys.Control, Key.F11),
            (ModifierKeys.Control | ModifierKeys.Shift, Key.F11),
            (ModifierKeys.Alt, Key.F11),
            (ModifierKeys.Control, Key.F12),
            (ModifierKeys.Control | ModifierKeys.Shift, Key.F12)
        };

        foreach (var (modifiers, key) in alternatives)
        {
            try
            {
                if (hotkeyManager.IsHotkeyAvailable(modifiers, key))
                {
                    var success = hotkeyManager.RegisterHotkey(1, modifiers, key);
                    if (success)
                    {
                        logger?.LogInformation("Successfully registered alternative hotkey: {Modifiers}+{Key}", 
                            modifiers, key);
                        
                        // Update settings with the new hotkey
                        var settingsManager = GetService<ISettingsManager>();
                        var settings = settingsManager.LoadSettings();
                        settings.Hotkeys.StartStopModifiers = modifiers;
                        settings.Hotkeys.StartStopKey = key;
                        settingsManager.SaveSettings(settings);
                        
                        // Notify user about the change
                        var systemTrayManager = GetService<ISystemTrayManager>();
                        systemTrayManager.ShowNotification("Hotkey Changed", 
                            $"Start/Stop recording hotkey changed to: {modifiers}+{key}");
                        
                        return; // Success, exit the loop
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Failed to register alternative hotkey: {Modifiers}+{Key}", 
                    modifiers, key);
            }
        }

        // If we get here, no alternative hotkeys worked
        logger?.LogWarning("No alternative hotkeys could be registered. Hotkey functionality will be disabled.");
        
        var systemTrayManager2 = GetService<ISystemTrayManager>();
        systemTrayManager2.ShowNotification("Hotkey Registration Failed", 
            "Could not register any hotkey combination. Use system tray to control recording.");
    }

    private void WireUpFloatingWidgetEvents(Views.FloatingRecordWidget floatingWidget)
    {
        var logger = _host?.Services.GetService<ILogger<App>>();
        var recordingService = GetService<IRecordingService>();
        var systemTrayManager = GetService<ISystemTrayManager>();
        var settingsManager = GetService<ISettingsManager>();
        var fileManager = GetService<IFileManager>();

        // Handle area selection requests
        floatingWidget.AreaSelectionRequested += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Area selection requested from floating widget");
                
                // Show area selection overlay
                var areaSelectionOverlay = new Views.AreaSelectionOverlay();
                var result = areaSelectionOverlay.ShowDialog();
                
                if (result == true && areaSelectionOverlay.AreaSelected)
                {
                    logger?.LogInformation("Area selected from overlay: X={X}, Y={Y}, Width={Width}, Height={Height}", 
                        areaSelectionOverlay.SelectedArea.X, areaSelectionOverlay.SelectedArea.Y, 
                        areaSelectionOverlay.SelectedArea.Width, areaSelectionOverlay.SelectedArea.Height);
                    
                    // Use SimpleRecordingService for direct recording
                    var settings = settingsManager.LoadSettings();
                    var outputPath = fileManager.GenerateRecordingFilename(settings.OutputDirectory);
                    
                    // Convert WPF Rect to System.Drawing.Rectangle
                    var selectedArea = areaSelectionOverlay.SelectedArea;
                    var captureArea = new System.Drawing.Rectangle(
                        (int)selectedArea.X, 
                        (int)selectedArea.Y, 
                        (int)selectedArea.Width, 
                        (int)selectedArea.Height);
                    
                    logger?.LogInformation("Converted to Rectangle: X={X}, Y={Y}, Width={Width}, Height={Height}", 
                        captureArea.X, captureArea.Y, captureArea.Width, captureArea.Height);
                    
                    var simpleRecordingService = GetService<SimpleRecordingService>();
                    var success = await simpleRecordingService.StartRecordingAsync(
                        outputPath, 
                        captureArea, 
                        settings.Audio.IncludeSystemAudio);

                    if (success)
                    {
                        floatingWidget.SetRecordingState(true);
                        systemTrayManager.ShowRecordingStatus(true);
                        systemTrayManager.ShowNotification("Recording Started", 
                            "Area recording has started. Click the widget or use hotkey to stop.");
                        
                        // Wire up progress updates to the floating widget
                        simpleRecordingService.ProgressChanged += (s, args) =>
                        {
                            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                            {
                                floatingWidget.UpdateRecordingProgress(args.Elapsed);
                            });
                        };
                        
                        // Wire up completion event
                        simpleRecordingService.RecordingCompleted += (s, args) =>
                        {
                            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                            {
                                floatingWidget.SetRecordingState(false);
                                systemTrayManager.ShowRecordingStatus(false);
                                
                                if (args.Success)
                                {
                                    fileManager.AddToRecentFiles(outputPath);
                                    var recentFiles = fileManager.GetRecentFiles();
                                    systemTrayManager.UpdateRecentFiles(recentFiles);
                                    
                                    var fileName = Path.GetFileName(outputPath);
                                    systemTrayManager.ShowNotification("Recording Completed", 
                                        $"Recording saved: {fileName}\nDuration: {args.Duration:mm\\:ss}");
                                }
                                else
                                {
                                    systemTrayManager.ShowNotification("Recording Failed", 
                                        args.ErrorMessage ?? "Recording failed due to an unknown error.");
                                }
                            });
                        };
                    }
                    else
                    {
                        systemTrayManager.ShowNotification("Recording Failed", 
                            "Failed to start area recording. Please check your settings.");
                    }
                }
                else
                {
                    logger?.LogInformation("Area selection cancelled");
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to handle area selection from floating widget");
                systemTrayManager.ShowNotification("Area Selection Error", 
                    "An error occurred during area selection.");
            }
        };

        // Handle quick record requests (full screen)
        floatingWidget.QuickRecordRequested += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Quick record requested from floating widget");
                
                var settings = settingsManager.LoadSettings();
                var outputPath = fileManager.GenerateRecordingFilename(settings.OutputDirectory);
                
                // Full screen capture area
                var screenBounds = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                var captureArea = new System.Drawing.Rectangle(0, 0, screenBounds.Width, screenBounds.Height);
                
                var simpleRecordingService = GetService<SimpleRecordingService>();
                var success = await simpleRecordingService.StartRecordingAsync(
                    outputPath, 
                    captureArea, 
                    settings.Audio.IncludeSystemAudio);

                if (success)
                {
                    floatingWidget.SetRecordingState(true);
                    systemTrayManager.ShowRecordingStatus(true);
                    systemTrayManager.ShowNotification("Recording Started", 
                        "Full screen recording has started. Click the widget or use hotkey to stop.");
                    
                    // Wire up progress updates to the floating widget
                    simpleRecordingService.ProgressChanged += (s, args) =>
                    {
                        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                        {
                            floatingWidget.UpdateRecordingProgress(args.Elapsed);
                        });
                    };
                    
                    // Wire up completion event
                    simpleRecordingService.RecordingCompleted += (s, args) =>
                    {
                        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                        {
                            floatingWidget.SetRecordingState(false);
                            systemTrayManager.ShowRecordingStatus(false);
                            
                            if (args.Success)
                            {
                                fileManager.AddToRecentFiles(outputPath);
                                var recentFiles = fileManager.GetRecentFiles();
                                systemTrayManager.UpdateRecentFiles(recentFiles);
                                
                                var fileName = Path.GetFileName(outputPath);
                                systemTrayManager.ShowNotification("Recording Completed", 
                                    $"Recording saved: {fileName}\nDuration: {args.Duration:mm\\:ss}");
                            }
                            else
                            {
                                systemTrayManager.ShowNotification("Recording Failed", 
                                    args.ErrorMessage ?? "Recording failed due to an unknown error.");
                            }
                        });
                    };
                }
                else
                {
                    systemTrayManager.ShowNotification("Recording Failed", 
                        "Failed to start full screen recording. Please check your settings.");
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to handle quick record from floating widget");
                systemTrayManager.ShowNotification("Quick Record Error", 
                    "An error occurred during quick record.");
            }
        };

        // Handle stop recording requests
        floatingWidget.StopRecordingRequested += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Stop recording requested from floating widget");
                
                var simpleRecordingService = GetService<SimpleRecordingService>();
                if (simpleRecordingService.IsRecording)
                {
                    await simpleRecordingService.StopRecordingAsync();
                }
                
                floatingWidget.SetRecordingState(false);
                systemTrayManager.ShowRecordingStatus(false);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to stop recording from floating widget");
                systemTrayManager.ShowNotification("Recording Error", 
                    "An error occurred while stopping recording.");
            }
        };

        // Update widget state when recording completes
        recordingService.RecordingCompleted += (sender, e) =>
        {
            try
            {
                floatingWidget.SetRecordingState(false);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to update floating widget recording state");
            }
        };
    }

    private void InitializeTriggers(ITriggerManager triggerManager, Models.AppSettings settings)
    {
        var logger = _host?.Services.GetService<ILogger<App>>();
        
        try
        {
            logger?.LogInformation("Initializing trigger mechanisms");

            // Configure trigger settings
            triggerManager.LongClickDurationMs = settings.Triggers.LongClickDurationMs;
            triggerManager.IsLongClickEnabled = settings.Triggers.LongClickEnabled;
            triggerManager.IsEscKeyEnabled = settings.Triggers.EscKeyEnabled;
            triggerManager.CurrentRecordingMode = settings.Triggers.DefaultRecordingMode;

            // Check for conflicts if enabled
            if (settings.Triggers.ShowConflictWarnings)
            {
                var conflicts = triggerManager.CheckForConflicts();
                if (conflicts.Count > 0)
                {
                    logger?.LogWarning("Found {ConflictCount} trigger conflicts", conflicts.Count);
                    
                    foreach (var conflict in conflicts)
                    {
                        logger?.LogWarning("Trigger conflict: {Description} (Severity: {Severity})", 
                            conflict.Description, conflict.Severity);
                    }

                    // Auto-resolve conflicts if enabled
                    if (settings.Triggers.AutoResolveConflicts)
                    {
                        var resolved = triggerManager.ResolveConflicts(conflicts);
                        if (resolved)
                        {
                            logger?.LogInformation("Successfully resolved trigger conflicts");
                        }
                        else
                        {
                            logger?.LogWarning("Some trigger conflicts could not be auto-resolved");
                        }
                    }
                }
            }

            // Enable trigger detection if configured
            if (settings.Triggers.TriggersEnabled)
            {
                triggerManager.Enable();
                logger?.LogInformation("Trigger detection enabled successfully");
            }
            else
            {
                logger?.LogInformation("Trigger detection is disabled in settings");
            }
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to initialize trigger mechanisms");
        }
    }

    private void WireUpTriggerEvents(ITriggerManager triggerManager)
    {
        var logger = _host?.Services.GetService<ILogger<App>>();
        var recordingService = GetService<IRecordingService>();
        var systemTrayManager = GetService<ISystemTrayManager>();
        var settingsManager = GetService<ISettingsManager>();
        var fileManager = GetService<IFileManager>();

        // Handle trigger activation events (start recording)
        triggerManager.TriggerActivated += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Recording trigger activated: {TriggerType} - {Action}", 
                    e.TriggerType, e.Action);

                // Only handle start recording triggers if not already recording
                if (e.Action == Models.TriggerAction.StartRecording && !recordingService.IsRecording)
                {
                    var settings = settingsManager.LoadSettings();
                    
                    // Determine recording mode from trigger data
                    var recordingMode = Models.RecordingMode.Zap; // Default
                    if (e.TriggerData is { } triggerData)
                    {
                        var dataType = triggerData.GetType();
                        var modeProperty = dataType.GetProperty("Mode");
                        if (modeProperty?.GetValue(triggerData) is Models.RecordingMode mode)
                        {
                            recordingMode = mode;
                        }
                    }
                    
                    // Extract selected area if available
                    System.Windows.Rect? selectedArea = null;
                    if (e.TriggerData is { } areaData)
                    {
                        var dataType = areaData.GetType();
                        var areaProperty = dataType.GetProperty("SelectedArea");
                        if (areaProperty?.GetValue(areaData) is System.Windows.Rect area)
                        {
                            selectedArea = area;
                        }
                    }
                    
                    var options = new Models.RecordingOptions
                    {
                        OutputPath = fileManager.GenerateRecordingFilename(settings.OutputDirectory, recordingMode),
                        IncludeSystemAudio = settings.Audio.IncludeSystemAudio,
                        IncludeMicrophoneAudio = settings.Audio.IncludeMicrophoneAudio,
                        AudioQuality = settings.Audio.DefaultAudioQuality,
                        AudioSource = settings.Audio.DefaultAudioSource,
                        CaptureArea = selectedArea
                    };

                    var success = await recordingService.StartRecordingAsync(options);
                    if (success)
                    {
                        systemTrayManager.ShowRecordingStatus(true);
                        
                        var triggerName = e.TriggerType switch
                        {
                            Models.TriggerType.LongMouseClick => "long mouse click",
                            Models.TriggerType.Hotkey => "hotkey",
                            _ => "trigger"
                        };
                        
                        systemTrayManager.ShowNotification("Recording Started", 
                            $"Recording started via {triggerName}. Press Esc to stop.");
                    }
                    else
                    {
                        systemTrayManager.ShowNotification("Recording Failed", 
                            $"Failed to start recording via {e.TriggerType}.");
                    }
                }
                else if (e.Action == Models.TriggerAction.ToggleRecording)
                {
                    // Handle toggle recording
                    if (recordingService.IsRecording)
                    {
                        await recordingService.StopRecordingAsync();
                        systemTrayManager.ShowRecordingStatus(false);
                        systemTrayManager.ShowNotification("Recording Stopped", 
                            $"Recording stopped via {e.TriggerType}.");
                    }
                    else
                    {
                        // Start recording (same logic as above)
                        var settings = settingsManager.LoadSettings();
                        var options = new Models.RecordingOptions
                        {
                            OutputPath = fileManager.GenerateRecordingFilename(settings.OutputDirectory),
                            IncludeSystemAudio = settings.Audio.IncludeSystemAudio,
                            IncludeMicrophoneAudio = settings.Audio.IncludeMicrophoneAudio,
                            AudioQuality = settings.Audio.DefaultAudioQuality,
                            AudioSource = settings.Audio.DefaultAudioSource
                        };

                        var success = await recordingService.StartRecordingAsync(options);
                        if (success)
                        {
                            systemTrayManager.ShowRecordingStatus(true);
                            systemTrayManager.ShowNotification("Recording Started", 
                                $"Recording started via {e.TriggerType}. Press Esc to stop.");
                        }
                        else
                        {
                            systemTrayManager.ShowNotification("Recording Failed", 
                                $"Failed to start recording via {e.TriggerType}.");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error handling trigger activation: {TriggerType}", e.TriggerType);
                systemTrayManager.ShowNotification("Trigger Error", 
                    "An error occurred while processing the recording trigger.");
            }
        };

        // Handle termination trigger events (stop recording)
        triggerManager.TerminationTriggerActivated += async (sender, e) =>
        {
            try
            {
                logger?.LogInformation("Recording termination trigger activated: {TriggerType}", e.TriggerType);

                // Only stop recording if currently recording
                if (recordingService.IsRecording)
                {
                    await recordingService.StopRecordingAsync();
                    systemTrayManager.ShowRecordingStatus(false);
                    
                    var triggerName = e.TriggerType switch
                    {
                        Models.TriggerType.EscapeKey => "Esc key",
                        Models.TriggerType.Hotkey => "hotkey",
                        _ => "trigger"
                    };
                    
                    systemTrayManager.ShowNotification("Recording Stopped", 
                        $"Recording stopped via {triggerName}.");
                }
                else
                {
                    logger?.LogDebug("Termination trigger activated but no recording is active");
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error handling termination trigger: {TriggerType}", e.TriggerType);
                systemTrayManager.ShowNotification("Trigger Error", 
                    "An error occurred while stopping recording.");
            }
        };
    }
}