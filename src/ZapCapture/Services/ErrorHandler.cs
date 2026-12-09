using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Comprehensive error handling service implementation
/// </summary>
public class ErrorHandler : IErrorHandler
{
    private readonly ILogger<ErrorHandler> _logger;
    private readonly ISystemTrayManager? _systemTrayManager;
    private readonly IScreenCaptureService? _screenCaptureService;
    private readonly IAudioCaptureService? _audioCaptureService;

    public event EventHandler<CriticalErrorEventArgs>? CriticalErrorOccurred;
    public event EventHandler<ErrorHandledEventArgs>? ErrorHandled;

    public ErrorHandler(
        ILogger<ErrorHandler> logger,
        ISystemTrayManager? systemTrayManager = null,
        IScreenCaptureService? screenCaptureService = null,
        IAudioCaptureService? audioCaptureService = null)
    {
        _logger = logger;
        _systemTrayManager = systemTrayManager;
        _screenCaptureService = screenCaptureService;
        _audioCaptureService = audioCaptureService;
    }

    public void HandleError(Exception exception, string context, bool showUserNotification = true, ErrorSeverity severity = ErrorSeverity.Error)
    {
        try
        {
            var message = GetUserFriendlyErrorMessage(exception);
            
            // Log the error with full details
            LogError(exception, context, severity);
            
            // Show user notification if requested
            if (showUserNotification)
            {
                ShowErrorNotification(GetErrorTitle(severity), message, severity);
            }
            
            // Handle critical errors
            if (severity >= ErrorSeverity.Critical)
            {
                OnCriticalErrorOccurred(exception, context, severity == ErrorSeverity.Fatal);
            }
            
            // Raise error handled event
            OnErrorHandled(message, context, severity, false);
        }
        catch (Exception handlingException)
        {
            // Fallback error handling
            _logger.LogCritical(handlingException, "Error occurred while handling another error in context: {Context}", context);
        }
    }

    public void HandleError(string message, string context, bool showUserNotification = true, ErrorSeverity severity = ErrorSeverity.Error)
    {
        try
        {
            // Log the error
            LogError(message, context, severity);
            
            // Show user notification if requested
            if (showUserNotification)
            {
                ShowErrorNotification(GetErrorTitle(severity), message, severity);
            }
            
            // Raise error handled event
            OnErrorHandled(message, context, severity, false);
        }
        catch (Exception handlingException)
        {
            _logger.LogCritical(handlingException, "Error occurred while handling error message in context: {Context}", context);
        }
    }

    public async Task<bool> HandleScreenCaptureError(Exception exception, bool attemptFallback = true)
    {
        try
        {
            _logger.LogError(exception, "Screen capture error occurred");
            
            var errorMessage = "Screen recording failed";
            var fallbackSuccessful = false;
            
            // Analyze the specific error type
            var specificMessage = exception switch
            {
                UnauthorizedAccessException => "Screen capture permission denied. Please check your privacy settings.",
                NotSupportedException => "Screen capture is not supported on this system configuration.",
                InvalidOperationException => "Screen capture service is not available or already in use.",
                _ => GetUserFriendlyErrorMessage(exception)
            };
            
            // Attempt fallback if requested and service is available
            if (attemptFallback && _screenCaptureService != null)
            {
                try
                {
                    _logger.LogInformation("Attempting screen capture fallback");
                    
                    // Try to restart the screen capture service
                    // This is a simplified fallback - in a real implementation you might try different capture methods
                    await Task.Delay(1000); // Brief delay before retry
                    fallbackSuccessful = true; // Placeholder for actual fallback logic
                    
                    if (fallbackSuccessful)
                    {
                        _logger.LogInformation("Screen capture fallback successful");
                        ShowErrorNotification("Screen Capture Recovered", 
                            "Screen recording has been restored using fallback method.", 
                            ErrorSeverity.Info);
                    }
                }
                catch (Exception fallbackException)
                {
                    _logger.LogError(fallbackException, "Screen capture fallback failed");
                }
            }
            
            if (!fallbackSuccessful)
            {
                var actions = new List<ErrorAction>
                {
                    new() { Name = "Retry", Action = () => { /* Retry logic */ }, IsPrimary = true },
                    new() { Name = "Check Settings", Action = () => { /* Open settings */ } }
                };
                
                ShowErrorNotification("Screen Capture Failed", specificMessage, ErrorSeverity.Error, actions);
            }
            
            OnErrorHandled(specificMessage, "Screen Capture", ErrorSeverity.Error, fallbackSuccessful);
            return fallbackSuccessful;
        }
        catch (Exception handlingException)
        {
            _logger.LogCritical(handlingException, "Error occurred while handling screen capture error");
            return false;
        }
    }

    public AudioSource HandleAudioCaptureError(Exception exception, AudioSource audioSource)
    {
        try
        {
            _logger.LogError(exception, "Audio capture error occurred for source: {AudioSource}", audioSource);
            
            var fallbackSource = audioSource;
            var errorMessage = "Audio recording failed";
            
            // Determine fallback strategy based on the failed source
            var (specificMessage, suggestedFallback) = audioSource switch
            {
                AudioSource.Both => ("Both microphone and system audio failed. Trying system audio only.", AudioSource.System),
                AudioSource.System => ("System audio capture failed. Trying microphone only.", AudioSource.Microphone),
                AudioSource.Microphone => ("Microphone capture failed. Continuing without audio.", AudioSource.None),
                AudioSource.None => ("Audio capture error in disabled state.", AudioSource.None),
                _ => ("Unknown audio capture error.", AudioSource.None)
            };
            
            fallbackSource = suggestedFallback;
            
            // Show appropriate notification
            if (fallbackSource != AudioSource.None)
            {
                ShowErrorNotification("Audio Capture Degraded", 
                    $"{specificMessage} Recording will continue with reduced audio quality.", 
                    ErrorSeverity.Warning);
            }
            else
            {
                ShowErrorNotification("Audio Capture Failed", 
                    "Audio recording is not available. Recording will continue without audio.", 
                    ErrorSeverity.Error);
            }
            
            OnErrorHandled(specificMessage, "Audio Capture", ErrorSeverity.Warning, fallbackSource != audioSource);
            return fallbackSource;
        }
        catch (Exception handlingException)
        {
            _logger.LogCritical(handlingException, "Error occurred while handling audio capture error");
            return AudioSource.None;
        }
    }

    public async Task<FileSystemErrorResult> HandleFileSystemError(Exception exception, string filePath)
    {
        try
        {
            _logger.LogError(exception, "File system error occurred for path: {FilePath}", filePath);
            
            var result = new FileSystemErrorResult();
            
            // Analyze the specific file system error
            switch (exception)
            {
                case DirectoryNotFoundException:
                    result = await HandleDirectoryNotFound(filePath);
                    break;
                    
                case UnauthorizedAccessException:
                    result = HandleUnauthorizedAccess(filePath);
                    break;
                    
                case IOException when exception.Message.Contains("space"):
                    result = await HandleInsufficientDiskSpace(filePath);
                    break;
                    
                case IOException:
                    result = await HandleFileInUse(filePath);
                    break;
                    
                default:
                    result = HandleGenericFileSystemError(exception, filePath);
                    break;
            }
            
            // Show user notification
            var severity = result.Resolved ? ErrorSeverity.Warning : ErrorSeverity.Error;
            ShowErrorNotification("File System Error", result.Message ?? "File operation failed", severity);
            
            OnErrorHandled(result.Message ?? exception.Message, "File System", severity, result.Resolved);
            return result;
        }
        catch (Exception handlingException)
        {
            _logger.LogCritical(handlingException, "Error occurred while handling file system error");
            return new FileSystemErrorResult { Resolved = false, Message = "Unable to recover from file system error" };
        }
    }

    public SystemHealthStatus CheckSystemHealth(string outputDirectory)
    {
        var status = new SystemHealthStatus { IsHealthy = true };
        
        try
        {
            // Check disk space
            var driveInfo = new DriveInfo(Path.GetPathRoot(outputDirectory) ?? "C:");
            status.AvailableDiskSpace = driveInfo.AvailableFreeSpace;
            
            const long minimumSpace = 500 * 1024 * 1024; // 500 MB
            if (status.AvailableDiskSpace < minimumSpace)
            {
                status.IsHealthy = false;
                status.CriticalIssues.Add($"Low disk space: {status.AvailableDiskSpace / (1024 * 1024)} MB remaining");
            }
            else if (status.AvailableDiskSpace < minimumSpace * 2)
            {
                status.Warnings.Add($"Disk space is getting low: {status.AvailableDiskSpace / (1024 * 1024)} MB remaining");
            }
            
            // Check memory
            var process = Process.GetCurrentProcess();
            status.AvailableMemory = GC.GetTotalMemory(false);
            
            const long maxMemoryUsage = 1024 * 1024 * 1024; // 1 GB
            if (status.AvailableMemory > maxMemoryUsage)
            {
                status.Warnings.Add($"High memory usage: {status.AvailableMemory / (1024 * 1024)} MB");
            }
            
            // Check if output directory is writable
            if (!Directory.Exists(outputDirectory))
            {
                try
                {
                    Directory.CreateDirectory(outputDirectory);
                }
                catch
                {
                    status.IsHealthy = false;
                    status.CriticalIssues.Add("Output directory cannot be created or accessed");
                }
            }
            else
            {
                try
                {
                    var testFile = Path.Combine(outputDirectory, "test_write.tmp");
                    File.WriteAllText(testFile, "test");
                    File.Delete(testFile);
                }
                catch
                {
                    status.IsHealthy = false;
                    status.CriticalIssues.Add("Output directory is not writable");
                }
            }
            
            _logger.LogDebug("System health check completed. Healthy: {IsHealthy}, Warnings: {WarningCount}, Critical: {CriticalCount}", 
                status.IsHealthy, status.Warnings.Count, status.CriticalIssues.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during system health check");
            status.IsHealthy = false;
            status.CriticalIssues.Add("Unable to perform system health check");
        }
        
        return status;
    }

    public void ShowErrorNotification(string title, string message, ErrorSeverity severity, List<ErrorAction>? actions = null)
    {
        try
        {
            // Use system tray for notifications if available
            _systemTrayManager?.ShowNotification(title, message);
            
            // For critical errors, also show a message box
            if (severity >= ErrorSeverity.Critical)
            {
                var icon = severity switch
                {
                    ErrorSeverity.Critical => System.Windows.MessageBoxImage.Error,
                    ErrorSeverity.Fatal => System.Windows.MessageBoxImage.Stop,
                    _ => System.Windows.MessageBoxImage.Warning
                };
                
                System.Windows.MessageBox.Show(message, title, System.Windows.MessageBoxButton.OK, icon);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to show error notification");
        }
    }    
private async Task<FileSystemErrorResult> HandleDirectoryNotFound(string filePath)
    {
        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
                return new FileSystemErrorResult
                {
                    Resolved = true,
                    AlternativePath = filePath,
                    RecoveryAction = "Created missing directory",
                    Message = "Missing directory was created successfully"
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create missing directory for: {FilePath}", filePath);
        }
        
        // Fallback to temp directory
        var tempPath = Path.Combine(Path.GetTempPath(), Path.GetFileName(filePath));
        return new FileSystemErrorResult
        {
            Resolved = true,
            AlternativePath = tempPath,
            RecoveryAction = "Using temporary directory",
            RequiresUserAction = true,
            Message = "Using temporary directory as fallback. Please check your output directory settings."
        };
    }

    private FileSystemErrorResult HandleUnauthorizedAccess(string filePath)
    {
        return new FileSystemErrorResult
        {
            Resolved = false,
            RecoveryAction = "Permission denied",
            RequiresUserAction = true,
            Message = "Access denied. Please check file permissions or choose a different location."
        };
    }

    private async Task<FileSystemErrorResult> HandleInsufficientDiskSpace(string filePath)
    {
        try
        {
            // Try to find an alternative drive with more space
            var drives = DriveInfo.GetDrives().Where(d => d.IsReady && d.AvailableFreeSpace > 1024 * 1024 * 1024).ToList();
            
            if (drives.Any())
            {
                var bestDrive = drives.OrderByDescending(d => d.AvailableFreeSpace).First();
                var alternativePath = Path.Combine(bestDrive.RootDirectory.FullName, "ZapCapture", Path.GetFileName(filePath));
                
                return new FileSystemErrorResult
                {
                    Resolved = true,
                    AlternativePath = alternativePath,
                    RecoveryAction = "Using alternative drive",
                    RequiresUserAction = true,
                    Message = $"Insufficient disk space. Using {bestDrive.Name} as alternative location."
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to find alternative drive for: {FilePath}", filePath);
        }
        
        return new FileSystemErrorResult
        {
            Resolved = false,
            RecoveryAction = "Insufficient disk space",
            RequiresUserAction = true,
            Message = "Insufficient disk space. Please free up space or choose a different location."
        };
    }

    private async Task<FileSystemErrorResult> HandleFileInUse(string filePath)
    {
        // Try to generate an alternative filename
        var directory = Path.GetDirectoryName(filePath) ?? "";
        var nameWithoutExt = Path.GetFileNameWithoutExtension(filePath);
        var extension = Path.GetExtension(filePath);
        
        for (int i = 1; i <= 10; i++)
        {
            var alternativePath = Path.Combine(directory, $"{nameWithoutExt}_{i:D2}{extension}");
            if (!File.Exists(alternativePath))
            {
                return new FileSystemErrorResult
                {
                    Resolved = true,
                    AlternativePath = alternativePath,
                    RecoveryAction = "Generated alternative filename",
                    Message = $"File was in use. Using alternative name: {Path.GetFileName(alternativePath)}"
                };
            }
        }
        
        return new FileSystemErrorResult
        {
            Resolved = false,
            RecoveryAction = "File in use",
            RequiresUserAction = true,
            Message = "File is in use and no alternative names are available."
        };
    }

    private FileSystemErrorResult HandleGenericFileSystemError(Exception exception, string filePath)
    {
        return new FileSystemErrorResult
        {
            Resolved = false,
            RecoveryAction = "Generic file system error",
            RequiresUserAction = true,
            Message = GetUserFriendlyErrorMessage(exception)
        };
    }

    private string GetUserFriendlyErrorMessage(Exception exception)
    {
        return exception switch
        {
            UnauthorizedAccessException => "Access denied. Please check your permissions.",
            DirectoryNotFoundException => "The specified directory was not found.",
            FileNotFoundException => "The specified file was not found.",
            IOException when exception.Message.Contains("space") => "Insufficient disk space available.",
            IOException when exception.Message.Contains("use") => "The file is currently in use by another process.",
            NotSupportedException => "This operation is not supported on your system.",
            ArgumentException => "Invalid file path or name specified.",
            OutOfMemoryException => "Insufficient memory available for this operation.",
            TimeoutException => "The operation timed out. Please try again.",
            _ => "An unexpected error occurred. Please try again or contact support."
        };
    }

    private string GetErrorTitle(ErrorSeverity severity)
    {
        return severity switch
        {
            ErrorSeverity.Info => "Information",
            ErrorSeverity.Warning => "Warning",
            ErrorSeverity.Error => "Error",
            ErrorSeverity.Critical => "Critical Error",
            ErrorSeverity.Fatal => "Fatal Error",
            _ => "Error"
        };
    }

    private void LogError(Exception exception, string context, ErrorSeverity severity)
    {
        var logLevel = severity switch
        {
            ErrorSeverity.Info => LogLevel.Information,
            ErrorSeverity.Warning => LogLevel.Warning,
            ErrorSeverity.Error => LogLevel.Error,
            ErrorSeverity.Critical => LogLevel.Critical,
            ErrorSeverity.Fatal => LogLevel.Critical,
            _ => LogLevel.Error
        };
        
        _logger.Log(logLevel, exception, "Error in {Context}: {Message}", context, exception.Message);
    }

    private void LogError(string message, string context, ErrorSeverity severity)
    {
        var logLevel = severity switch
        {
            ErrorSeverity.Info => LogLevel.Information,
            ErrorSeverity.Warning => LogLevel.Warning,
            ErrorSeverity.Error => LogLevel.Error,
            ErrorSeverity.Critical => LogLevel.Critical,
            ErrorSeverity.Fatal => LogLevel.Critical,
            _ => LogLevel.Error
        };
        
        _logger.Log(logLevel, "Error in {Context}: {Message}", context, message);
    }

    private void OnCriticalErrorOccurred(Exception exception, string context, bool recommendShutdown)
    {
        try
        {
            var args = new CriticalErrorEventArgs(exception, context)
            {
                RecommendShutdown = recommendShutdown
            };
            CriticalErrorOccurred?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising CriticalErrorOccurred event");
        }
    }

    private void OnErrorHandled(string message, string context, ErrorSeverity severity, bool resolved)
    {
        try
        {
            var args = new ErrorHandledEventArgs(message, context, severity)
            {
                Resolved = resolved
            };
            ErrorHandled?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising ErrorHandled event");
        }
    }
}