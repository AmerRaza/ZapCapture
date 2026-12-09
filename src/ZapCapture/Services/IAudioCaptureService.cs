using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for audio capture functionality
/// </summary>
public interface IAudioCaptureService : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether audio capture is currently active
    /// </summary>
    bool IsCapturing { get; }

    /// <summary>
    /// Starts audio capture with the specified options
    /// </summary>
    /// <param name="options">Audio capture options</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if capture started successfully, false otherwise</returns>
    Task<bool> StartCaptureAsync(AudioCaptureOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops the current audio capture
    /// </summary>
    /// <returns>Task representing the stop operation</returns>
    Task StopCaptureAsync();

    /// <summary>
    /// Gets available audio devices
    /// </summary>
    /// <returns>List of available audio devices</returns>
    List<AudioDevice> GetAvailableDevices(AudioDeviceType deviceType);

    /// <summary>
    /// Event raised when audio data is captured
    /// </summary>
    event EventHandler<AudioDataCapturedEventArgs>? AudioDataCaptured;

    /// <summary>
    /// Event raised when capture status changes
    /// </summary>
    event EventHandler<AudioCaptureStatusEventArgs>? StatusChanged;
}