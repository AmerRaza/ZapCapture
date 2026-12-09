using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using System.Collections.Concurrent;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of audio capture service using WASAPI
/// </summary>
public class AudioCaptureService : IAudioCaptureService
{
    private readonly ILogger<AudioCaptureService> _logger;
    private readonly object _lockObject = new();
    private bool _isCapturing;
    private bool _disposed;
    private CancellationTokenSource? _captureTokenSource;
    private Task? _captureTask;
    private AudioCaptureOptions? _currentOptions;

    // Audio capture components
    private WasapiCapture? _microphoneCapture;
    private WasapiLoopbackCapture? _systemAudioCapture;
    private WaveFormat? _waveFormat;
    private readonly ConcurrentQueue<byte[]> _microphoneBuffers = new();
    private readonly ConcurrentQueue<byte[]> _systemBuffers = new();

    public bool IsCapturing => _isCapturing;

    public event EventHandler<AudioDataCapturedEventArgs>? AudioDataCaptured;
    public event EventHandler<AudioCaptureStatusEventArgs>? StatusChanged;

    public AudioCaptureService(ILogger<AudioCaptureService> logger)
    {
        _logger = logger;
    }

    public async Task<bool> StartCaptureAsync(AudioCaptureOptions options, CancellationToken cancellationToken = default)
    {
        lock (_lockObject)
        {
            if (_isCapturing)
            {
                _logger.LogWarning("Audio capture is already active");
                return false;
            }
            _isCapturing = true;
            _currentOptions = options;
        }

        try
        {
            _logger.LogInformation("Starting audio capture with options: Source={Source}, Quality={Quality}", 
                options.AudioSource, options.Quality);

            OnStatusChanged(AudioCaptureStatus.Initializing);

            // Create cancellation token source
            _captureTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            // Initialize audio capture components
            if (!InitializeAudioCapture(options))
            {
                throw new InvalidOperationException("Failed to initialize audio capture");
            }

            // Start the capture loop
            _captureTask = Task.Run(async () => await CaptureLoopAsync(_captureTokenSource.Token), _captureTokenSource.Token);

            OnStatusChanged(AudioCaptureStatus.Capturing);
            _logger.LogInformation("Audio capture started successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start audio capture");
            await CleanupCaptureAsync();
            OnStatusChanged(AudioCaptureStatus.Failed, ex.Message);
            return false;
        }
    }

    public async Task StopCaptureAsync()
    {
        lock (_lockObject)
        {
            if (!_isCapturing)
            {
                _logger.LogWarning("Audio capture is not active");
                return;
            }
        }

        try
        {
            _logger.LogInformation("Stopping audio capture");
            OnStatusChanged(AudioCaptureStatus.Stopping);

            await CleanupCaptureAsync();

            _logger.LogInformation("Audio capture stopped successfully");
            OnStatusChanged(AudioCaptureStatus.Idle);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping audio capture");
            OnStatusChanged(AudioCaptureStatus.Failed, ex.Message);
        }
    }

    public List<AudioDevice> GetAvailableDevices(AudioDeviceType deviceType)
    {
        try
        {
            var devices = new List<AudioDevice>();
            var enumerator = new MMDeviceEnumerator();

            if (deviceType == AudioDeviceType.Input || deviceType == AudioDeviceType.Both)
            {
                var inputDevices = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
                foreach (var device in inputDevices)
                {
                    devices.Add(new AudioDevice
                    {
                        Id = device.ID,
                        Name = device.FriendlyName,
                        Description = device.DeviceFriendlyName,
                        IsDefault = device.ID == enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console).ID,
                        IsEnabled = true,
                        DeviceType = AudioDeviceType.Input,
                        State = AudioDeviceState.Active
                    });
                }
            }

            if (deviceType == AudioDeviceType.Output || deviceType == AudioDeviceType.Both)
            {
                var outputDevices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
                foreach (var device in outputDevices)
                {
                    devices.Add(new AudioDevice
                    {
                        Id = device.ID,
                        Name = device.FriendlyName,
                        Description = device.DeviceFriendlyName,
                        IsDefault = device.ID == enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console).ID,
                        IsEnabled = true,
                        DeviceType = AudioDeviceType.Output,
                        State = AudioDeviceState.Active
                    });
                }
            }

            _logger.LogDebug("Found {DeviceCount} audio devices of type {DeviceType}", devices.Count, deviceType);
            return devices;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get available audio devices");
            return new List<AudioDevice>();
        }
    }

    private bool InitializeAudioCapture(AudioCaptureOptions options)
    {
        try
        {
            // Clear any existing buffers
            while (_microphoneBuffers.TryDequeue(out _)) { }
            while (_systemBuffers.TryDequeue(out _)) { }

            // Set up wave format based on quality
            _waveFormat = GetWaveFormatForQuality(options.Quality);

            // Initialize microphone capture if needed
            if (options.AudioSource == AudioSource.Microphone || options.AudioSource == AudioSource.Both)
            {
                if (!InitializeMicrophoneCapture(options))
                {
                    _logger.LogError("Failed to initialize microphone capture");
                    return false;
                }
            }

            // Initialize system audio capture if needed
            if (options.AudioSource == AudioSource.System || options.AudioSource == AudioSource.Both)
            {
                if (!InitializeSystemAudioCapture(options))
                {
                    _logger.LogError("Failed to initialize system audio capture");
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize audio capture");
            return false;
        }
    }

    private bool InitializeMicrophoneCapture(AudioCaptureOptions options)
    {
        try
        {
            MMDevice? microphoneDevice = null;
            var enumerator = new MMDeviceEnumerator();

            // Get the specified microphone device or default
            if (!string.IsNullOrEmpty(options.MicrophoneDeviceId))
            {
                try
                {
                    microphoneDevice = enumerator.GetDevice(options.MicrophoneDeviceId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to get specified microphone device, falling back to default");
                }
            }

            // Fall back to default if needed
            microphoneDevice ??= enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);

            // Create the capture device
            _microphoneCapture = new WasapiCapture(microphoneDevice, false, 100);
            _microphoneCapture.WaveFormat = _waveFormat;
            _microphoneCapture.DataAvailable += MicrophoneCapture_DataAvailable;
            _microphoneCapture.RecordingStopped += MicrophoneCapture_RecordingStopped;

            // Start the capture
            _microphoneCapture.StartRecording();

            _logger.LogInformation("Microphone capture initialized: {DeviceName}", microphoneDevice.FriendlyName);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize microphone capture");
            return false;
        }
    }

    private bool InitializeSystemAudioCapture(AudioCaptureOptions options)
    {
        try
        {
            // Create the loopback capture device
            _systemAudioCapture = new WasapiLoopbackCapture();
            _systemAudioCapture.WaveFormat = _waveFormat;
            _systemAudioCapture.DataAvailable += SystemAudioCapture_DataAvailable;
            _systemAudioCapture.RecordingStopped += SystemAudioCapture_RecordingStopped;

            // Start the capture
            _systemAudioCapture.StartRecording();

            _logger.LogInformation("System audio capture initialized");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize system audio capture");
            return false;
        }
    }

    private void MicrophoneCapture_DataAvailable(object? sender, WaveInEventArgs e)
    {
        try
        {
            if (e.BytesRecorded > 0 && _isCapturing)
            {
                // Apply volume adjustment
                var volumeAdjustedBuffer = AdjustVolume(e.Buffer, e.BytesRecorded, _currentOptions?.MicrophoneVolume ?? 1.0);

                // Queue the buffer
                _microphoneBuffers.Enqueue(volumeAdjustedBuffer);

                // Raise event
                OnAudioDataCaptured(volumeAdjustedBuffer, AudioDeviceType.Input, DateTime.Now);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing microphone data");
        }
    }

    private void SystemAudioCapture_DataAvailable(object? sender, WaveInEventArgs e)
    {
        try
        {
            if (e.BytesRecorded > 0 && _isCapturing)
            {
                // Apply volume adjustment
                var volumeAdjustedBuffer = AdjustVolume(e.Buffer, e.BytesRecorded, _currentOptions?.SystemAudioVolume ?? 1.0);

                // Queue the buffer
                _systemBuffers.Enqueue(volumeAdjustedBuffer);

                // Raise event
                OnAudioDataCaptured(volumeAdjustedBuffer, AudioDeviceType.Output, DateTime.Now);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing system audio data");
        }
    }

    private void MicrophoneCapture_RecordingStopped(object? sender, StoppedEventArgs e)
    {
        _logger.LogInformation("Microphone recording stopped");
        if (e.Exception != null)
        {
            _logger.LogError(e.Exception, "Microphone recording stopped with error");
        }
    }

    private void SystemAudioCapture_RecordingStopped(object? sender, StoppedEventArgs e)
    {
        _logger.LogInformation("System audio recording stopped");
        if (e.Exception != null)
        {
            _logger.LogError(e.Exception, "System audio recording stopped with error");
        }
    }

    private async Task CaptureLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                // Process audio data if needed
                // For now, we're just raising events directly from the DataAvailable handlers
                await Task.Delay(100, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Audio capture loop cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in audio capture loop");
            OnStatusChanged(AudioCaptureStatus.Failed, ex.Message);
        }
    }

    private byte[] AdjustVolume(byte[] buffer, int bytesRecorded, double volume)
    {
        // Skip volume adjustment if volume is 1.0 (no change)
        if (Math.Abs(volume - 1.0) < 0.01)
        {
            // Create a copy of the buffer to avoid modifying the original
            var result = new byte[bytesRecorded];
            Array.Copy(buffer, result, bytesRecorded);
            return result;
        }

        // Create a new buffer for the adjusted audio
        var adjustedBuffer = new byte[bytesRecorded];

        // Assuming 16-bit PCM audio (2 bytes per sample)
        for (int i = 0; i < bytesRecorded; i += 2)
        {
            if (i + 1 < bytesRecorded)
            {
                // Convert bytes to short (16-bit sample)
                short sample = (short)((buffer[i + 1] << 8) | buffer[i]);

                // Apply volume adjustment
                sample = (short)(sample * volume);

                // Convert back to bytes
                adjustedBuffer[i] = (byte)(sample & 0xFF);
                adjustedBuffer[i + 1] = (byte)((sample >> 8) & 0xFF);
            }
        }

        return adjustedBuffer;
    }

    private WaveFormat GetWaveFormatForQuality(AudioQuality quality)
    {
        return quality switch
        {
            AudioQuality.Low => new WaveFormat(22050, 16, 1), // 22.05 kHz, 16-bit, mono
            AudioQuality.Standard => new WaveFormat(44100, 16, 2), // 44.1 kHz, 16-bit, stereo
            AudioQuality.High => new WaveFormat(48000, 16, 2), // 48 kHz, 16-bit, stereo
            AudioQuality.VeryHigh => new WaveFormat(96000, 24, 2), // 96 kHz, 24-bit, stereo
            _ => new WaveFormat(44100, 16, 2) // Default to standard quality
        };
    }

    private async Task CleanupCaptureAsync()
    {
        try
        {
            // Stop microphone capture
            if (_microphoneCapture != null)
            {
                _microphoneCapture.StopRecording();
                _microphoneCapture.DataAvailable -= MicrophoneCapture_DataAvailable;
                _microphoneCapture.RecordingStopped -= MicrophoneCapture_RecordingStopped;
                _microphoneCapture.Dispose();
                _microphoneCapture = null;
            }

            // Stop system audio capture
            if (_systemAudioCapture != null)
            {
                _systemAudioCapture.StopRecording();
                _systemAudioCapture.DataAvailable -= SystemAudioCapture_DataAvailable;
                _systemAudioCapture.RecordingStopped -= SystemAudioCapture_RecordingStopped;
                _systemAudioCapture.Dispose();
                _systemAudioCapture = null;
            }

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

            // Clear buffers
            while (_microphoneBuffers.TryDequeue(out _)) { }
            while (_systemBuffers.TryDequeue(out _)) { }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during audio capture cleanup");
        }
    }

    private void OnAudioDataCaptured(byte[] buffer, AudioDeviceType sourceType, DateTime timestamp)
    {
        try
        {
            AudioDataCaptured?.Invoke(this, new AudioDataCapturedEventArgs(buffer, sourceType, timestamp));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising AudioDataCaptured event");
        }
    }

    private void OnStatusChanged(AudioCaptureStatus status, string? message = null)
    {
        try
        {
            StatusChanged?.Invoke(this, new AudioCaptureStatusEventArgs(status, message));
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
                    _microphoneCapture?.Dispose();
                    _systemAudioCapture?.Dispose();
                    _captureTokenSource?.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during AudioCaptureService disposal");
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