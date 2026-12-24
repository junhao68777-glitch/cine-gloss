using System.Net;
using System.Net.NetworkInformation;
using CineGloss.Core.Abstractions;
using Windows.Networking.Connectivity;

namespace CineGloss.App.Windows.Network;

internal sealed class WindowsNetworkStatus : INetworkStatus, IDisposable
{
    private const uint PropVirtual = 53;
    private const uint Tunnel = 131;

    private readonly NetworkStatusTracker tracker;
    private readonly IAppLog log;
    private bool disposed;

    public WindowsNetworkStatus(IAppLog log)
    {
        this.log = log;
        tracker = new NetworkStatusTracker(Evaluate());
        tracker.Changed += OnTrackerChanged;
        NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
    }

    public NetworkState Current => tracker.Current;

    public event EventHandler? Changed
    {
        add => tracker.Changed += value;
        remove => tracker.Changed -= value;
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        NetworkInformation.NetworkStatusChanged -= OnNetworkStatusChanged;
        NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
        tracker.Changed -= OnTrackerChanged;
    }

    private void OnNetworkStatusChanged(object sender) => Refresh();

    private void OnNetworkAddressChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        if (disposed)
            return;
        tracker.Report(Evaluate());
    }

    private void OnTrackerChanged(object? sender, EventArgs e)
    {
        var value = tracker.Current.Connection == NetworkConnection.None ? "none" : "other";
        log.Write("network.state", $"value={value}");
    }

    private static NetworkConnection Evaluate()
    {
        try
        {
            var profile = NetworkInformation.GetInternetConnectionProfile();
            if (profile is not null &&
                profile.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None &&
                profile.NetworkAdapter is { } adapter &&
                !IsVirtualOrTunnel(adapter.IanaInterfaceType))
            {
                return NetworkConnection.Other;
            }
        }
        catch
        {
            // Fall through to adapter check.
        }

        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                if (IsVirtualOrTunnel((uint)ni.NetworkInterfaceType))
                    continue;

                var props = ni.GetIPProperties();
                if (props.GatewayAddresses.Any(g =>
                        g.Address is not null &&
                        !g.Address.Equals(IPAddress.Any) &&
                        !g.Address.Equals(IPAddress.IPv6Any) &&
                        !IPAddress.IsLoopback(g.Address)))
                {
                    return NetworkConnection.Other;
                }
            }
        }
        catch
        {
            return NetworkConnection.None;
        }

        return NetworkConnection.None;
    }

    private static bool IsVirtualOrTunnel(uint ianaType) => ianaType is PropVirtual or Tunnel;
}
