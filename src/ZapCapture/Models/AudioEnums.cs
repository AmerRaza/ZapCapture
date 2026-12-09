namespace ZapCapture.Models;

/// <summary>
/// Audio quality presets
/// </summary>
public enum AudioQuality
{
    /// <summary>
    /// Low quality - 64 kbps
    /// </summary>
    Low = 64,

    /// <summary>
    /// Standard quality - 128 kbps
    /// </summary>
    Standard = 128,

    /// <summary>
    /// High quality - 192 kbps
    /// </summary>
    High = 192,

    /// <summary>
    /// Very high quality - 256 kbps
    /// </summary>
    VeryHigh = 256
}

/// <summary>
/// Audio source types
/// </summary>
public enum AudioSource
{
    /// <summary>
    /// No audio recording
    /// </summary>
    None,

    /// <summary>
    /// Microphone only
    /// </summary>
    Microphone,

    /// <summary>
    /// System audio only
    /// </summary>
    System,

    /// <summary>
    /// Both microphone and system audio
    /// </summary>
    Both
}

/// <summary>
/// Video quality presets
/// </summary>
public enum VideoQuality
{
    /// <summary>
    /// Low quality - 720p, 2 Mbps
    /// </summary>
    Low,

    /// <summary>
    /// Standard quality - 1080p, 5 Mbps
    /// </summary>
    Standard,

    /// <summary>
    /// High quality - 1080p, 8 Mbps
    /// </summary>
    High,

    /// <summary>
    /// Very high quality - 1080p, 12 Mbps
    /// </summary>
    VeryHigh
}

/// <summary>
/// Frame rate options
/// </summary>
public enum FrameRate
{
    /// <summary>
    /// 15 frames per second
    /// </summary>
    Fps15 = 15,

    /// <summary>
    /// 24 frames per second
    /// </summary>
    Fps24 = 24,

    /// <summary>
    /// 30 frames per second (default)
    /// </summary>
    Fps30 = 30,

    /// <summary>
    /// 60 frames per second
    /// </summary>
    Fps60 = 60
}