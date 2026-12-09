using Avalonia;
using Avalonia.Threading;
using System.Collections.Concurrent;

namespace NightEmber.Tests.Unit;

internal sealed class AvaloniaTestHelperTests
{
    [Test]
    public async Task RunAsync_ConcurrentActions_RunOneAtATimeOnTheUiThreadWithSeparateApplications()
    {
        // Arrange
        const int actionCount = 4;
        var running = 0;
        var results = new ConcurrentQueue<(bool Overlapped, bool StayedOnUiThread, Application? Application)>();

        // Act
        await Task.WhenAll(
            Enumerable
                .Range(0, actionCount)
                .Select(_ => AvaloniaTestHelper.RunAsync(async () =>
                {
                    var overlapped = Interlocked.Increment(ref running) != 1;
                    var onUiThread = Dispatcher.UIThread.CheckAccess();
                    var application = Application.Current;
                    await Task.Yield();
                    var stayedOnUiThread = onUiThread &&
                        Dispatcher.UIThread.CheckAccess() &&
                        ReferenceEquals(application, Application.Current);
                    results.Enqueue((overlapped, stayedOnUiThread, application));
                    Interlocked.Decrement(ref running);
                })));

        // Assert
        await Assert.That(results).All(static result => !result.Overlapped && result.StayedOnUiThread)
            .And.All(static result => result.Application != null)
            .And.Count().IsEqualTo(actionCount);
        await Assert.That(results.Select(static result => result.Application)).HasDistinctItems();
    }

    [Test]
    public async Task RunAsync_ActionThrows_PropagatesFailureAndAllowsNextAction(CancellationToken cancellationToken)
    {
        // Arrange
        var expected = new InvalidOperationException("test failure");
        var nextActionRan = false;
        var failingAction = () => AvaloniaTestHelper.RunAsync(async () =>
        {
            await Task.Yield();
            throw expected;
        });

        // Act
        var exception = await Assert.That(failingAction).ThrowsExactly<InvalidOperationException>();
        await AvaloniaTestHelper.RunAsync(() =>
        {
            nextActionRan = true;
            return Task.CompletedTask;
        }).WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        // Assert
        await Assert.That(exception).IsSameReferenceAs(expected);
        await Assert.That(nextActionRan).IsTrue();
    }

    [Test]
    public async Task FlushDispatcher_QueuedBackgroundWork_RunsBeforeReturning()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var ran = false;
            Dispatcher.UIThread.Post(() => ran = true, DispatcherPriority.Background);

            // Act
            AvaloniaTestHelper.FlushDispatcher();

            // Assert
            await Assert.That(ran).IsTrue();
        });
    }
}
