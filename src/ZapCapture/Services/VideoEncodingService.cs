using FFMpegCore;
using FFMpegCore.Arguments;
using FFMpegCore.Enums;
using FFMpegCore.Pipes;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of video encoding service using FFMpegCore
/// </summary>
public class VideoEncodingService : IVideoEncodingService
{
    private readonly ILogger<VideoEncodingService> _logger;
    private readonly object _lockObject = new();
    private bool _isEncoding;
    private bool _disposed;
    private EncodingStatus _currentStatus = EncodingStatus.Idle;
    private CancellationTokenSource? _encodingTokenSource;
    private Task? _encodingTask;

    public bool IsEncoding => _isEncoding;
    public EncodingStatus CurrentStatus => _currentStatus;

    public event EventHandler<EncodingProgressEventArgs>? ProgressChanged;
    public event EventHandler<EncodingCompletedEventArgs>? EncodingCompleted;
    public event EventHandler<EncodingStatus>? StatusChanged;

    public VideoEncodingService(ILogger<VideoEncodingService> logger)
    {
        _logger = logger;
        
        // Configure FFMpegCore
        ConfigureFFMpeg();
    }

    public async Task<bool> StartEncodingAsync(VideoEncodingOptions options, CancellationToken cancellationToken = default)
    {
        lock (_lockObject)
        {
            if (_isEncoding)
            {
                _logger.LogWarning("Encoding is already active");
                return false;
            }
            _isEncoding = true;
        }

        try
        {
            _logger.LogInformation("Starting video encoding with options: Input={InputVideo}, Output={Output}", 
                options.InputVideoPath, options.OutputPath);

            SetStatus(EncodingStatus.Initializing);

            // Validate options
            if (!ValidateEncodingOptions(options))
            {
                throw new ArgumentException("Invalid encoding options");
            }

            // Create cancellation token source
            _encodingTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            // Start the encoding process
            _encodingTask = Task.Run(async () => await EncodeInternalAsync(options, _encodingTokenSource.Token), 
                _encodingTokenSource.Token);

            SetStatus(EncodingStatus.Encoding);
            _logger.LogInformation("Video encoding started successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start video encoding");
            await CleanupEncodingAsync();
            SetStatus(EncodingStatus.Failed);
            return false;
        }
    }

    public async Task StopEncodingAsync()
    {
        lock (_lockObject)
        {
            if (!_isEncoding)
            {
                _logger.LogWarning("Encoding is not active");
                return;
            }
        }

        try
        {
            _logger.LogInformation("Stopping video encoding");
            SetStatus(EncodingStatus.Finalizing);

            await CleanupEncodingAsync();

            _logger.LogInformation("Video encoding stopped successfully");
            SetStatus(EncodingStatus.Idle);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping video encoding");
            SetStatus(EncodingStatus.Failed);
        }
    }

    public async Task<bool> EncodeRecordingAsync(
        IEnumerable<byte[]> screenFrames, 
        IEnumerable<byte[]> audioData, 
        string outputPath, 
        RecordingOptions options, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting recording encoding to: {OutputPath}", outputPath);
            SetStatus(EncodingStatus.Initializing);

            // For now, create a simple placeholder video file since we don't have actual frame data yet
            // In a real implementation, this would process the actual captured frames
            var success = await CreateInterruptibleRecordingAsync(outputPath, options, cancellationToken);
            
            if (success)
            {
                SetStatus(EncodingStatus.Completed);
                var fileSize = File.Exists(outputPath) ? new FileInfo(outputPath).Length : 0;
                OnEncodingCompleted(true, outputPath, fileSize, TimeSpan.FromSeconds(1));
            }
            else
            {
                SetStatus(EncodingStatus.Failed);
                OnEncodingCompleted(false, outputPath, 0, TimeSpan.Zero, "Failed to create video file");
            }

            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to encode recording");
            SetStatus(EncodingStatus.Failed);
            OnEncodingCompleted(false, outputPath, 0, TimeSpan.Zero, ex.Message);
            return false;
        }
    }

    private async Task<bool> CreateInterruptibleRecordingAsync(string outputPath, RecordingOptions options, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating professional screen recording with audio: {OutputPath}", outputPath);

            // Ensure output directory exists
            var outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            var frameRate = (int)options.FrameRate;
            var videoBitrate = options.VideoBitrate > 0 ? options.VideoBitrate : 5000; // Higher default bitrate
            var audioBitrate = options.AudioBitrate > 0 ? options.AudioBitrate : 192; // Higher audio bitrate

            // Build professional FFmpeg command with proper audio capture
            string arguments;
            
            if (options.CaptureArea.HasValue)
            {
                // Capture specific area with audio
                var area = options.CaptureArea.Value;
                var width = (int)area.Width;
                var height = (int)area.Height;
                var x = (int)area.X;
                var y = (int)area.Y;
                
                _logger.LogInformation("Recording screen area with audio: {X},{Y} {Width}x{Height}", x, y, width, height);
                
                // Professional command with both video and audio inputs
                if (options.IncludeSystemAudio && options.IncludeMicrophoneAudio)
                {
                    // Both system audio and microphone
                    arguments = $"-f gdigrab -framerate {frameRate} -offset_x {x} -offset_y {y} -video_size {width}x{height} -i desktop " +
                               $"-f dshow -i audio=\"Stereo Mix\" " +
                               $"-f dshow -i audio=\"Microphone\" " +
                               $"-filter_complex \"[1:a][2:a]amix=inputs=2:duration=longest[aout]\" " +
                               $"-map 0:v -map \"[aout]\" " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-c:a aac -b:a {audioBitrate}k -ar 44100 " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
                else if (options.IncludeSystemAudio)
                {
                    // System audio only - use multiple fallback methods
                    var audioInput = GetBestAudioInput();
                    arguments = $"-f gdigrab -framerate {frameRate} -offset_x {x} -offset_y {y} -video_size {width}x{height} -i desktop " +
                               $"{audioInput} " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-c:a aac -b:a {audioBitrate}k -ar 44100 " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
                else if (options.IncludeMicrophoneAudio)
                {
                    // Microphone only
                    arguments = $"-f gdigrab -framerate {frameRate} -offset_x {x} -offset_y {y} -video_size {width}x{height} -i desktop " +
                               $"-f dshow -i audio=\"Microphone\" " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-c:a aac -b:a {audioBitrate}k -ar 44100 " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
                else
                {
                    // Video only
                    arguments = $"-f gdigrab -framerate {frameRate} -offset_x {x} -offset_y {y} -video_size {width}x{height} -i desktop " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
            }
            else
            {
                // Full screen capture with audio
                _logger.LogInformation("Recording full screen with audio");
                
                if (options.IncludeSystemAudio && options.IncludeMicrophoneAudio)
                {
                    // Both system audio and microphone
                    arguments = $"-f gdigrab -framerate {frameRate} -i desktop " +
                               $"-f dshow -i audio=\"Stereo Mix\" " +
                               $"-f dshow -i audio=\"Microphone\" " +
                               $"-filter_complex \"[1:a][2:a]amix=inputs=2:duration=longest[aout]\" " +
                               $"-map 0:v -map \"[aout]\" " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-c:a aac -b:a {audioBitrate}k -ar 44100 " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
                else if (options.IncludeSystemAudio)
                {
                    // System audio only - use dshow for compatibility
                    arguments = $"-f gdigrab -framerate {frameRate} -i desktop " +
                               $"-f dshow -i audio=\"Stereo Mix\" " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-c:a aac -b:a {audioBitrate}k -ar 44100 " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
                else if (options.IncludeMicrophoneAudio)
                {
                    // Microphone only
                    arguments = $"-f gdigrab -framerate {frameRate} -i desktop " +
                               $"-f dshow -i audio=\"Microphone\" " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-c:a aac -b:a {audioBitrate}k -ar 44100 " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
                else
                {
                    // Video only
                    arguments = $"-f gdigrab -framerate {frameRate} -i desktop " +
                               $"-c:v libx264 -preset fast -crf 18 -b:v {videoBitrate}k " +
                               $"-pix_fmt yuv420p -movflags +faststart " +
                               $"-y \"{outputPath}\"";
                }
            }

            // Log detailed FFmpeg command for debugging
            _logger.LogInformation("🎬 Professional FFmpeg Command: {Command}", arguments);
            _logger.LogInformation("🎬 FFmpeg Path: {Path}", Path.Combine(GlobalFFOptions.Current.BinaryFolder, "ffmpeg.exe"));

            // Execute FFmpeg process with cancellation support
            var processStartInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(GlobalFFOptions.Current.BinaryFolder, "ffmpeg.exe"),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true // Enable input redirection for 'q' command
            };

            using var process = new Process { StartInfo = processStartInfo };
            
            _logger.LogInformation("🚀 Starting professional FFmpeg recording process...");
            process.Start();

            // Create a task to handle cancellation
            var cancellationTask = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // Send 'q' command to FFmpeg to gracefully stop recording
                    try
                    {
                        _logger.LogInformation("🛑 Sending stop command to FFmpeg...");
                        await process.StandardInput.WriteLineAsync("q");
                        await process.StandardInput.FlushAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to send graceful stop command to FFmpeg");
                        // If graceful stop fails, kill the process
                        try
                        {
                            if (!process.HasExited)
                            {
                                process.Kill();
                            }
                        }
                        catch (Exception killEx)
                        {
                            _logger.LogError(killEx, "Failed to kill FFmpeg process");
                        }
                    }
                }
            });

            // Wait for either the process to complete or cancellation
            var processTask = process.WaitForExitAsync();
            var completedTask = await Task.WhenAny(processTask, cancellationTask);

            string output = "";
            string error = "";
            
            try
            {
                // Read output for logging (with timeout to avoid hanging)
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();
                
                var readTimeout = TimeSpan.FromSeconds(5);
                if (await Task.WhenAny(outputTask, Task.Delay(readTimeout)) == outputTask)
                {
                    output = await outputTask;
                }
                if (await Task.WhenAny(errorTask, Task.Delay(readTimeout)) == errorTask)
                {
                    error = await errorTask;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read FFmpeg output");
            }

            // Ensure process has exited
            if (!process.HasExited)
            {
                try
                {
                    using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    await process.WaitForExitAsync(timeoutCts.Token);
                }
                catch
                {
                    process.Kill();
                }
            }

            // Log detailed output for debugging
            _logger.LogInformation("🎬 FFmpeg Exit Code: {ExitCode}", process.ExitCode);
            
            if (!string.IsNullOrEmpty(output))
            {
                _logger.LogInformation("🎬 FFmpeg Output: {Output}", output);
            }
            
            if (!string.IsNullOrEmpty(error))
            {
                if (process.ExitCode == 0 || cancellationToken.IsCancellationRequested)
                {
                    _logger.LogInformation("🎬 FFmpeg Info: {Error}", error);
                }
                else
                {
                    _logger.LogError("❌ FFmpeg Error: {Error}", error);
                }
            }

            // Check if file was created and log file size
            if (File.Exists(outputPath))
            {
                var fileInfo = new FileInfo(outputPath);
                _logger.LogInformation("📁 Output file created: {Size} bytes", fileInfo.Length);
                
                if (fileInfo.Length < 1000) // Less than 1KB indicates corruption
                {
                    _logger.LogError("⚠️ WARNING: Output file is very small ({Size} bytes) - likely corrupted!", fileInfo.Length);
                }
            }
            else
            {
                _logger.LogError("❌ Output file was not created: {OutputPath}", outputPath);
            }

            // Consider it successful if the process exited gracefully (0) or was cancelled
            var success = process.ExitCode == 0 || cancellationToken.IsCancellationRequested;
            
            if (success)
            {
                _logger.LogInformation("✅ Professional screen recording created successfully: {OutputPath}", outputPath);
            }
            else
            {
                _logger.LogError("FFmpeg failed with exit code {ExitCode}. Error: {Error}", process.ExitCode, error);
            }

            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create professional recording");
            return false;
        }
    }

    private async Task<bool> CreatePlaceholderVideoAsync(string outputPath, RecordingOptions options, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating screen recording video file: {OutputPath}", outputPath);

            // Ensure output directory exists
            var outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            // Set recording duration (default 5 seconds for testing)
            var duration = 5; // 5 seconds
            var frameRate = (int)options.FrameRate;
            var bitrate = options.VideoBitrate > 0 ? options.VideoBitrate : 2000;

            // Build FFmpeg command arguments for screen capture
            string arguments;
            
            if (options.CaptureArea.HasValue)
            {
                // Capture specific area
                var area = options.CaptureArea.Value;
                var width = (int)area.Width;
                var height = (int)area.Height;
                var x = (int)area.X;
                var y = (int)area.Y;
                
                _logger.LogInformation("Recording screen area: {X},{Y} {Width}x{Height}", x, y, width, height);
                
                arguments = $"-f gdigrab -framerate {frameRate} -offset_x {x} -offset_y {y} -video_size {width}x{height} -i desktop " +
                           $"-c:v libx264 -b:v {bitrate}k -pix_fmt yuv420p -t {duration} -y \"{outputPath}\"";
            }
            else
            {
                // Capture full screen
                _logger.LogInformation("Recording full screen");
                
                arguments = $"-f gdigrab -framerate {frameRate} -i desktop " +
                           $"-c:v libx264 -b:v {bitrate}k -pix_fmt yuv420p -t {duration} -y \"{outputPath}\"";
            }

            // Log detailed FFmpeg command for debugging
            _logger.LogInformation("🎬 FFmpeg Command: {Command}", arguments);
            _logger.LogInformation("🎬 FFmpeg Path: {Path}", Path.Combine(GlobalFFOptions.Current.BinaryFolder, "ffmpeg.exe"));

            // Execute FFmpeg process
            var processStartInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(GlobalFFOptions.Current.BinaryFolder, "ffmpeg.exe"),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = new Process { StartInfo = processStartInfo };
            
            _logger.LogInformation("🚀 Starting FFmpeg process...");
            process.Start();

            // Read output for logging
            var output = await process.StandardOutput.ReadToEndAsync();
            var error = await process.StandardError.ReadToEndAsync();

            await process.WaitForExitAsync(cancellationToken);

            // Log detailed output for debugging
            _logger.LogInformation("🎬 FFmpeg Exit Code: {ExitCode}", process.ExitCode);
            
            if (!string.IsNullOrEmpty(output))
            {
                _logger.LogInformation("🎬 FFmpeg Output: {Output}", output);
            }
            
            if (!string.IsNullOrEmpty(error))
            {
                if (process.ExitCode == 0)
                {
                    _logger.LogInformation("🎬 FFmpeg Info: {Error}", error);
                }
                else
                {
                    _logger.LogError("❌ FFmpeg Error: {Error}", error);
                }
            }

            // Check if file was created and log file size
            if (File.Exists(outputPath))
            {
                var fileInfo = new FileInfo(outputPath);
                _logger.LogInformation("📁 Output file created: {Size} bytes", fileInfo.Length);
                
                if (fileInfo.Length < 1000) // Less than 1KB indicates corruption
                {
                    _logger.LogError("⚠️ WARNING: Output file is very small ({Size} bytes) - likely corrupted!", fileInfo.Length);
                }
            }
            else
            {
                _logger.LogError("❌ Output file was not created: {OutputPath}", outputPath);
            }

            if (process.ExitCode == 0)
            {
                _logger.LogInformation("✅ Screen recording created successfully: {OutputPath}", outputPath);
                return true;
            }
            else
            {
                _logger.LogError("FFmpeg failed with exit code {ExitCode}. Error: {Error}", process.ExitCode, error);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create placeholder video");
            return false;
        }
    }

    public async Task<string> GetFFmpegInfoAsync()
    {
        try
        {
            var ffmpegPath = GlobalFFOptions.Current.BinaryFolder;
            return $"FFmpeg configured at: {ffmpegPath}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get FFmpeg info");
            return $"FFmpeg not available: {ex.Message}";
        }
    }

    public async Task<bool> ValidateFFmpegAsync()
    {
        try
        {
            // Try to get FFmpeg version to validate it's working
            var ffmpegPath = Path.Combine(GlobalFFOptions.Current.BinaryFolder, "ffmpeg.exe");
            if (File.Exists(ffmpegPath))
            {
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "FFmpeg validation failed");
            return false;
        }
    } 
   private void ConfigureFFMpeg()
    {
        try
        {
            // Try to find FFmpeg in common locations
            var possiblePaths = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ffmpeg", "bin"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "ffmpeg", "bin"),
                @"C:\ffmpeg\bin",
                Environment.GetEnvironmentVariable("PATH")?.Split(';')
                    .FirstOrDefault(p => File.Exists(Path.Combine(p, "ffmpeg.exe"))) ?? ""
            };

            foreach (var path in possiblePaths.Where(p => !string.IsNullOrEmpty(p)))
            {
                if (Directory.Exists(path) && File.Exists(Path.Combine(path, "ffmpeg.exe")))
                {
                    GlobalFFOptions.Configure(new FFOptions { BinaryFolder = path });
                    _logger.LogInformation("FFmpeg configured at: {Path}", path);
                    return;
                }
            }

            _logger.LogWarning("FFmpeg not found in common locations. Please ensure FFmpeg is installed and accessible.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to configure FFmpeg");
        }
    }

    private bool ValidateEncodingOptions(VideoEncodingOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.OutputPath))
        {
            _logger.LogError("Output path is required");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(options.InputVideoPath) && !File.Exists(options.InputVideoPath))
        {
            _logger.LogError("Input video file does not exist: {Path}", options.InputVideoPath);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(options.InputAudioPath) && !File.Exists(options.InputAudioPath))
        {
            _logger.LogError("Input audio file does not exist: {Path}", options.InputAudioPath);
            return false;
        }

        // Ensure output directory exists
        var outputDir = Path.GetDirectoryName(options.OutputPath);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        return true;
    }

    private async Task EncodeInternalAsync(VideoEncodingOptions options, CancellationToken cancellationToken)
    {
        var startTime = DateTime.Now;
        
        try
        {
            _logger.LogInformation("Starting internal encoding process");
            SetStatus(EncodingStatus.Encoding);

            // Create FFmpeg arguments starting with input files
            var ffmpegArgs = FFMpegArguments.FromFileInput(options.InputVideoPath ?? "");

            // Add input audio if available
            if (!string.IsNullOrWhiteSpace(options.InputAudioPath))
            {
                ffmpegArgs = ffmpegArgs.AddFileInput(options.InputAudioPath);
            }

            // Configure output with simplified approach
            var outputArgs = ffmpegArgs.OutputToFile(options.OutputPath, true, outputOptions =>
            {
                // Video codec settings
                outputOptions = outputOptions.WithCustomArgument($"-c:v {GetVideoCodecString(options.VideoCodec)}");
                
                if (options.VideoBitrate > 0)
                {
                    outputOptions = outputOptions.WithVideoBitrate(options.VideoBitrate);
                }

                // Audio codec settings
                if (!string.IsNullOrWhiteSpace(options.InputAudioPath))
                {
                    outputOptions = outputOptions.WithCustomArgument($"-c:a {GetAudioCodecString(options.AudioCodec)}");
                    
                    if (options.AudioBitrate > 0)
                    {
                        outputOptions = outputOptions.WithAudioBitrate(options.AudioBitrate);
                    }
                }

                // Frame rate
                outputOptions = outputOptions.WithFramerate((int)options.FrameRate);

                // Additional arguments
                if (!string.IsNullOrWhiteSpace(options.AdditionalArguments))
                {
                    outputOptions = outputOptions.WithCustomArgument(options.AdditionalArguments);
                }
            });

            // Execute encoding
            await outputArgs.ProcessAsynchronously();

            var endTime = DateTime.Now;
            var duration = endTime - startTime;

            // Get output file size
            var fileSize = File.Exists(options.OutputPath) ? new FileInfo(options.OutputPath).Length : 0;

            _logger.LogInformation("Encoding completed successfully. Duration: {Duration}, Size: {Size} bytes", 
                duration, fileSize);

            SetStatus(EncodingStatus.Completed);
            OnEncodingCompleted(true, options.OutputPath, fileSize, duration);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Encoding was cancelled");
            SetStatus(EncodingStatus.Cancelled);
            OnEncodingCompleted(false, options.OutputPath, 0, DateTime.Now - startTime, "Encoding was cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Encoding failed");
            SetStatus(EncodingStatus.Failed);
            OnEncodingCompleted(false, options.OutputPath, 0, DateTime.Now - startTime, ex.Message);
        }
    }

    private async Task WriteFramesToVideoAsync(IEnumerable<byte[]> frames, string outputPath, RecordingOptions options, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Writing frames to temporary video file: {Path}", outputPath);

            // Create a simple video from frames using FFmpeg
            // This is a simplified implementation - in a real scenario, you'd need to handle frame timing and format properly
            var frameList = frames.ToList();
            if (!frameList.Any())
            {
                throw new InvalidOperationException("No frames to encode");
            }

            // For now, create a placeholder video file
            // In a real implementation, you would write the actual frame data
            await File.WriteAllTextAsync(outputPath + ".placeholder", "Video frames placeholder", cancellationToken);
            
            _logger.LogInformation("Frames written successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to write frames to video");
            throw;
        }
    }

    private async Task WriteAudioDataAsync(IEnumerable<byte[]> audioData, string outputPath, RecordingOptions options, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Writing audio data to temporary file: {Path}", outputPath);

            var audioList = audioData.ToList();
            if (!audioList.Any())
            {
                throw new InvalidOperationException("No audio data to encode");
            }

            // Write audio data to WAV file
            using var fileStream = new FileStream(outputPath, FileMode.Create);
            using var writer = new BinaryWriter(fileStream);

            // Write WAV header (simplified)
            var sampleRate = GetSampleRateForQuality(options.AudioQuality);
            var channels = 2; // Stereo
            var bitsPerSample = 16;
            var totalSamples = audioList.Sum(data => data.Length) / (bitsPerSample / 8);

            WriteWavHeader(writer, totalSamples, sampleRate, channels, bitsPerSample);

            // Write audio data
            foreach (var data in audioList)
            {
                writer.Write(data);
                cancellationToken.ThrowIfCancellationRequested();
            }

            _logger.LogInformation("Audio data written successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to write audio data");
            throw;
        }
    }

    private void WriteWavHeader(BinaryWriter writer, int totalSamples, int sampleRate, int channels, int bitsPerSample)
    {
        var byteRate = sampleRate * channels * (bitsPerSample / 8);
        var blockAlign = channels * (bitsPerSample / 8);
        var dataSize = totalSamples * blockAlign;

        // RIFF header
        writer.Write("RIFF".ToCharArray());
        writer.Write(36 + dataSize);
        writer.Write("WAVE".ToCharArray());

        // fmt chunk
        writer.Write("fmt ".ToCharArray());
        writer.Write(16); // chunk size
        writer.Write((short)1); // audio format (PCM)
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write((short)blockAlign);
        writer.Write((short)bitsPerSample);

        // data chunk
        writer.Write("data".ToCharArray());
        writer.Write(dataSize);
    }

    private int GetSampleRateForQuality(Models.AudioQuality quality)
    {
        return quality switch
        {
            Models.AudioQuality.Low => 22050,
            Models.AudioQuality.Standard => 44100,
            Models.AudioQuality.High => 48000,
            Models.AudioQuality.VeryHigh => 96000,
            _ => 44100
        };
    }

    private string GetVideoCodecString(Models.VideoCodec codec)
    {
        return codec switch
        {
            Models.VideoCodec.H264 => "libx264",
            Models.VideoCodec.H265 => "libx265",
            Models.VideoCodec.VP9 => "libvpx-vp9",
            Models.VideoCodec.AV1 => "libsvtav1",
            _ => "libx264"
        };
    }

    private string GetAudioCodecString(Models.AudioCodec codec)
    {
        return codec switch
        {
            Models.AudioCodec.AAC => "aac",
            Models.AudioCodec.MP3 => "libmp3lame",
            Models.AudioCodec.Opus => "libopus",
            Models.AudioCodec.FLAC => "flac",
            _ => "aac"
        };
    }

    private void OnEncodingProgress(double percentage)
    {
        try
        {
            var args = new EncodingProgressEventArgs(
                percentage,
                TimeSpan.Zero, // Would need to calculate from FFmpeg output
                TimeSpan.Zero, // Would need to calculate from FFmpeg output
                "1.0x", // Would need to parse from FFmpeg output
                "0 kbps" // Would need to parse from FFmpeg output
            );

            ProgressChanged?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising progress event");
        }
    }

    private void OnEncodingCompleted(bool success, string outputPath, long fileSizeBytes, TimeSpan duration, string? errorMessage = null)
    {
        try
        {
            var args = new EncodingCompletedEventArgs(success, outputPath, fileSizeBytes, duration, errorMessage);
            EncodingCompleted?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising encoding completed event");
        }
    }

    private void SetStatus(EncodingStatus status)
    {
        _currentStatus = status;
        try
        {
            StatusChanged?.Invoke(this, status);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising status changed event");
        }
    }

    private async Task CleanupEncodingAsync()
    {
        try
        {
            // Cancel encoding task
            _encodingTokenSource?.Cancel();

            // Wait for encoding task to complete
            if (_encodingTask != null)
            {
                try
                {
                    await _encodingTask;
                }
                catch (OperationCanceledException)
                {
                    // Expected when cancelling
                }
            }

            // Cleanup resources
            _encodingTokenSource?.Dispose();
            _encodingTokenSource = null;
            _encodingTask = null;

            lock (_lockObject)
            {
                _isEncoding = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during encoding cleanup");
        }
    }

    private string GetBestAudioInput()
    {
        try
        {
            _logger.LogInformation("Detecting best audio input method...");
            
            // Try different audio input methods in order of preference
            var audioMethods = new[]
            {
                "-f dshow -i audio=\"Stereo Mix\"",
                "-f dshow -i audio=\"What U Hear\"", 
                "-f dshow -i audio=\"Wave Out Mix\"",
                "-f dshow -i audio=\"Speakers\"",
                "-f dshow -i audio=\"Headphones\"",
                "" // Fallback: no audio
            };

            foreach (var method in audioMethods)
            {
                if (string.IsNullOrEmpty(method))
                {
                    _logger.LogWarning("No suitable audio input found, recording video only");
                    return "";
                }

                if (TestAudioInput(method))
                {
                    _logger.LogInformation("Using audio input method: {Method}", method);
                    return method;
                }
            }

            _logger.LogWarning("No audio input methods worked, recording video only");
            return "";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting audio input, falling back to video only");
            return "";
        }
    }

    private bool TestAudioInput(string audioInput)
    {
        try
        {
            // Quick test to see if the audio input is available
            var testArgs = $"{audioInput} -t 0.1 -f null -";
            var processStartInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(GlobalFFOptions.Current.BinaryFolder, "ffmpeg.exe"),
                Arguments = testArgs,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = new Process { StartInfo = processStartInfo };
            process.Start();
            process.WaitForExit(2000); // 2 second timeout

            return process.ExitCode == 0;
        }
        catch
        {
            return false;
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
                    if (_isEncoding)
                    {
                        _ = Task.Run(async () => await StopEncodingAsync());
                    }
                    _encodingTokenSource?.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during VideoEncodingService disposal");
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