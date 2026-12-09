using Microsoft.Extensions.Logging;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of screen capture service with Windows.Graphics.Capture API and GDI+ fallback
/// </summary>
public class ScreenCaptureService : IScreenCaptureService
{
    private readonly ILogger<ScreenCaptureService> _logger;
    private readonly object _lockObject = new();
    private bool _isCapturing;
    private bool _disposed;
    private CancellationTokenSource? _captureTokenSource;
    private Task? _captureTask;
    private ScreenCaptureOptions? _currentOptions;
    private long _frameNumber;
    private DateTime _captureStartTime;
    private bool _useModernCapture;
    
    // Frame buffer for collecting captured frames
    private readonly List<byte[]> _capturedFrames = new();
    private readonly object _frameBufferLock = new();

    // Win32 API imports for screen capture
    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hDC, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hGDIObj);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hDestDC, int x, int y, int nWidth, int nHeight,
        IntPtr hSrcDC, int xSrc, int ySrc, int dwRop);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr GetCursor();

    [DllImport("user32.dll")]
    private static extern bool DrawIcon(IntPtr hDC, int X, int Y, IntPtr hIcon);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    private const int SRCCOPY = 0x00CC0020;

    public bool IsCapturing => _isCapturing;

    public event EventHandler<FrameCapturedEventArgs>? FrameCaptured;
    public event EventHandler<CaptureStatusEventArgs>? StatusChanged;

    public ScreenCaptureService(ILogger<ScreenCaptureService> logger)
    {
        _logger = logger;
        
        // Check if modern capture API is available (Windows 10 1903+)
        _useModernCapture = IsModernCaptureAvailable();
        
        _logger.LogInformation("Screen capture service initialized. Modern capture available: {ModernCapture}", 
            _useModernCapture);
    }

    public async Task<bool> StartCaptureAsync(ScreenCaptureOptions options, CancellationToken cancellationToken = default)
    {
        lock (_lockObject)
        {
            if (_isCapturing)
            {
                _logger.LogWarning("Screen capture is already active");
                return false;
            }

            _isCapturing = true;
            _currentOptions = options;
            _frameNumber = 0;
            _captureStartTime = DateTime.Now;
        }

        try
        {
            _logger.LogInformation("Starting screen capture with options: FrameRate={FrameRate}, Quality={Quality}, Cursor={Cursor}", 
                options.FrameRate, options.Quality, options.CaptureCursor);

            OnStatusChanged(CaptureStatus.Initializing);

            // Create cancellation token source
            _captureTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            // Validate capture options
            if (!ValidateCaptureOptions(options))
            {
                throw new InvalidOperationException("Invalid capture options");
            }

            // Start the capture loop
            _captureTask = Task.Run(async () => await CaptureLoopAsync(_captureTokenSource.Token), _captureTokenSource.Token);

            OnStatusChanged(CaptureStatus.Capturing);
            _logger.LogInformation("Screen capture started successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start screen capture");
            await CleanupCaptureAsync();
            OnStatusChanged(CaptureStatus.Failed, ex.Message);
            return false;
        }
    }

    public async Task StopCaptureAsync()
    {
        lock (_lockObject)
        {
            if (!_isCapturing)
            {
                _logger.LogWarning("Screen capture is not active");
                return;
            }
        }

        try
        {
            _logger.LogInformation("Stopping screen capture");
            OnStatusChanged(CaptureStatus.Stopping);

            await CleanupCaptureAsync();

            _logger.LogInformation("Screen capture stopped successfully. Total frames captured: {FrameCount}", _frameNumber);
            OnStatusChanged(CaptureStatus.Idle);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping screen capture");
            OnStatusChanged(CaptureStatus.Failed, ex.Message);
        }
    }

    public async Task<Bitmap?> CaptureScreenshotAsync(Rectangle? bounds = null)
    {
        try
        {
            _logger.LogDebug("Capturing screenshot with bounds: {Bounds}", bounds);

            var captureBounds = bounds ?? GetPrimaryDisplayBounds();
            
            if (_useModernCapture)
            {
                return await CaptureScreenshotModernAsync(captureBounds);
            }
            else
            {
                return CaptureScreenshotGdi(captureBounds);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to capture screenshot");
            return null;
        }
    }

    public List<DisplayInfo> GetAvailableDisplays()
    {
        try
        {
            var displays = new List<DisplayInfo>();
            var screens = Screen.AllScreens;

            for (int i = 0; i < screens.Length; i++)
            {
                var screen = screens[i];
                var display = new DisplayInfo
                {
                    Index = i,
                    Name = screen.DeviceName,
                    Bounds = screen.Bounds,
                    IsPrimary = screen.Primary,
                    Resolution = screen.Bounds.Size,
                    ScalingFactor = GetDisplayScalingFactor(screen)
                };
                displays.Add(display);
            }

            _logger.LogDebug("Found {DisplayCount} displays", displays.Count);
            return displays;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get available displays");
            return new List<DisplayInfo>();
        }
    }

    private async Task CaptureLoopAsync(CancellationToken cancellationToken)
    {
        var frameInterval = TimeSpan.FromMilliseconds(1000.0 / _currentOptions!.FrameRate);
        var nextFrameTime = DateTime.Now;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var currentTime = DateTime.Now;
                
                // Wait for next frame time
                if (currentTime < nextFrameTime)
                {
                    var delay = nextFrameTime - currentTime;
                    if (delay > TimeSpan.Zero)
                    {
                        await Task.Delay(delay, cancellationToken);
                    }
                }

                // Capture frame
                var frame = await CaptureFrameAsync();
                if (frame != null)
                {
                    _frameNumber++;
                    OnFrameCaptured(frame, DateTime.Now, _frameNumber);
                }

                // Calculate next frame time
                nextFrameTime = nextFrameTime.Add(frameInterval);
                
                // Prevent drift by resetting if we're too far behind
                if (nextFrameTime < DateTime.Now.AddMilliseconds(-100))
                {
                    nextFrameTime = DateTime.Now;
                }
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Screen capture loop cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in screen capture loop");
            OnStatusChanged(CaptureStatus.Failed, ex.Message);
        }
    }

    private async Task<Bitmap?> CaptureFrameAsync()
    {
        try
        {
            var bounds = _currentOptions?.CaptureBounds ?? GetPrimaryDisplayBounds();
            
            if (_useModernCapture)
            {
                return await CaptureScreenshotModernAsync(bounds);
            }
            else
            {
                return CaptureScreenshotGdi(bounds);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to capture frame");
            return null;
        }
    }

    private async Task<Bitmap?> CaptureScreenshotModernAsync(Rectangle bounds)
    {
        try
        {
            // TODO: Implement Windows.Graphics.Capture API
            // For now, fall back to GDI+ capture
            _logger.LogDebug("Modern capture not yet implemented, falling back to GDI+");
            return CaptureScreenshotGdi(bounds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Modern capture failed, falling back to GDI+");
            return CaptureScreenshotGdi(bounds);
        }
    }

    private Bitmap? CaptureScreenshotGdi(Rectangle bounds)
    {
        IntPtr screenDC = IntPtr.Zero;
        IntPtr memoryDC = IntPtr.Zero;
        IntPtr bitmap = IntPtr.Zero;
        IntPtr oldBitmap = IntPtr.Zero;

        try
        {
            // Get screen DC
            screenDC = GetDC(IntPtr.Zero);
            if (screenDC == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to get screen DC");
            }

            // Create memory DC
            memoryDC = CreateCompatibleDC(screenDC);
            if (memoryDC == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to create memory DC");
            }

            // Create bitmap
            bitmap = CreateCompatibleBitmap(screenDC, bounds.Width, bounds.Height);
            if (bitmap == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to create bitmap");
            }

            // Select bitmap into memory DC
            oldBitmap = SelectObject(memoryDC, bitmap);

            // Copy screen to memory DC
            if (!BitBlt(memoryDC, 0, 0, bounds.Width, bounds.Height, 
                      screenDC, bounds.X, bounds.Y, SRCCOPY))
            {
                throw new InvalidOperationException("Failed to copy screen content");
            }

            // Draw cursor if enabled
            if (_currentOptions?.CaptureCursor == true)
            {
                DrawCursorOnBitmap(memoryDC, bounds);
            }

            // Create managed bitmap from native bitmap
            var managedBitmap = Image.FromHbitmap(bitmap);
            return new Bitmap(managedBitmap);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GDI+ screen capture failed");
            return null;
        }
        finally
        {
            // Cleanup native resources
            if (oldBitmap != IntPtr.Zero)
                SelectObject(memoryDC, oldBitmap);
            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
            if (memoryDC != IntPtr.Zero)
                DeleteDC(memoryDC);
            if (screenDC != IntPtr.Zero)
                ReleaseDC(IntPtr.Zero, screenDC);
        }
    }

    private void DrawCursorOnBitmap(IntPtr hdc, Rectangle bounds)
    {
        try
        {
            if (GetCursorPos(out POINT cursorPos))
            {
                var cursor = GetCursor();
                if (cursor != IntPtr.Zero)
                {
                    // Adjust cursor position relative to capture bounds
                    var relativeX = cursorPos.X - bounds.X;
                    var relativeY = cursorPos.Y - bounds.Y;

                    // Only draw if cursor is within bounds
                    if (relativeX >= 0 && relativeY >= 0 && 
                        relativeX < bounds.Width && relativeY < bounds.Height)
                    {
                        DrawIcon(hdc, relativeX, relativeY, cursor);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to draw cursor on bitmap");
        }
    }

    private bool ValidateCaptureOptions(ScreenCaptureOptions options)
    {
        if (options.FrameRate <= 0 || options.FrameRate > 120)
        {
            _logger.LogError("Invalid frame rate: {FrameRate}. Must be between 1 and 120.", options.FrameRate);
            return false;
        }

        if (options.DisplayIndex < 0)
        {
            _logger.LogError("Invalid display index: {DisplayIndex}. Must be >= 0.", options.DisplayIndex);
            return false;
        }

        var displays = GetAvailableDisplays();
        if (options.DisplayIndex >= displays.Count)
        {
            _logger.LogError("Display index {DisplayIndex} not found. Available displays: {DisplayCount}", 
                options.DisplayIndex, displays.Count);
            return false;
        }

        return true;
    }

    private Rectangle GetPrimaryDisplayBounds()
    {
        return Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
    }

    private float GetDisplayScalingFactor(Screen screen)
    {
        try
        {
            // Simple scaling factor calculation
            // In a full implementation, you'd use GetDpiForMonitor API
            return 1.0f;
        }
        catch
        {
            return 1.0f;
        }
    }

    private bool IsModernCaptureAvailable()
    {
        try
        {
            // Check Windows version for Windows.Graphics.Capture availability
            var version = Environment.OSVersion.Version;
            
            // Windows 10 1903 (build 18362) or later
            if (version.Major >= 10 && version.Build >= 18362)
            {
                return true;
            }
            
            return false;
        }
        catch
        {
            return false;
        }
    }

    private async Task CleanupCaptureAsync()
    {
        try
        {
            // Cancel capture task
            _captureTokenSource?.Cancel();

            // Wait for capture task to complete
            if (_captureTask != null)
            {
                try
                {
                    await _captureTask;
                }
                catch (OperationCanceledException)
                {
                    // Expected when cancelling
                }
            }

            // Cleanup resources
            _captureTokenSource?.Dispose();
            _captureTokenSource = null;
            _captureTask = null;

            lock (_lockObject)
            {
                _isCapturing = false;
                _currentOptions = null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during capture cleanup");
        }
    }

    private void OnFrameCaptured(Bitmap frame, DateTime timestamp, long frameNumber)
    {
        try
        {
            FrameCaptured?.Invoke(this, new FrameCapturedEventArgs(frame, timestamp, frameNumber));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising FrameCaptured event");
        }
    }

    private void OnStatusChanged(CaptureStatus status, string? message = null)
    {
        try
        {
            StatusChanged?.Invoke(this, new CaptureStatusEventArgs(status, message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising StatusChanged event");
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
                    if (_isCapturing)
                    {
                        _ = Task.Run(async () => await StopCaptureAsync());
                    }

                    _captureTokenSource?.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during ScreenCaptureService disposal");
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