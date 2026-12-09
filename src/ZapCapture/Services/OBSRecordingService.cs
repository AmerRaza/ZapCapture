using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using System.IO;

namespace ZapCapture.Services;

/// <summary>
/// Recording service using OBS Studio for reliable screen recording
/// </summary>
public class OBSRecordingService : IDisposable
{
    private readonly ILogger<OBSRecordingService> _logger;
    private Process? _obsProcess;
    private bool _isRecording;
    private DateTime _recordingStartTime;

    public bool IsRecording => _isRecording;
    public TimeSpan RecordingDuration => _isRecording ? DateTime.Now - _recordingStartTime : TimeSpan.Zero;

    public OBSRecordingService(ILogger<OBSRecordingService> logger)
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
            // Use Windows built-in Game Bar for recording (Win+G)
            // This is the most reliable method on Windows 10/11
            var success = await StartGameBarRecordingAsync();
            
            if (success)
            {
                _isRecording = true;
                _recordingStartTime = DateTime.Now;
                _logger.LogInformation("Game Bar recording started");
                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start OBS recording");
            return false;
        }
    }

    private async Task<bool> StartGameBarRecordingAsync()
    {
        try
        {
            // Send Win+Alt+R to start Game Bar recording
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = @"-Command ""Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.SendKeys]::SendWait('^%r')""",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            await process.WaitForExitAsync();
            
            return process.ExitCode == 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start Game Bar recording");
            return false;
        }
    }

    public async Task StopRecordingAsync()
    {
        if (!_isRecording)
            return;

        try
        {
            // Send Win+Alt+R to stop Game Bar recording
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = @"-Command ""Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.SendKeys]::SendWait('^%r')""",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            await process.WaitForExitAsync();
            
            _isRecording = false;
            _logger.LogInformation("Game Bar recording stopped");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to stop Game Bar recording");
        }
    }

    public void Dispose()
    {
        if (_isRecording)
        {
            _ = Task.Run(async () => await StopRecordingAsync());
        }
        _obsProcess?.Dispose();
    }
}