using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace RabbitDesk
{
    internal static class Com
    {
        internal static T Method<T>(IntPtr instance, int slot) where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(instance);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(vtable, slot * IntPtr.Size), typeof(T));
        }

        internal static void Check(int result)
        {
            if (result < 0) Marshal.ThrowExceptionForHR(result, new IntPtr(-1));
        }

        internal static void Release(ref IntPtr pointer)
        {
            if (pointer == IntPtr.Zero) return;
            Marshal.Release(pointer);
            pointer = IntPtr.Zero;
        }
    }

    internal sealed class DesktopCapture : IDisposable
    {
        private const int NotFound = unchecked((int)0x887a0002);
        private const int WaitTimeout = unchecked((int)0x887a0027);
        private static readonly Guid Factory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        private static readonly Guid Output1 = new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        private static readonly Guid Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        private IntPtr device, context, duplication, staging;
        private IntPtr monitor;
        private int rotation, sourceWidth, sourceHeight;
        private readonly int[] horizontal, vertical;
        private Acquire acquire;
        private ReleaseFrame releaseFrame;
        private CopyResource copyResource;
        private Map map;
        private Unmap unmap;
        internal Rectangle Bounds { get; private set; }
        internal int Width { get; private set; }
        internal int Height { get; private set; }

        internal DesktopCapture(string monitorName, Quality quality)
        {
            IntPtr factory = IntPtr.Zero;
            try
            {
                var iid = Factory1;
                Com.Check(CreateDXGIFactory1(ref iid, out factory));
                OpenOutput(factory, monitorName);
                acquire = Com.Method<Acquire>(duplication, 8);
                releaseFrame = Com.Method<ReleaseFrame>(duplication, 14);
                copyResource = Com.Method<CopyResource>(context, 47);
                map = Com.Method<Map>(context, 14);
                unmap = Com.Method<Unmap>(context, 15);
                double scale = Math.Min(1, Math.Min((double)quality.MaxWidth / Bounds.Width,
                    (double)quality.MaxHeight / Bounds.Height));
                Width = Dimension(Bounds.Width, scale);
                Height = Dimension(Bounds.Height, scale);
                horizontal = new int[Width];
                vertical = new int[Height];
                for (int x = 0; x < Width; x++) horizontal[x] = x * Bounds.Width / Width;
                for (int y = 0; y < Height; y++) vertical[y] = y * Bounds.Height / Height;
            }
            catch { Dispose(); throw; }
            finally { Com.Release(ref factory); }
        }

        private static int Dimension(int source, double scale)
        {
            return Math.Max(64, (int)(source * scale) / 16 * 16);
        }

        private void OpenOutput(IntPtr factory, string monitorName)
        {
            var adapterAt = Com.Method<Enumerate>(factory, 12);
            for (uint adapterIndex = 0; ; adapterIndex++)
            {
                IntPtr adapter;
                int result = adapterAt(factory, adapterIndex, out adapter);
                if (result == NotFound) break;
                Com.Check(result);
                try
                {
                    if (TryAdapter(adapter, monitorName)) return;
                }
                finally { Com.Release(ref adapter); }
            }
            throw new InvalidOperationException("The selected display is unavailable.");
        }

        private bool TryAdapter(IntPtr adapter, string monitorName)
        {
            var outputAt = Com.Method<Enumerate>(adapter, 7);
            for (uint outputIndex = 0; ; outputIndex++)
            {
                IntPtr output;
                int result = outputAt(adapter, outputIndex, out output);
                if (result == NotFound) return false;
                Com.Check(result);
                IntPtr output1 = IntPtr.Zero;
                try
                {
                    OutputDescription description;
                    Com.Check(Com.Method<GetOutputDescription>(output, 7)(output, out description));
                    if (description.Attached == 0 || (monitorName != null && description.Name != monitorName)) continue;
                    int featureLevel;
                    Com.Check(D3D11CreateDevice(adapter, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7,
                        out device, out featureLevel, out context));
                    var iid = Output1;
                    Com.Check(Marshal.QueryInterface(output, ref iid, out output1));
                    Com.Check(Com.Method<DuplicateOutput>(output1, 22)(output1, device, out duplication));
                    Bounds = description.Bounds.Rectangle;
                    rotation = description.Rotation;
                    monitor = description.Monitor;
                    return true;
                }
                finally
                {
                    Com.Release(ref output1);
                    Com.Release(ref output);
                }
            }
        }

        internal bool IsCurrent()
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            return GetMonitorInfo(monitor, ref info) && info.Bounds.Rectangle == Bounds;
        }

        internal unsafe bool ReadNv12(byte[] nv12, out Point cursor)
        {
            cursor = new Point(-1, -1);
            IntPtr resource, texture = IntPtr.Zero;
            FrameInfo frame;
            int result = acquire(duplication, 40, out frame, out resource);
            if (result == WaitTimeout) return false;
            Com.Check(result);
            try
            {
                if (frame.PointerVisible != 0)
                    cursor = new Point(frame.PointerX * Width / Bounds.Width, frame.PointerY * Height / Bounds.Height);
                var iid = Texture2D;
                Com.Check(Marshal.QueryInterface(resource, ref iid, out texture));
                if (staging == IntPtr.Zero) CreateStaging(texture);
                copyResource(context, staging, texture);
                Mapped mapped;
                Com.Check(map(context, staging, 0, 1, 0, out mapped));
                try { ConvertPixels((byte*)mapped.Data, (int)mapped.Pitch, nv12); }
                finally { unmap(context, staging, 0); }
                return true;
            }
            finally
            {
                Com.Release(ref texture);
                Com.Release(ref resource);
                Com.Check(releaseFrame(duplication));
            }
        }

        private void CreateStaging(IntPtr texture)
        {
            TextureDescription desc;
            Com.Method<GetTextureDescription>(texture, 10)(texture, out desc);
            sourceWidth = desc.Width;
            sourceHeight = desc.Height;
            bool rotated = rotation == 2 || rotation == 4;
            if (sourceWidth != (rotated ? Bounds.Height : Bounds.Width) ||
                sourceHeight != (rotated ? Bounds.Width : Bounds.Height) || desc.Format != 87)
                throw new InvalidOperationException("Desktop geometry changed.");
            desc.Usage = 3;
            desc.BindFlags = 0;
            desc.CpuAccessFlags = 0x20000;
            desc.MiscFlags = 0;
            Com.Check(Com.Method<CreateTexture>(device, 5)(device, ref desc, IntPtr.Zero, out staging));
        }

        private unsafe void ConvertPixels(byte* source, int pitch, byte[] nv12)
        {
            int rowStep = pitch, columnStep = 4;
            switch (rotation)
            {
                case 2:
                    source += (sourceHeight - 1) * pitch;
                    rowStep = 4; columnStep = -pitch; break;
                case 3:
                    source += (sourceHeight - 1) * pitch + (sourceWidth - 1) * 4;
                    rowStep = -pitch; columnStep = -4; break;
                case 4:
                    source += (sourceWidth - 1) * 4;
                    rowStep = -4; columnStep = pitch; break;
            }
            fixed (byte* output = nv12)
            fixed (int* columns = horizontal)
            fixed (int* rows = vertical)
            {
                byte* uv = output + Width * Height;
                int width = Width, height = Height;
                for (int y = 0; y < height; y++)
                {
                    bool chromaRow = (y & 1) == 0;
                    byte* row = source + rows[y] * rowStep;
                    byte* luminance = output + y * width;
                    byte* chroma = uv + y / 2 * width;
                    for (int x = 0; x < width; x++)
                    {
                        byte* pixel = row + columns[x] * columnStep;
                        int b = pixel[0], g = pixel[1], r = pixel[2];
                        luminance[x] = (byte)(((66 * r + 129 * g + 25 * b + 128) >> 8) + 16);
                        if (!chromaRow || (x & 1) != 0) continue;
                        chroma[x] = (byte)(((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128);
                        chroma[x + 1] = (byte)(((112 * r - 94 * g - 18 * b + 128) >> 8) + 128);
                    }
                }
            }
        }

        public void Dispose()
        {
            Com.Release(ref staging);
            Com.Release(ref duplication);
            Com.Release(ref context);
            Com.Release(ref device);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            internal int Left, Top, Right, Bottom;
            internal Rectangle Rectangle { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OutputDescription
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Name;
            internal Rect Bounds;
            internal int Attached, Rotation;
            internal IntPtr Monitor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { internal int Size; internal Rect Bounds, Work; internal int Flags; }

        [StructLayout(LayoutKind.Sequential)]
        private struct FrameInfo
        {
            internal long LastPresent, LastMouse;
            internal int Accumulated, Coalesced, ProtectedContent, PointerX, PointerY, PointerVisible, Metadata, PointerShape;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TextureDescription
        {
            internal int Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality;
            internal int Usage, BindFlags, CpuAccessFlags, MiscFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Mapped { internal IntPtr Data; internal uint Pitch, DepthPitch; }

        private delegate int Enumerate(IntPtr self, uint index, out IntPtr value);
        private delegate int GetOutputDescription(IntPtr self, out OutputDescription desc);
        private delegate int DuplicateOutput(IntPtr self, IntPtr device, out IntPtr value);
        private delegate int Acquire(IntPtr self, uint timeout, out FrameInfo frame, out IntPtr resource);
        private delegate int ReleaseFrame(IntPtr self);
        private delegate void GetTextureDescription(IntPtr self, out TextureDescription desc);
        private delegate int CreateTexture(IntPtr self, ref TextureDescription desc, IntPtr initialData, out IntPtr texture);
        private delegate void CopyResource(IntPtr self, IntPtr destination, IntPtr source);
        private delegate int Map(IntPtr self, IntPtr resource, uint subresource, int type, int flags, out Mapped mapped);
        private delegate void Unmap(IntPtr self, IntPtr resource, uint subresource);
        [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
        [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(IntPtr adapter, int driverType,
            IntPtr software, uint flags, IntPtr featureLevels, uint count, uint sdkVersion,
            out IntPtr device, out int level, out IntPtr context);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    }

    internal sealed class Quality
    {
        internal readonly string Name;
        internal readonly int MaxWidth, MaxHeight, Fps, Bitrate;
        internal readonly bool Adaptive;

        private Quality(string name, int width, int height, int fps, int bitrate, bool adaptive = false)
        {
            Name = name;
            MaxWidth = width;
            MaxHeight = height;
            Fps = fps;
            Bitrate = bitrate;
            Adaptive = adaptive;
        }

        public override string ToString() { return Name; }

        internal static readonly Quality[] Presets = {
            new Quality("Rabbit Turbo", 1280, 720, 30, 2400000),
            new Quality("Smooth", 1920, 1088, 60, 7500000),
            new Quality("Balanced", 1920, 1088, 30, 4500000),
            new Quality("Crystal Clear", 1920, 1088, 30, 10000000),
            new Quality("Low Bandwidth", 960, 544, 15, 900000),
            new Quality("Auto", 1920, 1088, 60, 6500000, true)
        };
    }
}
