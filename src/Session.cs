using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace RabbitDesk
{
    [Flags]
    internal enum Permission : byte { Denied = 0, View = 1, Control = 2, Chat = 4, Clipboard = 8 }

    internal sealed class Session : IDisposable
    {
        private sealed class Packet
        {
            internal readonly Message Kind;
            internal readonly byte[] Body;
            internal Packet(Message kind, byte[] body) { Kind = kind; Body = body; }
        }

        private readonly BlockingCollection<Packet> outbound = new BlockingCollection<Packet>(64);
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly object remoteLock = new object();
        private PeerLink link;
        private TcpListener listener;
        private TaskCompletionSource<Permission> pendingApproval;
        internal bool Stopped { get { return stop.IsCancellationRequested; } }
        internal event Action<Invitation> Ready;
        internal event Action<string> Consent;
        internal event Action<Permission> Connected;
        internal event Action<Message, string> TextReceived;
        internal event Action<Bitmap, Point> Frame;
        internal event Action<string> Stats;
        internal event Action<string> SecurityEvent;

        internal void RunHost(IPAddress address, string screen, Quality quality, RelayAddress relay = null)
        {
            using (var certificate = PeerLink.CreateCertificate())
            {
                var invitation = Invitation.FromCertificate(certificate.RawData);
                try
                {
                    if (relay != null)
                    {
                        using (var peer = PeerLink.Dial(relay))
                        {
                            Attach(peer);
                            peer.RegisterRelay(relay, invitation, true);
                            Ready(invitation);
                            peer.WaitForRelayViewer();
                            if (!Verify(peer, certificate, invitation)) throw new IOException("The relay peer failed authentication.");
                            Serve(peer, screen, quality);
                            return;
                        }
                    }
                    var tcp = new TcpListener(address ?? IPAddress.Any, PeerLink.Port);
                    lock (remoteLock)
                    {
                        ThrowIfStopped();
                        tcp.Server.ExclusiveAddressUse = true;
                        tcp.Start(4);
                        listener = tcp;
                    }
                    int expired = 0;
                    using (var discovery = new LanDiscovery(address ?? IPAddress.Any, invitation))
                    using (new Timer(_ => { Interlocked.Exchange(ref expired, 1); tcp.Stop(); }, null, 300000, Timeout.Infinite))
                    {
                        Ready(invitation);
                        for (int attempt = 0; attempt < 5; attempt++)
                        {
                            TcpClient socket;
                            try { socket = tcp.AcceptTcpClient(); }
                            catch (SocketException)
                            {
                                if (Volatile.Read(ref expired) == 1) throw new IOException("The invitation expired.");
                                throw;
                            }
                            using (var peer = new PeerLink(socket))
                            {
                                Attach(peer);
                                if (!Verify(peer, certificate, invitation)) continue;
                                if (Volatile.Read(ref expired) == 1) throw new IOException("The invitation expired.");
                                tcp.Stop();
                                discovery.Dispose();
                                Serve(peer, screen, quality);
                                return;
                            }
                        }
                    }
                    throw new IOException("Too many unsuccessful connection attempts. Create a new invitation.");
                }
                finally { Array.Clear(invitation.Secret, 0, invitation.Secret.Length); }
            }
        }

        private void Serve(PeerLink peer, string screen, Quality quality)
        {
            var permission = AskPermission(peer.RemoteAddress);
            ThrowIfStopped();
            if (permission == Permission.Denied)
            {
                if (SecurityEvent != null) SecurityEvent("consent_denied");
                Wire.Send(peer.Stream, Message.Denied, new byte[0]);
                return;
            }
            using (var capture = new DesktopCapture(screen, quality))
            using (var encoder = new H264(capture.Width, capture.Height, quality.Fps, quality.Bitrate, true))
            {
                ThrowIfStopped();
                Wire.Send(peer.Stream, Message.Accepted, new[] { (byte)permission });
                peer.SetTimeouts(7000, 5000);
                Connected(permission);
                HostLoop(peer, capture, encoder, permission, quality);
            }
        }

        private bool Verify(PeerLink peer, X509Certificate2 certificate, Invitation invitation)
        {
            byte[] secret = null;
            try
            {
                using (new Timer(_ => peer.DisposeTransport(), null, PeerLink.HandshakeTimeout, Timeout.Infinite))
                {
                    peer.AuthenticateHost(certificate);
                    Wire.Receive(peer.Stream, out secret, (kind, size) => kind == Message.Authenticate && size == 16);
                }
                if (Invitation.Equal(secret, invitation.Secret)) return true;
                Wire.Send(peer.Stream, Message.Denied, new byte[0]);
            }
            catch (Exception error)
            {
                if (Stopped) ThrowIfStopped();
                if (!(error is IOException) && !(error is System.Security.Authentication.AuthenticationException) &&
                    !(error is SocketException) && !(error is ObjectDisposedException)) throw;
            }
            finally { if (secret != null) Array.Clear(secret, 0, secret.Length); }
            if (SecurityEvent != null) SecurityEvent("authentication_failed");
            return false;
        }

        private Permission AskPermission(string endpoint)
        {
            var approval = new TaskCompletionSource<Permission>();
            lock (remoteLock)
            {
                ThrowIfStopped();
                pendingApproval = approval;
            }
            Consent(endpoint);
            try { return approval.Task.Wait(30000) ? approval.Task.Result : Permission.Denied; }
            finally { lock (remoteLock) pendingApproval = null; }
        }

        internal void Approve(Permission permission)
        {
            lock (remoteLock)
                if (pendingApproval != null) pendingApproval.TrySetResult(permission);
        }

        private void HostLoop(PeerLink peer, DesktopCapture capture, H264 encoder, Permission permission, Quality quality)
        {
            var reader = Task.Run(() =>
            {
                try
                {
                    var pace = Stopwatch.StartNew();
                    int traffic = 0, texts = 0;
                    using (var input = new RemoteInput(capture.Bounds))
                    {
                        while (!Stopped)
                        {
                            byte[] body;
                            var kind = Wire.Receive(peer.Stream, out body, Wire.IsViewerMessage);
                            if (pace.ElapsedMilliseconds >= 1000) { traffic = texts = 0; pace.Restart(); }
                            if (++traffic > 512) throw new InvalidDataException("Too many remote input events.");
                            if (kind == Message.Ping) Post(Message.Pong, body);
                            else if (kind == Message.Clipboard || kind == Message.Chat) ReceiveText(permission, kind, body, ref texts);
                            else if ((permission & Permission.Control) != 0)
                            {
                                if (Stopped || !capture.IsCurrent()) throw new IOException("The shared display changed.");
                                input.Apply(kind, body);
                            }
                        }
                    }
                }
                finally { peer.DisposeTransport(); }
            });
            try
            {
                var nv12 = new byte[capture.Width * capture.Height * 3 / 2];
                var pacer = quality.Adaptive ? new FramePacer(quality.Bitrate, encoder.SetBitrate) : null;
                var sample = Stopwatch.StartNew();
                int captured = 0, encoded = 0;
                while (!Stopped)
                {
                    if (reader.IsCompleted) reader.GetAwaiter().GetResult();
                    Flush(peer);
                    long start = Stopwatch.GetTimestamp();
                    Point cursor;
                    if (capture.ReadNv12(nv12, out cursor))
                    {
                        captured++;
                        long encoding = Stopwatch.GetTimestamp();
                        byte[] video = encoder.Encode(nv12);
                        if (video != null)
                        {
                            Wire.PutInt(video, 0, capture.Width);
                            Wire.PutInt(video, 4, capture.Height);
                            Wire.PutInt(video, 8, quality.Fps);
                            Wire.PutInt(video, 12, cursor.X);
                            Wire.PutInt(video, 16, cursor.Y);
                            Wire.PutInt(video, 20, MicrosecondsSince(encoding));
                            long sending = Stopwatch.GetTimestamp();
                            Wire.Send(peer.Stream, Message.Frame, video);
                            if (pacer != null) pacer.Observe(MicrosecondsSince(encoding), MicrosecondsSince(sending));
                            encoded++;
                        }
                    }
                    if (sample.ElapsedMilliseconds >= 1000)
                    {
                        double seconds = sample.Elapsed.TotalSeconds;
                        string target = pacer == null ? "" : string.Format(" · Auto target {0} FPS / {1:F1} Mb/s",
                            pacer.Fps, pacer.Bitrate * 1e-6);
                        Stats(string.Format("H.264 · {0:F0} capture FPS · {1:F0} sent FPS{2}", captured / seconds, encoded / seconds, target));
                        captured = encoded = 0;
                        sample.Restart();
                    }
                    long interval = Stopwatch.Frequency / (pacer == null ? quality.Fps : pacer.Fps);
                    int delay = (int)((interval - (Stopwatch.GetTimestamp() - start)) * 1000 / Stopwatch.Frequency);
                    if (delay > 0) stop.Token.WaitHandle.WaitOne(delay);
                }
            }
            finally
            {
                peer.DisposeTransport();
                Join(reader);
            }
        }

        internal void RunViewer(IPAddress address, Invitation invitation, RelayAddress relay = null)
        {
            try
            {
                if (relay == null && address == null) address = LanDiscovery.Find(invitation);
                ThrowIfStopped();
                using (var peer = relay == null ? PeerLink.Dial(address) : PeerLink.Dial(relay))
                {
                    Attach(peer);
                    if (relay != null) peer.RegisterRelay(relay, invitation, false);
                    using (new Timer(_ => peer.DisposeTransport(), null, PeerLink.HandshakeTimeout, Timeout.Infinite))
                        peer.AuthenticateViewer(invitation);
                    Wire.Send(peer.Stream, Message.Authenticate, invitation.Secret);
                    peer.SetTimeouts(40000, 5000);
                    byte[] body;
                    var response = Wire.Receive(peer.Stream, out body, (kind, size) =>
                        (kind == Message.Denied && size == 0) || (kind == Message.Accepted && size == 1));
                    if (response == Message.Denied) throw new IOException("The invitation was rejected or expired.");
                    var permission = (Permission)body[0];
                    if ((permission & Permission.View) == 0 || (body[0] & 0xf0) != 0)
                        throw new InvalidDataException("Invalid session permissions.");
                    peer.SetTimeouts(7000, 5000);
                    Connected(permission);
                    ViewerLoop(peer, permission);
                }
            }
            finally { Array.Clear(invitation.Secret, 0, invitation.Secret.Length); }
        }

        private void ViewerLoop(PeerLink peer, Permission permission)
        {
            long lastPing = 0;
            var sender = Task.Run(() =>
            {
                try
                {
                    long nextPing = 0;
                    while (!Stopped)
                    {
                        long now = Stopwatch.GetTimestamp();
                        if (now >= nextPing)
                        {
                            Interlocked.Exchange(ref lastPing, now);
                            Wire.Send(peer.Stream, Message.Ping, BitConverter.GetBytes(now));
                            nextPing = now + Stopwatch.Frequency * 2;
                        }
                        Packet packet;
                        if (outbound.TryTake(out packet, 50, stop.Token)) Wire.Send(peer.Stream, packet.Kind, packet.Body);
                    }
                }
                finally { peer.DisposeTransport(); }
            });
            H264 decoder = null;
            try
            {
                int width = 0, height = 0, fps = 0, decoded = 0, encodeTime = 0, decodeTime = 0, texts = 0;
                long bytes = 0;
                double rtt = double.NaN;
                var sample = Stopwatch.StartNew();
                while (!Stopped)
                {
                    byte[] body;
                    var kind = Wire.Receive(peer.Stream, out body, Wire.IsHostMessage);
                    switch (kind)
                    {
                        case Message.Frame:
                            int w = Wire.GetInt(body, 0), h = Wire.GetInt(body, 4), rate = Wire.GetInt(body, 8);
                            if (!ValidVideo(w, h, rate)) throw new InvalidDataException("Invalid video dimensions.");
                            if (decoder == null)
                            {
                                width = w; height = h; fps = rate;
                                decoder = new H264(width, height, fps, 0, false);
                            }
                            else if (w != width || h != height || rate != fps)
                                throw new InvalidDataException("Video configuration changed.");
                            long start = Stopwatch.GetTimestamp();
                            var bitmap = decoder.Decode(body);
                            decodeTime = MicrosecondsSince(start);
                            encodeTime = Math.Max(0, Wire.GetInt(body, 20));
                            bytes += body.Length - Wire.FrameHeaderBytes;
                            if (bitmap == null) break;
                            decoded++;
                            var cursor = new Point(Wire.GetInt(body, 12), Wire.GetInt(body, 16));
                            Frame(bitmap, cursor.X >= 0 && cursor.X < w && cursor.Y >= 0 && cursor.Y < h ? cursor : new Point(-1, -1));
                            break;
                        case Message.Pong:
                            long sent = BitConverter.ToInt64(body, 0);
                            if (sent > 0 && sent == Interlocked.Read(ref lastPing)) rtt = MicrosecondsSince(sent) / 1000.0;
                            break;
                        default:
                            ReceiveText(permission, kind, body, ref texts);
                            break;
                    }
                    if (sample.ElapsedMilliseconds >= 1000)
                    {
                        double seconds = sample.Elapsed.TotalSeconds;
                        string network = double.IsNaN(rtt) ? "RTT …" : string.Format("RTT {0:F1} ms", rtt);
                        Stats(string.Format("{0} · H.264 · {1} · {2:F0} decode FPS · {3:F2} Mb/s · {4:F1}/{5:F1} ms enc/dec",
                            peer.ViaRelay ? "Relay" : "LAN", network, decoded / seconds, bytes * 8e-6 / seconds,
                            encodeTime / 1000.0, decodeTime / 1000.0));
                        decoded = texts = 0;
                        bytes = 0;
                        sample.Restart();
                    }
                }
            }
            finally
            {
                if (decoder != null) decoder.Dispose();
                peer.DisposeTransport();
                Join(sender);
            }
        }

        internal static bool ValidVideo(int width, int height, int fps)
        {
            return width >= 64 && width <= 1920 && height >= 64 && height <= 1088 &&
                (width & 15) == 0 && (height & 15) == 0 && (fps == 15 || fps == 30 || fps == 60);
        }

        private void ReceiveText(Permission rights, Message kind, byte[] value, ref int count)
        {
            var flag = kind == Message.Clipboard ? Permission.Clipboard : Permission.Chat;
            if ((rights & flag) == 0) throw new InvalidDataException("Text sharing is disabled.");
            if (++count > 16) throw new InvalidDataException("Too many text messages.");
            TextReceived(kind, Wire.Utf8.GetString(value));
        }

        internal bool Post(Message kind, byte[] body)
        {
            if (Stopped) return false;
            if (kind == Message.MouseMove && outbound.Count >= 16) return false;
            if (outbound.TryAdd(new Packet(kind, body))) return true;
            Stop();
            return false;
        }

        private void Flush(PeerLink peer)
        {
            Packet packet;
            while (outbound.TryTake(out packet)) Wire.Send(peer.Stream, packet.Kind, packet.Body);
        }

        private void Attach(PeerLink peer)
        {
            lock (remoteLock)
            {
                ThrowIfStopped();
                link = peer;
            }
        }

        internal void Stop()
        {
            lock (remoteLock)
            {
                if (Stopped) return;
                stop.Cancel();
                if (pendingApproval != null) pendingApproval.TrySetResult(Permission.Denied);
                if (listener != null) listener.Stop();
                if (link != null) link.DisposeTransport();
            }
        }

        private void ThrowIfStopped() { stop.Token.ThrowIfCancellationRequested(); }

        private static void Join(Task worker)
        {
            try { worker.GetAwaiter().GetResult(); }
            catch (IOException) { }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (SocketException) { }
        }

        private static int MicrosecondsSince(long mark)
        {
            return (int)Math.Min(int.MaxValue, (Stopwatch.GetTimestamp() - mark) * 1000000.0 / Stopwatch.Frequency);
        }

        public void Dispose()
        {
            Stop();
            outbound.Dispose();
            stop.Dispose();
        }
    }
}
