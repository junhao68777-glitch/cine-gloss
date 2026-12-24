using Android.Content;
using Android.Net;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Translation;

internal sealed class AndroidNetworkStatus : INetworkStatus, IDisposable
{
    private readonly ConnectivityManager? connectivity;
    private readonly NetworkStatusTracker tracker;
    private readonly Callback callback;
    private readonly object gate = new();
    private global::Android.Net.Network? defaultNetwork;
    private NetworkCapabilities? defaultCaps;
    private bool blocked;
    private bool disposed;

    public AndroidNetworkStatus(Context context)
    {
        connectivity = context.GetSystemService(Context.ConnectivityService) as ConnectivityManager;
        defaultNetwork = connectivity?.ActiveNetwork;
        defaultCaps = defaultNetwork is not null ? connectivity?.GetNetworkCapabilities(defaultNetwork) : null;
        tracker = new NetworkStatusTracker(Classify(defaultNetwork, defaultCaps, blocked: false));
        callback = new Callback(this);
        connectivity?.RegisterDefaultNetworkCallback(callback);
    }

    public NetworkState Current => tracker.Current;

    public event EventHandler? Changed
    {
        add => tracker.Changed += value;
        remove => tracker.Changed -= value;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }
        try { connectivity?.UnregisterNetworkCallback(callback); } catch { }
        callback.Dispose();
    }

    private void Update(Action apply)
    {
        NetworkConnection next;
        lock (gate)
        {
            if (disposed)
                return;
            apply();
            next = Classify(defaultNetwork, defaultCaps, blocked);
        }
        tracker.Report(next);
    }

    private static NetworkConnection Classify(global::Android.Net.Network? network, NetworkCapabilities? caps, bool blocked)
    {
        if (network is null || caps is null || blocked)
            return NetworkConnection.None;

        var hasWifi = caps.HasTransport(TransportType.Wifi);
        var hasEthernet = caps.HasTransport(TransportType.Ethernet);
        var hasCellular = caps.HasTransport(TransportType.Cellular);
        var hasBluetooth = caps.HasTransport(TransportType.Bluetooth);
        var hasVpn = caps.HasTransport(TransportType.Vpn);

        if (hasVpn && !hasWifi && !hasEthernet && !hasCellular && !hasBluetooth)
            return NetworkConnection.None;

        if (hasCellular && !hasWifi && !hasEthernet)
            return NetworkConnection.Cellular;

        if (hasWifi || hasEthernet || hasBluetooth)
            return NetworkConnection.Other;

        return NetworkConnection.None;
    }

    private sealed class Callback(AndroidNetworkStatus owner) : ConnectivityManager.NetworkCallback
    {
        public override void OnAvailable(global::Android.Net.Network network) =>
            owner.Update(() =>
            {
                owner.defaultNetwork = network;
                owner.defaultCaps = owner.connectivity?.GetNetworkCapabilities(network);
                owner.blocked = false;
            });

        public override void OnCapabilitiesChanged(global::Android.Net.Network network, NetworkCapabilities networkCapabilities) =>
            owner.Update(() =>
            {
                if (owner.defaultNetwork is null || owner.defaultNetwork.Equals(network))
                {
                    owner.defaultNetwork = network;
                    owner.defaultCaps = networkCapabilities;
                }
            });

        public override void OnLost(global::Android.Net.Network network) =>
            owner.Update(() =>
            {
                if (owner.defaultNetwork is not null && owner.defaultNetwork.Equals(network))
                {
                    owner.defaultNetwork = null;
                    owner.defaultCaps = null;
                    owner.blocked = false;
                }
            });

        public override void OnBlockedStatusChanged(global::Android.Net.Network network, bool blocked) =>
            owner.Update(() =>
            {
                if (owner.defaultNetwork is not null && owner.defaultNetwork.Equals(network))
                    owner.blocked = blocked;
            });
    }
}
