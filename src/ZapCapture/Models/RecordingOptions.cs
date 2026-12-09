using System.ComponentModel.DataAnnotations;

namespace ZapCapture.Models;

/// <summary>
/// Configuration options for recording sessions
/// </summary>
public class RecordingOptions
{
    /// <summary>
    /// Gets or sets whether to include system audio in the recording
    /// </summary>
    public bool IncludeSystemAudio { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to include microphone audio in the recording
    /// </summary>
    public bool IncludeMicrophoneAudio { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum duration for the recording (null for unlimited)
    /// </summary>
    public TimeSpan? MaxDuration { get; set; }

    /// <summary>
    /// Gets or sets the output path for the recording file
    /// </summary>
    [Required]
    public string OutputPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the video quality preset
    /// </summary>
    public VideoQuality VideoQuality { get; set; } = VideoQuality.Standard;

    /// <summary>
    /// Gets or sets the audio quality preset
    /// </summary>
    public AudioQuality AudioQuality { get; set; } = AudioQuality.Standard;

    /// <summary>
    /// Gets or sets the audio source configuration
    /// </summary>
    public AudioSource AudioSource { get; set; } = AudioSource.Both;

    /// <summary>
    /// Gets or sets the target frame rate
    /// </summary>
    public FrameRate FrameRate { get; set; } = FrameRate.Fps30;

    /// <summary>
    /// Gets or sets the preferred microphone device ID
    /// </summary>
    public string? PreferredMicrophoneDeviceId { get; set; }

    /// <summary>
    /// Gets or sets whether to capture cursor in the recording
    /// </summary>
    public bool CaptureCursor { get; set; } = true;

    /// <summary>
    /// Gets or sets the capture area (null for full screen)
    /// </summary>
    public System.Windows.Rect? CaptureArea { get; set; }

    /// <summary>
    /// Gets the video bitrate based on quality setting
    /// </summary>
    public int VideoBitrate => VideoQuality switch
    {
        VideoQuality.Low => 2000,
        VideoQuality.Standard => 5000,
        VideoQuality.High => 8000,
        VideoQuality.VeryHigh => 12000,
        _ => 5000
    };

    /// <summary>
    /// Gets the audio bitrate based on quality setting
    /// </summary>
    public int AudioBitrate => (int)AudioQuality;

    /// <summary>
    /// Validates the recording options
    /// </summary>
    /// <returns>List of validation errors, empty if valid</returns>
    public List<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(OutputPath))
        {
            errors.Add("Output path is required");
        }

        if (MaxDuration.HasValue && MaxDuration.Value <= TimeSpan.Zero)
        {
            errors.Add("Maximum duration must be greater than zero");
        }

        if (AudioSource == AudioSource.None && !IncludeSystemAudio && !IncludeMicrophoneAudio)
        {
            errors.Add("At least one audio source must be enabled or audio source must not be None");
        }

        return errors;
    }

    /// <summary>
    /// Gets a value indicating whether the options are valid
    /// </summary>
    public bool IsValid => Validate().Count == 0;
}