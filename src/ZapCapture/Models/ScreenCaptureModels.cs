using System.Drawing;

namespace ZapCapture.Models;

/// <summary>
/// Options for screen capture configuration
/// </summary>
public class ScreenCaptureOptions
{
    /// <summary>
    /// Gets or sets the target frame rate for capture
    /// </summary>
    public int FrameRate { get; set; } = 30;

    /// <summary>
    /// Gets or sets the capture bounds (null for full screen)
    /// </summary>
    public Rectangle? CaptureBounds { get; set; }

    /// <summary>
    /// Gets or sets whether to capture the cursor
    /// </summary>
    public bool CaptureCursor { get; set; } = true;

    /// <summary>
    /// Gets or sets the display index to capture (0 for primary)
    /// </summary>
    public int DisplayIndex { get; set; } = 0;

    /// <summary>
    /// Gets or sets the capture quality (affects compression)
    /// </summary>
    public CaptureQuality Quality { get; set; } = CaptureQuality.High;

    /// <summary>
    /// Gets or sets whether to use hardware acceleration if available
    /// </summary>
    public bool UseHardwareAcceleration { get; set; } = true;
}

/// <summary>
/// Information about a display/monitor
/// </summary>
public class DisplayInfo
{
    /// <summary>
    /// Gets or sets the display index
    /// </summary>
    public int Index { get; set; }

    /// <summary>
    /// Gets or sets the display name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the display bounds
    /// </summary>
    public Rectangle Bounds { get; set; }

    /// <summary>
    /// Gets or sets whether this is the primary display
    /// </summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Gets or sets the display resolution
    /// </summary>
    public Size Resolution { get; set; }

    /// <summary>
    /// Gets or sets the display DPI scaling factor
    /// </summary>
    public float ScalingFactor { get; set; } = 1.0f;
}

/// <summary>
/// Event arguments for frame captured events
/// </summary>
public class FrameCapturedEventArgs : EventArgs
{
    /// <summary>
    /// Gets the captured frame bitmap
    /// </summary>
    public Bitmap Frame { get; }

    /// <summary>
    /// Gets the frame timestamp
    /// </summary>
    public DateTime Timestamp { get; }

    /// <summary>
    /// Gets the frame number
    /// </summary>
    public long FrameNumber { get; }

    public FrameCapturedEventArgs(Bitmap frame, DateTime timestamp, long frameNumber)
    {
        Frame = frame;
        Timestamp = timestamp;
        FrameNumber = frameNumber;
    }
}

/// <summary>
/// Event arguments for capture status changes
/// </summary>
public class CaptureStatusEventArgs : EventArgs
{
    /// <summary>
    /// Gets the capture status
    /// </summary>
    public CaptureStatus Status { get; }

    /// <summary>
    /// Gets the status message
    /// </summary>
    public string? Message { get; }

    public CaptureStatusEventArgs(CaptureStatus status, string? message = null)
    {
        Status = status;
        Message = message;
    }
}

/// <summary>
/// Screen capture quality levels
/// </summary>
public enum CaptureQuality
{
    /// <summary>
    /// Low quality - faster capture, larger compression
    /// </summary>
    Low,

    /// <summary>
    /// Medium quality - balanced capture and compression
    /// </summary>
    Medium,

    /// <summary>
    /// High quality - slower capture, minimal compression
    /// </summary>
    High,

    /// <summary>
    /// Lossless quality - no compression
    /// </summary>
    Lossless
}

/// <summary>
/// Screen capture status
/// </summary>
public enum CaptureStatus
{
    /// <summary>
    /// Capture is idle
    /// </summary>
    Idle,

    /// <summary>
    /// Capture is initializing
    /// </summary>
    Initializing,

    /// <summary>
    /// Capture is active
    /// </summary>
    Capturing,

    /// <summary>
    /// Capture is stopping
    /// </summary>
    Stopping,

    /// <summary>
    /// Capture failed
    /// </summary>
    Failed
}