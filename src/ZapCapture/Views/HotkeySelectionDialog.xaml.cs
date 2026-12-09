using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ZapCapture.Services;
using MessageBox = System.Windows.MessageBox;

namespace ZapCapture.Views;

/// <summary>
/// Interaction logic for HotkeySelectionDialog.xaml
/// </summary>
public partial class HotkeySelectionDialog : Window
{
    private readonly IHotkeyManager _hotkeyManager;
    
    public ModifierKeys SelectedModifiers { get; private set; }
    public Key SelectedKey { get; private set; }

    public HotkeySelectionDialog(ModifierKeys currentModifiers, Key currentKey, IHotkeyManager hotkeyManager)
    {
        InitializeComponent();
        
        _hotkeyManager = hotkeyManager;
        
        // Set current values
        SelectedModifiers = currentModifiers;
        SelectedKey = currentKey;
        
        LoadCurrentSettings();
        UpdatePreview();
        CheckForConflicts();
        
        // Wire up events
        CtrlCheckBox.Checked += ModifierCheckBox_Changed;
        CtrlCheckBox.Unchecked += ModifierCheckBox_Changed;
        AltCheckBox.Checked += ModifierCheckBox_Changed;
        AltCheckBox.Unchecked += ModifierCheckBox_Changed;
        ShiftCheckBox.Checked += ModifierCheckBox_Changed;
        ShiftCheckBox.Unchecked += ModifierCheckBox_Changed;
        WinCheckBox.Checked += ModifierCheckBox_Changed;
        WinCheckBox.Unchecked += ModifierCheckBox_Changed;
    }

    private void LoadCurrentSettings()
    {
        // Set modifier checkboxes
        CtrlCheckBox.IsChecked = SelectedModifiers.HasFlag(ModifierKeys.Control);
        AltCheckBox.IsChecked = SelectedModifiers.HasFlag(ModifierKeys.Alt);
        ShiftCheckBox.IsChecked = SelectedModifiers.HasFlag(ModifierKeys.Shift);
        WinCheckBox.IsChecked = SelectedModifiers.HasFlag(ModifierKeys.Windows);
        
        // Set key combobox
        foreach (ComboBoxItem item in KeyComboBox.Items)
        {
            if (item.Tag?.ToString() == SelectedKey.ToString())
            {
                KeyComboBox.SelectedItem = item;
                break;
            }
        }
    }

    private void ModifierCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        UpdateSelectedModifiers();
        UpdatePreview();
        CheckForConflicts();
    }

    private void KeyComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (KeyComboBox.SelectedItem is ComboBoxItem item && item.Tag != null)
        {
            if (Enum.TryParse<Key>(item.Tag.ToString(), out Key key))
            {
                SelectedKey = key;
                UpdatePreview();
                CheckForConflicts();
            }
        }
    }

    private void UpdateSelectedModifiers()
    {
        SelectedModifiers = ModifierKeys.None;
        
        if (CtrlCheckBox.IsChecked == true)
            SelectedModifiers |= ModifierKeys.Control;
        if (AltCheckBox.IsChecked == true)
            SelectedModifiers |= ModifierKeys.Alt;
        if (ShiftCheckBox.IsChecked == true)
            SelectedModifiers |= ModifierKeys.Shift;
        if (WinCheckBox.IsChecked == true)
            SelectedModifiers |= ModifierKeys.Windows;
    }

    private void UpdatePreview()
    {
        var preview = "";
        
        if (SelectedModifiers.HasFlag(ModifierKeys.Control))
            preview += "Ctrl + ";
        if (SelectedModifiers.HasFlag(ModifierKeys.Alt))
            preview += "Alt + ";
        if (SelectedModifiers.HasFlag(ModifierKeys.Shift))
            preview += "Shift + ";
        if (SelectedModifiers.HasFlag(ModifierKeys.Windows))
            preview += "Win + ";
        
        preview += SelectedKey.ToString();
        
        PreviewTextBox.Text = preview;
    }

    private void CheckForConflicts()
    {
        try
        {
            // Check if the hotkey is available
            bool isAvailable = _hotkeyManager.IsHotkeyAvailable(SelectedModifiers, SelectedKey);
            
            if (!isAvailable)
            {
                ConflictWarningTextBlock.Visibility = Visibility.Visible;
                ConflictWarningTextBlock.Text = "⚠️ This hotkey combination is already in use by another application.";
            }
            else
            {
                ConflictWarningTextBlock.Visibility = Visibility.Collapsed;
            }
            
            // Enable/disable OK button based on validity
            OkButton.IsEnabled = IsValidHotkey();
        }
        catch (Exception)
        {
            // If we can't check for conflicts, assume it's okay but show a warning
            ConflictWarningTextBlock.Visibility = Visibility.Visible;
            ConflictWarningTextBlock.Text = "⚠️ Unable to check for hotkey conflicts.";
            OkButton.IsEnabled = IsValidHotkey();
        }
    }

    private bool IsValidHotkey()
    {
        // Must have at least one modifier key
        if (SelectedModifiers == ModifierKeys.None)
            return false;
        
        // Must have a key selected
        if (SelectedKey == Key.None)
            return false;
        
        return true;
    }

    private void TestButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!IsValidHotkey())
            {
                MessageBox.Show("Please select at least one modifier key and a function key.", 
                    "Invalid Hotkey", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Try to register the hotkey temporarily to test it
            const int testHotkeyId = 9999;
            bool success = _hotkeyManager.RegisterHotkey(testHotkeyId, SelectedModifiers, SelectedKey);
            
            if (success)
            {
                // Immediately unregister it
                _hotkeyManager.UnregisterHotkey(testHotkeyId);
                MessageBox.Show($"Hotkey '{PreviewTextBox.Text}' is available and working!", 
                    "Test Successful", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show($"Hotkey '{PreviewTextBox.Text}' is not available or conflicts with another application.", 
                    "Test Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error testing hotkey: {ex.Message}", 
                "Test Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        if (!IsValidHotkey())
        {
            MessageBox.Show("Please select at least one modifier key and a function key.", 
                "Invalid Hotkey", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
        Close();
    }
}