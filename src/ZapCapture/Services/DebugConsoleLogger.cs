using Microsoft.Extensions.Logging;
using ZapCapture.Views;

namespace ZapCapture.Services;

/// <summary>
/// Custom logger that sends logs to the debug console window
/// </summary>
public class DebugConsoleLogger : ILogger
{
    private readonly string _categoryName;
    private readonly DebugConsoleWindow _debugConsole;

    public DebugConsoleLogger(string categoryName, DebugConsoleWindow debugConsole)
    {
        _categoryName = categoryName;
        _debugConsole = debugConsole;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Debug;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
            return;

        try
        {
            var message = formatter(state, exception);
            
            // Extract category name (remove namespace prefix for cleaner display)
            var category = _categoryName.Contains('.') 
                ? _categoryName.Substring(_categoryName.LastIndexOf('.') + 1)
                : _categoryName;

            // Add exception details if present
            if (exception != null)
            {
                message += $" | Exception: {exception.Message}";
                if (exception.StackTrace != null)
                {
                    message += $" | Stack: {exception.StackTrace.Split('\n').FirstOrDefault()?.Trim()}";
                }
            }

            _debugConsole.AddLogEntry(logLevel, category, message);
        }
        catch
        {
            // Ignore logging errors to prevent infinite loops
        }
    }
}

/// <summary>
/// Logger provider for the debug console
/// </summary>
public class DebugConsoleLoggerProvider : ILoggerProvider
{
    private readonly DebugConsoleWindow _debugConsole;

    public DebugConsoleLoggerProvider(DebugConsoleWindow debugConsole)
    {
        _debugConsole = debugConsole;
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new DebugConsoleLogger(categoryName, _debugConsole);
    }

    public void Dispose()
    {
        // Nothing to dispose
    }
}