using Microsoft.Extensions.Logging;
using Moq;
using System.IO;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Integration;

/// <summary>
/// Integration tests for the complete recording workflow
/// </summary>
public class RecordingWorkflowTests : IDisposable
{
    private readonly string _testOutputDirectory;
    private readonly Mock<ILogger<RecordingService>> _mockRecordingLogger;
    private readonly Mock<ILogger<VideoEncodingService>> _mockEncodingLogger;
    private readonly Mock<ILogger<FileManager>> _mockFileLogger;
    private readonly Mock<ILogger<SettingsManager>> _mockSettingsLogger;
    private readonly Mock<ISettingsManager> _mockSettingsManager;
    private readonly Mock<IScreenCaptureService> _mockScreenCapture;
    private readonly Mock<IAudioCaptureService> _mockAudioCapture;
    private readonly VideoEncodingService _videoEncodingService;
    private readonly FileManager _fileManager;

    public RecordingWorkflowTests()
    {
        _testOutputDirectory = Path.Combine(Path.GetTempPath(), "ZapCaptureIntegrationTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testOutputDirectory);

        // Create mocks
        _mockRecordingLogger = new Mock<ILogger<RecordingService>>();
        _mockEncodingLogger = new Mock<ILogger<VideoEncodingService>>();
        _mockFileLogger = new Mock<ILogger<FileManager>>();
        _mockSettingsLogger = new Mock<ILogger<SettingsManager>>();
        _mockSettingsManager = new Mock<ISettingsManager>();
        _mockScreenCapture = new Mock<IScreenCaptureService>();
        _mockAudioCapture = new Mock<IAudioCaptureService>();

        // Create real services
        _videoEncodingService = new VideoEncodingService(_mockEncodingLogger.Object);
        _fileManager = new FileManager(_mockFileLogger.Object, _mockSettingsManager.Object);

        // Setup settings mock
        var testSettings = new AppSettings
        {
            OutputDirectory = _testOutputDirectory,
            Audio = new AudioSettings
            {
                IncludeSystemAudio = true,
                IncludeMicrophoneAudio = false,
                DefaultAudioQuality = AudioQuality.Standard,
                DefaultAudioSource = AudioSource.SystemAudio
            }
        };
        _mockSettingsManager.Setup(x => x.LoadSettings()).Returns(testSettings);
    }

    [Fact]
    public void FileManager_GeneratesCorrectFilenames()
    {
        // Test basic filename generation
        var filename1 = _fileManager.GenerateRecordingFilename(_testOutputDirectory);
        Assert.Contains("ZapCapture_", filename1);
        Assert.EndsWith(".mp4", filename1);
        Assert.True(Path.IsPathRooted(filename1));

        // Test mode-specific filename generation
        var zapFilename = _fileManager.GenerateRecordingFilename(_testOutputDirectory, RecordingMode.Zap);
        var longFilename = _fileManager.GenerateRecordingFilename(_testOutputDirectory, RecordingMode.Long);

        Assert.Contains("ZapCapture_Zap_", zapFilename);
        Assert.Contains("ZapCapture_Long_", longFilename);
        Assert.NotEqual(zapFilename, longFilename);
    }

    [Fact]
    public void FileManager_HandlesFilenameDuplicates()
    {
        // Create a file to force duplicate handling
        var firstFilename = _fileManager.GenerateRecordingFilename(_testOutputDirectory, "Test");
        File.WriteAllText(firstFilename, "test content");

        // Generate another filename with same prefix
        var secondFilename = _fileManager.GenerateRecordingFilename(_testOutputDirectory, "Test");

        Assert.NotEqual(firstFilename, secondFilename);
        Assert.Contains("_01", secondFilename);
    }

    [Fact]
    public async Task VideoEncodingService_CreatesPlaceholderVideo()
    {
        // Arrange
        var outputPath = Path.Combine(_testOutputDirectory, "test_video.mp4");
        var options = new RecordingOptions
        {
            OutputPath = outputPath,
            VideoQuality = VideoQuality.Standard,
            AudioQuality = AudioQuality.Standard,
            FrameRate = FrameRate.Fps30,
            AudioSource = AudioSource.None
        };

        var screenFrames = new List<byte[]>();
        var audioData = new List<byte[]>();

        // Act
        var result = await _videoEncodingService.EncodeRecordingAsync(
            screenFrames, audioData, outputPath, options, CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal(EncodingStatus.Completed, _videoEncodingService.CurrentStatus);

        // Check if FFmpeg is available and file was created
        if (await _videoEncodingService.ValidateFFmpegAsync())
        {
            Assert.True(File.Exists(outputPath));
            var fileInfo = new FileInfo(outputPath);
            Assert.True(fileInfo.Length > 0);
        }
    }

    [Fact]
    public void RecordingOptions_ValidatesCorrectly()
    {
        // Valid options
        var validOptions = new RecordingOptions
        {
            OutputPath = Path.Combine(_testOutputDirectory, "valid.mp4"),
            VideoQuality = VideoQuality.Standard,
            AudioSource = AudioSource.SystemAudio
        };

        var validationErrors = validOptions.Validate();
        Assert.Empty(validationErrors);
        Assert.True(validOptions.IsValid);

        // Invalid options
        var invalidOptions = new RecordingOptions
        {
            OutputPath = "", // Invalid empty path
            MaxDuration = TimeSpan.FromSeconds(-1) // Invalid negative duration
        };

        var invalidErrors = invalidOptions.Validate();
        Assert.NotEmpty(invalidErrors);
        Assert.False(invalidOptions.IsValid);
    }

    [Fact]
    public void FileInformation_CalculatesFormattedSizeCorrectly()
    {
        var fileInfo = new FileInformation
        {
            FilePath = "test.mp4",
            FileName = "test.mp4",
            SizeBytes = 1024 * 1024 * 5, // 5 MB
            CreatedDate = DateTime.Now,
            ModifiedDate = DateTime.Now
        };

        Assert.Equal("5 MB", fileInfo.FormattedSize);
        Assert.Equal(".mp4", fileInfo.Extension);
    }

    [Fact]
    public async Task CompleteWorkflow_ZapMode_GeneratesCorrectFilename()
    {
        // Simulate Zap Mode recording workflow
        var zapFilename = _fileManager.GenerateRecordingFilename(_testOutputDirectory, RecordingMode.Zap);
        
        // Verify Zap mode filename format
        Assert.Contains("ZapCapture_Zap_", zapFilename);
        Assert.EndsWith(".mp4", zapFilename);

        // Test encoding with Zap mode filename
        var options = new RecordingOptions
        {
            OutputPath = zapFilename,
            VideoQuality = VideoQuality.Standard,
            AudioSource = AudioSource.None
        };

        var result = await _videoEncodingService.EncodeRecordingAsync(
            new List<byte[]>(), new List<byte[]>(), zapFilename, options, CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public async Task CompleteWorkflow_LongMode_GeneratesCorrectFilename()
    {
        // Simulate Long Mode recording workflow
        var longFilename = _fileManager.GenerateRecordingFilename(_testOutputDirectory, RecordingMode.Long);
        
        // Verify Long mode filename format
        Assert.Contains("ZapCapture_Long_", longFilename);
        Assert.EndsWith(".mp4", longFilename);

        // Test encoding with Long mode filename
        var options = new RecordingOptions
        {
            OutputPath = longFilename,
            VideoQuality = VideoQuality.High,
            AudioSource = AudioSource.None
        };

        var result = await _videoEncodingService.EncodeRecordingAsync(
            new List<byte[]>(), new List<byte[]>(), longFilename, options, CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public void FileManager_RecentFilesManagement()
    {
        // Test adding files to recent files
        var testFile = Path.Combine(_testOutputDirectory, "recent_test.mp4");
        File.WriteAllText(testFile, "test content");

        _fileManager.AddToRecentFiles(testFile);

        // Verify settings were called to save recent files
        _mockSettingsManager.Verify(x => x.SaveSettings(It.IsAny<AppSettings>()), Times.AtLeastOnce);
    }

    [Theory]
    [InlineData(VideoQuality.Low, 2000)]
    [InlineData(VideoQuality.Standard, 5000)]
    [InlineData(VideoQuality.High, 8000)]
    [InlineData(VideoQuality.VeryHigh, 12000)]
    public void RecordingOptions_VideoBitrateMapping(VideoQuality quality, int expectedBitrate)
    {
        var options = new RecordingOptions { VideoQuality = quality };
        Assert.Equal(expectedBitrate, options.VideoBitrate);
    }

    [Theory]
    [InlineData(AudioQuality.Low, 64)]
    [InlineData(AudioQuality.Standard, 128)]
    [InlineData(AudioQuality.High, 192)]
    [InlineData(AudioQuality.VeryHigh, 320)]
    public void RecordingOptions_AudioBitrateMapping(AudioQuality quality, int expectedBitrate)
    {
        var options = new RecordingOptions { AudioQuality = quality };
        Assert.Equal(expectedBitrate, options.AudioBitrate);
    }

    public void Dispose()
    {
        try
        {
            _videoEncodingService?.Dispose();
            
            // Clean up test directory
            if (Directory.Exists(_testOutputDirectory))
            {
                Directory.Delete(_testOutputDirectory, true);
            }
        }
        catch
        {
            // Ignore cleanup errors in tests
        }
    }
}