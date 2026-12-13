using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers.Http;

public static class UdpServerDiscovery
{
    public static async Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan window, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(window);
        var addresses = BroadcastAddresses();
        var replies = await Task.WhenAll(
            DiscoverKindAsync(ServerKind.Jellyfin, "who is JellyfinServer?", addresses, timeout.Token),
            DiscoverKindAsync(ServerKind.Emby, "who is EmbyServer?", addresses, timeout.Token)).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return replies.SelectMany(items => items).DistinctBy(item => item.ServerId, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static DiscoveredServer? ParseReply(byte[] data, ServerKind probeKind)
    {
        try
        {
            var reply = JsonSerializer.Deserialize(data, MediaServerJson.Default.DiscoveryReply);
            if (string.IsNullOrWhiteSpace(reply?.Id) || string.IsNullOrWhiteSpace(reply.Name) || string.IsNullOrWhiteSpace(reply.Address))
                return null;
            return new(probeKind, reply.Id, reply.Name, ServerTypeProbe.NormalizeAddress(reply.Address));
        }
        catch (Exception ex) when (ex is JsonException or MediaServerException) { return null; }
    }

    private static async Task<List<DiscoveredServer>> DiscoverKindAsync(ServerKind kind, string message,
        IReadOnlyList<IPAddress> addresses, CancellationToken ct)
    {
        var found = new List<DiscoveredServer>();
        try
        {
            // A separate socket for each probe associates each reply with its server type.
            using var socket = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
            var bytes = Encoding.ASCII.GetBytes(message);
            foreach (var address in addresses)
            {
                try { await socket.SendAsync(bytes.AsMemory(), new IPEndPoint(address, 7359), ct).ConfigureAwait(false); }
                catch (SocketException) { }
            }
            while (!ct.IsCancellationRequested)
            {
                var response = await socket.ReceiveAsync(ct).ConfigureAwait(false);
                if (ParseReply(response.Buffer, kind) is { } server)
                    found.Add(server);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (SocketException) { }
        return found;
    }

    private static IPAddress[] BroadcastAddresses()
    {
        var addresses = new HashSet<IPAddress> { IPAddress.Broadcast };
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces().Where(adapter => adapter.OperationalStatus == OperationalStatus.Up))
        {
            try
            {
                foreach (var entry in adapter.GetIPProperties().UnicastAddresses)
                {
                    if (entry.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(entry.Address))
                        continue;
                    var mask = entry.IPv4Mask.GetAddressBytes();
                    var bytes = entry.Address.GetAddressBytes();
                    for (var index = 0; index < bytes.Length; index++)
                        bytes[index] |= (byte)~mask[index];
                    addresses.Add(new IPAddress(bytes));
                }
            }
            catch (NetworkInformationException) { }
        }
        return addresses.ToArray();
    }
}
