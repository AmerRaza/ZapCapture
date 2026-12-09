namespace ZapCapture.Models;

/// <summary>
/// Represents an audio device (microphone or speaker)
/// </summary>
public class AudioDevice
{
    /// <summary>
    /// Gets or sets the unique device identifier
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the display name of the device
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the device description
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets whether this device is the system default
    /// </summary>
    public bool IsDefault { get; set; }

    /// <summary>
    /// Gets or sets whether this device is currently enabled/available
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the device type
    /// </summary>
    public AudioDeviceType DeviceType { get; set; }

    /// <summary>
    /// Gets or sets the device state
    /// </summary>
    public AudioDeviceState State { get; set; } = AudioDeviceState.Active;

    /// <summary>
    /// Returns a string representation of the audio device
    /// </summary>
    public override string ToString()
    {
        var defaultText = IsDefault ? " (Default)" : "";
        return $"{Name}{defaultText}";
    }

    /// <summary>
    /// Determines whether the specified object is equal to the current object
    /// </summary>
    public override bool Equals(object? obj)
    {
        return obj is AudioDevice device && Id == device.Id;
    }

    /// <summary>
    /// Returns a hash code for the current object
    /// </summary>
    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}

/// <summary>
/// Audio device types
/// </summary>
public enum AudioDeviceType
{
    /// <summary>
    /// Input device (microphone)
    /// </summary>
    Input,

    /// <summary>
    /// Output device (speaker/headphones)
    /// </summary>
    Output,

    /// <summary>
    /// Both input and output devices
    /// </summary>
    Both
}

/// <summary>
/// Audio device states
/// </summary>
public enum AudioDeviceState
{
    /// <summary>
    /// Device is active and available
    /// </summary>
    Active,

    /// <summary>
    /// Device is disabled
    /// </summary>
    Disabled,

    /// <summary>
    /// Device is not present
    /// </summary>
    NotPresent,

    /// <summary>
    /// Device is unplugged
    /// </summary>
    Unplugged
}