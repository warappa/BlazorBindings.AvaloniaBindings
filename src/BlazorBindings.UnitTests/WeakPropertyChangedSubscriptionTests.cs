using System.Runtime.CompilerServices;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.UnitTests.Components.Hosted;

namespace BlazorBindings.UnitTests;

public class WeakPropertyChangedSubscriptionTests
{
    private sealed class Target
    {
        public int Calls { get; set; }
    }

    [Test]
    public void NotifiesTarget()
    {
        var source = new TestViewModel("a");
        var target = new Target();
        using var subscription = new WeakPropertyChangedSubscription<Target>(source, target, static t => t.Calls++);

        source.Title = "b";

        Assert.That(target.Calls, Is.EqualTo(1));
    }

    [Test]
    public void DisposeUnsubscribes()
    {
        var source = new TestViewModel("a");
        var target = new Target();
        var subscription = new WeakPropertyChangedSubscription<Target>(source, target, static t => t.Calls++);

        subscription.Dispose();
        source.Title = "b";

        Assert.That(target.Calls, Is.Zero);
        Assert.That(source.HasSubscribers, Is.False);
    }

    [Test]
    public void SourceDoesNotKeepTargetAlive()
    {
        var source = new TestViewModel("a");
        var targetReference = Subscribe(source);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(targetReference.TryGetTarget(out _), Is.False, "the target was collected while subscribed");

        // The next event finds the target gone and unsubscribes.
        source.Title = "b";
        Assert.That(source.HasSubscribers, Is.False);
    }

    // Not inlined, so no local of this method keeps the target alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Target> Subscribe(TestViewModel source)
    {
        var target = new Target();
        _ = new WeakPropertyChangedSubscription<Target>(source, target, static t => t.Calls++);
        return new WeakReference<Target>(target);
    }
}
