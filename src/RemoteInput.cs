using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace RabbitDesk
{
    internal sealed class RemoteInput : IDisposable
    {
        private readonly HashSet<int> keys = new HashSet<int>();
        private readonly HashSet<int> buttons = new HashSet<int>();
        private readonly Rectangle display;

        internal RemoteInput(Rectangle display) { this.display = display; }

        internal void Apply(Message kind, byte[] body)
        {
            switch (kind)
            {
                case Message.ReleaseInput:
                    Dispose();
                    return;
                case Message.Key:
                    int scan = body[0], extended = body[1], up = body[2];
                    if (scan == 0 || scan > 127 || extended > 1 || up > 1) throw Invalid();
                    int key = scan | extended << 8;
                    if (up == 1 && !keys.Contains(key)) return;
                    if (SendKey(key, up == 1))
                    {
                        if (up == 1) keys.Remove(key);
                        else keys.Add(key);
                    }
                    return;
                case Message.MouseMove:
                    Move(body);
                    return;
                case Message.MouseButton:
                    int button = body[8];
                    if (button < 1 || button > 3 || body[9] > 1) throw Invalid();
                    bool release = body[9] == 1;
                    if (release && !buttons.Contains(button)) return;
                    bool positioned = Move(body);
                    if ((!release && !positioned) || !SendMouse(0, 0, 0, ButtonFlag(button, release))) return;
                    if (release) buttons.Remove(button);
                    else buttons.Add(button);
                    return;
                case Message.Wheel:
                    int delta = Wire.GetInt(body, 8);
                    if (delta < -1200 || delta > 1200) throw Invalid();
                    if (Move(body)) SendMouse(0, 0, delta, 0x800);
                    return;
            }
        }

        private bool Move(byte[] bytes)
        {
            int x = Wire.GetInt(bytes, 0), y = Wire.GetInt(bytes, 4);
            if (x < 0 || y < 0 || x > 65535 || y > 65535) throw Invalid();
            int virtualWidth = GetSystemMetrics(78), virtualHeight = GetSystemMetrics(79);
            if (virtualWidth <= 0 || virtualHeight <= 0) return false;
            int pixelX = display.Left + MapCoordinate(x, display.Width) - GetSystemMetrics(76);
            int pixelY = display.Top + MapCoordinate(y, display.Height) - GetSystemMetrics(77);
            if (pixelX < 0 || pixelY < 0 || pixelX >= virtualWidth || pixelY >= virtualHeight) return false;
            return SendMouse(NormalizePixel(pixelX, virtualWidth), NormalizePixel(pixelY, virtualHeight), 0, 0xc001);
        }

        internal static int MapCoordinate(int normalized, int length) { return (int)((long)normalized * length / 65536); }
        internal static int NormalizePixel(int pixel, int length) { return (int)((pixel * 65536L + 32768) / length); }
        private static InvalidDataException Invalid() { return new InvalidDataException("Invalid remote input."); }
        private static uint ButtonFlag(int button, bool up) { return (uint)(2 << ((button - 1) * 2 + (up ? 1 : 0))); }

        private static bool SendMouse(int x, int y, int data, uint flags)
        {
            var input = new Input { Mouse = new Mouse { X = x, Y = y, Data = data, Flags = flags } };
            return SendInput(1, ref input, InputSize) == 1;
        }

        private static bool SendKey(int key, bool up)
        {
            var input = new Input { Type = 1, Keyboard = new Keyboard
                { Scan = (ushort)(key & 255), Flags = (uint)(8 | (key >> 8) | (up ? 2 : 0)) } };
            return SendInput(1, ref input, InputSize) == 1;
        }

        public void Dispose()
        {
            foreach (int button in buttons) SendMouse(0, 0, 0, ButtonFlag(button, true));
            foreach (int key in keys) SendKey(key, true);
            buttons.Clear();
            keys.Clear();
        }

        private static readonly int InputSize = Marshal.SizeOf(typeof(Input));
        [StructLayout(LayoutKind.Explicit)]
        private struct Input
        {
            [FieldOffset(0)] internal int Type;
            [FieldOffset(8)] internal Mouse Mouse;
            [FieldOffset(8)] internal Keyboard Keyboard;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Mouse { internal int X, Y, Data; internal uint Flags, Time; internal UIntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Keyboard { internal ushort Vk, Scan; internal uint Flags, Time; internal UIntPtr Extra; }
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, ref Input input, int size);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    }
}
