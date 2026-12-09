using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of global hotkey management service
/// </summary>
public class HotkeyManager : IHotkeyManager, IDisposable
{
    private readonly ILogger<HotkeyManager> _logger;
    private readonly Dictionary<int, HotkeyRegistration> _registeredHotkeys = new();
    private IntPtr _windowHandle = IntPtr.Zero;
    private HwndSource? _hwndSource;
    private bool _disposed;
    private int _nextHotkeyId = 1;

    // Win32 constants
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;
    private const uint MOD_NOREPEAT = 0x4000;

    public event EventHandler<HotkeyPressedEventArgs>? HotkeyPressed;

    // Win32 API imports for hotkey registration
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("kernel32.dll")]
    private static extern uint GetLastError();

    public HotkeyManager(ILogger<HotkeyManager> logger)
    {
        _logger = logger;
        InitializeWindowHandle();
    }

    private void InitializeWindowHandle()
    {
        try
        {
            // Get the main application window handle
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                var mainWindow = System.Windows.Application.Current.MainWindow;
                if (mainWindow != null)
                {
                    var windowInteropHelper = new WindowInteropHelper(mainWindow);
                    _windowHandle = windowInteropHelper.Handle;

                    if (_windowHandle == IntPtr.Zero)
                    {
                        // If handle is not available yet, ensure the window is shown
                        windowInteropHelper.EnsureHandle();
                        _windowHandle = windowInteropHelper.Handle;
                    }

                    // Set up message hook
                    _hwndSource = HwndSource.FromHwnd(_windowHandle);
                    _hwndSource?.AddHook(WndProc);

                    _logger.LogInformation("Window handle initialized: {Handle}", _windowHandle);
                }
                else
                {
                    _logger.LogWarning("Main window not available for hotkey registration");
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize window handle");
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            try
            {
                var hotkeyId = wParam.ToInt32();
                if (_registeredHotkeys.TryGetValue(hotkeyId, out var registration))
                {
                    _logger.LogDebug("Hotkey pressed: {Id} ({Modifiers}+{Key})", 
                        hotkeyId, registration.Modifiers, registration.Key);
                    
                    HotkeyPressed?.Invoke(this, new HotkeyPressedEventArgs(hotkeyId));
                    handled = true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing hotkey message");
            }
        }

        return IntPtr.Zero;
    }

    public bool RegisterHotkey(int id, ModifierKeys modifiers, Key key)
    {
        try
        {
            if (_windowHandle == IntPtr.Zero)
            {
                _logger.LogError("Window handle not available for hotkey registration");
                return false;
            }

            // Check if hotkey is already registered
            if (_registeredHotkeys.ContainsKey(id))
            {
                _logger.LogWarning("Hotkey {Id} is already registered", id);
                return false;
            }

            // Convert WPF modifiers to Win32 modifiers
            uint win32Modifiers = MOD_NOREPEAT; // Prevent key repeat
            if (modifiers.HasFlag(ModifierKeys.Alt))
                win32Modifiers |= MOD_ALT;
            if (modifiers.HasFlag(ModifierKeys.Control))
                win32Modifiers |= MOD_CONTROL;
            if (modifiers.HasFlag(ModifierKeys.Shift))
                win32Modifiers |= MOD_SHIFT;
            if (modifiers.HasFlag(ModifierKeys.Windows))
                win32Modifiers |= MOD_WIN;

            // Convert WPF key to virtual key code
            var virtualKey = KeyInterop.VirtualKeyFromKey(key);

            if (RegisterHotKey(_windowHandle, id, win32Modifiers, (uint)virtualKey))
            {
                var registration = new HotkeyRegistration
                {
                    Id = id,
                    Modifiers = modifiers,
                    Key = key,
                    VirtualKey = virtualKey,
                    Win32Modifiers = win32Modifiers,
                    RegisteredAt = DateTime.Now
                };

                _registeredHotkeys[id] = registration;
                _logger.LogInformation("Successfully registered hotkey {Id}: {Modifiers}+{Key}", 
                    id, modifiers, key);
                return true;
            }
            else
            {
                var error = GetLastError();
                _logger.LogError("Failed to register hotkey {Id}: {Modifiers}+{Key}. Win32 Error: {Error}", 
                    id, modifiers, key, error);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while registering hotkey {Id}: {Modifiers}+{Key}", 
                id, modifiers, key);
            return false;
        }
    }

    public void UnregisterHotkey(int id)
    {
        try
        {
            if (_registeredHotkeys.TryGetValue(id, out var registration))
            {
                if (UnregisterHotKey(_windowHandle, id))
                {
                    _registeredHotkeys.Remove(id);
                    _logger.LogInformation("Successfully unregistered hotkey {Id}: {Modifiers}+{Key}", 
                        id, registration.Modifiers, registration.Key);
                }
                else
                {
                    var error = GetLastError();
                    _logger.LogError("Failed to unregister hotkey {Id}. Win32 Error: {Error}", id, error);
                }
            }
            else
            {
                _logger.LogWarning("Hotkey {Id} is not registered", id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while unregistering hotkey {Id}", id);
        }
    }

    public void UnregisterAllHotkeys()
    {
        var hotkeyIds = _registeredHotkeys.Keys.ToList();
        foreach (var id in hotkeyIds)
        {
            UnregisterHotkey(id);
        }
        _logger.LogInformation("Unregistered all hotkeys ({Count} total)", hotkeyIds.Count);
    }

    public bool IsHotkeyRegistered(int id)
    {
        return _registeredHotkeys.ContainsKey(id);
    }

    public bool IsHotkeyAvailable(ModifierKeys modifiers, Key key)
    {
        try
        {
            var tempId = GetNextHotkeyId();
            var registered = RegisterHotkey(tempId, modifiers, key);
            
            if (registered)
            {
                UnregisterHotkey(tempId);
                return true;
            }
            
            return false;
        }
        catch
        {
            return false;
        }
    }

    public int RegisterHotkey(ModifierKeys modifiers, Key key)
    {
        var id = GetNextHotkeyId();
        return RegisterHotkey(id, modifiers, key) ? id : -1;
    }

    public List<HotkeyRegistration> GetRegisteredHotkeys()
    {
        return _registeredHotkeys.Values.ToList();
    }

    private int GetNextHotkeyId()
    {
        return _nextHotkeyId++;
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                try
                {
                    UnregisterAllHotkeys();
                    _hwndSource?.RemoveHook(WndProc);
                    _hwndSource?.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during hotkey manager disposal");
                }
            }
            _disposed = true;
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Represents a registered hotkey with metadata
/// </summary>
public class HotkeyRegistration
{
    public int Id { get; set; }
    public ModifierKeys Modifiers { get; set; }
    public Key Key { get; set; }
    public int VirtualKey { get; set; }
    public uint Win32Modifiers { get; set; }
    public DateTime RegisteredAt { get; set; }

    public string DisplayName => $"{Modifiers}+{Key}";
}