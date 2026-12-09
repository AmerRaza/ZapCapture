using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of recording trigger management service
/// </summary>
public class TriggerManager : ITriggerManager, IDisposable
{
    private readonly ILogger<TriggerManager> _logger;
    private readonly IHotkeyManager _hotkeyManager;
    private readonly object _lockObject = new();
    private bool _disposed;
    private bool _isEnabled;

    // Mouse click detection (Zap Mode and Long Mode)
    private bool _isLongClickEnabled = true;
    private int _longClickDurationMs = 3000; // 3 seconds default
    private DateTime _mouseDownTime;
    private bool _isMouseDown;
    private bool _zapModeRecordingActive; // Track if recording was started by Zap Mode
    private bool _longModeRecordingActive; // Track if recording was started by Long Mode
    private RecordingMode _currentRecordingMode = RecordingMode.Zap; // Default to Zap Mode
    private System.Threading.Timer? _longClickTimer;
    
    // Ctrl key state tracking
    private bool _isCtrlPressed = false;

    // Escape key detection
    private bool _isEscKeyEnabled = true;
    private IntPtr _keyboardHookId = IntPtr.Zero;
    private LowLevelKeyboardProc? _keyboardProc;

    // Mouse hook
    private IntPtr _mouseHookId = IntPtr.Zero;
    private LowLevelMouseProc? _mouseProc;

    // Win32 constants
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int VK_ESCAPE = 0x1B;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_CONTROL = 0x11;

    // Win32 delegates
    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    // Win32 API imports
    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    public bool IsEnabled => _isEnabled;
    public int LongClickDurationMs 
    { 
        get => _longClickDurationMs; 
        set => _longClickDurationMs = Math.Max(1000, Math.Min(10000, value)); // Clamp between 1-10 seconds
    }
    public bool IsLongClickEnabled { get; set; } = true;
    public bool IsEscKeyEnabled { get; set; } = true;
    
    /// <summary>
    /// Gets or sets the current recording mode (Zap or Long)
    /// </summary>
    public RecordingMode CurrentRecordingMode 
    { 
        get => _currentRecordingMode; 
        set => _currentRecordingMode = value; 
    }

    public event EventHandler<RecordingTriggerEventArgs>? TriggerActivated;
    public event EventHandler<RecordingTriggerEventArgs>? TerminationTriggerActivated;

    public TriggerManager(ILogger<TriggerManager> logger, IHotkeyManager hotkeyManager)
    {
        _logger = logger;
        _hotkeyManager = hotkeyManager;
        
        // Set up hook procedures
        _keyboardProc = KeyboardHookProc;
        _mouseProc = MouseHookProc;
    }

    public void Enable()
    {
        lock (_lockObject)
        {
            if (_isEnabled || _disposed)
                return;

            try
            {
                _logger.LogInformation("Enabling trigger detection");

                // Install keyboard hook for Esc key detection
                if (_isEscKeyEnabled)
                {
                    InstallKeyboardHook();
                }

                // Install mouse hook for long click detection
                if (_isLongClickEnabled)
                {
                    InstallMouseHook();
                }

                _isEnabled = true;
                _logger.LogInformation("Trigger detection enabled successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to enable trigger detection");
                throw;
            }
        }
    }

    public void Disable()
    {
        lock (_lockObject)
        {
            if (!_isEnabled)
                return;

            try
            {
                _logger.LogInformation("Disabling trigger detection");

                // Uninstall hooks
                UninstallKeyboardHook();
                UninstallMouseHook();

                // Cancel any pending long click timer
                _longClickTimer?.Dispose();
                _longClickTimer = null;
                _isMouseDown = false;

                _isEnabled = false;
                _logger.LogInformation("Trigger detection disabled successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error disabling trigger detection");
            }
        }
    }

    public List<TriggerConflict> CheckForConflicts()
    {
        var conflicts = new List<TriggerConflict>();

        try
        {
            // Check for conflicts between different trigger types
            if (_isLongClickEnabled && _isEscKeyEnabled)
            {
                // These don't typically conflict, but we can warn about potential user confusion
                conflicts.Add(new TriggerConflict
                {
                    ConflictingTrigger1 = TriggerType.LongMouseClick,
                    ConflictingTrigger2 = TriggerType.EscapeKey,
                    Description = "Long mouse click starts recording while Esc key stops it. Users might find this confusing.",
                    Severity = TriggerConflictSeverity.Low,
                    SuggestedResolution = "Consider using consistent trigger mechanisms (e.g., same key for start/stop)"
                });
            }

            // Check for hotkey conflicts
            var registeredHotkeys = _hotkeyManager.GetRegisteredHotkeys();
            foreach (var hotkey in registeredHotkeys)
            {
                if (hotkey.Key == Key.Escape)
                {
                    conflicts.Add(new TriggerConflict
                    {
                        ConflictingTrigger1 = TriggerType.EscapeKey,
                        ConflictingTrigger2 = TriggerType.Hotkey,
                        Description = $"Escape key is registered as both a termination trigger and hotkey ({hotkey.DisplayName})",
                        Severity = TriggerConflictSeverity.High,
                        SuggestedResolution = "Disable Esc key termination or change the hotkey combination"
                    });
                }
            }

            _logger.LogDebug("Found {ConflictCount} trigger conflicts", conflicts.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking for trigger conflicts");
        }

        return conflicts;
    }

    public bool ResolveConflicts(List<TriggerConflict> conflicts)
    {
        try
        {
            bool resolved = true;

            foreach (var conflict in conflicts)
            {
                _logger.LogInformation("Attempting to resolve conflict: {Description}", conflict.Description);

                switch (conflict.Severity)
                {
                    case TriggerConflictSeverity.High:
                        // For high severity conflicts, disable one of the conflicting triggers
                        if (conflict.ConflictingTrigger1 == TriggerType.EscapeKey || 
                            conflict.ConflictingTrigger2 == TriggerType.EscapeKey)
                        {
                            _logger.LogInformation("Disabling Esc key termination due to high severity conflict");
                            IsEscKeyEnabled = false;
                        }
                        break;

                    case TriggerConflictSeverity.Medium:
                        // For medium severity, log a warning but don't auto-resolve
                        _logger.LogWarning("Medium severity trigger conflict detected but not auto-resolved: {Description}", 
                            conflict.Description);
                        resolved = false;
                        break;

                    case TriggerConflictSeverity.Low:
                        // For low severity, just log the conflict
                        _logger.LogInformation("Low severity trigger conflict noted: {Description}", 
                            conflict.Description);
                        break;
                }
            }

            return resolved;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resolving trigger conflicts");
            return false;
        }
    }

    private void InstallKeyboardHook()
    {
        try
        {
            using var curProcess = System.Diagnostics.Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            
            if (curModule?.ModuleName != null)
            {
                _keyboardHookId = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc!,
                    GetModuleHandle(curModule.ModuleName), 0);

                if (_keyboardHookId == IntPtr.Zero)
                {
                    var error = Marshal.GetLastWin32Error();
                    throw new InvalidOperationException($"Failed to install keyboard hook. Win32 Error: {error}");
                }

                _logger.LogDebug("Keyboard hook installed successfully");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to install keyboard hook");
            throw;
        }
    }

    private void InstallMouseHook()
    {
        try
        {
            using var curProcess = System.Diagnostics.Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            
            if (curModule?.ModuleName != null)
            {
                _mouseHookId = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc!,
                    GetModuleHandle(curModule.ModuleName), 0);

                if (_mouseHookId == IntPtr.Zero)
                {
                    var error = Marshal.GetLastWin32Error();
                    throw new InvalidOperationException($"Failed to install mouse hook. Win32 Error: {error}");
                }

                _logger.LogDebug("Mouse hook installed successfully");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to install mouse hook");
            throw;
        }
    }

    private void UninstallKeyboardHook()
    {
        if (_keyboardHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHookId);
            _keyboardHookId = IntPtr.Zero;
            _logger.LogDebug("Keyboard hook uninstalled");
        }
    }

    private void UninstallMouseHook()
    {
        if (_mouseHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
            _logger.LogDebug("Mouse hook uninstalled");
        }
    }

    private IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                var vkCode = Marshal.ReadInt32(lParam);
                
                // Track Ctrl key state
                if (vkCode == VK_LCONTROL || vkCode == VK_RCONTROL || vkCode == VK_CONTROL)
                {
                    if (wParam == (IntPtr)WM_KEYDOWN)
                    {
                        _isCtrlPressed = true;
                        _logger.LogDebug("Ctrl key pressed");
                    }
                    else if (wParam == (IntPtr)WM_KEYUP)
                    {
                        _isCtrlPressed = false;
                        _logger.LogDebug("Ctrl key released");
                        
                        // If mouse is down but Ctrl is released, cancel the long click timer
                        if (_isMouseDown)
                        {
                            _logger.LogDebug("Ctrl released while mouse down - cancelling area selection");
                            CancelAreaSelection();
                        }
                    }
                }
                
                // Handle Escape key for recording termination
                if (wParam == (IntPtr)WM_KEYDOWN && _isEscKeyEnabled && vkCode == VK_ESCAPE)
                {
                    _logger.LogDebug("Escape key pressed - triggering recording termination");
                    
                    // Raise termination trigger event
                    System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                    {
                        try
                        {
                            TerminationTriggerActivated?.Invoke(this, 
                                new RecordingTriggerEventArgs(TriggerType.EscapeKey, Models.TriggerAction.StopRecording));
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error raising termination trigger event");
                        }
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in keyboard hook procedure");
        }

        return CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && _isLongClickEnabled)
            {
                switch ((int)wParam)
                {
                    case WM_LBUTTONDOWN:
                        HandleMouseDown();
                        break;

                    case WM_LBUTTONUP:
                        HandleMouseUp();
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in mouse hook procedure");
        }

        return CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private void HandleMouseDown()
    {
        lock (_lockObject)
        {
            if (_isMouseDown)
                return;

            _isMouseDown = true;
            _mouseDownTime = DateTime.Now;

            // Only start area selection timer if Ctrl is pressed
            if (_isCtrlPressed)
            {
                _logger.LogDebug("Ctrl + Mouse down detected - starting area selection timer");

                // Start timer for area selection (Ctrl + Left Click for 3 seconds)
                _longClickTimer?.Dispose();
                _longClickTimer = new System.Threading.Timer(OnLongClickTimerElapsed, null, 
                    _longClickDurationMs, Timeout.Infinite);
            }
            else
            {
                _logger.LogDebug("Mouse down detected without Ctrl - no area selection trigger");
            }
        }
    }

    private void HandleMouseUp()
    {
        lock (_lockObject)
        {
            if (!_isMouseDown)
                return;

            _isMouseDown = false;
            var clickDuration = DateTime.Now - _mouseDownTime;

            _logger.LogDebug("Mouse up detected - click duration: {Duration}ms", clickDuration.TotalMilliseconds);

            // Cancel the long click timer
            _longClickTimer?.Dispose();
            _longClickTimer = null;

            // FIXED: Don't immediately stop recording on mouse release in Zap Mode
            // The recording should continue until the user explicitly stops it
            // Zap Mode now means: quick start with area selection, manual stop
            if (_zapModeRecordingActive)
            {
                _logger.LogDebug("Zap Mode: Mouse released but recording continues (manual stop required)");
                // Recording continues - user must stop manually via Esc, hotkey, or widget
            }
        }
    }

    private void OnLongClickTimerElapsed(object? state)
    {
        try
        {
            lock (_lockObject)
            {
                if (!_isMouseDown)
                    return;

                var clickDuration = DateTime.Now - _mouseDownTime;
                _logger.LogInformation("Long mouse click detected - duration: {Duration}ms, Mode: {Mode}", 
                    clickDuration.TotalMilliseconds, _currentRecordingMode);

                // Set the appropriate recording mode flag
                if (_currentRecordingMode == RecordingMode.Zap)
                {
                    _zapModeRecordingActive = true;
                    _logger.LogInformation("Zap Mode activated - recording will continue until manually stopped");
                }
                else if (_currentRecordingMode == RecordingMode.Long)
                {
                    _longModeRecordingActive = true;
                    _logger.LogInformation("Long Mode activated - recording will stop on Esc key or hotkey");
                }

                // Show area selection overlay on UI thread
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        ShowAreaSelectionOverlay(clickDuration);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error showing area selection overlay");
                    }
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in long click timer elapsed handler");
        }
    }

    private void CancelAreaSelection()
    {
        try
        {
            _logger.LogDebug("Cancelling area selection");
            
            // Cancel the long click timer
            _longClickTimer?.Dispose();
            _longClickTimer = null;
            
            // Reset mouse state
            _isMouseDown = false;
            
            // Reset recording mode flags
            _zapModeRecordingActive = false;
            _longModeRecordingActive = false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling area selection");
        }
    }

    private void ShowAreaSelectionOverlay(TimeSpan clickDuration)
    {
        try
        {
            _logger.LogInformation("Showing area selection overlay for Ctrl + Left Click trigger");
            
            var overlay = new Views.AreaSelectionOverlay();
            var result = overlay.ShowDialog();
            
            if (result == true && overlay.AreaSelected)
            {
                _logger.LogInformation("Area selected: {Area}", overlay.SelectedArea);
                
                // Raise trigger event with selected area
                TriggerActivated?.Invoke(this, 
                    new RecordingTriggerEventArgs(TriggerType.LongMouseClick, Models.TriggerAction.StartRecording, 
                        new { 
                            Duration = clickDuration, 
                            Mode = _currentRecordingMode,
                            SelectedArea = overlay.SelectedArea,
                            TriggerMethod = "Ctrl+LeftClick"
                        }));
            }
            else
            {
                _logger.LogInformation("Area selection cancelled by user");
                
                // Reset recording mode flags since user cancelled
                _zapModeRecordingActive = false;
                _longModeRecordingActive = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in area selection overlay");
            
            // Reset recording mode flags on error
            _zapModeRecordingActive = false;
            _longModeRecordingActive = false;
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                try
                {
                    Disable();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during TriggerManager disposal");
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