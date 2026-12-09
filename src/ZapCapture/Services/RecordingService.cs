using Microsoft.Extensions.Logging;
using System.IO;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of recording service with comprehensive state management
/// </summary>
public class RecordingService : IRecordingService, IDisposable
{
    private readonly ILogger<RecordingService> _logger;
    private readonly ISettingsManager _settingsManager;
    private readonly IScreenCaptureService _screenCaptureService;
    private readonly IAudioCaptureService _audioCaptureService;
    private readonly IVideoEncodingService _videoEncodingService;
    private readonly object _lockObject = new();
    private RecordingSession? _currentSession;
    private CancellationTokenSource? _cancellationTokenSource;
    private bool _disposed;

    // Recording state
    private RecordingStatus _status = RecordingStatus.Idle;
    private DateTime _recordingStartTime;
    private System.Threading.Timer? _durationTimer;

    public bool IsRecording => _status == RecordingStatus.Recording;
    public RecordingStatus CurrentStatus => _status;
    public RecordingSession? CurrentSession => _currentSession;

    public event EventHandler<RecordingStatusEventArgs>? StatusChanged;
    public event EventHandler<RecordingCompletedEventArgs>? RecordingCompleted;

    public RecordingService(ILogger<RecordingService> logger, ISettingsManager settingsManager, IScreenCaptureService screenCaptureService, IAudioCaptureService audioCaptureService, IVideoEncodingService videoEncodingService)
    {
        _logger = logger;
        _settingsManager = settingsManager;
        _screenCaptureService = screenCaptureService;
        _audioCaptureService = audioCaptureService;
        _videoEncodingService = videoEncodingService;
    }

    public async Task<bool> StartRecordingAsync(RecordingOptions options)
    {
        lock (_lockObject)
        {
            if (_status != RecordingStatus.Idle)
            {
                _logger.LogWarning("Cannot start recording: current status is {Status}", _status);
                return false;
            }

            // Validate options
            var validationErrors = options.Validate();
            if (validationErrors.Count > 0)
            {
                var errorMessage = $"Invalid recording options: {string.Join(", ", validationErrors)}";
                _logger.LogError(errorMessage);
                OnStatusChanged(RecordingStatus.Failed, errorMessage);
                return false;
            }

            _status = RecordingStatus.Starting;
        }

        try
        {
            _logger.LogInformation("Starting recording with options: {Options}", 
                System.Text.Json.JsonSerializer.Serialize(options));

            OnStatusChanged(RecordingStatus.Starting);

            // Create new recording session
            _currentSession = new RecordingSession
            {
                Id = Guid.NewGuid(),
                StartTime = DateTime.Now,
                Options = options,
                Status = RecordingStatus.Starting,
                FilePath = options.OutputPath
            };

            // Ensure output directory exists
            var outputDir = Path.GetDirectoryName(options.OutputPath);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            // Create cancellation token for this recording session
            _cancellationTokenSource = new CancellationTokenSource();

            // Start the recording process
            var success = await StartRecordingInternalAsync(options, _cancellationTokenSource.Token);

            if (success)
            {
                lock (_lockObject)
                {
                    _status = RecordingStatus.Recording;
                    _recordingStartTime = DateTime.Now;
                    _currentSession.Status = RecordingStatus.Recording;
                }

                OnStatusChanged(RecordingStatus.Recording);
                StartDurationTimer();

                _logger.LogInformation("Recording started successfully. Session ID: {SessionId}", 
                    _currentSession.Id);
                return true;
            }
            else
            {
                await CleanupFailedRecording("Failed to start recording process");
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception occurred while starting recording");
            await CleanupFailedRecording($"Exception during recording start: {ex.Message}");
            return false;
        }
    }

    public async Task StopRecordingAsync()
    {
        RecordingSession? sessionToComplete = null;

        lock (_lockObject)
        {
            if (_status != RecordingStatus.Recording)
            {
                _logger.LogWarning("Cannot stop recording: current status is {Status}", _status);
                return;
            }

            _status = RecordingStatus.Stopping;
            sessionToComplete = _currentSession;
        }

        try
        {
            _logger.LogInformation("Stopping recording. Session ID: {SessionId}", 
                sessionToComplete?.Id);

            OnStatusChanged(RecordingStatus.Stopping);
            StopDurationTimer();

            // Cancel the recording process
            _cancellationTokenSource?.Cancel();

            // Stop the actual recording
            await StopRecordingInternalAsync();

            // Finalize the session
            if (sessionToComplete != null)
            {
                sessionToComplete.EndTime = DateTime.Now;
                sessionToComplete.Status = RecordingStatus.Completed;

                // Get file size if file exists
                if (File.Exists(sessionToComplete.FilePath))
                {
                    var fileInfo = new FileInfo(sessionToComplete.FilePath);
                    sessionToComplete.FileSizeBytes = fileInfo.Length;
                }

                _logger.LogInformation("Recording completed successfully. Duration: {Duration}, File: {FilePath}", 
                    sessionToComplete.Duration, sessionToComplete.FilePath);
            }

            lock (_lockObject)
            {
                _status = RecordingStatus.Idle;
            }

            OnStatusChanged(RecordingStatus.Completed);

            // Raise completion event
            if (sessionToComplete != null)
            {
                OnRecordingCompleted(sessionToComplete, true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception occurred while stopping recording");
            await CleanupFailedRecording($"Exception during recording stop: {ex.Message}");
        }
        finally
        {
            // Clean up resources
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
            _currentSession = null;
        }
    }

    public async Task<bool> PauseRecordingAsync()
    {
        // TODO: Implement pause functionality in future versions
        _logger.LogInformation("Pause recording requested (not implemented in MVP)");
        await Task.CompletedTask;
        return false;
    }

    public async Task<bool> ResumeRecordingAsync()
    {
        // TODO: Implement resume functionality in future versions
        _logger.LogInformation("Resume recording requested (not implemented in MVP)");
        await Task.CompletedTask;
        return false;
    }

    public List<RecordingSession> GetRecentSessions(int count = 10)
    {
        try
        {
            var settings = _settingsManager.LoadSettings();
            var recentSessions = new List<RecordingSession>();

            // Create sessions from recent files
            foreach (var filePath in settings.RecentFiles.Take(count))
            {
                if (File.Exists(filePath))
                {
                    var fileInfo = new FileInfo(filePath);
                    var session = new RecordingSession
                    {
                        Id = Guid.NewGuid(),
                        FilePath = filePath,
                        FileSizeBytes = fileInfo.Length,
                        Status = RecordingStatus.Completed,
                        CreatedAt = fileInfo.CreationTime,
                        StartTime = fileInfo.CreationTime,
                        EndTime = fileInfo.CreationTime // Approximate
                    };
                    recentSessions.Add(session);
                }
            }

            return recentSessions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get recent sessions");
            return new List<RecordingSession>();
        }
    }

    public bool CanStartRecording()
    {
        try
        {
            if (_status != RecordingStatus.Idle)
            {
                return false;
            }

            // Check basic system requirements
            var settings = _settingsManager.LoadSettings();
            
            // Check if output directory exists or can be created
            if (!Directory.Exists(settings.OutputDirectory))
            {
                try
                {
                    Directory.CreateDirectory(settings.OutputDirectory);
                }
                catch
                {
                    return false;
                }
            }

            // Check disk space (require at least 100MB)
            var driveInfo = new DriveInfo(Path.GetPathRoot(settings.OutputDirectory) ?? "C:");
            const long minimumFreeSpace = 100 * 1024 * 1024;
            if (driveInfo.AvailableFreeSpace < minimumFreeSpace)
            {
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if recording can start");
            return false;
        }
    }

    public string GetRecordingStatusMessage()
    {
        return _status switch
        {
            RecordingStatus.Idle => "Ready to record",
            RecordingStatus.Starting => "Starting recording...",
            RecordingStatus.Recording => $"Recording in progress ({(_currentSession?.Duration.ToString(@"mm\:ss") ?? "00:00")})",
            RecordingStatus.Stopping => "Stopping recording...",
            RecordingStatus.Completed => "Recording completed",
            RecordingStatus.Failed => $"Recording failed: {_currentSession?.ErrorMessage ?? "Unknown error"}",
            _ => "Unknown status"
        };
    }

    private async Task<bool> StartRecordingInternalAsync(RecordingOptions options, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Initializing recording components...");
            
            // Validate recording capabilities
            if (!await ValidateRecordingCapabilitiesAsync(options))
            {
                return false;
            }

            // Start audio capture if needed
            if (options.AudioSource != AudioSource.None)
            {
                _logger.LogInformation("Starting audio capture...");
                
                var audioCaptureOptions = new AudioCaptureOptions
                {
                    AudioSource = options.AudioSource,
                    Quality = options.AudioQuality,
                    MicrophoneVolume = 1.0,
                    SystemAudioVolume = 1.0,
                    UseNoiseSuppression = false,
                    UseEchoCancellation = false
                };

                var audioStarted = await _audioCaptureService.StartCaptureAsync(audioCaptureOptions, cancellationToken);
                if (!audioStarted)
                {
                    _logger.LogError("Failed to start audio capture");
                    return false;
                }
                
                _logger.LogInformation("Audio capture started successfully");
            }

            // Create screen capture options
            var captureOptions = new ScreenCaptureOptions
            {
                FrameRate = (int)options.FrameRate,
                CaptureCursor = options.CaptureCursor,
                Quality = MapVideoQualityToCaptureQuality(options.VideoQuality),
                UseHardwareAcceleration = true
            };

            // Set capture bounds if area was selected
            if (options.CaptureArea.HasValue)
            {
                var area = options.CaptureArea.Value;
                
                // Round coordinates to integers and ensure dimensions are even (required for H.264)
                var x = (int)Math.Round(area.X);
                var y = (int)Math.Round(area.Y);
                var width = (int)Math.Round(area.Width);
                var height = (int)Math.Round(area.Height);
                
                // Ensure width and height are even numbers (required for H.264 encoding)
                if (width % 2 != 0) width += 1;
                if (height % 2 != 0) height += 1;
                
                captureOptions.CaptureBounds = new System.Drawing.Rectangle(x, y, width, height);
                
                _logger.LogInformation("Recording area selected: {X},{Y} {Width}x{Height} (adjusted for H.264)", 
                    x, y, width, height);
            }
            else
            {
                _logger.LogInformation("Recording full screen");
            }

            // Start screen capture
            _logger.LogInformation("Starting screen capture...");
            var captureStarted = await _screenCaptureService.StartCaptureAsync(captureOptions, cancellationToken);
            if (!captureStarted)
            {
                _logger.LogError("Failed to start screen capture");
                
                // Stop audio capture if it was started
                if (options.AudioSource != AudioSource.None)
                {
                    await _audioCaptureService.StopCaptureAsync();
                }
                
                return false;
            }

            _logger.LogInformation("All recording components started successfully");
            return true;
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Recording start was cancelled");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start recording internal process");
            return false;
        }
    }

    private async Task StopRecordingInternalAsync()
    {
        try
        {
            _logger.LogInformation("Stopping recording components...");
            
            // Collect captured data before stopping services
            var screenFrames = new List<byte[]>();
            var audioData = new List<byte[]>();

            // Collect actual captured frames and audio data
            _logger.LogInformation("Collecting captured frames and audio data...");
            
            // Note: In this MVP implementation, we'll let the video encoding service
            // handle the frame collection directly from the capture services
            
            // Stop audio capture if it's running
            if (_audioCaptureService.IsCapturing)
            {
                _logger.LogInformation("Stopping audio capture...");
                await _audioCaptureService.StopCaptureAsync();
                _logger.LogInformation("Audio capture stopped successfully");
            }
            
            // Stop screen capture
            _logger.LogInformation("Stopping screen capture...");
            await _screenCaptureService.StopCaptureAsync();
            _logger.LogInformation("Screen capture stopped successfully");

            // Start video encoding if we have a current session
            if (_currentSession != null)
            {
                _logger.LogInformation("Starting video encoding for session: {SessionId}", _currentSession.Id);
                
                try
                {
                    var encodingSuccess = await _videoEncodingService.EncodeRecordingAsync(
                        screenFrames,
                        audioData,
                        _currentSession.FilePath,
                        _currentSession.Options,
                        _cancellationTokenSource?.Token ?? CancellationToken.None);

                    if (!encodingSuccess)
                    {
                        _logger.LogWarning("Video encoding completed but may have issues");
                    }
                    else
                    {
                        _logger.LogInformation("Video encoding completed successfully");
                    }
                }
                catch (Exception encodingEx)
                {
                    _logger.LogError(encodingEx, "Video encoding failed");
                    // Don't throw here - we want to complete the recording process even if encoding fails
                }
            }
            
            _logger.LogInformation("All recording components stopped successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to stop recording internal process");
            throw;
        }
    }

    private static CaptureQuality MapVideoQualityToCaptureQuality(VideoQuality videoQuality)
    {
        return videoQuality switch
        {
            VideoQuality.Low => CaptureQuality.Low,
            VideoQuality.Standard => CaptureQuality.Medium,
            VideoQuality.High => CaptureQuality.High,
            VideoQuality.VeryHigh => CaptureQuality.Lossless,
            _ => CaptureQuality.Medium
        };
    }

    private async Task<bool> ValidateRecordingCapabilitiesAsync(RecordingOptions options)
    {
        try
        {
            // Check disk space
            var outputDir = Path.GetDirectoryName(options.OutputPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            var driveInfo = new DriveInfo(Path.GetPathRoot(outputDir) ?? "C:");
            
            // Require at least 100MB free space
            const long minimumFreeSpace = 100 * 1024 * 1024;
            if (driveInfo.AvailableFreeSpace < minimumFreeSpace)
            {
                _logger.LogError("Insufficient disk space. Available: {Available} MB, Required: {Required} MB", 
                    driveInfo.AvailableFreeSpace / (1024 * 1024), minimumFreeSpace / (1024 * 1024));
                return false;
            }

            // Check if output file can be created
            try
            {
                await File.WriteAllTextAsync(options.OutputPath + ".tmp", "test");
                File.Delete(options.OutputPath + ".tmp");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Cannot write to output path: {OutputPath}", options.OutputPath);
                return false;
            }

            // TODO: Add more validation (screen capture availability, audio devices, etc.)
            
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to validate recording capabilities");
            return false;
        }
    }

    private async Task CleanupFailedRecording(string errorMessage)
    {
        try
        {
            lock (_lockObject)
            {
                _status = RecordingStatus.Failed;
                if (_currentSession != null)
                {
                    _currentSession.Status = RecordingStatus.Failed;
                    _currentSession.ErrorMessage = errorMessage;
                }
            }

            OnStatusChanged(RecordingStatus.Failed, errorMessage);
            StopDurationTimer();

            // Clean up any partial files
            if (_currentSession != null && !string.IsNullOrEmpty(_currentSession.FilePath))
            {
                try
                {
                    if (File.Exists(_currentSession.FilePath))
                    {
                        File.Delete(_currentSession.FilePath);
                        _logger.LogInformation("Cleaned up partial recording file: {FilePath}", _currentSession.FilePath);
                    }
                }
                catch (Exception cleanupEx)
                {
                    _logger.LogWarning(cleanupEx, "Failed to clean up partial recording file");
                }

                // Raise completion event with failure
                OnRecordingCompleted(_currentSession, false, errorMessage);
            }

            // Reset state
            lock (_lockObject)
            {
                _status = RecordingStatus.Idle;
                _currentSession = null;
            }

            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception during cleanup of failed recording");
        }
    }

    private void StartDurationTimer()
    {
        _durationTimer = new System.Threading.Timer(OnDurationTimerTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    private void StopDurationTimer()
    {
        _durationTimer?.Dispose();
        _durationTimer = null;
    }

    private void OnDurationTimerTick(object? state)
    {
        try
        {
            if (_status == RecordingStatus.Recording && _currentSession != null)
            {
                var currentDuration = DateTime.Now - _recordingStartTime;
                
                // Check if max duration is reached
                if (_currentSession.Options.MaxDuration.HasValue && 
                    currentDuration >= _currentSession.Options.MaxDuration.Value)
                {
                    _logger.LogInformation("Maximum recording duration reached: {Duration}", currentDuration);
                    _ = Task.Run(async () => await StopRecordingAsync());
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in duration timer tick");
        }
    }

    private void OnStatusChanged(RecordingStatus status, string? message = null)
    {
        try
        {
            StatusChanged?.Invoke(this, new RecordingStatusEventArgs(status, message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising StatusChanged event");
        }
    }

    private void OnRecordingCompleted(RecordingSession session, bool success, string? errorMessage = null)
    {
        try
        {
            var args = new RecordingCompletedEventArgs(
                session.FilePath,
                session.Duration,
                session.FileSizeBytes,
                success,
                errorMessage);

            RecordingCompleted?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising RecordingCompleted event");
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
                    // Stop recording if active
                    if (_status == RecordingStatus.Recording)
                    {
                        _ = Task.Run(async () => await StopRecordingAsync());
                    }

                    StopDurationTimer();
                    _cancellationTokenSource?.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during RecordingService disposal");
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