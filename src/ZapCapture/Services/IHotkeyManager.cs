using System.Windows.Input;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for managing global hotkeys
/// </summary>
public interface IHotkeyManager : IDisposable
{
    /// <summary>
    /// Registers a global hotkey with a specific ID
    /// </summary>
    /// <param name="id">Unique identifier for the hotkey</param>
    /// <param name="modifiers">Modifier keys (Ctrl, Alt, etc.)</param>
    /// <param name="key">The key to register</param>
    /// <returns>True if registration was successful, false otherwise</returns>
    bool RegisterHotkey(int id, ModifierKeys modifiers, Key key);

    /// <summary>
    /// Registers a global hotkey with auto-generated ID
    /// </summary>
    /// <param name="modifiers">Modifier keys (Ctrl, Alt, etc.)</param>
    /// <param name="key">The key to register</param>
    /// <returns>The hotkey ID if registration was successful, -1 otherwise</returns>
    int RegisterHotkey(ModifierKeys modifiers, Key key);

    /// <summary>
    /// Unregisters a previously registered hotkey
    /// </summary>
    /// <param name="id">Unique identifier of the hotkey to unregister</param>
    void UnregisterHotkey(int id);

    /// <summary>
    /// Unregisters all hotkeys
    /// </summary>
    void UnregisterAllHotkeys();

    /// <summary>
    /// Checks if a hotkey with the specified ID is registered
    /// </summary>
    /// <param name="id">Hotkey ID to check</param>
    /// <returns>True if the hotkey is registered, false otherwise</returns>
    bool IsHotkeyRegistered(int id);

    /// <summary>
    /// Checks if a hotkey combination is available for registration
    /// </summary>
    /// <param name="modifiers">Modifier keys to check</param>
    /// <param name="key">Key to check</param>
    /// <returns>True if the combination is available, false otherwise</returns>
    bool IsHotkeyAvailable(ModifierKeys modifiers, Key key);

    /// <summary>
    /// Gets a list of all registered hotkeys
    /// </summary>
    /// <returns>List of registered hotkey information</returns>
    List<HotkeyRegistration> GetRegisteredHotkeys();

    /// <summary>
    /// Event raised when a registered hotkey is pressed
    /// </summary>
    event EventHandler<HotkeyPressedEventArgs>? HotkeyPressed;
}