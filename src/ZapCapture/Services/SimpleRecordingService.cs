using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Simple and reliable screen recording service using FFmpeg
/// </summary>
public class SimpleRecordingService : IDisposable
{
    private readonly ILogger<SimpleRecordingService> _logger;
    private Process? _ffmpegProcess;
    private bool _isRecording;
    private bool _disposed;
    private DateTime _recordingStartTime;
    private string? _currentOutputPath;

    public bool IsRecording => _isRecording;
    public TimeSpan RecordingDuration => _isRecording ? DateTime.Now - _recordingStartTime : TimeSpan.Zero;

    public event EventHandler<SimpleRecordingProgressEventArgs>? ProgressChanged;
    public event EventHandler<SimpleRecordingCompletedEventArgs>? RecordingCompleted;

    public SimpleRecordingService(ILogger<SimpleRecordingService> logger)
    {
        _logger = logger;
    }

    public async Task<bool> StartRecordingAsync(string outputPath, Rectangle captureArea, bool includeAudio = true)
    {
        if (_isRecording)
        {
            _logger.LogWarning("Recording is already in progress");
            return false;
        }

        try
        {
            _logger.LogInformation("Starting simple recording to: {OutputPath}", outputPath);
            _logger.LogInformation("Capture area: X={X}, Y={Y}, Width={Width}, Height={Height}", 
                captureArea.X, captureArea.Y, captureArea.Width, captureArea.Height);

            _currentOutputPath = outputPath;
            _recordingStartTime = DateTime.Now;
            _isRecording = true;

            // Ensure output directory exists
            var outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            // Use FFmpeg for reliable screen recording
            var success = await StartFFmpegRecordingAsync(outputPath, captureArea, includeAudio);
            
            if (!success)
            {
                _isRecording = false;
                return false;
            }

            _logger.LogInformation("Simple recording started successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start simple recording");
            _isRecording = false;
            return false;
        }
    }

    public async Task StopRecordingAsync()
    {
        if (!_isRecording)
        {
            _logger.LogWarning("No recording in progress");
            return;
        }

        try
        {
            _logger.LogInformation("Stopping simple recording...");

            // Stop FFmpeg process gracefully
            if (_ffmpegProcess != null && !_ffmpegProcess.HasExited)
            {
                // Send 'q' to FFmpeg to stop recording gracefully
                try
                {
                    await _ffmpegProcess.StandardInput.WriteLineAsync("q");
                    await _ffmpegProcess.StandardInput.FlushAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send quit command to FFmpeg, killing process");
                    _ffmpegProcess.Kill();
                }

                // Wait for process to exit (give more time for file finalization)
                if (!_ffmpegProcess.WaitForExit(10000)) // Increased to 10 seconds
                {
                    _logger.LogWarning("FFmpeg did not exit gracefully, killing process");
                    _ffmpegProcess.Kill();
                }
                
                // Wait a bit more for file to be fully written
                await Task.Delay(1000);
                
                // Check if file exists and log file info
                if (!string.IsNullOrEmpty(_currentOutputPath) && File.Exists(_currentOutputPath))
                {
                    var fileInfo = new FileInfo(_currentOutputPath);
                    _logger.LogInformation("Recording file created successfully: {FilePath}, Size: {Size} MB", 
                        _currentOutputPath, fileInfo.Length / (1024.0 * 1024.0));
                }
                else
                {
                    _logger.LogError("Recording file was not created: {FilePath}", _currentOutputPath);
                }
            }

            var duration = DateTime.Now - _recordingStartTime;
            _logger.LogInformation("Simple recording completed. Duration: {Duration}", duration);

            _isRecording = false;
            OnRecordingCompleted(true, duration);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping simple recording");
            _isRecording = false;
            OnRecordingCompleted(false, TimeSpan.Zero, ex.Message);
        }
        finally
        {
            CleanupFFmpegProcess();
        }
    }

    private async Task<bool> StartFFmpegRecordingAsync(string outputPath, Rectangle captureArea, bool includeAudio)
    {
        try
        {
            // Check if FFmpeg is available
            var ffmpegPath = FindFFmpegPath();
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                _logger.LogError("FFmpeg not found. Please install FFmpeg or add it to PATH");
                return false;
            }

            // Build FFmpeg command for screen recording
            var arguments = BuildFFmpegArguments(outputPath, captureArea, includeAudio);
            
            _logger.LogInformation("Starting FFmpeg with arguments: {Arguments}", arguments);

            var startInfo = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            _ffmpegProcess = new Process { StartInfo = startInfo };
            
            // Handle FFmpeg output for progress tracking
            _ffmpegProcess.ErrorDataReceived += FFmpegProcess_ErrorDataReceived;
            
            _ffmpegProcess.Start();
            _ffmpegProcess.BeginErrorReadLine();

            _logger.LogInformation("FFmpeg process started successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start FFmpeg recording");
            return false;
        }
    }

    private string BuildFFmpegArguments(string outputPath, Rectangle captureArea, bool includeAudio)
    {
        var args = new List<string>();

        // Input: Screen capture using GDI
        args.Add("-f gdigrab");
        
        // Capture area (if specified)
        if (captureArea.Width > 0 && captureArea.Height > 0)
        {
            args.Add($"-offset_x {captureArea.X}");
            args.Add($"-offset_y {captureArea.Y}");
            args.Add($"-video_size {captureArea.Width}x{captureArea.Height}");
        }
        
        args.Add("-i desktop");

        // Skip audio for now to ensure video recording works
        // Audio can be added later once basic recording is working
        _logger.LogInformation("Audio recording disabled for reliability - focusing on video first");

        // Video codec and settings
        args.Add("-c:v libx264");
        args.Add("-preset ultrafast"); // Faster encoding
        args.Add("-crf 28"); // Slightly lower quality but smaller files
        args.Add("-r 10"); // Reduce to 10 FPS for smaller files
        args.Add("-pix_fmt yuv420p"); // Ensure compatibility

        // Output format
        args.Add("-y"); // Overwrite output file if it exists
        args.Add($"\"{outputPath}\"");

        return string.Join(" ", args);
    }

    private string? FindFFmpegPath()
    {
        try
        {
            // Try common locations
            var commonPaths = new[]
            {
                "ffmpeg.exe", // In PATH
                @"C:\ffmpeg\bin\ffmpeg.exe",
                @"C:\Program Files\ffmpeg\bin\ffmpeg.exe",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg", "ffmpeg.exe")
            };

            foreach (var path in commonPaths)
            {
                try
                {
                    var process = Process.Start(new ProcessStartInfo
                    {
                        FileName = path,
                        Arguments = "-version",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    });

                    if (process != null)
                    {
                        process.WaitForExit(3000);
                        if (process.ExitCode == 0)
                        {
                            _logger.LogInformation("Found FFmpeg at: {Path}", path);
                            return path;
                        }
                    }
                }
                catch
                {
                    // Continue to next path
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding FFmpeg");
            return null;
        }
    }

    private void FFmpegProcess_ErrorDataReceived(object sender, DataReceivedEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.Data))
        {
            // Parse FFmpeg output for progress information
            if (e.Data.Contains("time="))
            {
                // Extract time information for progress
                var elapsed = DateTime.Now - _recordingStartTime;
                OnProgressChanged(elapsed);
            }
            
            // Log FFmpeg output for debugging
            _logger.LogDebug("FFmpeg: {Output}", e.Data);
        }
    }

    private void CleanupFFmpegProcess()
    {
        try
        {
            if (_ffmpegProcess != null)
            {
                if (!_ffmpegProcess.HasExited)
                {
                    _ffmpegProcess.Kill();
                }
                _ffmpegProcess.Dispose();
                _ffmpegProcess = null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up FFmpeg process");
        }
    }

    private void OnProgressChanged(TimeSpan elapsed)
    {
        try
        {
            ProgressChanged?.Invoke(this, new SimpleRecordingProgressEventArgs(elapsed));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising progress event");
        }
    }

    private void OnRecordingCompleted(bool success, TimeSpan duration, string? errorMessage = null)
    {
        try
        {
            RecordingCompleted?.Invoke(this, new SimpleRecordingCompletedEventArgs(success, duration, _currentOutputPath, errorMessage));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising recording completed event");
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            if (_isRecording)
            {
                _ = Task.Run(async () => await StopRecordingAsync());
            }
            CleanupFFmpegProcess();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}

// Event argument classes
public class SimpleRecordingProgressEventArgs : EventArgs
{
    public TimeSpan Elapsed { get; }

    public SimpleRecordingProgressEventArgs(TimeSpan elapsed)
    {
        Elapsed = elapsed;
    }
}

public class SimpleRecordingCompletedEventArgs : EventArgs
{
    public bool Success { get; }
    public TimeSpan Duration { get; }
    public string? FilePath { get; }
    public string? ErrorMessage { get; }

    public SimpleRecordingCompletedEventArgs(bool success, TimeSpan duration, string? filePath, string? errorMessage = null)
    {
        Success = success;
        Duration = duration;
        FilePath = filePath;
        ErrorMessage = errorMessage;
    }
}