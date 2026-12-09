using System.Drawing;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for screen capture functionality
/// </summary>
public interface IScreenCaptureService : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether screen capture is currently active
    /// </summary>
    bool IsCapturing { get; }

    /// <summary>
    /// Starts screen capture with the specified options
    /// </summary>
    /// <param name="options">Screen capture options</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if capture started successfully, false otherwise</returns>
    Task<bool> StartCaptureAsync(ScreenCaptureOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops the current screen capture
    /// </summary>
    /// <returns>Task representing the stop operation</returns>
    Task StopCaptureAsync();

    /// <summary>
    /// Captures a single screenshot
    /// </summary>
    /// <param name="bounds">Screen bounds to capture (null for full screen)</param>
    /// <returns>Captured bitmap or null if failed</returns>
    Task<Bitmap?> CaptureScreenshotAsync(Rectangle? bounds = null);

    /// <summary>
    /// Gets available display information
    /// </summary>
    /// <returns>List of available displays</returns>
    List<DisplayInfo> GetAvailableDisplays();

    /// <summary>
    /// Event raised when a frame is captured
    /// </summary>
    event EventHandler<FrameCapturedEventArgs>? FrameCaptured;

    /// <summary>
    /// Event raised when capture status changes
    /// </summary>
    event EventHandler<CaptureStatusEventArgs>? StatusChanged;
}