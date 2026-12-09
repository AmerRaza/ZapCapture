using Microsoft.Extensions.Logging;
using NAudio.Wave;
using SharpAvi;
using SharpAvi.Codecs;
using SharpAvi.Output;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Professional screen recording service using SharpAvi for reliable recording
/// </summary>
public class ProfessionalRecordingService : IDisposable
{
    private readonly ILogger<ProfessionalRecordingService> _logger;
    private readonly object _lockObject = new();
    private bool _isRecording;
    private bool _disposed;

    // Recording components
    private AviWriter? _aviWriter;
    private IAviVideoStream? _videoStream;
    private IAviAudioStream? _audioStream;
    private Thread? _recordingThread;
    private CancellationTokenSource? _cancellationTokenSource;
    
    // Audio capture
    private WasapiLoopbackCapture? _audioCapture;
    
    // Recording settings
    private Rectangle _captureArea;
    private int _frameRate = 10; // Reduce frame rate to prevent massive files
    private DateTime _recordingStartTime;
    private int _frameCount;
    
    // Events
    public event EventHandler<ProfessionalRecordingProgressEventArgs>? ProgressChanged;
    public event EventHandler<ProfessionalRecordingCompletedEventArgs>? RecordingCompleted;

    public bool IsRecording => _isRecording;
    public TimeSpan RecordingDuration => _isRecording ? DateTime.Now - _recordingStartTime : TimeSpan.Zero;

    public ProfessionalRecordingService(ILogger<ProfessionalRecordingService> logger)
    {
        _logger = logger;
    }

    public async Task<bool> StartRecordingAsync(string outputPath, Rectangle captureArea, bool includeAudio = true)
    {
        lock (_lockObject)
        {
            if (_isRecording)
            {
                _logger.LogWarning("Recording is already in progress");
                return false;
            }
            _isRecording = true;
        }

        try
        {
            _logger.LogInformation("Starting professional recording to: {OutputPath}", outputPath);
            _logger.LogInformation("Capture area: {Area}", captureArea);

            _captureArea = captureArea;
            _recordingStartTime = DateTime.Now;
            _frameCount = 0;

            // Ensure output directory exists
            var outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            // Initialize AVI writer
            _aviWriter = new AviWriter(outputPath)
            {
                FramesPerSecond = _frameRate,
                EmitIndex1 = true
            };

            // Create video stream with compression
            _videoStream = _aviWriter.AddVideoStream();
            _videoStream.Width = captureArea.Width;
            _videoStream.Height = captureArea.Height;
            
            // Try different codecs in order of preference
            try
            {
                _videoStream.Codec = CodecIds.MotionJpeg;
                _videoStream.BitsPerPixel = BitsPerPixel.Bpp24;
                _logger.LogInformation("Using MJPEG codec for video compression");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MJPEG codec not available, falling back to uncompressed");
                _videoStream.Codec = CodecIds.Uncompressed;
                _videoStream.BitsPerPixel = BitsPerPixel.Bpp24;
            }

            // Initialize audio capture if requested
            if (includeAudio)
            {
                await InitializeAudioCaptureAsync();
            }

            // Start recording thread
            _cancellationTokenSource = new CancellationTokenSource();
            _recordingThread = new Thread(() => RecordingLoop(_cancellationTokenSource.Token))
            {
                Name = "Professional Recording Thread",
                IsBackground = false
            };
            _recordingThread.Start();

            _logger.LogInformation("Professional recording started successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start professional recording");
            await CleanupAsync();
            return false;
        }
    }

    public async Task StopRecordingAsync()
    {
        lock (_lockObject)
        {
            if (!_isRecording)
            {
                _logger.LogWarning("No recording in progress");
                return;
            }
        }

        try
        {
            _logger.LogInformation("Stopping professional recording...");

            // Signal recording thread to stop
            _cancellationTokenSource?.Cancel();

            // Wait for recording thread to finish
            if (_recordingThread != null && _recordingThread.IsAlive)
            {
                _recordingThread.Join(TimeSpan.FromSeconds(5));
            }

            // Stop audio capture
            _audioCapture?.StopRecording();

            // Finalize AVI file
            _aviWriter?.Close();

            var duration = DateTime.Now - _recordingStartTime;
            _logger.LogInformation("Professional recording completed. Duration: {Duration}, Frames: {Frames}", 
                duration, _frameCount);

            // Raise completion event
            OnRecordingCompleted(true, duration, _frameCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping professional recording");
            OnRecordingCompleted(false, TimeSpan.Zero, 0, ex.Message);
        }
        finally
        {
            await CleanupAsync();
        }
    }

    private async Task InitializeAudioCaptureAsync()
    {
        try
        {
            _logger.LogInformation("Initializing professional audio capture...");

            // Initialize WASAPI loopback capture for system audio
            _audioCapture = new WasapiLoopbackCapture();
            
            // Create audio stream in AVI writer
            _audioStream = _aviWriter?.AddAudioStream();
            if (_audioStream != null)
            {
                _audioStream.ChannelCount = _audioCapture.WaveFormat.Channels;
                _audioStream.SamplesPerSecond = _audioCapture.WaveFormat.SampleRate;
                _audioStream.BitsPerSample = _audioCapture.WaveFormat.BitsPerSample;
                // SharpAvi uses default PCM format for audio streams
            }

            // Wire up audio data event to write directly to AVI stream
            _audioCapture.DataAvailable += (sender, e) =>
            {
                if (_audioStream != null && e.BytesRecorded > 0 && _isRecording)
                {
                    try
                    {
                        _audioStream.WriteBlock(e.Buffer, 0, e.BytesRecorded);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error writing audio data to stream");
                    }
                }
            };

            // Start audio capture
            _audioCapture.StartRecording();

            _logger.LogInformation("Professional audio capture initialized successfully - Format: {Channels}ch, {SampleRate}Hz, {BitsPerSample}bit", 
                _audioCapture.WaveFormat.Channels, _audioCapture.WaveFormat.SampleRate, _audioCapture.WaveFormat.BitsPerSample);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize professional audio capture");
        }
    }

    private void RecordingLoop(CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Professional recording loop started");

            var frameInterval = TimeSpan.FromMilliseconds(1000.0 / _frameRate);
            var nextFrameTime = DateTime.Now;

            while (!cancellationToken.IsCancellationRequested)
            {
                var currentTime = DateTime.Now;
                
                if (currentTime >= nextFrameTime)
                {
                    // Capture frame
                    CaptureFrame();
                    
                    // Update progress
                    var elapsed = currentTime - _recordingStartTime;
                    OnProgressChanged(elapsed, _frameCount);
                    
                    // Calculate next frame time
                    nextFrameTime = nextFrameTime.Add(frameInterval);
                    
                    // If we're behind, catch up
                    if (nextFrameTime < currentTime)
                    {
                        nextFrameTime = currentTime.Add(frameInterval);
                    }
                }
                else
                {
                    // Sleep until next frame
                    var sleepTime = nextFrameTime - currentTime;
                    if (sleepTime > TimeSpan.Zero && sleepTime < TimeSpan.FromMilliseconds(100))
                    {
                        Thread.Sleep(sleepTime);
                    }
                }
            }

            _logger.LogInformation("Professional recording loop completed. Total frames: {Frames}", _frameCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in professional recording loop");
        }
    }

    private void CaptureFrame()
    {
        try
        {
            // Use 24-bit format to match video stream
            using var bitmap = new Bitmap(_captureArea.Width, _captureArea.Height, PixelFormat.Format24bppRgb);
            using var graphics = Graphics.FromImage(bitmap);
            
            // Capture screen area
            graphics.CopyFromScreen(_captureArea.Location, Point.Empty, _captureArea.Size);

            // Lock bitmap data
            var bitmapData = bitmap.LockBits(
                new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format24bppRgb);

            try
            {
                // Calculate the actual data size
                var width = bitmap.Width;
                var height = bitmap.Height;
                var stride = bitmapData.Stride;
                var bytesPerPixel = 3; // 24-bit = 3 bytes per pixel
                
                // Copy frame data
                var frameData = new byte[stride * height];
                Marshal.Copy(bitmapData.Scan0, frameData, 0, frameData.Length);
                
                // Log frame info for debugging (only first few frames)
                if (_frameCount < 5)
                {
                    _logger.LogInformation("Frame {Frame}: Size={Width}x{Height}, Stride={Stride}, DataSize={DataSize} bytes", 
                        _frameCount, width, height, stride, frameData.Length);
                }
                
                // Fix BGR to RGB color order (Windows bitmaps are BGR, most video codecs expect RGB)
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        var pixelIndex = y * stride + x * bytesPerPixel;
                        if (pixelIndex + 2 < frameData.Length)
                        {
                            // Swap R and B channels (BGR to RGB)
                            var temp = frameData[pixelIndex];     // B
                            frameData[pixelIndex] = frameData[pixelIndex + 2]; // R
                            frameData[pixelIndex + 2] = temp;     // B
                        }
                    }
                }
                
                _videoStream?.WriteFrame(true, frameData, 0, frameData.Length);
                _frameCount++;
                
                // Log progress every 30 frames
                if (_frameCount % 30 == 0)
                {
                    var elapsed = DateTime.Now - _recordingStartTime;
                    _logger.LogInformation("Recording progress: {Frames} frames in {Duration}", _frameCount, elapsed);
                }
            }
            finally
            {
                bitmap.UnlockBits(bitmapData);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error capturing frame {FrameNumber}", _frameCount);
        }
    }

    private void OnProgressChanged(TimeSpan elapsed, int frameCount)
    {
        try
        {
            ProgressChanged?.Invoke(this, new ProfessionalRecordingProgressEventArgs(elapsed, frameCount));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising progress event");
        }
    }

    private void OnRecordingCompleted(bool success, TimeSpan duration, int frameCount, string? errorMessage = null)
    {
        try
        {
            RecordingCompleted?.Invoke(this, new ProfessionalRecordingCompletedEventArgs(success, duration, frameCount, errorMessage));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising recording completed event");
        }
    }

    private async Task CleanupAsync()
    {
        try
        {
            lock (_lockObject)
            {
                _isRecording = false;
            }

            // Cleanup audio
            _audioCapture?.Dispose();
            _audioCapture = null;

            // Cleanup video
            _videoStream = null;
            _aviWriter?.Close();
            _aviWriter = null;

            // Cleanup threading
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
            _recordingThread = null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during cleanup");
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _ = Task.Run(async () => await CleanupAsync());
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}

// Event argument classes for professional recording
public class ProfessionalRecordingProgressEventArgs : EventArgs
{
    public TimeSpan Elapsed { get; }
    public int FrameCount { get; }

    public ProfessionalRecordingProgressEventArgs(TimeSpan elapsed, int frameCount)
    {
        Elapsed = elapsed;
        FrameCount = frameCount;
    }
}

public class ProfessionalRecordingCompletedEventArgs : EventArgs
{
    public bool Success { get; }
    public TimeSpan Duration { get; }
    public int FrameCount { get; }
    public string? ErrorMessage { get; }

    public ProfessionalRecordingCompletedEventArgs(bool success, TimeSpan duration, int frameCount, string? errorMessage = null)
    {
        Success = success;
        Duration = duration;
        FrameCount = frameCount;
        ErrorMessage = errorMessage;
    }
}