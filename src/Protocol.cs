using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace RabbitDesk
{
    internal sealed class Invitation
    {
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        internal readonly byte[] Pin;
        internal readonly byte[] Secret;

        internal Invitation(byte[] pin, byte[] secret)
        {
            Pin = pin;
            Secret = secret;
        }

        internal string Id { get { return Pin.Length == 32 ? Encode(Pin) : HumanCode(Pin); } }
        internal string Password { get { return Pin.Length == 32 ? Encode(Secret) : HumanCode(Secret); } }
        internal string Code { get { return (Pin.Length == 32 ? "RD1." : "RD3.") + Id + "." + Password; } }

        internal bool MatchesCertificate(byte[] certificate)
        {
            var digest = Digest(certificate);
            int difference = 0;
            for (int i = 0; i < Pin.Length; i++) difference |= Pin[i] ^ digest[i];
            return difference == 0;
        }

        internal byte[] RouteToken(byte purpose = 1)
        {
            var bytes = new byte[1 + Pin.Length + Secret.Length];
            bytes[0] = purpose;
            Buffer.BlockCopy(Pin, 0, bytes, 1, Pin.Length);
            Buffer.BlockCopy(Secret, 0, bytes, 1 + Pin.Length, Secret.Length);
            try { return Digest(bytes); }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }

        internal static Invitation Parse(string value)
        {
            if (value == null || value.Length > 128) throw new FormatException();
            var parts = value.Trim().Split('.');
            if (parts.Length != 3) throw new FormatException();
            if (parts[0] == "RD3") return ParsePair(parts[1], parts[2]);
            if (parts[0] == "RD1" && parts[1].Length == 43 && parts[2].Length == 22)
                return new Invitation(Decode(parts[1], 32), Decode(parts[2], 16));
            throw new FormatException();
        }

        internal static Invitation ParsePair(string id, string password)
        {
            id = id.Trim();
            password = password.Trim();
            if (id.Length == 43 && password.Length == 22)
                return new Invitation(Decode(id, 32), Decode(password, 16));
            return new Invitation(ReadHumanCode(id), ReadHumanCode(password));
        }

        internal static Invitation FromCertificate(byte[] certificate)
        {
            var pin = new byte[16];
            Buffer.BlockCopy(Digest(certificate), 0, pin, 0, pin.Length);
            return new Invitation(pin, Random(16));
        }

        private static string HumanCode(byte[] bytes)
        {
            var result = new StringBuilder(32);
            int remainder = 0, bits = 0, symbols = 0;
            foreach (byte value in bytes)
            {
                remainder = (remainder << 8) | value;
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    if (symbols > 0 && symbols % 4 == 0) result.Append('-');
                    result.Append(Alphabet[(remainder >> bits) & 31]);
                    symbols++;
                }
            }
            if (bits > 0)
            {
                if (symbols % 4 == 0) result.Append('-');
                result.Append(Alphabet[(remainder << (5 - bits)) & 31]);
            }
            return result.ToString();
        }

        private static byte[] ReadHumanCode(string code)
        {
            if (code.Length > 64) throw new FormatException();
            var bytes = new byte[16];
            int remainder = 0, bits = 0, count = 0, symbols = 0;
            foreach (char input in code)
            {
                if (input == '-' || input == ' ') continue;
                char normalized = char.ToUpperInvariant(input);
                if (normalized == 'O') normalized = '0';
                if (normalized == 'I' || normalized == 'L') normalized = '1';
                int value = Alphabet.IndexOf(normalized);
                if (value < 0 || ++symbols > 26) throw new FormatException();
                remainder = (remainder << 5) | value;
                bits += 5;
                if (bits < 8) continue;
                bits -= 8;
                bytes[count++] = (byte)(remainder >> bits);
            }
            if (count != bytes.Length || symbols != 26 || (remainder & ((1 << bits) - 1)) != 0) throw new FormatException();
            return bytes;
        }

        internal static byte[] Digest(byte[] value)
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(value);
        }

        internal static byte[] Random(int length)
        {
            var bytes = new byte[length];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return bytes;
        }

        internal static bool Equal(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            int difference = 0;
            for (int i = 0; i < left.Length; i++) difference |= left[i] ^ right[i];
            return difference == 0;
        }

        private static string Encode(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static byte[] Decode(string value, int length)
        {
            string base64 = value.Replace('-', '+').Replace('_', '/');
            var decoded = Convert.FromBase64String(base64.PadRight((base64.Length + 3) / 4 * 4, '='));
            if (decoded.Length != length || Encode(decoded) != value) throw new FormatException();
            return decoded;
        }
    }

    internal sealed class RelayAddress
    {
        internal readonly string Host;
        internal readonly int Port;
        internal readonly byte[] Pin;

        private RelayAddress(string host, int port, byte[] pin) { Host = host; Port = port; Pin = pin; }

        internal static RelayAddress Parse(string value)
        {
            Uri uri;
            if (!Uri.TryCreate("https://" + value.Trim(), UriKind.Absolute, out uri) || uri.UserInfo.Length != 0 ||
                uri.AbsolutePath != "/" || uri.Query.Length != 0 ||
                (uri.HostNameType != UriHostNameType.Dns && uri.HostNameType != UriHostNameType.IPv4))
                throw new FormatException("Invalid relay address.");
            byte[] pin = null;
            if (uri.Fragment.Length != 0)
            {
                if (uri.Fragment.Length != 65) throw new FormatException("Invalid relay fingerprint.");
                pin = new byte[32];
                for (int i = 0; i < pin.Length; i++) pin[i] = Convert.ToByte(uri.Fragment.Substring(1 + 2 * i, 2), 16);
            }
            return new RelayAddress(uri.IdnHost, uri.Port, pin);
        }

        internal bool Validate(X509Certificate certificate, SslPolicyErrors errors)
        {
            if (Pin == null) return errors == SslPolicyErrors.None;
            if (certificate == null || !Invitation.Equal(Pin, Invitation.Digest(certificate.GetRawCertData()))) return false;
            using (var match = new X509Certificate2(certificate))
                return DateTime.Now >= match.NotBefore && DateTime.Now <= match.NotAfter;
        }
    }

    internal sealed class PeerLink : IDisposable
    {
        internal const int Port = 45321;
        internal const int HandshakeTimeout = 5000;
        private readonly TcpClient socket;
        private readonly bool relayRoute;
        private SslStream relayStream;
        private int closed;
        internal SslStream Stream { get; private set; }
        internal bool ViaRelay { get { return relayRoute; } }
        internal string RemoteAddress { get { return relayRoute ? "Relay" : ((IPEndPoint)socket.Client.RemoteEndPoint).Address.ToString(); } }

        internal PeerLink(TcpClient socket, bool relayRoute = false)
        {
            this.socket = socket;
            this.relayRoute = relayRoute;
            socket.NoDelay = true;
            socket.SendBufferSize = 64 * 1024;
            socket.ReceiveBufferSize = 128 * 1024;
        }

        internal static PeerLink Dial(IPAddress address)
        {
            return Dial(address.ToString(), Port, false);
        }

        internal static PeerLink Dial(RelayAddress address)
        {
            return Dial(address.Host, address.Port, true);
        }

        private static PeerLink Dial(string address, int port, bool relay)
        {
            var socket = new TcpClient(AddressFamily.InterNetwork);
            try
            {
                var connect = socket.ConnectAsync(address, port);
                if (!connect.Wait(HandshakeTimeout)) throw new IOException("Connection timed out.");
                return new PeerLink(socket, relay);
            }
            catch { socket.Close(); throw; }
        }

        internal void RegisterRelay(RelayAddress address, Invitation invite, bool host)
        {
            var network = socket.GetStream();
            network.ReadTimeout = network.WriteTimeout = HandshakeTimeout;
            relayStream = new SslStream(network, false, (sender, cert, chain, errors) => address.Validate(cert, errors));
            using (new Timer(_ => DisposeTransport(), null, HandshakeTimeout, Timeout.Infinite))
            {
                relayStream.AuthenticateAsClient(address.Host, new X509CertificateCollection(), SslProtocols.Tls12, false);
                if (!relayStream.IsEncrypted || !relayStream.IsSigned || relayStream.CipherStrength < 128)
                    throw new AuthenticationException("A strong encrypted relay connection is required.");
                var message = new byte[37];
                message[0] = (byte)'R'; message[1] = (byte)'D'; message[2] = (byte)'R'; message[3] = (byte)'1';
                message[4] = (byte)(host ? 'H' : 'V');
                var token = invite.RouteToken();
                try
                {
                    Buffer.BlockCopy(token, 0, message, 5, token.Length);
                    relayStream.Write(message, 0, message.Length);
                    int reply = relayStream.ReadByte();
                    if (reply == (host ? 1 : 2)) return;
                    if (reply == 3) throw new IOException("The relay invitation is unavailable or expired.");
                    throw new IOException("The relay is unavailable or at capacity.");
                }
                finally
                {
                    Array.Clear(token, 0, token.Length);
                    Array.Clear(message, 5, token.Length);
                }
            }
        }

        internal void WaitForRelayViewer()
        {
            relayStream.ReadTimeout = 310000;
            if (relayStream.ReadByte() != 2) throw new IOException("The relay invitation expired.");
        }

        internal static X509Certificate2 CreateCertificate()
        {
            using (var key = new RSACng(2048))
            {
                var request = new CertificateRequest("CN=RabbitDesk session", key, HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1);
                request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
                request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
                using (var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),
                    DateTimeOffset.UtcNow.AddDays(1)))
                {
                    string password = Convert.ToBase64String(Invitation.Random(32));
                    byte[] pfx = certificate.Export(X509ContentType.Pkcs12, password);
                    try
                    {
                        return new X509Certificate2(pfx, password, X509KeyStorageFlags.UserKeySet);
                    }
                    finally { Array.Clear(pfx, 0, pfx.Length); }
                }
            }
        }

        internal void AuthenticateHost(X509Certificate2 certificate)
        {
            Stream = new SslStream(Transport, true);
            SetTimeouts(HandshakeTimeout, HandshakeTimeout);
            Stream.AuthenticateAsServer(certificate, false, SslProtocols.Tls12, false);
            CheckEncryption();
        }

        internal void AuthenticateViewer(Invitation invitation)
        {
            Stream = new SslStream(Transport, true, (sender, certificate, chain, error) =>
                certificate != null && invitation.MatchesCertificate(certificate.GetRawCertData()));
            SetTimeouts(HandshakeTimeout, HandshakeTimeout);
            Stream.AuthenticateAsClient("RabbitDesk session", new X509CertificateCollection(), SslProtocols.Tls12, false);
            CheckEncryption();
        }

        private void CheckEncryption()
        {
            if (!Stream.IsEncrypted || !Stream.IsSigned || Stream.CipherStrength < 128)
                throw new AuthenticationException("A strong encrypted connection is required.");
        }

        internal void SetTimeouts(int read, int write)
        {
            Stream.ReadTimeout = read;
            Stream.WriteTimeout = write;
        }

        private Stream Transport { get { return relayStream == null ? (Stream)socket.GetStream() : relayStream; } }

        internal void DisposeTransport()
        {
            if (Interlocked.Exchange(ref closed, 1) == 0) socket.Close();
        }

        public void Dispose()
        {
            DisposeTransport();
            try { if (Stream != null) Stream.Dispose(); }
            finally { if (relayStream != null) relayStream.Dispose(); }
        }
    }

    internal enum Message : byte
    {
        Authenticate = 1, Denied, Accepted, Frame, MouseMove, MouseButton, Wheel, Key,
        ReleaseInput, Ping, Pong, Chat, Clipboard
    }

    internal static class Wire
    {
        internal const int MaxFrameBytes = 2 * 1024 * 1024;
        internal const int FrameHeaderBytes = 24;
        internal const int MaxTextBytes = 4096;
        internal static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        internal static void Send(Stream stream, Message kind, byte[] body)
        {
            var header = new byte[5];
            header[0] = (byte)kind;
            PutInt(header, 1, body.Length);
            stream.Write(header, 0, header.Length);
            if (body.Length != 0) stream.Write(body, 0, body.Length);
        }

        internal static Message Receive(Stream stream, out byte[] body, Func<Message, int, bool> validate)
        {
            var header = new byte[5];
            ReadExactly(stream, header);
            var kind = (Message)header[0];
            int size = GetInt(header, 1);
            if (size < 0 || size > MaxFrameBytes + FrameHeaderBytes || !validate(kind, size))
                throw new InvalidDataException("Invalid RabbitDesk message.");
            body = new byte[size];
            ReadExactly(stream, body);
            return kind;
        }

        internal static bool IsViewerMessage(Message kind, int size)
        {
            switch (kind)
            {
                case Message.MouseMove: return size == 8;
                case Message.MouseButton: return size == 10;
                case Message.Key: return size == 3;
                case Message.Wheel: return size == 12;
                case Message.ReleaseInput: return size == 0;
                case Message.Ping: return size == 8;
                case Message.Chat:
                case Message.Clipboard: return size > 0 && size <= MaxTextBytes;
                default: return false;
            }
        }

        internal static bool IsHostMessage(Message kind, int size)
        {
            switch (kind)
            {
                case Message.Frame: return size > FrameHeaderBytes && size <= MaxFrameBytes + FrameHeaderBytes;
                case Message.Pong: return size == 8;
                case Message.Chat:
                case Message.Clipboard: return size > 0 && size <= MaxTextBytes;
                default: return false;
            }
        }

        internal static int GetInt(byte[] bytes, int offset)
        {
            return bytes[offset] | bytes[offset + 1] << 8 | bytes[offset + 2] << 16 | bytes[offset + 3] << 24;
        }

        internal static void PutInt(byte[] bytes, int offset, int value)
        {
            for (int i = 0; i < 4; i++) bytes[offset + i] = (byte)(value >> (i * 8));
        }

        private static void ReadExactly(Stream stream, byte[] body)
        {
            for (int offset = 0; offset < body.Length;)
            {
                int count = stream.Read(body, offset, body.Length - offset);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
        }
    }
}
