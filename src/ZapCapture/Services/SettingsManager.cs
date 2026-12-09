using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of settings management service with encryption support
/// </summary>
public class SettingsManager : ISettingsManager
{
    private readonly ILogger<SettingsManager> _logger;
    private readonly string _settingsFilePath;
    private readonly string _backupFilePath;
    private AppSettings? _cachedSettings;
    private readonly object _lockObject = new();

    public event EventHandler<SettingsChangedEventArgs>? SettingsChanged;

    public SettingsManager(ILogger<SettingsManager> logger)
    {
        _logger = logger;
        
        // Store settings in user's AppData folder
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var appFolder = Path.Combine(appDataPath, "ZapCapture");
        Directory.CreateDirectory(appFolder);
        _settingsFilePath = Path.Combine(appFolder, "settings.dat");
        _backupFilePath = Path.Combine(appFolder, "settings.bak");
    }

    public AppSettings LoadSettings()
    {
        lock (_lockObject)
        {
            if (_cachedSettings != null)
                return _cachedSettings;

            _cachedSettings = LoadSettingsInternal() ?? CreateDefaultSettings();
            
            // Validate loaded settings
            var validationErrors = _cachedSettings.Validate();
            if (validationErrors.Count > 0)
            {
                _logger.LogWarning("Settings validation failed: {Errors}. Using defaults for invalid values.", 
                    string.Join(", ", validationErrors));
                
                // Reset invalid settings to defaults
                ResetInvalidSettings(_cachedSettings);
            }

            // Ensure output directory exists
            try
            {
                _cachedSettings.EnsureOutputDirectoryExists();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create output directory, using default");
                _cachedSettings.OutputDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), 
                    "ZapCapture");
                Directory.CreateDirectory(_cachedSettings.OutputDirectory);
            }

            return _cachedSettings;
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        if (settings == null)
            throw new ArgumentNullException(nameof(settings));

        // Validate settings before saving
        var validationErrors = settings.Validate();
        if (validationErrors.Count > 0)
        {
            var errorMessage = $"Cannot save invalid settings: {string.Join(", ", validationErrors)}";
            _logger.LogError(errorMessage);
            throw new InvalidOperationException(errorMessage);
        }

        lock (_lockObject)
        {
            try
            {
                // Create backup of current settings
                if (File.Exists(_settingsFilePath))
                {
                    File.Copy(_settingsFilePath, _backupFilePath, true);
                }

                // Serialize and encrypt settings
                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                var encryptedData = ProtectData(json);
                
                // Write to file
                File.WriteAllBytes(_settingsFilePath, encryptedData);
                
                _cachedSettings = settings;
                _logger.LogInformation("Settings saved successfully to {FilePath}", _settingsFilePath);
                
                // Clean up backup on successful save
                if (File.Exists(_backupFilePath))
                {
                    File.Delete(_backupFilePath);
                }
                
                SettingsChanged?.Invoke(this, new SettingsChangedEventArgs(settings));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save settings");
                
                // Restore from backup if available
                if (File.Exists(_backupFilePath))
                {
                    try
                    {
                        File.Copy(_backupFilePath, _settingsFilePath, true);
                        _logger.LogInformation("Settings restored from backup");
                    }
                    catch (Exception backupEx)
                    {
                        _logger.LogError(backupEx, "Failed to restore settings from backup");
                    }
                }
                
                throw;
            }
        }
    }

    public void ResetToDefaults()
    {
        lock (_lockObject)
        {
            try
            {
                _cachedSettings = CreateDefaultSettings();
                SaveSettings(_cachedSettings);
                _logger.LogInformation("Settings reset to defaults");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to reset settings to defaults");
                throw;
            }
        }
    }

    public bool BackupSettings(string backupPath)
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                File.Copy(_settingsFilePath, backupPath, true);
                _logger.LogInformation("Settings backed up to {BackupPath}", backupPath);
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to backup settings to {BackupPath}", backupPath);
            return false;
        }
    }

    public bool RestoreSettings(string backupPath)
    {
        try
        {
            if (File.Exists(backupPath))
            {
                File.Copy(backupPath, _settingsFilePath, true);
                _cachedSettings = null; // Force reload
                LoadSettings(); // Reload and validate
                _logger.LogInformation("Settings restored from {BackupPath}", backupPath);
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to restore settings from {BackupPath}", backupPath);
            return false;
        }
    }

    private AppSettings? LoadSettingsInternal()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                var encryptedData = File.ReadAllBytes(_settingsFilePath);
                var json = UnprotectData(encryptedData);
                var settings = JsonConvert.DeserializeObject<AppSettings>(json);
                
                if (settings != null)
                {
                    _logger.LogInformation("Settings loaded from {FilePath}", _settingsFilePath);
                    return settings;
                }
            }
            
            // Try to load from legacy JSON file (for migration)
            var legacyPath = Path.Combine(Path.GetDirectoryName(_settingsFilePath)!, "settings.json");
            if (File.Exists(legacyPath))
            {
                var json = File.ReadAllText(legacyPath);
                var settings = JsonConvert.DeserializeObject<AppSettings>(json);
                
                if (settings != null)
                {
                    _logger.LogInformation("Settings migrated from legacy file {LegacyPath}", legacyPath);
                    
                    // Save in new encrypted format and delete legacy file
                    SaveSettings(settings);
                    File.Delete(legacyPath);
                    
                    return settings;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load settings, will use defaults");
        }

        return null;
    }

    private AppSettings CreateDefaultSettings()
    {
        var settings = new AppSettings();
        _logger.LogInformation("Created default settings");
        return settings;
    }

    private void ResetInvalidSettings(AppSettings settings)
    {
        var defaults = new AppSettings();
        
        if (string.IsNullOrWhiteSpace(settings.OutputDirectory))
            settings.OutputDirectory = defaults.OutputDirectory;
            
        if (settings.MaxRecentFiles < 0 || settings.MaxRecentFiles > 100)
            settings.MaxRecentFiles = defaults.MaxRecentFiles;
            
        if (settings.Audio.SystemAudioVolume < 0.0 || settings.Audio.SystemAudioVolume > 1.0)
            settings.Audio.SystemAudioVolume = defaults.Audio.SystemAudioVolume;
            
        if (settings.Audio.MicrophoneVolume < 0.0 || settings.Audio.MicrophoneVolume > 1.0)
            settings.Audio.MicrophoneVolume = defaults.Audio.MicrophoneVolume;
    }

    private byte[] ProtectData(string data)
    {
        try
        {
            var dataBytes = Encoding.UTF8.GetBytes(data);
            return ProtectedData.Protect(dataBytes, null, DataProtectionScope.CurrentUser);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to encrypt settings, saving as plain text");
            return Encoding.UTF8.GetBytes(data);
        }
    }

    private string UnprotectData(byte[] encryptedData)
    {
        try
        {
            var decryptedBytes = ProtectedData.Unprotect(encryptedData, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(decryptedBytes);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to decrypt settings, trying as plain text");
            return Encoding.UTF8.GetString(encryptedData);
        }
    }
}