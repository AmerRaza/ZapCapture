using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Implementation of file management functionality
/// </summary>
public class FileManager : IFileManager
{
    private readonly ILogger<FileManager> _logger;
    private readonly ISettingsManager _settingsManager;

    public event EventHandler<FileOperationEventArgs>? FileOperationCompleted;

    public FileManager(ILogger<FileManager> logger, ISettingsManager settingsManager)
    {
        _logger = logger;
        _settingsManager = settingsManager;
    }

    public string GenerateRecordingFilename(string outputDirectory, string? prefix = null, string extension = ".mp4")
    {
        try
        {
            // Ensure output directory exists
            Directory.CreateDirectory(outputDirectory);

            // Generate timestamp-based filename
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var basePrefix = prefix ?? "ZapCapture";
            var baseFilename = $"{basePrefix}_{timestamp}";
            
            var filePath = Path.Combine(outputDirectory, baseFilename + extension);
            
            // Handle duplicate filenames by adding a counter
            var counter = 1;
            while (File.Exists(filePath))
            {
                var numberedFilename = $"{baseFilename}_{counter:D2}";
                filePath = Path.Combine(outputDirectory, numberedFilename + extension);
                counter++;
            }

            _logger.LogDebug("Generated recording filename: {FilePath}", filePath);
            return filePath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate recording filename");
            
            // Fallback to a simple filename in temp directory
            var fallbackName = $"ZapCapture_{DateTime.Now:yyyyMMdd_HHmmss}{extension}";
            return Path.Combine(Path.GetTempPath(), fallbackName);
        }
    }

    /// <summary>
    /// Generates a recording filename with mode-specific prefix
    /// </summary>
    public string GenerateRecordingFilename(string outputDirectory, RecordingMode mode, string extension = ".mp4")
    {
        var prefix = mode switch
        {
            RecordingMode.Zap => "ZapCapture_Zap",
            RecordingMode.Long => "ZapCapture_Long",
            _ => "ZapCapture"
        };
        
        return GenerateRecordingFilename(outputDirectory, prefix, extension);
    }

    public void AddToRecentFiles(string filePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                _logger.LogWarning("Cannot add non-existent file to recent files: {FilePath}", filePath);
                return;
            }

            var settings = _settingsManager.LoadSettings();
            
            // Remove if already exists to avoid duplicates
            settings.RecentFiles.Remove(filePath);
            
            // Add to the beginning of the list
            settings.RecentFiles.Insert(0, filePath);
            
            // Limit the number of recent files
            if (settings.RecentFiles.Count > settings.MaxRecentFiles)
            {
                settings.RecentFiles = settings.RecentFiles.Take(settings.MaxRecentFiles).ToList();
            }
            
            _settingsManager.SaveSettings(settings);
            
            _logger.LogDebug("Added file to recent files: {FilePath}", filePath);
            OnFileOperationCompleted(FileOperationType.AddToRecent, filePath, true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add file to recent files: {FilePath}", filePath);
            OnFileOperationCompleted(FileOperationType.AddToRecent, filePath, false, ex.Message);
        }
    }

    public List<string> GetRecentFiles()
    {
        try
        {
            var settings = _settingsManager.LoadSettings();
            return settings.RecentFiles.Where(File.Exists).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get recent files");
            return new List<string>();
        }
    }

    public void CleanupRecentFiles()
    {
        try
        {
            var settings = _settingsManager.LoadSettings();
            var originalCount = settings.RecentFiles.Count;
            
            // Remove files that no longer exist
            settings.RecentFiles = settings.RecentFiles.Where(File.Exists).ToList();
            
            var removedCount = originalCount - settings.RecentFiles.Count;
            
            if (removedCount > 0)
            {
                _settingsManager.SaveSettings(settings);
                _logger.LogInformation("Cleaned up {RemovedCount} non-existent files from recent files", removedCount);
            }
            
            OnFileOperationCompleted(FileOperationType.CleanupRecent, "", true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cleanup recent files");
            OnFileOperationCompleted(FileOperationType.CleanupRecent, "", false, ex.Message);
        }
    }

    public bool OpenFile(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                _logger.LogWarning("Cannot open non-existent file: {FilePath}", filePath);
                OnFileOperationCompleted(FileOperationType.Open, filePath, false, "File does not exist");
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true,
                Verb = "open"
            };

            Process.Start(startInfo);
            
            _logger.LogInformation("Opened file: {FilePath}", filePath);
            OnFileOperationCompleted(FileOperationType.Open, filePath, true);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open file: {FilePath}", filePath);
            OnFileOperationCompleted(FileOperationType.Open, filePath, false, ex.Message);
            return false;
        }
    }

    public bool ShowFileInExplorer(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                _logger.LogWarning("Cannot show non-existent file in explorer: {FilePath}", filePath);
                OnFileOperationCompleted(FileOperationType.ShowInExplorer, filePath, false, "File does not exist");
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = true
            };

            Process.Start(startInfo);
            
            _logger.LogInformation("Showed file in explorer: {FilePath}", filePath);
            OnFileOperationCompleted(FileOperationType.ShowInExplorer, filePath, true);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to show file in explorer: {FilePath}", filePath);
            OnFileOperationCompleted(FileOperationType.ShowInExplorer, filePath, false, ex.Message);
            return false;
        }
    }

    public bool OpenDirectory(string directoryPath)
    {
        try
        {
            if (!Directory.Exists(directoryPath))
            {
                _logger.LogWarning("Cannot open non-existent directory: {DirectoryPath}", directoryPath);
                OnFileOperationCompleted(FileOperationType.OpenDirectory, directoryPath, false, "Directory does not exist");
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = directoryPath,
                UseShellExecute = true,
                Verb = "open"
            };

            Process.Start(startInfo);
            
            _logger.LogInformation("Opened directory: {DirectoryPath}", directoryPath);
            OnFileOperationCompleted(FileOperationType.OpenDirectory, directoryPath, true);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open directory: {DirectoryPath}", directoryPath);
            OnFileOperationCompleted(FileOperationType.OpenDirectory, directoryPath, false, ex.Message);
            return false;
        }
    }

    public FileInformation? GetFileInformation(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return null;
            }

            var fileInfo = new FileInfo(filePath);
            
            return new FileInformation
            {
                FilePath = filePath,
                FileName = fileInfo.Name,
                SizeBytes = fileInfo.Length,
                CreatedDate = fileInfo.CreationTime,
                ModifiedDate = fileInfo.LastWriteTime
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get file information: {FilePath}", filePath);
            return null;
        }
    }

    public long CalculateDirectorySize(string directoryPath)
    {
        try
        {
            if (!Directory.Exists(directoryPath))
            {
                return 0;
            }

            var directoryInfo = new DirectoryInfo(directoryPath);
            return directoryInfo.EnumerateFiles("*", SearchOption.AllDirectories)
                              .Sum(file => file.Length);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to calculate directory size: {DirectoryPath}", directoryPath);
            return 0;
        }
    }

    public long GetAvailableDiskSpace(string directoryPath)
    {
        try
        {
            var rootPath = Path.GetPathRoot(directoryPath) ?? "C:";
            var driveInfo = new DriveInfo(rootPath);
            return driveInfo.AvailableFreeSpace;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get available disk space for: {DirectoryPath}", directoryPath);
            return 0;
        }
    }

    public bool ValidateFilePath(string filePath)
    {
        try
        {
            // Check if path is valid
            Path.GetFullPath(filePath);
            
            // Check if directory exists or can be created
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
            }
            
            // Try to create a test file to check write permissions
            var testFile = filePath + ".tmp";
            File.WriteAllText(testFile, "test");
            File.Delete(testFile);
            
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("File path validation failed: {FilePath}, Error: {Error}", filePath, ex.Message);
            return false;
        }
    }

    public string? CreateBackup(string filePath, string? backupDirectory = null)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                _logger.LogWarning("Cannot backup non-existent file: {FilePath}", filePath);
                OnFileOperationCompleted(FileOperationType.Backup, filePath, false, "File does not exist");
                return null;
            }

            // Determine backup directory
            var backupDir = backupDirectory ?? Path.Combine(Path.GetDirectoryName(filePath) ?? "", "Backups");
            Directory.CreateDirectory(backupDir);

            // Generate backup filename
            var originalName = Path.GetFileNameWithoutExtension(filePath);
            var extension = Path.GetExtension(filePath);
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var backupName = $"{originalName}_backup_{timestamp}{extension}";
            var backupPath = Path.Combine(backupDir, backupName);

            // Copy file
            File.Copy(filePath, backupPath, true);
            
            _logger.LogInformation("Created backup: {OriginalFile} -> {BackupFile}", filePath, backupPath);
            OnFileOperationCompleted(FileOperationType.Backup, filePath, true);
            
            return backupPath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create backup for file: {FilePath}", filePath);
            OnFileOperationCompleted(FileOperationType.Backup, filePath, false, ex.Message);
            return null;
        }
    }

    private void OnFileOperationCompleted(FileOperationType operation, string filePath, bool success, string? errorMessage = null)
    {
        try
        {
            FileOperationCompleted?.Invoke(this, new FileOperationEventArgs(operation, filePath, success, errorMessage));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error raising FileOperationCompleted event");
        }
    }
}