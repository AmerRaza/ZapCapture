using Microsoft.Extensions.Logging;
using Moq;
using System.Windows.Input;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Services;

/// <summary>
/// Unit tests for TriggerManager service
/// </summary>
public class TriggerManagerTests : IDisposable
{
    private readonly Mock<ILogger<TriggerManager>> _mockLogger;
    private readonly Mock<IHotkeyManager> _mockHotkeyManager;
    private readonly TriggerManager _triggerManager;

    public TriggerManagerTests()
    {
        _mockLogger = new Mock<ILogger<TriggerManager>>();
        _mockHotkeyManager = new Mock<IHotkeyManager>();
        _triggerManager = new TriggerManager(_mockLogger.Object, _mockHotkeyManager.Object);
    }

    [Fact]
    public void Constructor_SetsDefaultValues()
    {
        // Assert
        Assert.False(_triggerManager.IsEnabled);
        Assert.Equal(3000, _triggerManager.LongClickDurationMs);
        Assert.True(_triggerManager.IsLongClickEnabled);
        Assert.True(_triggerManager.IsEscKeyEnabled);
    }

    [Theory]
    [InlineData(500, 1000)]  // Below minimum, should clamp to 1000
    [InlineData(1500, 1500)] // Valid value
    [InlineData(5000, 5000)] // Valid value
    [InlineData(15000, 10000)] // Above maximum, should clamp to 10000
    public void LongClickDurationMs_ClampsToValidRange(int input, int expected)
    {
        // Act
        _triggerManager.LongClickDurationMs = input;

        // Assert
        Assert.Equal(expected, _triggerManager.LongClickDurationMs);
    }

    [Fact]
    public void CheckForConflicts_ReturnsEmptyList_WhenNoConflicts()
    {
        // Arrange
        _mockHotkeyManager.Setup(x => x.GetRegisteredHotkeys())
            .Returns(new List<HotkeyRegistration>());

        // Act
        var conflicts = _triggerManager.CheckForConflicts();

        // Assert
        Assert.Empty(conflicts);
    }

    [Fact]
    public void CheckForConflicts_DetectsLowSeverityConflict_WhenBothTriggersEnabled()
    {
        // Arrange
        _triggerManager.IsLongClickEnabled = true;
        _triggerManager.IsEscKeyEnabled = true;
        _mockHotkeyManager.Setup(x => x.GetRegisteredHotkeys())
            .Returns(new List<HotkeyRegistration>());

        // Act
        var conflicts = _triggerManager.CheckForConflicts();

        // Assert
        Assert.Single(conflicts);
        Assert.Equal(TriggerConflictSeverity.Low, conflicts[0].Severity);
        Assert.Equal(TriggerType.LongMouseClick, conflicts[0].ConflictingTrigger1);
        Assert.Equal(TriggerType.EscapeKey, conflicts[0].ConflictingTrigger2);
    }

    [Fact]
    public void CheckForConflicts_DetectsHighSeverityConflict_WhenEscKeyRegisteredAsHotkey()
    {
        // Arrange
        _triggerManager.IsEscKeyEnabled = true;
        var hotkeyRegistration = new HotkeyRegistration
        {
            Id = 1,
            Key = Key.Escape,
            Modifiers = ModifierKeys.Control
        };
        
        _mockHotkeyManager.Setup(x => x.GetRegisteredHotkeys())
            .Returns(new List<HotkeyRegistration> { hotkeyRegistration });

        // Act
        var conflicts = _triggerManager.CheckForConflicts();

        // Assert
        var highSeverityConflict = conflicts.FirstOrDefault(c => c.Severity == TriggerConflictSeverity.High);
        Assert.NotNull(highSeverityConflict);
        Assert.Equal(TriggerType.EscapeKey, highSeverityConflict.ConflictingTrigger1);
        Assert.Equal(TriggerType.Hotkey, highSeverityConflict.ConflictingTrigger2);
    }

    [Fact]
    public void ResolveConflicts_DisablesEscKey_ForHighSeverityConflicts()
    {
        // Arrange
        var conflicts = new List<TriggerConflict>
        {
            new TriggerConflict
            {
                ConflictingTrigger1 = TriggerType.EscapeKey,
                ConflictingTrigger2 = TriggerType.Hotkey,
                Severity = TriggerConflictSeverity.High,
                Description = "Test conflict"
            }
        };

        // Act
        var resolved = _triggerManager.ResolveConflicts(conflicts);

        // Assert
        Assert.True(resolved);
        Assert.False(_triggerManager.IsEscKeyEnabled);
    }

    [Fact]
    public void ResolveConflicts_DoesNotAutoResolve_MediumSeverityConflicts()
    {
        // Arrange
        var conflicts = new List<TriggerConflict>
        {
            new TriggerConflict
            {
                ConflictingTrigger1 = TriggerType.LongMouseClick,
                ConflictingTrigger2 = TriggerType.Hotkey,
                Severity = TriggerConflictSeverity.Medium,
                Description = "Test medium conflict"
            }
        };

        // Act
        var resolved = _triggerManager.ResolveConflicts(conflicts);

        // Assert
        Assert.False(resolved);
    }

    [Fact]
    public void ResolveConflicts_LogsLowSeverityConflicts_WithoutDisabling()
    {
        // Arrange
        var conflicts = new List<TriggerConflict>
        {
            new TriggerConflict
            {
                ConflictingTrigger1 = TriggerType.LongMouseClick,
                ConflictingTrigger2 = TriggerType.EscapeKey,
                Severity = TriggerConflictSeverity.Low,
                Description = "Test low conflict"
            }
        };

        // Act
        var resolved = _triggerManager.ResolveConflicts(conflicts);

        // Assert
        Assert.True(resolved);
        Assert.True(_triggerManager.IsLongClickEnabled);
        Assert.True(_triggerManager.IsEscKeyEnabled);
    }

    [Fact]
    public void Enable_SetsIsEnabledToTrue()
    {
        // Act
        _triggerManager.Enable();

        // Assert
        Assert.True(_triggerManager.IsEnabled);
    }

    [Fact]
    public void Disable_SetsIsEnabledToFalse()
    {
        // Arrange
        _triggerManager.Enable();
        Assert.True(_triggerManager.IsEnabled);

        // Act
        _triggerManager.Disable();

        // Assert
        Assert.False(_triggerManager.IsEnabled);
    }

    [Fact]
    public void Enable_DoesNotThrow_WhenCalledMultipleTimes()
    {
        // Act & Assert
        _triggerManager.Enable();
        _triggerManager.Enable(); // Should not throw
        
        Assert.True(_triggerManager.IsEnabled);
    }

    [Fact]
    public void Disable_DoesNotThrow_WhenCalledMultipleTimes()
    {
        // Arrange
        _triggerManager.Enable();

        // Act & Assert
        _triggerManager.Disable();
        _triggerManager.Disable(); // Should not throw
        
        Assert.False(_triggerManager.IsEnabled);
    }

    [Fact]
    public void Disable_DoesNotThrow_WhenCalledWithoutEnable()
    {
        // Act & Assert
        _triggerManager.Disable(); // Should not throw
        
        Assert.False(_triggerManager.IsEnabled);
    }

    [Fact]
    public void TriggerActivated_Event_CanBeSubscribedAndUnsubscribed()
    {
        // Arrange
        var eventFired = false;
        EventHandler<RecordingTriggerEventArgs> handler = (sender, e) => eventFired = true;

        // Act
        _triggerManager.TriggerActivated += handler;
        _triggerManager.TriggerActivated -= handler;

        // Assert - No exception should be thrown
        Assert.False(eventFired);
    }

    [Fact]
    public void TerminationTriggerActivated_Event_CanBeSubscribedAndUnsubscribed()
    {
        // Arrange
        var eventFired = false;
        EventHandler<RecordingTriggerEventArgs> handler = (sender, e) => eventFired = true;

        // Act
        _triggerManager.TerminationTriggerActivated += handler;
        _triggerManager.TerminationTriggerActivated -= handler;

        // Assert - No exception should be thrown
        Assert.False(eventFired);
    }

    [Fact]
    public void Properties_CanBeSetAndRetrieved()
    {
        // Act & Assert
        _triggerManager.IsLongClickEnabled = false;
        Assert.False(_triggerManager.IsLongClickEnabled);

        _triggerManager.IsEscKeyEnabled = false;
        Assert.False(_triggerManager.IsEscKeyEnabled);

        _triggerManager.LongClickDurationMs = 2500;
        Assert.Equal(2500, _triggerManager.LongClickDurationMs);
    }

    public void Dispose()
    {
        _triggerManager?.Dispose();
    }
}

/// <summary>
/// Integration tests for TriggerManager that test event handling
/// Note: These tests are more complex due to the need to simulate Windows messages
/// In a real scenario, these would be tested with UI automation or manual testing
/// </summary>
public class TriggerManagerIntegrationTests
{
    [Fact]
    public void RecordingTriggerEventArgs_Constructor_SetsPropertiesCorrectly()
    {
        // Arrange
        var triggerType = TriggerType.LongMouseClick;
        var action = TriggerAction.StartRecording;
        var triggerData = new { Duration = TimeSpan.FromSeconds(3) };

        // Act
        var eventArgs = new RecordingTriggerEventArgs(triggerType, action, triggerData);

        // Assert
        Assert.Equal(triggerType, eventArgs.TriggerType);
        Assert.Equal(action, eventArgs.Action);
        Assert.Equal(triggerData, eventArgs.TriggerData);
        Assert.True(eventArgs.Timestamp <= DateTime.Now);
        Assert.True(eventArgs.Timestamp > DateTime.Now.AddSeconds(-1));
    }

    [Fact]
    public void TriggerConflict_Properties_CanBeSetAndRetrieved()
    {
        // Arrange
        var conflict = new TriggerConflict();

        // Act
        conflict.ConflictingTrigger1 = TriggerType.LongMouseClick;
        conflict.ConflictingTrigger2 = TriggerType.EscapeKey;
        conflict.Description = "Test conflict";
        conflict.Severity = TriggerConflictSeverity.Medium;
        conflict.SuggestedResolution = "Test resolution";

        // Assert
        Assert.Equal(TriggerType.LongMouseClick, conflict.ConflictingTrigger1);
        Assert.Equal(TriggerType.EscapeKey, conflict.ConflictingTrigger2);
        Assert.Equal("Test conflict", conflict.Description);
        Assert.Equal(TriggerConflictSeverity.Medium, conflict.Severity);
        Assert.Equal("Test resolution", conflict.SuggestedResolution);
    }

    [Theory]
    [InlineData(TriggerType.LongMouseClick)]
    [InlineData(TriggerType.EscapeKey)]
    [InlineData(TriggerType.Hotkey)]
    [InlineData(TriggerType.SystemTray)]
    [InlineData(TriggerType.Manual)]
    public void TriggerType_AllValuesAreValid(TriggerType triggerType)
    {
        // Act & Assert - Should not throw
        var eventArgs = new RecordingTriggerEventArgs(triggerType, TriggerAction.StartRecording);
        Assert.Equal(triggerType, eventArgs.TriggerType);
    }

    [Theory]
    [InlineData(TriggerAction.StartRecording)]
    [InlineData(TriggerAction.StopRecording)]
    [InlineData(TriggerAction.ToggleRecording)]
    public void TriggerAction_AllValuesAreValid(TriggerAction action)
    {
        // Act & Assert - Should not throw
        var eventArgs = new RecordingTriggerEventArgs(TriggerType.Manual, action);
        Assert.Equal(action, eventArgs.Action);
    }

    [Theory]
    [InlineData(TriggerConflictSeverity.Low)]
    [InlineData(TriggerConflictSeverity.Medium)]
    [InlineData(TriggerConflictSeverity.High)]
    public void TriggerConflictSeverity_AllValuesAreValid(TriggerConflictSeverity severity)
    {
        // Act & Assert - Should not throw
        var conflict = new TriggerConflict { Severity = severity };
        Assert.Equal(severity, conflict.Severity);
    }
}