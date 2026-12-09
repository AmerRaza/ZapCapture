using System.Windows.Input;
using System.IO;

namespace ZapCapture.Models;

/// <summary>
/// Application settings and user preferences
/// </summary>
public class AppSettings
{
    /// <summary>
    /// Gets or sets the output directory for recordings
    /// </summary>
    public string OutputDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), 
        "ZapCapture");

    /// <summary>
    /// Gets or sets hotkey settings
    /// </summary>
    public HotkeySettings Hotkeys { get; set; } = new();

    /// <summary>
    /// Gets or sets audio settings
    /// </summary>
    public AudioSettings Audio { get; set; } = new();

    /// <summary>
    /// Gets or sets trigger settings
    /// </summary>
    public TriggerSettings Triggers { get; set; } = new();

    /// <summary>
    /// Gets or sets the list of recent recording files
    /// </summary>
    public List<string> RecentFiles { get; set; } = new();

    /// <summary>
    /// Gets or sets whether the application should start minimized
    /// </summary>
    public bool StartMinimized { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to show notifications
    /// </summary>
    public bool ShowNotifications { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum number of recent files to track
    /// </summary>
    public int MaxRecentFiles { get; set; } = 10;

    /// <summary>
    /// Validates the application settings
    /// </summary>
    /// <returns>List of validation errors, empty if valid</returns>
    public List<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(OutputDirectory))
        {
            errors.Add("Output directory is required");
        }

        if (MaxRecentFiles < 0 || MaxRecentFiles > 100)
        {
            errors.Add("Maximum recent files must be between 0 and 100");
        }

        // Validate audio settings
        if (Audio.SystemAudioVolume < 0.0 || Audio.SystemAudioVolume > 1.0)
        {
            errors.Add("System audio volume must be between 0.0 and 1.0");
        }

        if (Audio.MicrophoneVolume < 0.0 || Audio.MicrophoneVolume > 1.0)
        {
            errors.Add("Microphone volume must be between 0.0 and 1.0");
        }

        return errors;
    }

    /// <summary>
    /// Gets a value indicating whether the settings are valid
    /// </summary>
    public bool IsValid => Validate().Count == 0;

    /// <summary>
    /// Ensures the output directory exists
    /// </summary>
    public void EnsureOutputDirectoryExists()
    {
        if (!string.IsNullOrWhiteSpace(OutputDirectory))
        {
            Directory.CreateDirectory(OutputDirectory);
        }
    }
}

/// <summary>
/// Hotkey configuration settings
/// </summary>
public class HotkeySettings
{
    /// <summary>
    /// Gets or sets the key for start/stop recording hotkey
    /// </summary>
    public Key StartStopKey { get; set; } = Key.F9;

    /// <summary>
    /// Gets or sets the modifier keys for start/stop recording
    /// </summary>
    public ModifierKeys StartStopModifiers { get; set; } = ModifierKeys.Control;

    /// <summary>
    /// Gets or sets whether hotkeys are enabled
    /// </summary>
    public bool HotkeysEnabled { get; set; } = true;
}

/// <summary>
/// Audio configuration settings
/// </summary>
public class AudioSettings
{
    /// <summary>
    /// Gets or sets the default audio source configuration
    /// </summary>
    public AudioSource DefaultAudioSource { get; set; } = AudioSource.Both;

    /// <summary>
    /// Gets or sets the default audio quality
    /// </summary>
    public AudioQuality DefaultAudioQuality { get; set; } = AudioQuality.Standard;

    /// <summary>
    /// Gets or sets whether to include system audio by default
    /// </summary>
    public bool IncludeSystemAudio { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to include microphone audio by default
    /// </summary>
    public bool IncludeMicrophoneAudio { get; set; } = true;

    /// <summary>
    /// Gets or sets the preferred microphone device ID
    /// </summary>
    public string? PreferredMicrophoneDeviceId { get; set; }

    /// <summary>
    /// Gets or sets the list of available microphone devices
    /// </summary>
    public List<AudioDevice> AvailableMicrophones { get; set; } = new();

    /// <summary>
    /// Gets or sets the system audio volume level (0.0 to 1.0)
    /// </summary>
    public double SystemAudioVolume { get; set; } = 1.0;

    /// <summary>
    /// Gets or sets the microphone volume level (0.0 to 1.0)
    /// </summary>
    public double MicrophoneVolume { get; set; } = 1.0;

    /// <summary>
    /// Gets the audio bitrate based on quality setting
    /// </summary>
    public int AudioBitrate => (int)DefaultAudioQuality;
}

/// <summary>
/// Trigger configuration settings
/// </summary>
public class TriggerSettings
{
    /// <summary>
    /// Gets or sets whether long mouse click detection is enabled
    /// </summary>
    public bool LongClickEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the long click duration threshold in milliseconds
    /// </summary>
    public int LongClickDurationMs { get; set; } = 3000;

    /// <summary>
    /// Gets or sets whether Esc key termination is enabled
    /// </summary>
    public bool EscKeyEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets whether trigger detection is enabled overall
    /// </summary>
    public bool TriggersEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to show trigger conflict warnings
    /// </summary>
    public bool ShowConflictWarnings { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to auto-resolve trigger conflicts
    /// </summary>
    public bool AutoResolveConflicts { get; set; } = true;

    /// <summary>
    /// Gets or sets the default recording mode (Zap or Long)
    /// </summary>
    public RecordingMode DefaultRecordingMode { get; set; } = RecordingMode.Zap;
}