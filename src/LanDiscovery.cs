using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace RabbitDesk
{
    internal sealed class LanDiscovery : IDisposable
    {
        internal const int Port = 45322;
        private const int Query = 0x31514452, Reply = 0x31414452;
        private readonly UdpClient socket = new UdpClient(AddressFamily.InterNetwork);
        private readonly Task worker;
        private readonly byte[] token;
        private int stopped;

        internal LanDiscovery(IPAddress address, Invitation invitation)
        {
            token = invitation.RouteToken(2);
            try
            {
                socket.ExclusiveAddressUse = true;
                socket.Client.Bind(new IPEndPoint(address, Port));
                worker = Task.Run((Action)Respond);
            }
            catch { socket.Dispose(); throw; }
        }

        private void Respond()
        {
            var localNetworks = Networks();
            byte[] response = Packet(Reply, token);
            var remote = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                while (Volatile.Read(ref stopped) == 0)
                {
                    byte[] received = socket.Receive(ref remote);
                    if ((IPAddress.IsLoopback(remote.Address) || IsLocal(remote.Address, localNetworks)) &&
                        Matches(received, Query, token))
                        socket.Send(response, response.Length, remote);
                }
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            finally { Array.Clear(response, 0, response.Length); }
        }

        internal static IPAddress Find(Invitation invitation, IEnumerable<IPAddress> destinations = null)
        {
            var clock = Stopwatch.StartNew();
            var token = invitation.RouteToken(2);
            byte[] query = Packet(Query, token);
            try
            {
                using (var client = new UdpClient(AddressFamily.InterNetwork))
                {
                    client.EnableBroadcast = true;
                    client.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                    client.Client.ReceiveTimeout = 180;
                    var networks = Networks();
                    var targets = destinations ?? Broadcasts(networks);
                    var remote = new IPEndPoint(IPAddress.Any, 0);
                    long nextSend = 0;
                    while (clock.ElapsedMilliseconds < 1400)
                    {
                        if (clock.ElapsedMilliseconds >= nextSend)
                        {
                            foreach (var target in targets)
                            {
                                try { client.Send(query, query.Length, new IPEndPoint(target, Port)); }
                                catch (SocketException) { }
                            }
                            nextSend = clock.ElapsedMilliseconds + 330;
                        }
                        try
                        {
                            var reply = client.Receive(ref remote);
                            if (remote.Port == Port && (IPAddress.IsLoopback(remote.Address) || IsLocal(remote.Address, networks)) &&
                                Matches(reply, Reply, token))
                                return remote.Address;
                        }
                        catch (SocketException error)
                        {
                            if (error.SocketErrorCode != SocketError.TimedOut && error.SocketErrorCode != SocketError.ConnectionReset)
                                throw;
                        }
                    }
                }
                throw new IOException("LAN_PARTNER_NOT_FOUND");
            }
            finally
            {
                Array.Clear(token, 0, token.Length);
                Array.Clear(query, 0, query.Length);
            }
        }

        private static byte[] Packet(int kind, byte[] token)
        {
            var packet = new byte[36];
            Wire.PutInt(packet, 0, kind);
            Buffer.BlockCopy(token, 0, packet, 4, token.Length);
            return packet;
        }

        private static bool Matches(byte[] packet, int expected, byte[] token)
        {
            if (packet.Length != 36 || Wire.GetInt(packet, 0) != expected) return false;
            int difference = 0;
            for (int i = 0; i < token.Length; i++) difference |= packet[i + 4] ^ token[i];
            return difference == 0;
        }

        private static List<Tuple<uint, uint>> Networks()
        {
            var networks = new List<Tuple<uint, uint>>();
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var address in adapter.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address.Address)) continue;
                    uint ip = ToNumber(address.Address);
                    var subnet = address.IPv4Mask;
                    if (subnet == null) continue;
                    uint mask = ToNumber(subnet);
                    if (mask == 0 || ~mask < 3) continue;
                    networks.Add(Tuple.Create(ip & mask, mask));
                }
            }
            return networks;
        }

        private static IEnumerable<IPAddress> Broadcasts(IEnumerable<Tuple<uint, uint>> networks)
        {
            var unique = new HashSet<uint>();
            foreach (var network in networks)
            {
                uint address = network.Item1 | ~network.Item2;
                if (unique.Add(address))
                    yield return new IPAddress(new[] { (byte)(address >> 24), (byte)(address >> 16), (byte)(address >> 8), (byte)address });
            }
        }

        private static bool IsLocal(IPAddress address, IEnumerable<Tuple<uint, uint>> networks)
        {
            uint ip = ToNumber(address);
            foreach (var network in networks)
                if ((ip & network.Item2) == network.Item1) return true;
            return false;
        }

        private static uint ToNumber(IPAddress address)
        {
            var bytes = address.GetAddressBytes();
            return (uint)bytes[0] << 24 | (uint)bytes[1] << 16 | (uint)bytes[2] << 8 | bytes[3];
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref stopped, 1) != 0) return;
            socket.Dispose();
            try { worker.GetAwaiter().GetResult(); }
            finally { Array.Clear(token, 0, token.Length); }
        }
    }
}
