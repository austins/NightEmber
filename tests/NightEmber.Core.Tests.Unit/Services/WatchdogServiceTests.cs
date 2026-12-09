using NightEmber.Core.Services;

namespace NightEmber.Core.Tests.Unit.Services;

internal sealed class WatchdogServiceTests
{
    [Test]
    [Arguments(0, false, 0, 0)]
    [Arguments(0, true, 0, 0)]
    [Arguments(1, true, 1, 0)]
    [Arguments(1, false, 1, 1)]
    public async Task Run_WaitResult_RechecksOrderlyExitBeforeRecovery(
        int signaledHandle,
        bool orderly,
        int expectedChecks,
        int expectedResets)
    {
        // Arrange
        var checks = 0;
        var resets = 0;

        // Act
        WatchdogService.Run(
            0,
            _ => signaledHandle,
            _ =>
            {
                checks++;
                return orderly;
            },
            () => resets++);

        // Assert
        await Assert.That(checks).IsEqualTo(expectedChecks);
        await Assert.That(resets).IsEqualTo(expectedResets);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Run_ParentDisappearsDuringMonitoring_RespectsOrderlyExit(bool orderly)
    {
        // Arrange
        Exception[] failures =
        [
            new ArgumentException("parent no longer exists"),
            new InvalidOperationException(),
            new System.ComponentModel.Win32Exception(),
        ];
        var resetCounts = new List<int>();

        // Act
        foreach (var failure in failures)
        {
            var resets = 0;
            WatchdogService.Run(0, _ => throw failure, _ => orderly, () => resets++);
            resetCounts.Add(resets);
        }

        // Assert
        await Assert.That(resetCounts).All().Satisfy(resets => resets.IsEqualTo(orderly ? 0 : 1));
    }

    [Test]
    public async Task Run_OrderlySignalArrivesWithParentExit_SuppressesRecovery()
    {
        // Arrange
        var orderly = false;
        var resets = 0;

        // Act
        WatchdogService.Run(
            0,
            _ =>
            {
                orderly = true;
                return 1;
            },
            _ => orderly,
            () => resets++);

        // Assert
        await Assert.That(resets).IsEqualTo(0);
    }

    [Test]
    public async Task Run_UnrelatedMonitoringFailure_PropagatesWithoutRecovery()
    {
        // Arrange
        var resets = 0;
        var checks = 0;

        // Act
        var run = () => WatchdogService.Run(
            0,
            _ => throw new IOException("unrelated"),
            _ =>
            {
                checks++;
                return false;
            },
            () => resets++);

        // Assert
        await Assert.That(run).Throws<IOException>().WithMessage("unrelated", StringComparison.OrdinalIgnoreCase);
        await Assert.That(resets).IsEqualTo(0);
        await Assert.That(checks).IsEqualTo(0);
    }

    [Test]
    public async Task Run_UnexpectedExit_RecoveryFailurePropagates()
    {
        // Arrange
        var failure = new IOException("recovery failed");

        // Act
        var run = () => WatchdogService.Run(0, _ => 1, _ => false, () => throw failure);

        // Assert
        await Assert.That(run).Throws<IOException>().WithMessage("recovery failed", StringComparison.OrdinalIgnoreCase);
    }

    [Test]
    public async Task Run_UnexpectedExitAndNoDisplays_AttemptsRecoveryOnceWithoutThrowing()
    {
        // Arrange
        var resets = 0;

        // Act
        var run = () => WatchdogService.Run(
            0,
            _ => 1,
            _ => false,
            () =>
            {
                resets++;
                throw new System.ComponentModel.Win32Exception("no displays");
            });

        // Assert
        await Assert.That(run).ThrowsNothing();
        await Assert.That(resets).IsEqualTo(1);
    }

    [Test]
    [Arguments(new[] { "--watchdog" }, true)]
    [Arguments(new[] { "--watchdog", "1", "x" }, true)]
    [Arguments(new[] { "--watchdog-launcher", "1", "x" }, true)]
    [Arguments(new[] { "--WATCHDOG" }, false)]
    [Arguments(new[] { "--hidden" }, false)]
    [Arguments(new string[0], false)]
    public async Task IsWatchdogCommand_Arguments_MatchesOnlyExactFirstSwitch(string[] arguments, bool expected)
    {
        // Act
        var result = WatchdogService.IsWatchdogCommand(arguments);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task RunFromCommandLine_MalformedArguments_ReturnsErrorWithoutMonitoring()
    {
        // Arrange
        var runs = 0;
        var resets = 0;

        // Act
        var exitCode = WatchdogService.RunFromCommandLine(
            ["--watchdog", "not-a-pid"],
            (_, _) => runs++,
            () => resets++,
            (_, _) => runs++);

        // Assert
        await Assert.That(exitCode).IsNotEqualTo(0);
        await Assert.That(runs).IsEqualTo(0);
        await Assert.That(resets).IsEqualTo(0);
    }

    [Test]
    public async Task RunFromCommandLine_ValidArguments_MonitorsParsedProcess()
    {
        // Arrange
        const string eventName = @"Local\NightEmber.Watchdog.0123456789abcdef0123456789abcdef";
        (int ProcessId, string EventName)? monitored = null;

        // Act
        var exitCode = WatchdogService.RunFromCommandLine(
            ["--watchdog", "42", eventName],
            (processId, name) => monitored = (processId, name),
            static () => throw new InvalidOperationException("unexpected reset"),
            static (_, _) => throw new InvalidOperationException("unexpected launch"));

        // Assert
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(monitored).IsEqualTo((42, eventName));
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RunFromCommandLine_OrderlyExitEventMissing_ResetsWithoutThrowing(bool resetFails)
    {
        // Arrange
        const string eventName = @"Local\NightEmber.Watchdog.0123456789abcdef0123456789abcdef";
        var resets = 0;

        // Act
        var exitCode = WatchdogService.RunFromCommandLine(
            ["--watchdog", "42", eventName],
            static (_, _) => throw new WaitHandleCannotBeOpenedException(),
            () =>
            {
                resets++;
                if (resetFails)
                {
                    throw new System.ComponentModel.Win32Exception("no displays");
                }
            },
            static (_, _) => throw new InvalidOperationException("unexpected launch"));

        // Assert
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(resets).IsEqualTo(1);
    }

    [Test]
    [Arguments("--watchdog")]
    [Arguments("--watchdog-launcher")]
    public async Task TryParseArguments_ValidArguments_ReturnsParsedValues(string mode)
    {
        // Arrange
        const string eventName = @"Local\NightEmber.Watchdog.0123456789abcdef0123456789abcdef";
        string[] arguments = [mode, "42", eventName];

        // Act
        var result = WatchdogService.TryParseArguments(arguments, out var processId, out var parsedEventName);

        // Assert
        await Assert.That(result).IsTrue();
        await Assert.That(processId).IsEqualTo(42);
        await Assert.That(parsedEventName).IsEqualTo(eventName);
    }

    [Test]
    public async Task RunFromCommandLine_Launcher_StartsWatchdogAndExitsWithoutMonitoring()
    {
        // Arrange
        const string eventName = @"Local\NightEmber.Watchdog.0123456789abcdef0123456789abcdef";
        (int ProcessId, string EventName)? launched = null;
        var runs = 0;

        // Act
        var exitCode = WatchdogService.RunFromCommandLine(
            ["--watchdog-launcher", "42", eventName],
            (_, _) => runs++,
            static () => throw new InvalidOperationException("unexpected reset"),
            (processId, name) => launched = (processId, name));

        // Assert
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(runs).IsEqualTo(0);
        await Assert.That(launched).IsEqualTo((42, eventName));
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RunFromCommandLine_LauncherCannotStartWatchdog_ReturnsFailureWithoutReset(bool win32Failure)
    {
        // Arrange
        const string eventName = @"Local\NightEmber.Watchdog.0123456789abcdef0123456789abcdef";
        Exception failure = win32Failure
            ? new System.ComponentModel.Win32Exception("access denied")
            : new InvalidOperationException("no path");
        var resets = 0;

        // Act
        var exitCode = WatchdogService.RunFromCommandLine(
            ["--watchdog-launcher", "42", eventName],
            static (_, _) => throw new InvalidOperationException("unexpected run"),
            () => resets++,
            (_, _) => throw failure);

        // Assert
        await Assert.That(exitCode).IsNotEqualTo(0);
        await Assert.That(resets).IsEqualTo(0);
    }

    [Test]
    public async Task TryParseArguments_InvalidArguments_ReturnsFalseAndClearsOutputs()
    {
        // Arrange
        const string validEvent = @"Local\NightEmber.Watchdog.0123456789abcdef0123456789abcdef";
        string[][] invalidArguments =
        [
            [],
            ["--watchdog"],
            ["--watchdog", "42"],
            ["--watchdog", "42", validEvent, "extra"],
            ["--WATCHDOG", "42", validEvent],
            ["--watchdog-launcher", "42"],
            ["watchdog", "42", validEvent],
            ["--watchdog", "0", validEvent],
            ["--watchdog", "-1", validEvent],
            ["--watchdog", "+42", validEvent],
            ["--watchdog", " 42", validEvent],
            ["--watchdog", "not-a-number", validEvent],
            ["--watchdog", "42", @"Local\NightEmber.Other.0123456789abcdef0123456789abcdef"],
            ["--watchdog", "42", @"Local\NightEmber.Watchdog.not-a-guid"],
            ["--watchdog", "42", @"Local\NightEmber.Watchdog.01234567-89ab-cdef-0123-456789abcdef"],
        ];

        // Act
        var results = invalidArguments
            .Select(arguments =>
            {
                var result = WatchdogService.TryParseArguments(arguments, out var processId, out var eventName);
                return (Result: result, ProcessId: processId, EventName: eventName);
            })
            .ToArray();

        // Assert
        foreach (var result in results)
        {
            await Assert.That(result.Result).IsFalse();
            await Assert.That(result.ProcessId).IsEqualTo(0);
            await Assert.That(result.EventName).IsEmpty();
        }
    }

    [Test]
    public async Task IsProcessMonitoringException_KnownProcessFailures_ReturnsTrue()
    {
        // Arrange
        Exception[] exceptions =
        [
            new ArgumentException("Invalid argument."),
            new InvalidOperationException(),
            new System.ComponentModel.Win32Exception(),
        ];

        // Act
        var results = exceptions.Select(WatchdogService.IsProcessMonitoringException);

        // Assert
        await Assert.That(results).All().Satisfy(static result => result.IsTrue());
    }

    [Test]
    public async Task IsProcessMonitoringException_UnrelatedFailure_ReturnsFalse()
    {
        // Arrange
        var exception = new IOException();

        // Act
        var result = WatchdogService.IsProcessMonitoringException(exception);

        // Assert
        await Assert.That(result).IsFalse();
    }
}
