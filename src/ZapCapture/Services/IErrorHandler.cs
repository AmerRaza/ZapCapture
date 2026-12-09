using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for comprehensive error handling and user notifications
/// </summary>
public interface IErrorHandler
{
    /// <summary>
    /// Handles an exception with appropriate logging and user notification
    /// </summary>
    /// <param name="exception">The exception to handle</param>
    /// <param name="context">Context information about where the error occurred</param>
    /// <param name="showUserNotification">Whether to show a notification to the user</param>
    /// <param name="severity">The severity level of the error</param>
    void HandleError(Exception exception, string context, bool showUserNotification = true, ErrorSeverity severity = ErrorSeverity.Error);

    /// <summary>
    /// Handles a custom error message
    /// </summary>
    /// <param name="message">The error message</param>
    /// <param name="context">Context information</param>
    /// <param name="showUserNotification">Whether to show a notification to the user</param>
    /// <param name="severity">The severity level of the error</param>
    void HandleError(string message, string context, bool showUserNotification = true, ErrorSeverity severity = ErrorSeverity.Error);

    /// <summary>
    /// Handles screen capture specific errors with fallback options
    /// </summary>
    /// <param name="exception">The screen capture exception</param>
    /// <param name="attemptFallback">Whether to attempt fallback capture methods</param>
    /// <returns>True if fallback was successful, false otherwise</returns>
    Task<bool> HandleScreenCaptureError(Exception exception, bool attemptFallback = true);

    /// <summary>
    /// Handles audio capture errors with graceful degradation
    /// </summary>
    /// <param name="exception">The audio capture exception</param>
    /// <param name="audioSource">The audio source that failed</param>
    /// <returns>Suggested fallback audio configuration</returns>
    AudioSource HandleAudioCaptureError(Exception exception, AudioSource audioSource);

    /// <summary>
    /// Handles file system errors with recovery suggestions
    /// </summary>
    /// <param name="exception">The file system exception</param>
    /// <param name="filePath">The file path that caused the error</param>
    /// <returns>Recovery action result</returns>
    Task<FileSystemErrorResult> HandleFileSystemError(Exception exception, string filePath);

    /// <summary>
    /// Checks system resources and warns about potential issues
    /// </summary>
    /// <param name="outputDirectory">Directory to check for space</param>
    /// <returns>System health status</returns>
    SystemHealthStatus CheckSystemHealth(string outputDirectory);

    /// <summary>
    /// Shows a user-friendly error notification
    /// </summary>
    /// <param name="title">Notification title</param>
    /// <param name="message">Notification message</param>
    /// <param name="severity">Error severity</param>
    /// <param name="actions">Optional recovery actions</param>
    void ShowErrorNotification(string title, string message, ErrorSeverity severity, List<ErrorAction>? actions = null);

    /// <summary>
    /// Event raised when a critical error occurs that may require application shutdown
    /// </summary>
    event EventHandler<CriticalErrorEventArgs>? CriticalErrorOccurred;

    /// <summary>
    /// Event raised when an error is handled
    /// </summary>
    event EventHandler<ErrorHandledEventArgs>? ErrorHandled;
}

/// <summary>
/// Error severity levels
/// </summary>
public enum ErrorSeverity
{
    /// <summary>
    /// Informational message
    /// </summary>
    Info,

    /// <summary>
    /// Warning that doesn't prevent operation
    /// </summary>
    Warning,

    /// <summary>
    /// Error that affects functionality
    /// </summary>
    Error,

    /// <summary>
    /// Critical error that may require application restart
    /// </summary>
    Critical,

    /// <summary>
    /// Fatal error that requires application shutdown
    /// </summary>
    Fatal
}

/// <summary>
/// File system error recovery results
/// </summary>
public class FileSystemErrorResult
{
    /// <summary>
    /// Whether the error was resolved
    /// </summary>
    public bool Resolved { get; set; }

    /// <summary>
    /// Alternative file path if original failed
    /// </summary>
    public string? AlternativePath { get; set; }

    /// <summary>
    /// Recovery action taken
    /// </summary>
    public string? RecoveryAction { get; set; }

    /// <summary>
    /// Whether user intervention is required
    /// </summary>
    public bool RequiresUserAction { get; set; }

    /// <summary>
    /// User-friendly message about the resolution
    /// </summary>
    public string? Message { get; set; }
}

/// <summary>
/// System health status information
/// </summary>
public class SystemHealthStatus
{
    /// <summary>
    /// Overall system health
    /// </summary>
    public bool IsHealthy { get; set; }

    /// <summary>
    /// Available disk space in bytes
    /// </summary>
    public long AvailableDiskSpace { get; set; }

    /// <summary>
    /// Available memory in bytes
    /// </summary>
    public long AvailableMemory { get; set; }

    /// <summary>
    /// CPU usage percentage
    /// </summary>
    public double CpuUsage { get; set; }

    /// <summary>
    /// List of health warnings
    /// </summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// List of critical issues
    /// </summary>
    public List<string> CriticalIssues { get; set; } = new();
}

/// <summary>
/// Error recovery actions
/// </summary>
public class ErrorAction
{
    /// <summary>
    /// Display name for the action
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Action to execute
    /// </summary>
    public Action Action { get; set; } = () => { };

    /// <summary>
    /// Whether this is the primary/recommended action
    /// </summary>
    public bool IsPrimary { get; set; }
}

/// <summary>
/// Event arguments for critical errors
/// </summary>
public class CriticalErrorEventArgs : EventArgs
{
    /// <summary>
    /// The critical error that occurred
    /// </summary>
    public Exception Exception { get; }

    /// <summary>
    /// Context where the error occurred
    /// </summary>
    public string Context { get; }

    /// <summary>
    /// Whether application shutdown is recommended
    /// </summary>
    public bool RecommendShutdown { get; set; }

    public CriticalErrorEventArgs(Exception exception, string context)
    {
        Exception = exception;
        Context = context;
    }
}

/// <summary>
/// Event arguments for handled errors
/// </summary>
public class ErrorHandledEventArgs : EventArgs
{
    /// <summary>
    /// The error message
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Error context
    /// </summary>
    public string Context { get; }

    /// <summary>
    /// Error severity
    /// </summary>
    public ErrorSeverity Severity { get; }

    /// <summary>
    /// Whether the error was resolved
    /// </summary>
    public bool Resolved { get; set; }

    public ErrorHandledEventArgs(string message, string context, ErrorSeverity severity)
    {
        Message = message;
        Context = context;
        Severity = severity;
    }
}