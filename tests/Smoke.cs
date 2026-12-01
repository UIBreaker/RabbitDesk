using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RabbitDesk
{
    internal static class Smoke
    {
        [MTAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (Array.IndexOf(args, "--benchmark") >= 0) return CodecBenchmark.Run();
                TestInvitation();
                TestWire();
                TestCoordinates();
                TestFramePacer();
                TestCodec();
                TestTls();
                TestConsent();
                if (Array.IndexOf(args, "--desktop") >= 0)
                {
                    TestDesktopSession(null);
                    Console.WriteLine("PASS DXGI + H.264 + consented LAN view-only (loopback)");
                }
                int relay = Array.IndexOf(args, "--relay");
                if (relay >= 0)
                {
                    TestRelay(RelayAddress.Parse(args[relay + 1]));
                    Console.WriteLine("PASS self-hosted relay with independently pinned inner TLS and actual desktop video (loopback)");
                }
                if (Array.IndexOf(args, "--layout") >= 0) TestLayout();
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        private static void TestInvitation()
        {
            var invite = new Invitation(Invitation.Random(32), Invitation.Random(16));
            var copy = Invitation.Parse(invite.Code);
            Check(Invitation.Equal(invite.Pin, copy.Pin) && Invitation.Equal(invite.Secret, copy.Secret), "invitation round trip");
            Throws<FormatException>(() => Invitation.Parse(invite.Code + "="));
            Throws<FormatException>(() => Invitation.Parse(invite.Code.Replace("RD1", "RD0")));
            Check(!Invitation.Equal(invite.Pin, new byte[32]), "certificate pin mismatch");
            var modern = Invitation.FromCertificate(Invitation.Random(64));
            var pair = Invitation.ParsePair(modern.Id.ToLowerInvariant().Replace("-", ""), modern.Password);
            var packed = Invitation.Parse(modern.Code);
            Check(Invitation.Equal(modern.Pin, pair.Pin) && Invitation.Equal(modern.Secret, pair.Secret) &&
                Invitation.Equal(modern.Pin, packed.Pin) && Invitation.Equal(modern.Secret, packed.Secret), "current ID and password round trip");
            Throws<FormatException>(() => Invitation.ParsePair(modern.Id, "1234"));
            Console.WriteLine("PASS ID and password encoding, input validation and legacy invitations");
        }

        private static void TestWire()
        {
            using (var stream = new MemoryStream())
            {
                Wire.Send(stream, Message.Ping, new byte[8]);
                stream.Position = 0;
                byte[] body;
                Check(Wire.Receive(stream, out body, Wire.IsViewerMessage) == Message.Ping && body.Length == 8, "wire round trip");
            }
            using (var stream = new MemoryStream(new byte[] { (byte)Message.Frame, 0, 0, 0, 128 }))
            {
                Throws<InvalidDataException>(() => { byte[] body; Wire.Receive(stream, out body, Wire.IsHostMessage); });
            }
            using (var stream = new MemoryStream(new byte[] { (byte)Message.Wheel, 12, 0, 0, 0, 1 }))
            {
                Throws<EndOfStreamException>(() => { byte[] body; Wire.Receive(stream, out body, Wire.IsViewerMessage); });
            }
            Check(!Wire.IsViewerMessage(Message.Authenticate, 16) && !Wire.IsHostMessage(Message.Key, 3), "reject wrong direction");
            Check(!Session.ValidVideo(1920, 1080, 60) && !Session.ValidVideo(1920, 1088, 999) &&
                Session.ValidVideo(1920, 1088, 60), "video limits");
            Console.WriteLine("PASS bounds, directions and truncated packets");
        }

        private static void TestCoordinates()
        {
            foreach (int length in new[] { 1, 64, 720, 1920, 3840, 13115 })
                for (int pixel = 0; pixel < length; pixel++)
                    Check(RemoteInput.MapCoordinate(RemoteInput.NormalizePixel(pixel, length), length) == pixel,
                        "absolute mouse coordinate");
            Console.WriteLine("PASS coordinate mapping including wide virtual desktops");
        }

        private static void TestCodec()
        {
            const int width = 320, height = 176;
            using (var encoder = new H264(width, height, 30, 500000, true))
            using (var decoder = new H264(width, height, 30, 0, false))
            {
                var nv12 = new byte[width * height * 3 / 2];
                for (int i = width * height; i < nv12.Length; i++) nv12[i] = 128;
                int count = 0;
                for (int frame = 0; frame < 12; frame++)
                {
                    for (int y = 0; y < height; y++)
                        for (int x = 0; x < width; x++) nv12[y * width + x] = (byte)(x < width / 2 ? 35 + frame : 215 - frame);
                    var accessUnit = encoder.Encode(nv12);
                    if (accessUnit == null) continue;
                    using (var bitmap = decoder.Decode(accessUnit))
                    {
                        if (bitmap == null) continue;
                        Check(bitmap.Width == width && bitmap.Height == height, "decoded dimensions");
                        Check(bitmap.GetPixel(width / 4, height / 2).R < 65 &&
                            bitmap.GetPixel(width * 3 / 4, height / 2).R > 185, "decoded video content");
                        count++;
                    }
                    if (frame == 5) Check(encoder.SetBitrate(260000), "live Media Foundation bitrate adjustment");
                }
                Check(count >= 10, "low-latency codec produced decoded frames");
                Console.WriteLine("PASS Windows H.264 encoder/decoder and decoded pixels (" + count + "/12)");
            }
        }

        private static void TestFramePacer()
        {
            int bitrate = 6500000;
            var pacing = new FramePacer(bitrate, value => { bitrate = value; return true; });
            Check(pacing.Fps == 30, "adaptive startup target");
            for (int i = 0; i < 8; i++) pacing.Observe(70000, 20000);
            Check(pacing.Fps == 15 && bitrate < 4000000 && pacing.Bitrate == bitrate, "reduce pacing and bitrate under pressure");
            for (int i = 0; i < 600; i++) pacing.Observe(3000, 500);
            Check(pacing.Fps == 60 && bitrate == 6500000, "recover gradually to configured target");
            Console.WriteLine("PASS adaptive capture pacing and bitrate control");
        }

        private static void TestTls()
        {
            using (var certificate = PeerLink.CreateCertificate())
            {
                var invite = new Invitation(Invitation.Digest(certificate.RawData), Invitation.Random(16));
                WithTcp((server, client) =>
                {
                    var auth = Task.Run(() =>
                    {
                        server.AuthenticateHost(certificate);
                        byte[] secret;
                        Wire.Receive(server.Stream, out secret, (kind, size) => kind == Message.Authenticate && size == 16);
                        Check(Invitation.Equal(secret, invite.Secret), "TLS invitation secret");
                        Wire.Send(server.Stream, Message.Accepted, new[] { (byte)Permission.View });
                    });
                    client.AuthenticateViewer(invite);
                    Wire.Send(client.Stream, Message.Authenticate, invite.Secret);
                    byte[] accepted;
                    Check(Wire.Receive(client.Stream, out accepted, (kind, size) => kind == Message.Accepted && size == 1)
                        == Message.Accepted && accepted[0] == 1, "TLS exchange");
                    auth.GetAwaiter().GetResult();
                });
                WithTcp((server, client) =>
                {
                    var auth = Task.Run(() => server.AuthenticateHost(certificate));
                    var wrong = new Invitation(Invitation.Random(32), invite.Secret);
                    Throws<AuthenticationException>(() => client.AuthenticateViewer(wrong));
                    client.DisposeTransport();
                    try { auth.GetAwaiter().GetResult(); }
                    catch (AuthenticationException) { }
                    catch (IOException) { }
                });
                Console.WriteLine("PASS TLS 1.2 certificate pinning and wrong-pin rejection (loopback)");
            }
        }

        private static void TestConsent()
        {
            using (var host = new Session())
            {
                var ready = new TaskCompletionSource<Invitation>();
                int failed = 0, prompted = 0;
                host.Ready += invite => ready.TrySetResult(Invitation.Parse(invite.Code));
                host.SecurityEvent += outcome => { if (outcome == "authentication_failed") Interlocked.Increment(ref failed); };
                host.Consent += _ => { Interlocked.Increment(ref prompted); host.Approve(Permission.Denied); };
                host.Connected += _ => { throw new InvalidOperationException("A denied session was opened."); };
                var run = Task.Run(() => host.RunHost(IPAddress.Loopback, null, Quality.Presets[4]));
                try
                {
                    Check(Task.WaitAny(new Task[] { ready.Task, run }, 8000) >= 0, "consent test host ready");
                    if (run.IsCompleted) run.GetAwaiter().GetResult();
                    Invitation valid = ready.Task.Result;
                    Check(Denied(new Invitation(valid.Pin, Invitation.Random(16))), "wrong secret denied");
                    Check(Denied(valid), "local rejection denied");
                    run.GetAwaiter().GetResult();
                    Check(failed == 1 && prompted == 1, "only authenticated peers prompt for consent");
                }
                finally
                {
                    host.Stop();
                    Drain(run);
                }
            }
            Console.WriteLine("PASS wrong password and local denial prevent media and input");
        }

        private static bool Denied(Invitation invite)
        {
            using (var peer = PeerLink.Dial(IPAddress.Loopback))
            {
                peer.AuthenticateViewer(invite);
                Wire.Send(peer.Stream, Message.Authenticate, invite.Secret);
                byte[] ignored;
                return Wire.Receive(peer.Stream, out ignored, (kind, size) => kind == Message.Denied && size == 0) == Message.Denied;
            }
        }

        private static void TestRelay(RelayAddress relay)
        {
            var invite = new Invitation(Invitation.Random(32), Invitation.Random(16));
            using (var peer = PeerLink.Dial(relay))
                Throws<IOException>(() => peer.RegisterRelay(relay, invite, false));
            using (var waiting = PeerLink.Dial(relay))
            {
                waiting.RegisterRelay(relay, invite, true);
                using (var duplicate = PeerLink.Dial(relay))
                    Throws<IOException>(() => duplicate.RegisterRelay(relay, invite, true));
            }
            TestDesktopSession(relay);
        }

        private static void WithTcp(Action<PeerLink, PeerLink> test)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(1);
            try
            {
                using (var tcp = new TcpClient())
                {
                    tcp.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
                    using (var server = new PeerLink(listener.AcceptTcpClient()))
                    using (var client = new PeerLink(tcp))
                        test(server, client);
                }
            }
            finally { listener.Stop(); }
        }

        private static void TestDesktopSession(RelayAddress relay)
        {
            using (var host = new Session())
            using (var viewer = new Session())
            using (var captured = new ManualResetEvent(false))
            {
                var ready = new TaskCompletionSource<Invitation>();
                host.Ready += invite => ready.TrySetResult(Invitation.Parse(invite.Code));
                host.Consent += _ => host.Approve(Permission.View | Permission.Chat | Permission.Clipboard);
                host.Connected += _ => { };
                host.Stats += _ => { };
                viewer.Connected += rights => Check((rights & Permission.Control) == 0, "view-only permission");
                viewer.Stats += _ => { };
                var textReceived = new TaskCompletionSource<string>();
                host.TextReceived += (kind, value) =>
                {
                    if (kind == Message.Chat) host.Post(Message.Clipboard, Wire.Utf8.GetBytes(value));
                };
                viewer.TextReceived += (kind, value) => { if (kind == Message.Clipboard) textReceived.TrySetResult(value); };
                viewer.Frame += (bitmap, point) =>
                {
                    using (bitmap) Check(bitmap.Width >= 64 && bitmap.Height >= 64, "decoded captured desktop");
                    captured.Set();
                };
                var hostTask = Task.Run(() => host.RunHost(IPAddress.Loopback, Screen.PrimaryScreen.DeviceName, Quality.Presets[4], relay));
                Task viewerTask = null;
                try
                {
                    Check(Task.WaitAny(new Task[] { ready.Task, hostTask }, 8000) >= 0, "host invitation ready");
                    if (hostTask.IsCompleted) hostTask.GetAwaiter().GetResult();
                    var invitation = ready.Task.Result;
                    var address = IPAddress.Loopback;
                    if (relay == null)
                    {
                        var targets = new[] { IPAddress.Loopback };
                        Throws<IOException>(() => LanDiscovery.Find(new Invitation(invitation.Pin, Invitation.Random(16)), targets));
                        address = LanDiscovery.Find(Invitation.ParsePair(invitation.Id, invitation.Password), targets);
                        Check(address.Equals(IPAddress.Loopback), "LAN discovery by ID and password");
                        Console.WriteLine("PASS LAN discovery with a matching ID and password and rejection of a wrong password");
                    }
                    viewerTask = Task.Run(() => viewer.RunViewer(address, invitation, relay));
                    for (int i = 0; i < 60 && !captured.WaitOne(100); i++)
                    {
                        if (hostTask.IsCompleted) hostTask.GetAwaiter().GetResult();
                        if (viewerTask.IsCompleted) viewerTask.GetAwaiter().GetResult();
                    }
                    Check(captured.WaitOne(0), "captured and decoded desktop over loopback");
                    const string text = "Văn bản kiểm thử RabbitDesk";
                    Check(viewer.Post(Message.Chat, Wire.Utf8.GetBytes(text)), "queued chat");
                    Check(textReceived.Task.Wait(5000) && textReceived.Task.Result == text, "authorized Unicode text exchange");
                }
                finally
                {
                    viewer.Stop();
                    host.Stop();
                    Drain(hostTask);
                    if (viewerTask != null) Drain(viewerTask);
                }
            }
        }

        private static void TestLayout()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    Application.EnableVisualStyles();
                    using (var window = new MainWindow(false))
                    {
                        window.StartPosition = FormStartPosition.Manual;
                        window.Location = new Point(-12000, -12000);
                        window.Show();
                        Application.DoEvents();
                        window.PerformLayout();
                        Check(window.Controls.Count > 0 && window.Controls[0].Visible, "main layout is visible");
                        using (var bitmap = new Bitmap(window.Width, window.Height))
                        {
                            window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                            bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "main-layout-light.png"));
                        }
                        CheckBounds(window);
                        ((Button)window.Controls.Find("theme", true)[0]).PerformClick();
                        ((Button)window.Controls.Find("language", true)[0]).PerformClick();
                        window.Size = window.MinimumSize;
                        Application.DoEvents();
                        CheckBounds(window);
                        using (var bitmap = new Bitmap(window.Width, window.Height))
                        {
                            window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                            bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "main-layout-dark.png"));
                        }
                        window.Close();
                    }
                }
                catch (Exception error) { failure = error; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) throw failure;
            Console.WriteLine("PASS native application initialized and rendered");
        }

        private static void CheckBounds(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (!child.Visible) continue;
                Check(child.Width > 10 && child.Left >= 0 && child.Right <= parent.ClientSize.Width + 1,
                    "horizontal layout: " + child.GetType().Name + " " + child.Text + " " + child.Bounds + " in " + parent.ClientSize);
                Check(child.Top >= 0 && child.Bottom <= parent.ClientSize.Height + 1,
                    "vertical layout: " + child.GetType().Name + " " + child.Text + " " + child.Bounds + " in " + parent.ClientSize);
            }
            foreach (Control child in parent.Controls)
                if (child.Visible) CheckBounds(child);
        }

        private static void Drain(Task task)
        {
            try { Check(Task.WaitAny(new[] { task }, 5000) == 0, "session stopped"); }
            catch (AggregateException) { }
        }

        private static void Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException("Expected " + typeof(T).Name);
        }

        private static void Check(bool success, string step)
        {
            if (!success) throw new InvalidOperationException(step);
        }
    }
}
