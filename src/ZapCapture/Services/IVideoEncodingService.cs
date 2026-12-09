using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for video encoding functionality
/// </summary>
public interface IVideoEncodingService : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether encoding is currently active
    /// </summary>
    bool IsEncoding { get; }

    /// <summary>
    /// Gets the current encoding status
    /// </summary>
    EncodingStatus CurrentStatus { get; }

    /// <summary>
    /// Starts encoding with the specified options
    /// </summary>
    /// <param name="options">Encoding options</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if encoding started successfully, false otherwise</returns>
    Task<bool> StartEncodingAsync(VideoEncodingOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops the current encoding process
    /// </summary>
    /// <returns>Task representing the stop operation</returns>
    Task StopEncodingAsync();

    /// <summary>
    /// Encodes captured screen and audio data into a video file
    /// </summary>
    /// <param name="screenFrames">Screen capture frames</param>
    /// <param name="audioData">Audio capture data</param>
    /// <param name="outputPath">Output file path</param>
    /// <param name="options">Recording options</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if encoding completed successfully</returns>
    Task<bool> EncodeRecordingAsync(
        IEnumerable<byte[]> screenFrames, 
        IEnumerable<byte[]> audioData, 
        string outputPath, 
        RecordingOptions options, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets information about the FFmpeg installation
    /// </summary>
    /// <returns>FFmpeg version and path information</returns>
    Task<string> GetFFmpegInfoAsync();

    /// <summary>
    /// Validates that FFmpeg is available and working
    /// </summary>
    /// <returns>True if FFmpeg is available and functional</returns>
    Task<bool> ValidateFFmpegAsync();

    /// <summary>
    /// Event raised when encoding progress changes
    /// </summary>
    event EventHandler<EncodingProgressEventArgs>? ProgressChanged;

    /// <summary>
    /// Event raised when encoding completes
    /// </summary>
    event EventHandler<EncodingCompletedEventArgs>? EncodingCompleted;

    /// <summary>
    /// Event raised when encoding status changes
    /// </summary>
    event EventHandler<EncodingStatus>? StatusChanged;
}