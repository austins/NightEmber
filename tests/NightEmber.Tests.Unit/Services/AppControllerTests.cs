using Microsoft.Win32;
using NightEmber.Core.Display;
using NightEmber.Core.Models;
using NightEmber.Core.Services;
using NightEmber.Services;
using NightEmber.Tests.Shared;
using TUnit.Assertions.Enums;

namespace NightEmber.Tests.Unit.Services;

internal sealed class AppControllerTests
{
    [Test]
    public async Task Preview_DuplicateSuccessfulValues_AppliesOnceAndCancelRestoresSavedState()
    {
        // Arrange
        using var fixture = new ControllerFixture();

        // Act
        fixture.Controller.Preview(4000, 80);
        fixture.Controller.Preview(4000, 80);
        fixture.Controller.UpdateSchedule(true);
        var previewStates = fixture.Gamma.Applied.ToArray();
        fixture.Controller.CancelPreview();
        fixture.Controller.CancelPreview();

        // Assert
        await Assert.That(previewStates).IsEquivalentTo([(4000d, 80d)]);
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(4000d, 80d), (3400d, 75d)], CollectionOrdering.Matching);
        await Assert.That(fixture.Controller.CurrentSettings.Temperature).IsEqualTo(3400);
    }

    [Test]
    public async Task Preview_RejectedRamp_IsRetriedRatherThanRemembered()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ApplyResults.Enqueue(false);

        // Act
        fixture.Controller.Preview(4000, 80);
        fixture.Controller.Preview(4000, 80);

        // Assert
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(4000d, 80d), (4000d, 80d)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Preview_DuringFade_StopsOldTimerAndCancelReturnsToSavedTarget()
    {
        // Arrange
        using var fixture = new ControllerFixture(1000);
        fixture.Controller.UpdateSchedule(false);
        var fade = fixture.Runtime.Timers[^1];
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(500);
        fade.Fire();

        // Act
        fixture.Controller.Preview(4200, 90);
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(1000);
        fade.Fire();
        fixture.Controller.CancelPreview();

        // Assert
        await Assert.That(fade.IsRunning).IsFalse();
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(4950d, 87.5d), (4200d, 90d), (3400d, 75d)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Toggle_DuringPreview_EndsPreviewAndFollowsLogicalTintState()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.UpdateSchedule(true);
        fixture.Controller.Preview(4200, 90);

        // Act
        fixture.Controller.Toggle();
        fixture.Controller.CancelPreview();
        fixture.Controller.UpdateSchedule(false);

        // Assert
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(3400d, 75d), (4200d, 90d), (6500d, 100d)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Toggle_DuringFade_StartsReverseFadeFromLastAppliedValues()
    {
        // Arrange
        using var fixture = new ControllerFixture(1000);
        fixture.Controller.UpdateSchedule(false);
        var firstFade = fixture.Runtime.Timers[^1];
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(500);
        firstFade.Fire();

        // Act
        fixture.Controller.Toggle();
        var reverseFade = fixture.Runtime.Timers[^1];
        firstFade.Fire();
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(1000);
        reverseFade.Fire();

        var intermediateStates = fixture.Gamma.Applied.ToArray();
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(1500);
        reverseFade.Fire();

        // Assert
        await Assert.That(firstFade.IsRunning).IsFalse();
        await Assert.That(intermediateStates).IsEquivalentTo([(4950d, 87.5d), (5725d, 93.75d)], CollectionOrdering.Matching);
        await Assert.That(reverseFade.IsRunning).IsFalse();
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo((6500d, 100d));
    }

    [Test]
    public async Task UpdateSchedule_ManualOverride_ExpiresAtNextBoundary()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Runtime.Now = new DateTime(2026, 9, 4, 20, 0, 0, DateTimeKind.Local);
        fixture.Controller.UpdateSchedule(false);

        // Act
        fixture.Controller.Toggle();
        fixture.Controller.UpdateSchedule(false);
        fixture.Runtime.Now = fixture.Runtime.Now.AddHours(1);
        fixture.Controller.UpdateSchedule(false);
        fixture.Runtime.Now = fixture.Runtime.Now.AddHours(10);
        fixture.Controller.UpdateSchedule(false);

        // Assert
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(3400d, 75d), (6500d, 100d)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task SaveSettings_PreviewActive_PersistsNormalizedSettingsBeforeApplyAndStartup()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.Preview(4200, 90);
        fixture.Events.Clear();
        var settings = new AppSettings
        {
            Temperature = 100,
            Brightness = 80,
            Mode = ScheduleMode.Custom,
            FadeMs = 0,
        };

        // Act
        var warning = fixture.Controller.SaveSettings(settings, true);
        fixture.Controller.CancelPreview();

        // Assert
        await Assert.That(warning).IsNull();
        await Assert.That(fixture.Events).IsEquivalentTo(["save", "apply", "startup:True"], CollectionOrdering.Matching);
        await Assert.That(fixture.Runtime.Saved).IsNotNull();
        await Assert.That(fixture.Runtime.Saved.Temperature).IsEqualTo(3400);
        await Assert.That(fixture.Controller.CurrentSettings).IsEquivalentTo(fixture.Runtime.Saved);
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo((3400d, 80d));
    }

    [Test]
    public async Task SaveSettings_SaveFails_PreservesPreviewAndPreviouslySavedConfiguration()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.Preview(4200, 90);
        fixture.Runtime.SaveException = new IOException("disk full");
        fixture.Events.Clear();

        // Act
        var exception = await Assert.That(() => fixture.Controller.SaveSettings(new AppSettings { Temperature = 5000 }, true))
            .ThrowsExactly<IOException>();
        fixture.Controller.UpdateSchedule(true);
        var eventsAfterFailedSave = fixture.Events.ToArray();
        fixture.Controller.CancelPreview();

        // Assert
        await Assert.That(exception?.Message).IsEqualTo("disk full");
        await Assert.That(eventsAfterFailedSave).IsEquivalentTo(["save"]);
        await Assert.That(fixture.Controller.CurrentSettings.Temperature).IsEqualTo(3400);
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo((3400d, 75d));
    }

    [Test]
    public async Task SaveSettings_StartupFails_ReturnsWarningAfterSavedStateIsApplied()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Runtime.StartupException = new UnauthorizedAccessException("denied");

        // Act
        var warning = fixture.Controller.SaveSettings(
            new AppSettings
            {
                Temperature = 5000,
                Mode = ScheduleMode.Custom,
                FadeMs = 0,
            },
            true);

        // Assert
        await Assert.That(warning).Contains("Settings were saved");
        await Assert.That(warning).Contains("denied");
        await Assert.That(fixture.Events).IsEquivalentTo(["save", "apply", "startup:True"], CollectionOrdering.Matching);
        await Assert.That(fixture.Controller.CurrentSettings.Temperature).IsEqualTo(5000);
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(5000d, 100d)]);
    }

    [Test]
    public async Task SaveSettings_ManualOverrideActive_ClearsOverrideAndReturnsIndependentSettings()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.UpdateSchedule(true);
        fixture.Controller.Toggle();
        var settings = fixture.Controller.CurrentSettings;

        // Act
        fixture.Controller.SaveSettings(settings, false);

        // Assert
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo((3400d, 75d));
        await Assert.That(fixture.Controller.CurrentSettings).IsNotSameReferenceAs(settings);
        await Assert.That(fixture.Controller.CurrentSettings).IsNotSameReferenceAs(fixture.Controller.CurrentSettings);
    }

    [Test]
    public async Task SaveSettings_UnrelatedStartupFailure_PropagatesAfterPersistingAndApplying()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Runtime.StartupException = new NotSupportedException("unrelated");

        // Act
        Action save = () => fixture.Controller.SaveSettings(fixture.Controller.CurrentSettings, false);

        // Assert
        await Assert.That(save).Throws<NotSupportedException>().WithMessage("unrelated", StringComparison.OrdinalIgnoreCase);
        await Assert.That(fixture.Events).IsEquivalentTo(["save", "apply", "startup:False"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(PowerModes.Resume, 1)]
    [Arguments(PowerModes.Suspend, 0)]
    [Arguments(PowerModes.StatusChange, 0)]
    public async Task OnPowerModeChanged_OnlyResume_PostsReapply(PowerModes mode, int expectedPosts)
    {
        // Arrange
        using var fixture = new ControllerFixture();

        // Act
        fixture.Controller.OnPowerModeChanged(fixture, new PowerModeChangedEventArgs(mode));

        // Assert
        await Assert.That(fixture.Runtime.Posted).Count().IsEqualTo(expectedPosts);
        await Assert.That(fixture.Gamma.Applied).IsEmpty();
    }

    [Test]
    [Arguments(SessionSwitchReason.SessionUnlock, 1)]
    [Arguments(SessionSwitchReason.SessionLock, 0)]
    [Arguments(SessionSwitchReason.SessionLogon, 0)]
    public async Task OnSessionSwitch_OnlyUnlock_PostsReapply(SessionSwitchReason reason, int expectedPosts)
    {
        // Arrange
        using var fixture = new ControllerFixture();

        // Act
        fixture.Controller.OnSessionSwitch(fixture, new SessionSwitchEventArgs(reason));

        // Assert
        await Assert.That(fixture.Runtime.Posted).Count().IsEqualTo(expectedPosts);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ReapplyDisplays_RepeatedNotifications_DebouncesAndRestoresPreviewOrScheduledState(bool preview)
    {
        // Arrange
        using var fixture = new ControllerFixture();
        if (preview)
        {
            fixture.Controller.Preview(4200, 90);
        }

        fixture.Events.Clear();

        // Act
        fixture.Controller.OnPowerModeChanged(fixture, new PowerModeChangedEventArgs(PowerModes.Resume));
        fixture.Controller.OnPowerModeChanged(fixture, new PowerModeChangedEventArgs(PowerModes.Resume));
        fixture.Runtime.DrainPosted();
        var reapply = fixture.Runtime.Timers[2];

        var eventsBeforeTick = fixture.Events.ToArray();
        reapply.Fire();

        // Assert
        await Assert.That(reapply.StartCount).IsEqualTo(2);
        await Assert.That(reapply.Interval).IsEqualTo(TimeSpan.FromMilliseconds(1200));
        await Assert.That(eventsBeforeTick).IsEmpty();
        await Assert.That(fixture.Events).IsEquivalentTo(["open", "apply"], CollectionOrdering.Matching);
        await Assert.That(reapply.IsRunning).IsFalse();
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo(preview ? (4200d, 90d) : (3400d, 75d));
    }

    [Test]
    public async Task ReapplyDisplays_QueuedBeforeExit_DoesNotRestartTimerAfterShutdown()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.OnPowerModeChanged(fixture, new PowerModeChangedEventArgs(PowerModes.Resume));

        // Act
        fixture.Controller.Exit();
        fixture.Runtime.DrainPosted();
        fixture.Controller.OnPowerModeChanged(fixture, new PowerModeChangedEventArgs(PowerModes.Resume));

        // Assert
        await Assert.That(fixture.Runtime.Timers).All(static timer => !timer.IsRunning);
        await Assert.That(fixture.Runtime.Timers[2].StartCount).IsEqualTo(0);
        await Assert.That(fixture.Runtime.Posted).IsEmpty();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ReapplyDisplays_DisplayOpenFails_RetriesWithoutAnotherNotification(bool preview)
    {
        // Arrange
        using var fixture = new ControllerFixture();
        if (preview)
        {
            fixture.Controller.Preview(4200, 90);
        }

        fixture.Events.Clear();
        fixture.Gamma.OpenException = new System.ComponentModel.Win32Exception("display unavailable");

        // Act
        fixture.Controller.OnPowerModeChanged(fixture, new PowerModeChangedEventArgs(PowerModes.Resume));
        fixture.Runtime.DrainPosted();
        fixture.Runtime.Timers[2].Fire();

        var eventsAfterFailure = fixture.Events.ToArray();
        var timerRunningAfterFailure = fixture.Runtime.Timers[2].IsRunning;
        fixture.Runtime.Timers[2].Fire();
        fixture.Gamma.OpenException = null;
        fixture.Runtime.Timers[2].Fire();

        // Assert
        await Assert.That(eventsAfterFailure).IsEquivalentTo(["open"]);
        await Assert.That(timerRunningAfterFailure).IsTrue();
        await Assert.That(fixture.Events).IsEquivalentTo(["open", "open", "open", "apply"], CollectionOrdering.Matching);
        await Assert.That(fixture.Runtime.Timers[2].IsRunning).IsFalse();
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo(preview ? (4200d, 90d) : (3400d, 75d));
    }

    [Test]
    public async Task RepairGammaDrift_TintStates_OnlyRepairsActiveStableTint()
    {
        // Arrange
        using var fixture = new ControllerFixture(1000);
        var drift = fixture.Runtime.Timers[1];
        drift.Start();

        // Act
        drift.Fire();
        fixture.Controller.UpdateSchedule(false);
        drift.Fire();
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(1000);
        fixture.Runtime.Timers[^1].Fire();
        drift.Fire();
        fixture.Controller.Preview(4200, 90);
        drift.Fire();
        fixture.Controller.CancelPreview();
        drift.Fire();
        fixture.Controller.Exit();
        drift.Fire();

        // Assert
        await Assert.That(fixture.Events.Count(static entry => entry == "repair")).IsEqualTo(2);
    }

    [Test]
    public async Task RepairGammaDrift_RecognizedFailure_IsRecoverableButUnrelatedFailurePropagates()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.UpdateSchedule(true);
        var drift = fixture.Runtime.Timers[1];
        drift.Start();
        fixture.Gamma.RepairException = new System.ComponentModel.Win32Exception();

        // Act
        drift.Fire();
        fixture.Gamma.RepairException = null;
        drift.Fire();
        fixture.Gamma.RepairException = new IOException("unrelated");
        var repair = drift.Fire;

        // Assert
        await Assert.That(repair).Throws<IOException>().WithMessage("unrelated", StringComparison.OrdinalIgnoreCase);
        await Assert.That(fixture.Events.Count(static entry => entry == "repair")).IsEqualTo(2);
    }

    [Test]
    public async Task RepairGammaDrift_RepairRejected_ShowsErrorAndRetriesUntilApplySucceeds()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.UpdateSchedule(true);
        var drift = fixture.Runtime.Timers[1];
        fixture.Gamma.RepairResult = false;
        fixture.Events.Clear();

        // Act
        drift.Fire();
        var afterRejection = fixture.Controller.GammaError;
        drift.Fire();

        // Assert
        await Assert.That(afterRejection).IsEqualTo("The display driver rejected the requested gamma ramp.");
        await Assert.That(fixture.Events).IsEquivalentTo(["repair", "apply"], CollectionOrdering.Matching);
        await Assert.That(fixture.Controller.GammaError).IsNull();
    }

    [Test]
    public async Task RepairGammaDrift_PreviewRejected_RetriesPreviewValuesAndStopsMonitoring()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        var drift = fixture.Runtime.Timers[1];
        fixture.Gamma.ApplyResults.Enqueue(false);
        fixture.Controller.Preview(4000, 80);
        var afterRejection = fixture.Controller.GammaError;

        // Act
        drift.Fire();

        // Assert
        await Assert.That(afterRejection).IsNotNull();
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(4000d, 80d), (4000d, 80d)], CollectionOrdering.Matching);
        await Assert.That(fixture.Controller.GammaError).IsNull();
        await Assert.That(drift.IsRunning).IsFalse();
    }

    [Test]
    public async Task RepairGammaDrift_RepairThrows_RetriesApplyAndClearsError()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.UpdateSchedule(true);
        var drift = fixture.Runtime.Timers[1];
        fixture.Gamma.RepairException = new System.ComponentModel.Win32Exception("display lost");
        fixture.Events.Clear();

        // Act
        drift.Fire();
        var afterFailure = fixture.Controller.GammaError;
        fixture.Gamma.RepairException = null;
        drift.Fire();

        // Assert
        await Assert.That(afterFailure).IsEqualTo("display lost");
        await Assert.That(fixture.Events).IsEquivalentTo(["repair", "apply"], CollectionOrdering.Matching);
        await Assert.That(fixture.Controller.GammaError).IsNull();
    }

    [Test]
    public async Task ApplyGamma_RecognizedDisplayException_StopsFadeWithoutAdvancingRememberedState()
    {
        // Arrange
        using var fixture = new ControllerFixture(1000);
        fixture.Controller.UpdateSchedule(false);
        var fade = fixture.Runtime.Timers[^1];
        fixture.Gamma.ApplyException = new System.ComponentModel.Win32Exception("display unavailable");
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(500);

        // Act
        fade.Fire();

        var timerRunningAfterFailure = fade.IsRunning;
        fixture.Gamma.ApplyException = null;
        fixture.Controller.Preview(6500, 100);

        // Assert
        await Assert.That(timerRunningAfterFailure).IsFalse();
        await Assert.That(fixture.Gamma.Applied).HasSingleItem();
    }

    [Test]
    public async Task Preview_UnrelatedException_Propagates()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ApplyException = new IOException("unrelated");

        // Act
        var preview = () => fixture.Controller.Preview(4200, 90);

        // Assert
        await Assert.That(preview).Throws<IOException>().WithMessage("unrelated", StringComparison.OrdinalIgnoreCase);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Exit_ResetFails_UsesFallbackBeforeShutdownAndDisposesOnce(bool throws)
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ResetResult = false;
        if (throws)
        {
            fixture.Gamma.ResetException = new System.ComponentModel.Win32Exception();
        }

        // Act
        fixture.Controller.Exit();
        fixture.Controller.Exit();
        fixture.Controller.Dispose();
        fixture.Controller.Dispose();
        fixture.Controller.Toggle();
        fixture.Controller.Preview(4200, 90);
        fixture.Controller.CancelPreview();

        // Assert
        await Assert.That(fixture.Events).IsEquivalentTo(["reset", "reset-all", "shutdown", "dispose"], CollectionOrdering.Matching);
        await Assert.That(fixture.Runtime.Timers).All(static timer => !timer.IsRunning);
    }

    [Test]
    public async Task Dispose_WithoutExit_ResetsBeforeReleasingGamma()
    {
        // Arrange
        using var fixture = new ControllerFixture();

        // Act
        fixture.Controller.Dispose();
        fixture.Controller.Dispose();

        // Assert
        await Assert.That(fixture.Events).IsEquivalentTo(["reset", "dispose"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task OnSessionEnding_OnOrOffDispatcher_ResetsSynchronouslyWithoutShutdown(bool hasAccess)
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Runtime.HasAccess = hasAccess;
        string[] expected = hasAccess ? ["reset", "dispose"] : ["invoke", "reset", "dispose"];

        // Act
        fixture.Controller.OnSessionEnding(fixture, new SessionEndingEventArgs(SessionEndReasons.Logoff));
        fixture.Controller.Dispose();

        // Assert
        await Assert.That(fixture.Events).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task OnSessionEnding_UnavailableDispatcher_FallsBackToIndependentReset()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Runtime.HasAccess = false;
        fixture.Runtime.InvokeException = new InvalidOperationException("dispatcher stopped");

        // Act
        fixture.Controller.OnSessionEnding(fixture, new SessionEndingEventArgs(SessionEndReasons.SystemShutdown));

        // Assert
        await Assert.That(fixture.Events).IsEquivalentTo(["invoke", "reset-all"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Exit_UnrelatedResetFailure_PropagatesWithoutShutdownOrFallback()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ResetException = new IOException("unrelated");

        // Act
        var exit = fixture.Controller.Exit;

        // Assert
        await Assert.That(exit).Throws<IOException>().WithMessage("unrelated", StringComparison.OrdinalIgnoreCase);
        await Assert.That(fixture.Events).IsEquivalentTo(["reset"]);
    }

    [Test]
    public async Task OnSessionEnding_StopsTimersAndIgnoresLaterBackgroundWork()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Controller.UpdateSchedule(true);
        var drift = fixture.Runtime.Timers[1];
        fixture.Controller.OnSessionEnding(fixture, new SessionEndingEventArgs(SessionEndReasons.Logoff));
        var timersRunning = fixture.Runtime.Timers.Select(static timer => timer.IsRunning).ToArray();
        fixture.Events.Clear();

        // Act
        fixture.Controller.UpdateSchedule(true);
        fixture.Controller.Toggle();
        fixture.Controller.OnPowerModeChanged(fixture, new PowerModeChangedEventArgs(PowerModes.Resume));
        fixture.Controller.OnTimeChanged(fixture, EventArgs.Empty);
        fixture.Runtime.DrainPosted();
        drift.Start();
        drift.Fire();

        // Assert
        await Assert.That(timersRunning).All(static running => !running);
        await Assert.That(fixture.Events).IsEmpty();
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(3400d, 75d)]);
    }

    [Test]
    public async Task Exit_FallbackResetThrowsDisplayException_StillShutsDown()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ResetResult = false;
        fixture.Gamma.ResetAllException = new System.ComponentModel.Win32Exception("no displays");

        // Act
        fixture.Controller.Exit();

        // Assert
        await Assert.That(fixture.Events).IsEquivalentTo(["reset", "reset-all", "shutdown"], CollectionOrdering.Matching);
        await Assert.That(fixture.Controller.NeutralRestoreFailed).IsFalse();
    }

    [Test]
    [Arguments(true, false)]
    [Arguments(false, true)]
    public async Task Exit_ResetFallback_ReportsWhetherTheWatchdogMustRetry(bool fallbackRestored, bool expectedFailed)
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ResetResult = false;
        fixture.Gamma.ResetAllResult = fallbackRestored;

        // Act
        fixture.Controller.Exit();

        // Assert
        await Assert.That(fixture.Controller.NeutralRestoreFailed).IsEqualTo(expectedFailed);
    }

    [Test]
    public async Task OnSessionEnding_UnavailableDispatcherAndResetAllThrows_DoesNotPropagate()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Runtime.HasAccess = false;
        fixture.Runtime.InvokeException = new InvalidOperationException("dispatcher stopped");
        fixture.Gamma.ResetAllException = new System.ComponentModel.Win32Exception("no displays");

        // Act
        var sessionEnding = () => fixture.Controller.OnSessionEnding(
            fixture,
            new SessionEndingEventArgs(SessionEndReasons.Logoff));

        // Assert
        await Assert.That(sessionEnding).ThrowsNothing();
        await Assert.That(fixture.Events).IsEquivalentTo(["invoke", "reset-all"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task OnTimeChanged_RefreshesTimeZoneBeforeReevaluatingSchedule()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Runtime.Now = new DateTime(2026, 9, 4, 12, 0, 0, DateTimeKind.Local);
        fixture.Controller.UpdateSchedule(true);
        fixture.Events.Clear();
        fixture.Runtime.Now = new DateTime(2026, 9, 4, 22, 0, 0, DateTimeKind.Local);

        // Act
        fixture.Controller.OnTimeChanged(fixture, EventArgs.Empty);
        var eventsBeforeDispatch = fixture.Events.ToArray();
        fixture.Runtime.DrainPosted();

        // Assert
        await Assert.That(eventsBeforeDispatch).IsEmpty();
        await Assert.That(fixture.Events).IsEquivalentTo(["refresh-tz", "apply"], CollectionOrdering.Matching);
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo((3400d, 75d));
    }

    [Test]
    public async Task RepairGammaDrift_PreviousWriteRejected_RetriesTargetInsteadOfRepairing()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ApplyResults.Enqueue(false);
        fixture.Controller.UpdateSchedule(true);
        var drift = fixture.Runtime.Timers[1];
        fixture.Events.Clear();

        // Act
        drift.Fire();
        drift.Fire();

        // Assert
        await Assert.That(fixture.Events).IsEquivalentTo(["apply", "repair"], CollectionOrdering.Matching);
        await Assert.That(fixture.Gamma.Applied).IsEquivalentTo([(3400d, 75d), (3400d, 75d)], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(false, true)]
    [Arguments(true, true)]
    public async Task ReapplyDisplays_AllHandlesUnavailable_RetryRestoresActiveRamp(bool preview, bool on)
    {
        // Arrange
        var events = new List<string>();
        var runtime = new FakeRuntime(events);
        var devices = new FakeDevices();
        using var controller = new AppController(
            () => new GammaService(devices),
            runtime,
            () => { },
            new AppSettings
            {
                Mode = ScheduleMode.Custom,
                FadeMs = 0,
            });
        controller.UpdateSchedule(true);
        if (!on)
        {
            controller.Toggle();
        }

        if (preview)
        {
            controller.Preview(4200, 80);
        }

        var expected = (ushort[])devices.CurrentRamps["first"].Clone();
        devices.CurrentRamps.Clear();
        devices.OpenResults.Enqueue(0);
        devices.OpenResults.Enqueue(0);
        controller.OnPowerModeChanged(runtime, new PowerModeChangedEventArgs(PowerModes.Resume));
        runtime.DrainPosted();

        // Act
        runtime.Timers[2].Fire();
        var retryPending = runtime.Timers[2].IsRunning;
        runtime.Timers[2].Fire();

        // Assert
        await Assert.That(retryPending).IsTrue();
        await Assert.That(runtime.Timers[2].IsRunning).IsFalse();
        await Assert.That(devices.OpenCount).IsEqualTo(6);
        await Assert.That(devices.CurrentRamps).Count().IsEqualTo(2);
        await Assert.That(devices.CurrentRamps.Values).All().Satisfy(ramp => ramp.IsEquivalentTo(expected, CollectionOrdering.Matching));
    }

    [Test]
    public async Task Toggle_PartialEnableAndDisableFailures_RetriesUntilEveryDisplayIsNeutral()
    {
        // Arrange
        var events = new List<string>();
        var runtime = new FakeRuntime(events);
        var devices = new FakeDevices();
        using var controller = new AppController(
            () => new GammaService(devices),
            runtime,
            () => { },
            new AppSettings
            {
                Mode = ScheduleMode.Custom,
                FadeMs = 0,
            });
        var neutral = GammaRampBuilder.Build(1, 1, 1, 1, true);
        foreach (var result in new[] { false, false, true, false, false, true })
        {
            devices.WriteResults.Enqueue(result);
        }

        controller.UpdateSchedule(true);
        var tintedRamp = (ushort[])devices.CurrentRamps["second"].Clone();
        foreach (var result in new[] { true, false, false, true, false, false })
        {
            devices.WriteResults.Enqueue(result);
        }

        // Act
        controller.Toggle();
        var retryPending = runtime.Timers[1].IsRunning;
        var rampAfterFailedDisable = devices.CurrentRamps["second"];
        for (var index = 0; index < 8; index++)
        {
            devices.WriteResults.Enqueue(false);
        }

        runtime.Timers[1].Fire();
        var retryPendingAfterSecondFailure = runtime.Timers[1].IsRunning;
        runtime.Timers[1].Fire();
        var writesAfterRecovery = devices.Writes.Count;
        runtime.Timers[1].Fire();
        controller.UpdateSchedule(false);

        // Assert
        await Assert.That(tintedRamp).IsNotEquivalentTo(neutral, CollectionOrdering.Matching);
        await Assert.That(rampAfterFailedDisable).IsEquivalentTo(tintedRamp, CollectionOrdering.Matching);
        await Assert.That(retryPending).IsTrue();
        await Assert.That(retryPendingAfterSecondFailure).IsTrue();
        await Assert.That(runtime.Timers[1].IsRunning).IsFalse();
        await Assert.That(devices.CurrentRamps).Count().IsEqualTo(2);
        await Assert.That(devices.CurrentRamps.Values).All().Satisfy(ramp => ramp.IsEquivalentTo(neutral, CollectionOrdering.Matching));
        await Assert.That(devices.Writes).Count().IsEqualTo(writesAfterRecovery);
    }

    [Test]
    public async Task DriftMonitoring_RunsOnlyWhileTintIsOn()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        var drift = fixture.Runtime.Timers[1];
        var runningInitially = drift.IsRunning;

        // Act
        fixture.Controller.UpdateSchedule(true);
        var runningWhileOn = drift.IsRunning;
        fixture.Controller.Toggle();

        // Assert
        await Assert.That(runningInitially).IsFalse();
        await Assert.That(runningWhileOn).IsTrue();
        await Assert.That(drift.IsRunning).IsFalse();
    }

    [Test]
    public async Task GammaError_RejectedThenSuccessfulApply_IsSetThenCleared()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        var changes = 0;
        fixture.Controller.GammaErrorChanged += (_, _) => changes++;
        fixture.Gamma.ApplyResults.Enqueue(false);

        // Act
        fixture.Controller.Preview(4000, 80);
        var afterRejection = fixture.Controller.GammaError;
        fixture.Controller.Preview(4200, 80);

        // Assert
        await Assert.That(afterRejection).IsEqualTo("The display driver rejected the requested gamma ramp.");
        await Assert.That(fixture.Controller.GammaError).IsNull();
        await Assert.That(changes).IsEqualTo(2);
    }

    [Test]
    public async Task GammaError_SameRejectionAfterRecovery_IsShownAgain()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ApplyResults.Enqueue(false);
        fixture.Gamma.ApplyResults.Enqueue(true);
        fixture.Gamma.ApplyResults.Enqueue(false);

        // Act
        fixture.Controller.Preview(4000, 80);
        fixture.Controller.Preview(4200, 80);
        fixture.Controller.Preview(4400, 80);

        // Assert
        await Assert.That(fixture.Controller.GammaError).IsEqualTo("The display driver rejected the requested gamma ramp.");
    }

    [Test]
    public async Task GammaError_ApplyThrowsDisplayException_ExposesTheMessage()
    {
        // Arrange
        using var fixture = new ControllerFixture();
        fixture.Gamma.ApplyException = new System.ComponentModel.Win32Exception("Display unavailable");

        // Act
        fixture.Controller.Preview(4000, 80);

        // Assert
        await Assert.That(fixture.Controller.GammaError).IsEqualTo("Display unavailable");
    }

    [Test]
    public async Task ApplyGamma_RejectedDuringFade_StopsFade()
    {
        // Arrange
        using var fixture = new ControllerFixture(1000);
        fixture.Controller.UpdateSchedule(false);
        var fade = fixture.Runtime.Timers[^1];
        fixture.Gamma.ApplyResults.Enqueue(false);
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(500);

        // Act
        fade.Fire();

        // Assert
        await Assert.That(fade.IsRunning).IsFalse();
        await Assert.That(fixture.Gamma.Applied).HasSingleItem();
    }

    [Test]
    public async Task RepairGammaDrift_FadeOffRejected_RetriesNeutralThenStopsMonitoring()
    {
        // Arrange
        using var fixture = new ControllerFixture(1000);
        fixture.Controller.UpdateSchedule(true);
        var drift = fixture.Runtime.Timers[1];
        fixture.Controller.Toggle();
        var fade = fixture.Runtime.Timers[^1];
        var runningDuringFade = drift.IsRunning;
        fixture.Gamma.ApplyResults.Enqueue(false);
        fixture.Runtime.Elapsed = TimeSpan.FromMilliseconds(500);
        fade.Fire();
        var runningAfterRejection = drift.IsRunning;
        fixture.Events.Clear();

        // Act
        drift.Fire();

        // Assert
        await Assert.That(runningDuringFade).IsFalse();
        await Assert.That(runningAfterRejection).IsTrue();
        await Assert.That(fixture.Events).IsEquivalentTo(["apply"]);
        await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo((6500d, 100d));
        await Assert.That(drift.IsRunning).IsFalse();
    }

    internal sealed class ControllerFixture : IDisposable
    {
        public ControllerFixture(int fadeMilliseconds = 0)
        {
            Gamma = new FakeGamma(Events);
            Runtime = new FakeRuntime(Events);
            Controller = new AppController(
                () => Gamma,
                Runtime,
                () => Events.Add("shutdown"),
                new AppSettings
                {
                    Temperature = 3400,
                    Brightness = 75,
                    Mode = ScheduleMode.Custom,
                    FadeMs = fadeMilliseconds,
                });
        }

        public List<string> Events { get; } = [];

        public FakeGamma Gamma { get; }

        public FakeRuntime Runtime { get; }

        public AppController Controller { get; }

        public void Dispose()
        {
            Controller.Dispose();
            Gamma.Dispose();
        }
    }

    internal sealed class FakeGamma(List<string> events) : IGammaService
    {
        private bool _disposed;

        public List<(double Kelvin, double Brightness)> Applied { get; } = [];

        public Queue<bool> ApplyResults { get; } = new();

        public Exception? ApplyException { get; set; }

        public Exception? ResetException { get; set; }

        public Exception? OpenException { get; set; }

        public Exception? RepairException { get; set; }

        public Exception? ResetAllException { get; set; }

        public bool ResetResult { get; set; } = true;

        public bool RepairResult { get; set; } = true;

        public bool ResetAllResult { get; set; } = true;

        public void OpenDisplays()
        {
            events.Add("open");
            if (OpenException is not null)
            {
                throw OpenException;
            }
        }

        public bool Apply(double kelvin, double brightnessPercent)
        {
            events.Add("apply");
            Applied.Add((kelvin, brightnessPercent));
            if (ApplyException is not null)
            {
                throw ApplyException;
            }

            return !ApplyResults.TryDequeue(out var result) || result;
        }

        public bool Reset()
        {
            events.Add("reset");
            if (ResetException is not null)
            {
                throw ResetException;
            }

            return ResetResult;
        }

        public bool RepairDrift()
        {
            events.Add("repair");
            if (RepairException is not null)
            {
                throw RepairException;
            }

            return RepairResult;
        }

        public bool ResetAll()
        {
            events.Add("reset-all");
            if (ResetAllException is not null)
            {
                throw ResetAllException;
            }

            return ResetAllResult;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                events.Add("dispose");
                _disposed = true;
            }
        }
    }

    internal sealed class FakeRuntime(List<string> events) : IAppControllerRuntime
    {
        public DateTime Now { get; set; } = new(2026, 9, 4, 22, 0, 0, DateTimeKind.Local);

        public bool IsStartupEnabled => false;

        public TimeSpan Elapsed { get; set; }

        public List<FakeTimer> Timers { get; } = [];

        public Queue<Action> Posted { get; } = new();

        public AppSettings? Saved { get; private set; }

        public Exception? SaveException { get; set; }

        public Exception? StartupException { get; set; }

        public Exception? InvokeException { get; set; }

        public bool HasAccess { get; set; } = true;

        public long GetTimestamp()
        {
            return Elapsed.Ticks;
        }

        public TimeSpan GetElapsedTime(long timestamp)
        {
            return Elapsed - TimeSpan.FromTicks(timestamp);
        }

        public SettingsLoadResult LoadSettings()
        {
            throw new NotSupportedException("Tests must not initialize live UI.");
        }

        public void SaveSettings(AppSettings settings)
        {
            events.Add("save");
            if (SaveException is not null)
            {
                throw SaveException;
            }

            Saved = settings;
        }

        public void SetStartupEnabled(bool enabled)
        {
            events.Add($"startup:{enabled}");
            if (StartupException is not null)
            {
                throw StartupException;
            }
        }

        public IControllerTimer CreateTimer(TimeSpan interval, EventHandler handler)
        {
            var timer = new FakeTimer(interval, handler);
            Timers.Add(timer);
            return timer;
        }

        public void Post(Action action)
        {
            Posted.Enqueue(action);
        }

        public bool CheckAccess()
        {
            return HasAccess;
        }

        public void Invoke(Action action)
        {
            events.Add("invoke");
            if (InvokeException is not null)
            {
                throw InvokeException;
            }

            action();
        }

        public void DrainPosted()
        {
            while (Posted.TryDequeue(out var action))
            {
                action();
            }
        }

        public void RefreshTimeZone()
        {
            events.Add("refresh-tz");
        }
    }

    internal sealed class FakeTimer(TimeSpan interval, EventHandler handler) : IControllerTimer
    {
        public TimeSpan Interval { get; } = interval;

        public bool IsRunning { get; private set; }

        public int StartCount { get; private set; }

        public void Start()
        {
            StartCount++;
            IsRunning = true;
        }

        public void Stop()
        {
            IsRunning = false;
        }

        public void Fire()
        {
            if (IsRunning)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
