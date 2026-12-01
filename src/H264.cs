using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RabbitDesk
{
    internal sealed class H264 : IDisposable
    {
        private const int NeedInput = unchecked((int)0xc00d6d72);
        private const int StreamChange = unchecked((int)0xc00d6d61);
        private static readonly Guid TransformId = new Guid("bf94c121-5b05-4e6f-8000-ba598961414d");
        private static readonly Guid EncoderId = new Guid("6ca50344-051a-4ded-9779-a43305165e35");
        private static readonly Guid DecoderId = new Guid("62ce7e72-4c71-4d20-b15d-452831a87d9d");
        private static readonly Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        private static readonly Guid Subtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        private static readonly Guid Video = new Guid("73646976-0000-0010-8000-00aa00389b71");
        private static readonly Guid Nv12 = new Guid("3231564e-0000-0010-8000-00aa00389b71");
        private static readonly Guid Avc = new Guid("34363248-0000-0010-8000-00aa00389b71");
        private static readonly Guid Size = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        private static readonly Guid Rate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        private static readonly Guid Aspect = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        private static readonly Guid Interlace = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        private static readonly Guid Bitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        private static readonly Guid Profile = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036");
        private static readonly Guid Stride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        private static readonly Guid LowLatency = new Guid("9c27891a-ed7a-40e1-88e8-b22727a024ee");
        private static readonly Guid CodecApiId = new Guid("901db4c7-31ce-41a2-85dc-8fa0bf41b8da");
        private static readonly Guid MeanBitrate = new Guid("f7222374-2144-4815-b550-a37f8e12ee52");
        private readonly int width, height, fps;
        private readonly bool encode;
        private readonly long duration;
        private int stride;
        private long timestamp;
        private IntPtr transform;
        private bool started;

        internal H264(int width, int height, int fps, int bitrate, bool encode)
        {
            this.width = width;
            this.height = height;
            this.fps = fps;
            this.encode = encode;
            stride = width;
            duration = 10000000 / fps;
            IntPtr first = IntPtr.Zero, second = IntPtr.Zero, attributes = IntPtr.Zero;
            try
            {
                Com.Check(MFStartup(0x00020070, 0));
                started = true;
                var clsid = encode ? EncoderId : DecoderId;
                var iid = TransformId;
                Com.Check(CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out transform));
                if (Com.Method<GetPointer>(transform, 8)(transform, out attributes) == 0)
                {
                    var latency = LowLatency;
                    Com.Method<Set32>(attributes, 21)(attributes, ref latency, 1);
                }
                first = MediaType(Avc, encode ? bitrate : 0);
                second = MediaType(Nv12, 0);
                Com.Check(Com.Method<SetType>(transform, encode ? 16 : 15)(transform, 0, first, 0));
                Com.Check(Com.Method<SetType>(transform, encode ? 15 : 16)(transform, 0, second, 0));
                var notify = Com.Method<Notify>(transform, 23);
                Com.Check(notify(transform, 0x10000000, IntPtr.Zero));
                Com.Check(notify(transform, 0x10000003, IntPtr.Zero));
            }
            catch { Dispose(); throw; }
            finally
            {
                Com.Release(ref attributes);
                Com.Release(ref first);
                Com.Release(ref second);
            }
        }

        private IntPtr MediaType(Guid format, int bitrate)
        {
            IntPtr type;
            Com.Check(MFCreateMediaType(out type));
            try
            {
                var guid = Com.Method<SetGuid>(type, 24);
                var set32 = Com.Method<Set32>(type, 21);
                var set64 = Com.Method<Set64>(type, 22);
                var major = Major;
                var video = Video;
                var subtype = Subtype;
                var size = Size;
                var rate = Rate;
                var aspect = Aspect;
                var interlace = Interlace;
                Com.Check(guid(type, ref major, ref video));
                Com.Check(guid(type, ref subtype, ref format));
                Com.Check(set64(type, ref size, ((long)width << 32) | (uint)height));
                Com.Check(set64(type, ref rate, ((long)fps << 32) | 1));
                Com.Check(set64(type, ref aspect, (1L << 32) | 1));
                Com.Check(set32(type, ref interlace, 2));
                if (bitrate > 0)
                {
                    var bitrateId = Bitrate;
                    var profileId = Profile;
                    Com.Check(set32(type, ref bitrateId, bitrate));
                    Com.Check(set32(type, ref profileId, 66));
                }
                return type;
            }
            catch { Com.Release(ref type); throw; }
        }

        internal byte[] Encode(byte[] pixels)
        {
            return Process(pixels, 0, (data, length) =>
            {
                if (length <= 0 || length > Wire.MaxFrameBytes) throw new InvalidDataException("H.264 access unit exceeds limit.");
                var result = new byte[length + Wire.FrameHeaderBytes];
                Marshal.Copy(data, result, Wire.FrameHeaderBytes, length);
                return result;
            });
        }

        internal Bitmap Decode(byte[] frame)
        {
            return Process(frame, Wire.FrameHeaderBytes, ToBitmap);
        }

        internal bool SetBitrate(int bitsPerSecond)
        {
            var iid = CodecApiId;
            IntPtr codec;
            if (!encode || Marshal.QueryInterface(transform, ref iid, out codec) != 0) return false;
            try
            {
                var property = MeanBitrate;
                var value = new Variant { Type = 19, Value = bitsPerSecond };
                return Com.Method<SetCodecValue>(codec, 9)(codec, ref property, ref value) == 0;
            }
            finally { Com.Release(ref codec); }
        }

        private T Process<T>(byte[] bytes, int offset, Func<IntPtr, int, T> read) where T : class
        {
            IntPtr input = NewSample(bytes.Length - offset, 0, bytes, offset);
            try
            {
                Com.Check(Com.Method<SampleTime>(input, 36)(input, timestamp));
                Com.Check(Com.Method<SampleTime>(input, 38)(input, duration));
                timestamp += duration;
                Com.Check(Com.Method<TransformInput>(transform, 24)(transform, 0, input, 0));
            }
            finally { Com.Release(ref input); }

            for (int attempt = 0; attempt < 3; attempt++)
            {
                OutputInfo info;
                Com.Check(Com.Method<GetOutputInfo>(transform, 7)(transform, 0, out info));
                int max = encode ? 16 * 1024 * 1024 : 8 * 1024 * 1024;
                if (info.Size < 0 || info.Size > max) throw new InvalidDataException("Invalid decoder buffer size.");
                IntPtr sample = (info.Flags & 0x300) != 0 ? IntPtr.Zero : NewSample(info.Size, info.Alignment, null, 0);
                var output = new OutputBuffer { Sample = sample };
                try
                {
                    int status;
                    int result = Com.Method<TransformOutput>(transform, 25)(transform, 0, 1, ref output, out status);
                    if (result == NeedInput) return null;
                    if (result == StreamChange && !encode)
                    {
                        SetDecoderOutput();
                        continue;
                    }
                    Com.Check(result);
                    if (output.Sample == IntPtr.Zero) return null;
                    IntPtr buffer;
                    Com.Check(Com.Method<GetPointer>(output.Sample, 41)(output.Sample, out buffer));
                    try
                    {
                        IntPtr data;
                        int capacity, length;
                        Com.Check(Com.Method<LockBuffer>(buffer, 3)(buffer, out data, out capacity, out length));
                        try { return read(data, length); }
                        finally { Com.Check(Com.Method<UnlockBuffer>(buffer, 4)(buffer)); }
                    }
                    finally { Com.Release(ref buffer); }
                }
                finally
                {
                    if (output.Sample != sample) Com.Release(ref output.Sample);
                    Com.Release(ref output.Events);
                    Com.Release(ref sample);
                }
            }
            throw new InvalidDataException("Repeated decoder format changes.");
        }

        private void SetDecoderOutput()
        {
            for (uint index = 0; index < 32; index++)
            {
                IntPtr type;
                int result = Com.Method<AvailableType>(transform, 14)(transform, 0, index, out type);
                if (result < 0) break;
                try
                {
                    Guid format, subtype = Subtype;
                    long size;
                    var sizeId = Size;
                    if (Com.Method<GetGuid>(type, 10)(type, ref subtype, out format) != 0 || format != Nv12 ||
                        Com.Method<Get64>(type, 8)(type, ref sizeId, out size) != 0 ||
                        (int)(size >> 32) != width || (int)size != height) continue;
                    Com.Check(Com.Method<SetType>(transform, 16)(transform, 0, type, 0));
                    var strideId = Stride;
                    int value;
                    if (Com.Method<Get32>(type, 7)(type, ref strideId, out value) == 0) stride = value;
                    if (stride < width || stride > 4096) throw new InvalidDataException("Invalid decoder stride.");
                    return;
                }
                finally { Com.Release(ref type); }
            }
            throw new InvalidDataException("H.264 stream changed its dimensions.");
        }

        private static IntPtr NewSample(int size, int alignment, byte[] bytes, int offset)
        {
            IntPtr sample, buffer = IntPtr.Zero;
            Com.Check(MFCreateSample(out sample));
            try
            {
                Com.Check(MFCreateAlignedMemoryBuffer(size, alignment, out buffer));
                if (bytes != null)
                {
                    IntPtr data;
                    int capacity, length;
                    Com.Check(Com.Method<LockBuffer>(buffer, 3)(buffer, out data, out capacity, out length));
                    try { Marshal.Copy(bytes, offset, data, size); }
                    finally { Com.Check(Com.Method<UnlockBuffer>(buffer, 4)(buffer)); }
                    Com.Check(Com.Method<BufferLength>(buffer, 6)(buffer, size));
                }
                Com.Check(Com.Method<AddBuffer>(sample, 42)(sample, buffer));
                return sample;
            }
            catch { Com.Release(ref sample); throw; }
            finally { Com.Release(ref buffer); }
        }

        private unsafe Bitmap ToBitmap(IntPtr data, int length)
        {
            if (length < stride * height * 3 / 2) throw new InvalidDataException("Invalid NV12 surface.");
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);
            try
            {
                var bits = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, bitmap.PixelFormat);
                try
                {
                    byte* luma = (byte*)data;
                    byte* chroma = luma + stride * height;
                    int columns = width, rows = height, sourceStride = stride, destinationStride = bits.Stride;
                    for (int y = 0; y < rows; y += 2)
                    {
                        byte* top = luma + y * sourceStride;
                        byte* bottom = top + sourceStride;
                        byte* colors = chroma + y / 2 * sourceStride;
                        uint* topOutput = (uint*)((byte*)bits.Scan0 + destinationStride * y);
                        uint* bottomOutput = (uint*)((byte*)topOutput + destinationStride);
                        for (int x = 0; x < columns; x += 2)
                        {
                            int u = colors[x] - 128, v = colors[x + 1] - 128;
                            int blue = 516 * u + 128;
                            int green = 128 - 100 * u - 208 * v;
                            int red = 409 * v + 128;
                            topOutput[x] = Pixel(top[x], blue, green, red);
                            topOutput[x + 1] = Pixel(top[x + 1], blue, green, red);
                            bottomOutput[x] = Pixel(bottom[x], blue, green, red);
                            bottomOutput[x + 1] = Pixel(bottom[x + 1], blue, green, red);
                        }
                    }
                }
                finally { bitmap.UnlockBits(bits); }
                return bitmap;
            }
            catch { bitmap.Dispose(); throw; }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint Pixel(int luma, int blue, int green, int red)
        {
            int scaled = 298 * Math.Max(0, luma - 16);
            return (uint)(Clamp((scaled + blue) >> 8) | Clamp((scaled + green) >> 8) << 8 | Clamp((scaled + red) >> 8) << 16);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Clamp(int value) { return value < 0 ? 0 : (value > 255 ? 255 : value); }

        public void Dispose()
        {
            Com.Release(ref transform);
            if (started)
            {
                MFShutdown();
                started = false;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OutputInfo { internal int Flags, Size, Alignment; }
        [StructLayout(LayoutKind.Sequential)]
        private struct OutputBuffer { internal uint Id; internal IntPtr Sample; internal uint Status; internal IntPtr Events; }
        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct Variant { [FieldOffset(0)] internal ushort Type; [FieldOffset(8)] internal int Value; }

        private delegate int GetPointer(IntPtr self, out IntPtr value);
        private delegate int GetGuid(IntPtr self, ref Guid key, out Guid value);
        private delegate int Get32(IntPtr self, ref Guid key, out int value);
        private delegate int Get64(IntPtr self, ref Guid key, out long value);
        private delegate int SetGuid(IntPtr self, ref Guid key, ref Guid value);
        private delegate int Set32(IntPtr self, ref Guid key, int value);
        private delegate int Set64(IntPtr self, ref Guid key, long value);
        private delegate int SetType(IntPtr self, uint id, IntPtr type, uint flags);
        private delegate int Notify(IntPtr self, uint message, IntPtr value);
        private delegate int SampleTime(IntPtr self, long value);
        private delegate int AddBuffer(IntPtr self, IntPtr buffer);
        private delegate int LockBuffer(IntPtr self, out IntPtr data, out int capacity, out int length);
        private delegate int UnlockBuffer(IntPtr self);
        private delegate int BufferLength(IntPtr self, int length);
        private delegate int TransformInput(IntPtr self, uint stream, IntPtr sample, uint flags);
        private delegate int TransformOutput(IntPtr self, uint flags, uint count, ref OutputBuffer output, out int status);
        private delegate int GetOutputInfo(IntPtr self, uint id, out OutputInfo info);
        private delegate int AvailableType(IntPtr self, uint id, uint index, out IntPtr type);
        private delegate int SetCodecValue(IntPtr self, ref Guid property, ref Variant value);
        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer,
            uint context, ref Guid iid, out IntPtr instance);
        [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll")] private static extern int MFShutdown();
        [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfplat.dll")] private static extern int MFCreateSample(out IntPtr sample);
        [DllImport("mfplat.dll")] private static extern int MFCreateAlignedMemoryBuffer(int size, int alignment, out IntPtr buffer);
    }
}
