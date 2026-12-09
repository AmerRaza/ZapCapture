using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for managing application settings
/// </summary>
public interface ISettingsManager
{
    /// <summary>
    /// Loads application settings from storage
    /// </summary>
    /// <returns>Application settings</returns>
    AppSettings LoadSettings();

    /// <summary>
    /// Saves application settings to storage
    /// </summary>
    /// <param name="settings">Settings to save</param>
    void SaveSettings(AppSettings settings);

    /// <summary>
    /// Resets all settings to their default values
    /// </summary>
    void ResetToDefaults();

    /// <summary>
    /// Creates a backup of current settings
    /// </summary>
    /// <param name="backupPath">Path where to save the backup</param>
    /// <returns>True if backup was successful, false otherwise</returns>
    bool BackupSettings(string backupPath);

    /// <summary>
    /// Restores settings from a backup file
    /// </summary>
    /// <param name="backupPath">Path to the backup file</param>
    /// <returns>True if restore was successful, false otherwise</returns>
    bool RestoreSettings(string backupPath);

    /// <summary>
    /// Event raised when settings are changed
    /// </summary>
    event EventHandler<SettingsChangedEventArgs>? SettingsChanged;
}