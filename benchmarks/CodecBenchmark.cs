using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace RabbitDesk
{
    internal static class CodecBenchmark
    {
        internal static int Run()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string cpu = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                "ProcessorNameString", "Unknown CPU") as string;
            Console.WriteLine("{0} | {1} logical processors | {2}", cpu, Environment.ProcessorCount, Environment.OSVersion);
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "codec-local.csv");
            using (var output = new StreamWriter(path))
            {
                output.WriteLine("width,height,target_fps,target_bitrate_bps,sample,encode_ms,decode_to_rgb_ms,access_unit_bytes");
                Measure(output, 1280, 720, 30, 2400000);
                Measure(output, 1920, 1072, 30, 4500000);
            }
            return 0;
        }

        private static void Measure(StreamWriter output, int width, int height, int fps, int bitrate)
        {
            const int warmup = 24, samples = 150;
            var encode = new double[samples];
            var decode = new double[samples];
            var combined = new double[samples];
            var nv12 = new byte[width * height * 3 / 2];
            for (int i = width * height; i < nv12.Length; i++) nv12[i] = 128;
            using (var encoder = new H264(width, height, fps, bitrate, true))
            using (var decoder = new H264(width, height, fps, 0, false))
            {
                for (int frame = -warmup; frame < samples; frame++)
                {
                    int phase = frame + warmup;
                    int boxX = phase * 7 % (width - 120), boxY = phase * 3 % (height - 64);
                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            bool box = x >= boxX && x < boxX + 120 && y >= boxY && y < boxY + 64;
                            nv12[y * width + x] = box ? (byte)80 : ((x / 8 + y / 13) % 11 < 2 ? (byte)35 : (byte)222);
                        }
                    }
                    long start = Stopwatch.GetTimestamp();
                    var accessUnit = encoder.Encode(nv12);
                    long middle = Stopwatch.GetTimestamp();
                    if (accessUnit == null) throw new InvalidOperationException("Encoder delayed a benchmark sample.");
                    using (var bitmap = decoder.Decode(accessUnit))
                    {
                        long end = Stopwatch.GetTimestamp();
                        if (bitmap == null) throw new InvalidOperationException("Decoder delayed a benchmark sample.");
                        if (frame < 0) continue;
                        encode[frame] = Milliseconds(middle - start);
                        decode[frame] = Milliseconds(end - middle);
                        combined[frame] = Milliseconds(end - start);
                        output.WriteLine("{0},{1},{2},{3},{4},{5:F4},{6:F4},{7}", width, height, fps, bitrate, frame,
                            encode[frame], decode[frame], accessUnit.Length - Wire.FrameHeaderBytes);
                    }
                }
            }
            Console.WriteLine("{0}×{1} {2} samples · median/P95/P99 in ms", width, height, samples);
            Console.WriteLine("  Encode: {0}  Decode+RGB: {1}  Combined: {2}", Percentiles(encode), Percentiles(decode), Percentiles(combined));
        }

        private static double Milliseconds(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }

        private static string Percentiles(double[] series)
        {
            Array.Sort(series);
            return string.Join("/", new[] { 0.5, 0.95, 0.99 }
                .Select(p => series[(int)Math.Ceiling(series.Length * p) - 1].ToString("F2")));
        }
    }
}
