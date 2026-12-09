namespace ZapCapture.Models;

/// <summary>
/// Options for audio capture configuration
/// </summary>
public class AudioCaptureOptions
{
    /// <summary>
    /// Gets or sets the audio source configuration
    /// </summary>
    public AudioSource AudioSource { get; set; } = AudioSource.Both;

    /// <summary>
    /// Gets or sets the preferred microphone device ID
    /// </summary>
    public string? MicrophoneDeviceId { get; set; }

    /// <summary>
    /// Gets or sets the microphone volume level (0.0 to 1.0)
    /// </summary>
    public double MicrophoneVolume { get; set; } = 1.0;

    /// <summary>
    /// Gets or sets the system audio volume level (0.0 to 1.0)
    /// </summary>
    public double SystemAudioVolume { get; set; } = 1.0;

    /// <summary>
    /// Gets or sets the audio quality
    /// </summary>
    public AudioQuality Quality { get; set; } = AudioQuality.Standard;

    /// <summary>
    /// Gets or sets whether to use noise suppression for microphone
    /// </summary>
    public bool UseNoiseSuppression { get; set; } = false;

    /// <summary>
    /// Gets or sets whether to use echo cancellation for microphone
    /// </summary>
    public bool UseEchoCancellation { get; set; } = false;
}

/// <summary>
/// Event arguments for audio data captured events
/// </summary>
public class AudioDataCapturedEventArgs : EventArgs
{
    /// <summary>
    /// Gets the audio data buffer
    /// </summary>
    public byte[] Buffer { get; }

    /// <summary>
    /// Gets the audio source type
    /// </summary>
    public AudioDeviceType SourceType { get; }

    /// <summary>
    /// Gets the timestamp
    /// </summary>
    public DateTime Timestamp { get; }

    public AudioDataCapturedEventArgs(byte[] buffer, AudioDeviceType sourceType, DateTime timestamp)
    {
        Buffer = buffer;
        SourceType = sourceType;
        Timestamp = timestamp;
    }
}

/// <summary>
/// Event arguments for audio capture status changes
/// </summary>
public class AudioCaptureStatusEventArgs : EventArgs
{
    /// <summary>
    /// Gets the capture status
    /// </summary>
    public AudioCaptureStatus Status { get; }

    /// <summary>
    /// Gets the status message
    /// </summary>
    public string? Message { get; }

    public AudioCaptureStatusEventArgs(AudioCaptureStatus status, string? message = null)
    {
        Status = status;
        Message = message;
    }
}

/// <summary>
/// Audio capture status
/// </summary>
public enum AudioCaptureStatus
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