namespace ZapCapture.Models;

/// <summary>
/// Options for video encoding configuration
/// </summary>
public class VideoEncodingOptions
{
    /// <summary>
    /// Gets or sets the input video file path
    /// </summary>
    public string InputVideoPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the input audio file path (optional)
    /// </summary>
    public string? InputAudioPath { get; set; }

    /// <summary>
    /// Gets or sets the output file path
    /// </summary>
    public string OutputPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the video codec to use
    /// </summary>
    public VideoCodec VideoCodec { get; set; } = VideoCodec.H264;

    /// <summary>
    /// Gets or sets the audio codec to use
    /// </summary>
    public AudioCodec AudioCodec { get; set; } = AudioCodec.AAC;

    /// <summary>
    /// Gets or sets the video quality
    /// </summary>
    public VideoQuality VideoQuality { get; set; } = VideoQuality.Standard;

    /// <summary>
    /// Gets or sets the audio quality
    /// </summary>
    public AudioQuality AudioQuality { get; set; } = AudioQuality.Standard;

    /// <summary>
    /// Gets or sets the target frame rate
    /// </summary>
    public FrameRate FrameRate { get; set; } = FrameRate.Fps30;

    /// <summary>
    /// Gets or sets whether to use hardware acceleration
    /// </summary>
    public bool UseHardwareAcceleration { get; set; } = true;

    /// <summary>
    /// Gets or sets the video bitrate in kbps
    /// </summary>
    public int VideoBitrate { get; set; } = 5000;

    /// <summary>
    /// Gets or sets the audio bitrate in kbps
    /// </summary>
    public int AudioBitrate { get; set; } = 128;

    /// <summary>
    /// Gets or sets additional FFmpeg arguments
    /// </summary>
    public string? AdditionalArguments { get; set; }
}

/// <summary>
/// Event arguments for encoding progress updates
/// </summary>
public class EncodingProgressEventArgs : EventArgs
{
    /// <summary>
    /// Gets the progress percentage (0-100)
    /// </summary>
    public double ProgressPercentage { get; }

    /// <summary>
    /// Gets the current processing time
    /// </summary>
    public TimeSpan ProcessedTime { get; }

    /// <summary>
    /// Gets the total duration being encoded
    /// </summary>
    public TimeSpan TotalDuration { get; }

    /// <summary>
    /// Gets the current encoding speed (e.g., "2.5x")
    /// </summary>
    public string Speed { get; }

    /// <summary>
    /// Gets the current bitrate
    /// </summary>
    public string Bitrate { get; }

    public EncodingProgressEventArgs(double progressPercentage, TimeSpan processedTime, TimeSpan totalDuration, string speed, string bitrate)
    {
        ProgressPercentage = progressPercentage;
        ProcessedTime = processedTime;
        TotalDuration = totalDuration;
        Speed = speed;
        Bitrate = bitrate;
    }
}

/// <summary>
/// Event arguments for encoding completion
/// </summary>
public class EncodingCompletedEventArgs : EventArgs
{
    /// <summary>
    /// Gets whether the encoding was successful
    /// </summary>
    public bool Success { get; }

    /// <summary>
    /// Gets the output file path
    /// </summary>
    public string OutputPath { get; }

    /// <summary>
    /// Gets the file size in bytes
    /// </summary>
    public long FileSizeBytes { get; }

    /// <summary>
    /// Gets the encoding duration
    /// </summary>
    public TimeSpan EncodingDuration { get; }

    /// <summary>
    /// Gets the error message if encoding failed
    /// </summary>
    public string? ErrorMessage { get; }

    public EncodingCompletedEventArgs(bool success, string outputPath, long fileSizeBytes, TimeSpan encodingDuration, string? errorMessage = null)
    {
        Success = success;
        OutputPath = outputPath;
        FileSizeBytes = fileSizeBytes;
        EncodingDuration = encodingDuration;
        ErrorMessage = errorMessage;
    }
}

/// <summary>
/// Video codec options
/// </summary>
public enum VideoCodec
{
    /// <summary>
    /// H.264/AVC codec (most compatible)
    /// </summary>
    H264,

    /// <summary>
    /// H.265/HEVC codec (better compression)
    /// </summary>
    H265,

    /// <summary>
    /// VP9 codec (open source)
    /// </summary>
    VP9,

    /// <summary>
    /// AV1 codec (newest, best compression)
    /// </summary>
    AV1
}

/// <summary>
/// Audio codec options
/// </summary>
public enum AudioCodec
{
    /// <summary>
    /// AAC codec (most compatible)
    /// </summary>
    AAC,

    /// <summary>
    /// MP3 codec (widely supported)
    /// </summary>
    MP3,

    /// <summary>
    /// Opus codec (high quality, low bitrate)
    /// </summary>
    Opus,

    /// <summary>
    /// FLAC codec (lossless)
    /// </summary>
    FLAC
}

/// <summary>
/// Encoding status
/// </summary>
public enum EncodingStatus
{
    /// <summary>
    /// Encoding is idle
    /// </summary>
    Idle,

    /// <summary>
    /// Encoding is initializing
    /// </summary>
    Initializing,

    /// <summary>
    /// Encoding is in progress
    /// </summary>
    Encoding,

    /// <summary>
    /// Encoding is completing
    /// </summary>
    Finalizing,

    /// <summary>
    /// Encoding completed successfully
    /// </summary>
    Completed,

    /// <summary>
    /// Encoding failed
    /// </summary>
    Failed,

    /// <summary>
    /// Encoding was cancelled
    /// </summary>
    Cancelled
}