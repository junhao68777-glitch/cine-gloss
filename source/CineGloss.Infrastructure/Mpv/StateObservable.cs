using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

internal sealed class StateObservable : IObservable<PlaybackState>
{
    private readonly object gate = new();
    private readonly List<Subscription> subscriptions = [];
    private PlaybackState current = PlaybackState.Initial;
    private bool completed;
    private Exception? failure;

    public IDisposable Subscribe(IObserver<PlaybackState> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (gate)
        {
            var subscription = new Subscription(this, observer);
            if (completed)
            {
                NotifyCompletion(observer, failure);
                return subscription;
            }

            subscriptions.Add(subscription);
            try
            {
                observer.OnNext(current);
            }
            catch
            {
                subscription.Dispose();
                throw;
            }

            return subscription;
        }
    }

    public void Update(Func<PlaybackState, PlaybackState> change)
    {
        lock (gate)
        {
            var next = change(current);
            if (next == current || completed)
                return;

            current = next;
            foreach (var subscription in subscriptions.ToArray())
            {
                if (subscription.IsDisposed)
                    continue;

                try
                {
                    subscription.Observer.OnNext(next);
                }
                catch
                {
                    subscription.Dispose();
                }
            }
        }
    }

    public void Complete(Exception? error)
    {
        lock (gate)
        {
            if (completed)
                return;

            completed = true;
            failure = error;
            var remaining = subscriptions.ToArray();
            subscriptions.Clear();
            foreach (var subscription in remaining)
            {
                if (!subscription.IsDisposed)
                    NotifyCompletion(subscription.Observer, failure);
            }
        }
    }

    private static void NotifyCompletion(IObserver<PlaybackState> observer, Exception? error)
    {
        try
        {
            if (error is null)
                observer.OnCompleted();
            else
                observer.OnError(error);
        }
        catch
        {
            // One observer cannot interrupt delivery to the others.
        }
    }

    private sealed class Subscription(StateObservable owner, IObserver<PlaybackState> observer) : IDisposable
    {
        public IObserver<PlaybackState> Observer { get; } = observer;
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            lock (owner.gate)
            {
                IsDisposed = true;
                owner.subscriptions.Remove(this);
            }
        }
    }
}
