using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ZapCapture.Models;
using ZapCapture.Services;
using MessageBox = System.Windows.MessageBox;

namespace ZapCapture.Views;

/// <summary>
/// Interaction logic for SettingsWindow.xaml
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly ILogger<SettingsWindow> _logger;
    private readonly ISettingsManager _settingsManager;
    private readonly IAudioCaptureService _audioCaptureService;
    private readonly IHotkeyManager _hotkeyManager;
    private AppSettings _currentSettings;
    private AppSettings _originalSettings;
    private bool _isLoading = true;

    public SettingsWindow(
        ILogger<SettingsWindow> logger,
        ISettingsManager settingsManager,
        IAudioCaptureService audioCaptureService,
        IHotkeyManager hotkeyManager)
    {
        InitializeComponent();
        
        _logger = logger;
        _settingsManager = settingsManager;
        _audioCaptureService = audioCaptureService;
        _hotkeyManager = hotkeyManager;
        
        // Load current settings
        _originalSettings = _settingsManager.LoadSettings();
        _currentSettings = CloneSettings(_originalSettings);
        
        InitializeUI();
        LoadSettingsToUI();
        
        _isLoading = false;
        
        _logger.LogInformation("Settings window initialized");
    }

    private void InitializeUI()
    {
        try
        {
            // Load audio devices
            RefreshAudioDevices();
            
            // Set up event handlers for real-time validation
            OutputDirectoryTextBox.TextChanged += (s, e) => ValidateSettings();
            MaxRecentFilesTextBox.TextChanged += (s, e) => ValidateSettings();
            
            _logger.LogDebug("Settings UI initialized successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize settings UI");
            MessageBox.Show($"Failed to initialize settings: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadSettingsToUI()
    {
        try
        {
            _isLoading = true;
            
            // Recording mode settings
            SetComboBoxSelection(RecordingModeComboBox, _currentSettings.Triggers.DefaultRecordingMode.ToString());
            
            // Trigger settings
            LongPressEnabledCheckBox.IsChecked = _currentSettings.Triggers.LongClickEnabled;
            MouseHoldDurationSlider.Value = _currentSettings.Triggers.LongClickDurationMs / 1000.0; // Convert ms to seconds
            LongPressDurationSlider.Value = 2.0; // Default keyboard press duration
            MouseHoldDurationLabel.Content = $"{MouseHoldDurationSlider.Value:F1}s";
            LongPressDurationLabel.Content = $"{LongPressDurationSlider.Value:F1}s";
            UpdateTriggerControlsEnabled();
            
            // Screen capture settings
            SetComboBoxSelection(CaptureAreaComboBox, "FullScreen"); // Default
            ShowCapturePreviewCheckBox.IsChecked = false; // Default
            CaptureCursorCheckBox.IsChecked = true; // Default
            
            // General settings
            OutputDirectoryTextBox.Text = _currentSettings.OutputDirectory;
            MaxRecentFilesTextBox.Text = _currentSettings.MaxRecentFiles.ToString();
            StartMinimizedCheckBox.IsChecked = _currentSettings.StartMinimized;
            ShowNotificationsCheckBox.IsChecked = _currentSettings.ShowNotifications;
            
            // Premium features (disabled for free users)
            UnlimitedDurationCheckBox.IsChecked = false;
            SystemAudioPremiumCheckBox.IsChecked = false;
            EditingFeaturesCheckBox.IsChecked = false;
            
            // Hotkey settings
            HotkeysEnabledCheckBox.IsChecked = _currentSettings.Hotkeys.HotkeysEnabled;
            UpdateHotkeyDisplay();
            UpdateHotkeyControlsEnabled();
            
            // Audio settings
            SetComboBoxSelection(AudioSourceComboBox, _currentSettings.Audio.DefaultAudioSource.ToString());
            SetComboBoxSelection(AudioQualityComboBox, _currentSettings.Audio.DefaultAudioQuality.ToString());
            IncludeSystemAudioCheckBox.IsChecked = _currentSettings.Audio.IncludeSystemAudio;
            IncludeMicrophoneAudioCheckBox.IsChecked = _currentSettings.Audio.IncludeMicrophoneAudio;
            SystemAudioVolumeSlider.Value = _currentSettings.Audio.SystemAudioVolume;
            MicrophoneVolumeSlider.Value = _currentSettings.Audio.MicrophoneVolume;
            
            // Set preferred microphone device
            if (!string.IsNullOrEmpty(_currentSettings.Audio.PreferredMicrophoneDeviceId))
            {
                foreach (ComboBoxItem item in MicrophoneDeviceComboBox.Items)
                {
                    if (item.Tag?.ToString() == _currentSettings.Audio.PreferredMicrophoneDeviceId)
                    {
                        MicrophoneDeviceComboBox.SelectedItem = item;
                        break;
                    }
                }
            }
            
            // Video settings (using defaults for now)
            SetComboBoxSelection(VideoQualityComboBox, "Standard");
            SetComboBoxSelection(FrameRateComboBox, "Fps30");
            
            _isLoading = false;
            
            _logger.LogDebug("Settings loaded to UI successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load settings to UI");
            MessageBox.Show($"Failed to load settings: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveSettingsFromUI()
    {
        try
        {
            // Recording mode and trigger settings
            _currentSettings.Triggers.DefaultRecordingMode = GetEnumFromComboBox<RecordingMode>(RecordingModeComboBox);
            _currentSettings.Triggers.LongClickEnabled = LongPressEnabledCheckBox.IsChecked ?? false;
            _currentSettings.Triggers.LongClickDurationMs = (int)(MouseHoldDurationSlider.Value * 1000); // Convert seconds to ms
            
            // General settings
            _currentSettings.OutputDirectory = OutputDirectoryTextBox.Text;
            if (int.TryParse(MaxRecentFilesTextBox.Text, out int maxRecentFiles))
            {
                _currentSettings.MaxRecentFiles = maxRecentFiles;
            }
            _currentSettings.StartMinimized = StartMinimizedCheckBox.IsChecked ?? false;
            _currentSettings.ShowNotifications = ShowNotificationsCheckBox.IsChecked ?? false;
            
            // Hotkey settings
            _currentSettings.Hotkeys.HotkeysEnabled = HotkeysEnabledCheckBox.IsChecked ?? false;
            
            // Audio settings
            _currentSettings.Audio.DefaultAudioSource = GetEnumFromComboBox<AudioSource>(AudioSourceComboBox);
            _currentSettings.Audio.DefaultAudioQuality = GetEnumFromComboBox<AudioQuality>(AudioQualityComboBox);
            _currentSettings.Audio.IncludeSystemAudio = IncludeSystemAudioCheckBox.IsChecked ?? false;
            _currentSettings.Audio.IncludeMicrophoneAudio = IncludeMicrophoneAudioCheckBox.IsChecked ?? false;
            _currentSettings.Audio.SystemAudioVolume = SystemAudioVolumeSlider.Value;
            _currentSettings.Audio.MicrophoneVolume = MicrophoneVolumeSlider.Value;
            
            // Set preferred microphone device
            if (MicrophoneDeviceComboBox.SelectedItem is ComboBoxItem selectedMic)
            {
                _currentSettings.Audio.PreferredMicrophoneDeviceId = selectedMic.Tag?.ToString();
            }
            
            _logger.LogDebug("Settings saved from UI successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save settings from UI");
            throw;
        }
    }

    private bool ValidateSettings()
    {
        try
        {
            var errors = new List<string>();
            
            // Validate output directory
            if (string.IsNullOrWhiteSpace(OutputDirectoryTextBox.Text))
            {
                errors.Add("Output directory is required");
            }
            else if (!IsValidPath(OutputDirectoryTextBox.Text))
            {
                errors.Add("Output directory path is invalid");
            }
            
            // Validate max recent files
            if (!int.TryParse(MaxRecentFilesTextBox.Text, out int maxFiles) || maxFiles < 0 || maxFiles > 100)
            {
                errors.Add("Maximum recent files must be between 0 and 100");
            }
            
            // Update Apply button state
            ApplyButton.IsEnabled = errors.Count == 0;
            OkButton.IsEnabled = errors.Count == 0;
            
            if (errors.Count > 0 && !_isLoading)
            {
                _logger.LogDebug("Settings validation failed: {Errors}", string.Join(", ", errors));
            }
            
            return errors.Count == 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during settings validation");
            return false;
        }
    }

    private void RefreshAudioDevices()
    {
        try
        {
            MicrophoneDeviceComboBox.Items.Clear();
            
            // Add default option
            MicrophoneDeviceComboBox.Items.Add(new ComboBoxItem 
            { 
                Content = "System Default", 
                Tag = "" 
            });
            
            // Get available microphone devices
            var devices = _audioCaptureService.GetAvailableDevices(AudioDeviceType.Input);
            foreach (var device in devices)
            {
                MicrophoneDeviceComboBox.Items.Add(new ComboBoxItem 
                { 
                    Content = device.ToString(), 
                    Tag = device.Id 
                });
            }
            
            // Select the first item if nothing is selected
            if (MicrophoneDeviceComboBox.SelectedItem == null && MicrophoneDeviceComboBox.Items.Count > 0)
            {
                MicrophoneDeviceComboBox.SelectedIndex = 0;
            }
            
            _logger.LogDebug("Audio devices refreshed: {DeviceCount} devices found", devices.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh audio devices");
            MessageBox.Show($"Failed to refresh audio devices: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateHotkeyDisplay()
    {
        try
        {
            var modifiers = _currentSettings.Hotkeys.StartStopModifiers;
            var key = _currentSettings.Hotkeys.StartStopKey;
            
            var hotkeyText = "";
            if (modifiers.HasFlag(ModifierKeys.Control)) hotkeyText += "Ctrl + ";
            if (modifiers.HasFlag(ModifierKeys.Alt)) hotkeyText += "Alt + ";
            if (modifiers.HasFlag(ModifierKeys.Shift)) hotkeyText += "Shift + ";
            if (modifiers.HasFlag(ModifierKeys.Windows)) hotkeyText += "Win + ";
            
            hotkeyText += key.ToString();
            
            StartStopHotkeyTextBox.Text = hotkeyText;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update hotkey display");
        }
    }

    private void UpdateHotkeyControlsEnabled()
    {
        var enabled = HotkeysEnabledCheckBox.IsChecked ?? false;
        HotkeyConfigGrid.IsEnabled = enabled;
    }

    private void UpdateTriggerControlsEnabled()
    {
        var enabled = LongPressEnabledCheckBox.IsChecked ?? false;
        TriggerConfigGrid.IsEnabled = enabled;
    }

    private static void SetComboBoxSelection(System.Windows.Controls.ComboBox comboBox, string value)
    {
        foreach (ComboBoxItem item in comboBox.Items)
        {
            if (item.Tag?.ToString() == value)
            {
                comboBox.SelectedItem = item;
                break;
            }
        }
    }

    private static T GetEnumFromComboBox<T>(System.Windows.Controls.ComboBox comboBox) where T : struct, Enum
    {
        if (comboBox.SelectedItem is ComboBoxItem item && item.Tag != null)
        {
            if (Enum.TryParse<T>(item.Tag.ToString(), out T result))
            {
                return result;
            }
        }
        return default;
    }

    private static bool IsValidPath(string path)
    {
        try
        {
            Path.GetFullPath(path);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static AppSettings CloneSettings(AppSettings original)
    {
        // Simple cloning - in a real app you might use a more sophisticated approach
        var json = System.Text.Json.JsonSerializer.Serialize(original);
        return System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
    }

    #region Event Handlers

    private void BrowseOutputButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select output directory for recordings",
                SelectedPath = OutputDirectoryTextBox.Text,
                ShowNewFolderButton = true
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                OutputDirectoryTextBox.Text = dialog.SelectedPath;
                ValidateSettings();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error browsing for output directory");
            MessageBox.Show($"Error selecting directory: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void HotkeysEnabledCheckBox_Checked(object sender, RoutedEventArgs e)
    {
        UpdateHotkeyControlsEnabled();
    }

    private void HotkeysEnabledCheckBox_Unchecked(object sender, RoutedEventArgs e)
    {
        UpdateHotkeyControlsEnabled();
    }

    private void ChangeHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var hotkeyDialog = new HotkeySelectionDialog(_currentSettings.Hotkeys.StartStopModifiers, 
                _currentSettings.Hotkeys.StartStopKey, _hotkeyManager);
            
            if (hotkeyDialog.ShowDialog() == true)
            {
                _currentSettings.Hotkeys.StartStopModifiers = hotkeyDialog.SelectedModifiers;
                _currentSettings.Hotkeys.StartStopKey = hotkeyDialog.SelectedKey;
                UpdateHotkeyDisplay();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error changing hotkey");
            MessageBox.Show($"Error changing hotkey: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AudioSourceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        
        try
        {
            var selectedSource = GetEnumFromComboBox<AudioSource>(AudioSourceComboBox);
            
            // Update checkboxes based on selection
            switch (selectedSource)
            {
                case AudioSource.None:
                    IncludeSystemAudioCheckBox.IsChecked = false;
                    IncludeMicrophoneAudioCheckBox.IsChecked = false;
                    break;
                case AudioSource.Microphone:
                    IncludeSystemAudioCheckBox.IsChecked = false;
                    IncludeMicrophoneAudioCheckBox.IsChecked = true;
                    break;
                case AudioSource.System:
                    IncludeSystemAudioCheckBox.IsChecked = true;
                    IncludeMicrophoneAudioCheckBox.IsChecked = false;
                    break;
                case AudioSource.Both:
                    IncludeSystemAudioCheckBox.IsChecked = true;
                    IncludeMicrophoneAudioCheckBox.IsChecked = true;
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling audio source selection change");
        }
    }

    private void RefreshDevicesButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshAudioDevices();
    }

    private void RecordingModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        
        try
        {
            // Update UI based on selected recording mode
            var selectedMode = GetEnumFromComboBox<RecordingMode>(RecordingModeComboBox);
            _logger.LogDebug("Recording mode changed to: {Mode}", selectedMode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling recording mode selection change");
        }
    }

    private void LongPressEnabledCheckBox_Checked(object sender, RoutedEventArgs e)
    {
        UpdateTriggerControlsEnabled();
    }

    private void LongPressEnabledCheckBox_Unchecked(object sender, RoutedEventArgs e)
    {
        UpdateTriggerControlsEnabled();
    }

    private void MouseHoldDurationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isLoading) return;
        
        try
        {
            MouseHoldDurationLabel.Content = $"{e.NewValue:F1}s";
            _logger.LogDebug("Mouse hold duration changed to: {Duration}s", e.NewValue);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling mouse hold duration change");
        }
    }

    private void LongPressDurationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isLoading) return;
        
        try
        {
            LongPressDurationLabel.Content = $"{e.NewValue:F1}s";
            _logger.LogDebug("Long press duration changed to: {Duration}s", e.NewValue);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling long press duration change");
        }
    }

    private void UpgradeToPremiumButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _logger.LogInformation("Premium upgrade requested");
            MessageBox.Show(
                "Premium features are not available in this MVP version.\n\nPremium features would include:\n• Unlimited recording duration\n• System audio recording\n• Basic editing features\n• Priority support",
                "Premium Features",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling premium upgrade request");
        }
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var result = MessageBox.Show(
                "Are you sure you want to reset all settings to their default values?",
                "Reset Settings",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _currentSettings = new AppSettings();
                LoadSettingsToUI();
                _logger.LogInformation("Settings reset to defaults");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting settings");
            MessageBox.Show($"Error resetting settings: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _logger.LogInformation("Settings dialog cancelled");
            DialogResult = false;
            Close();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling settings dialog");
            Close();
        }
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ValidateSettings())
            {
                MessageBox.Show("Please correct the validation errors before applying settings.", 
                    "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveSettingsFromUI();
            _settingsManager.SaveSettings(_currentSettings);
            _originalSettings = CloneSettings(_currentSettings);
            
            _logger.LogInformation("Settings applied successfully");
            MessageBox.Show("Settings have been applied successfully.", "Settings Applied", 
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error applying settings");
            MessageBox.Show($"Error applying settings: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ValidateSettings())
            {
                MessageBox.Show("Please correct the validation errors before saving settings.", 
                    "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveSettingsFromUI();
            _settingsManager.SaveSettings(_currentSettings);
            
            _logger.LogInformation("Settings saved and dialog closed");
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving settings");
            MessageBox.Show($"Error saving settings: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            // Check if settings have been modified
            SaveSettingsFromUI();
            var currentJson = System.Text.Json.JsonSerializer.Serialize(_currentSettings);
            var originalJson = System.Text.Json.JsonSerializer.Serialize(_originalSettings);
            
            if (currentJson != originalJson)
            {
                var result = MessageBox.Show(
                    "You have unsaved changes. Do you want to save them before closing?",
                    "Unsaved Changes",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                switch (result)
                {
                    case MessageBoxResult.Yes:
                        _settingsManager.SaveSettings(_currentSettings);
                        DialogResult = true;
                        break;
                    case MessageBoxResult.No:
                        DialogResult = false;
                        break;
                    case MessageBoxResult.Cancel:
                        e.Cancel = true;
                        return;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during settings window closing");
        }
        
        base.OnClosing(e);
    }

    #endregion
}