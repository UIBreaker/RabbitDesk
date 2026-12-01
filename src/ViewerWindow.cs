using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace RabbitDesk
{
    internal sealed class ViewerWindow : Form
    {
        private readonly Session session;
        private readonly Surface surface;
        private readonly FlowLayoutPanel toolbar;
        private readonly Label stats;
        private readonly CheckBox viewOnly;
        private bool allowed, internalClose, full;
        private FormWindowState previousState;

        internal ViewerWindow(Session session, bool vi)
        {
            this.session = session;
            Text = "RabbitDesk · " + (vi ? "Màn hình từ xa" : "Remote screen");
            ClientSize = new Size(1080, 681);
            MinimumSize = new Size(660, 380);
            BackColor = Color.Black;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9f, GraphicsUnit.Point);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 43, WrapContents = false,
                BackColor = Color.FromArgb(28, 30, 43), ForeColor = Color.White, Padding = new Padding(7, 4, 0, 0) };
            surface = new Surface(session) { Dock = DockStyle.Fill };
            Controls.Add(surface);
            Controls.Add(toolbar);
            var fullButton = Tool(vi ? "Toàn màn hình" : "Full screen");
            fullButton.Click += (sender, args) => ToggleFull();
            toolbar.Controls.Add(fullButton);
            viewOnly = new CheckBox { Text = vi ? "Chỉ xem" : "View only", ForeColor = Color.White, AutoSize = true,
                Checked = true, Margin = new Padding(8, 8, 8, 0) };
            viewOnly.CheckedChanged += (sender, args) =>
            {
                surface.ControlEnabled = allowed && !viewOnly.Checked;
                surface.Focus();
            };
            toolbar.Controls.Add(viewOnly);
            var disconnect = Tool(vi ? "Ngắt kết nối" : "Disconnect");
            disconnect.BackColor = Color.FromArgb(165, 45, 70);
            disconnect.Click += (sender, args) => Close();
            toolbar.Controls.Add(disconnect);
            stats = new Label { ForeColor = Color.Gainsboro, AutoSize = true, Padding = new Padding(8, 8, 0, 0),
                Text = vi ? "Đang chờ hình ảnh…" : "Waiting for video…" };
            toolbar.Controls.Add(stats);
            surface.FullScreen += ToggleFull;
            Shown += (sender, args) => surface.Focus();
            Deactivate += (sender, args) => surface.ReleaseInput();
        }

        internal void EnableInput(bool enabled)
        {
            allowed = enabled;
            viewOnly.Enabled = enabled;
            viewOnly.Checked = !enabled;
            surface.ControlEnabled = enabled;
        }

        internal void Publish(Bitmap bitmap, Point cursor) { surface.Publish(bitmap, cursor); }
        internal void SetStats(string text) { stats.Text = text + surface.RenderStats(); }
        internal void CloseFromHost() { internalClose = true; Close(); }

        protected override void OnFormClosing(FormClosingEventArgs args)
        {
            if (!internalClose) session.Stop();
            base.OnFormClosing(args);
        }

        private void ToggleFull()
        {
            if (!full)
            {
                previousState = WindowState;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
            else
            {
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = previousState;
            }
            full = !full;
            surface.Focus();
        }

        private static Button Tool(string text)
        {
            var button = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Color.White,
                BackColor = Color.FromArgb(55, 53, 76), Height = 29, Margin = new Padding(3, 0, 4, 0) };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private sealed class Surface : Control
        {
            private readonly Session session;
            private readonly System.Windows.Forms.Timer refresh;
            private readonly object frameLock = new object();
            private readonly Stopwatch paintClock = Stopwatch.StartNew();
            private Bitmap displayed, pending;
            private Point displayedCursor, pendingCursor, lastPointer;
            private bool disposed, controlEnabled, pointerChanged;
            private MouseButtons held;
            private int dropped, painted;
            private bool newFrame;
            internal event Action FullScreen;

            internal Surface(Session session)
            {
                this.session = session;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                BackColor = Color.Black;
                TabStop = true;
                refresh = new System.Windows.Forms.Timer { Interval = 15 };
                refresh.Tick += (sender, args) =>
                {
                    lock (frameLock)
                    {
                        if (pending != null)
                        {
                            if (displayed != null) displayed.Dispose();
                            displayed = pending;
                            newFrame = true;
                            displayedCursor = pendingCursor;
                            pending = null;
                            Invalidate();
                        }
                    }
                    if (pointerChanged && ControlEnabled)
                    {
                        pointerChanged = false;
                        SendPoint(Message.MouseMove, lastPointer, 8);
                    }
                };
                refresh.Start();
            }

            internal bool ControlEnabled
            {
                get { return controlEnabled; }
                set
                {
                    if (controlEnabled && !value) ReleaseInput();
                    controlEnabled = value;
                }
            }

            internal void Publish(Bitmap bitmap, Point point)
            {
                lock (frameLock)
                {
                    if (disposed) { bitmap.Dispose(); return; }
                    if (pending != null)
                    {
                        pending.Dispose();
                        Interlocked.Increment(ref dropped);
                    }
                    pending = bitmap;
                    pendingCursor = point;
                }
            }

            internal string RenderStats()
            {
                double seconds = paintClock.Elapsed.TotalSeconds;
                double rate = seconds > 0 ? painted / seconds : 0;
                painted = 0;
                paintClock.Restart();
                return string.Format(" · {0:F0} render FPS · {1} dropped", rate, Interlocked.Exchange(ref dropped, 0));
            }

            internal static Rectangle Fit(Size viewport, Size video)
            {
                if (viewport.Width <= 0 || viewport.Height <= 0 || video.Width <= 0 || video.Height <= 0) return Rectangle.Empty;
                double scale = Math.Min((double)viewport.Width / video.Width, (double)viewport.Height / video.Height);
                int width = Math.Max(1, (int)(video.Width * scale));
                int height = Math.Max(1, (int)(video.Height * scale));
                return new Rectangle((viewport.Width - width) / 2, (viewport.Height - height) / 2, width, height);
            }

            private Rectangle Viewport() { return displayed == null ? Rectangle.Empty : Fit(ClientSize, displayed.Size); }

            protected override void OnPaint(PaintEventArgs args)
            {
                if (displayed == null) return;
                Rectangle bounds = Viewport();
                if (bounds.IsEmpty) return;
                args.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                args.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                args.Graphics.DrawImage(displayed, bounds);
                if (newFrame)
                {
                    painted++;
                    newFrame = false;
                }
                if (displayedCursor.X >= 0)
                {
                    int x = bounds.X + displayedCursor.X * bounds.Width / displayed.Width;
                    int y = bounds.Y + displayedCursor.Y * bounds.Height / displayed.Height;
                    var shape = new[] { new Point(x, y), new Point(x, y + 15), new Point(x + 4, y + 11),
                        new Point(x + 10, y + 11) };
                    args.Graphics.FillPolygon(Brushes.White, shape);
                    args.Graphics.DrawPolygon(Pens.Black, shape);
                }
            }

            protected override void OnMouseMove(MouseEventArgs args)
            {
                if (!ControlEnabled || (held == MouseButtons.None && !Viewport().Contains(args.Location))) return;
                lastPointer = args.Location;
                pointerChanged = true;
            }

            protected override void OnMouseDown(MouseEventArgs args)
            {
                Focus();
                if (!ControlEnabled || !Viewport().Contains(args.Location)) return;
                if (SendButton(args, false))
                {
                    held |= args.Button;
                    Capture = true;
                }
            }

            protected override void OnMouseUp(MouseEventArgs args)
            {
                if (!ControlEnabled || (held & args.Button) == 0) return;
                SendButton(args, true);
                held &= ~args.Button;
                if (held == MouseButtons.None) Capture = false;
            }

            protected override void OnMouseCaptureChanged(EventArgs args)
            {
                if (!Capture && held != MouseButtons.None) ReleaseInput();
                base.OnMouseCaptureChanged(args);
            }

            protected override void OnMouseWheel(MouseEventArgs args)
            {
                if (!ControlEnabled || !Viewport().Contains(args.Location)) return;
                var bytes = Coordinates(args.Location, 12);
                if (bytes == null) return;
                Wire.PutInt(bytes, 8, Math.Max(-1200, Math.Min(1200, args.Delta)));
                pointerChanged = false;
                session.Post(Message.Wheel, bytes);
            }

            private bool SendButton(MouseEventArgs args, bool up)
            {
                byte code;
                switch (args.Button)
                {
                    case MouseButtons.Left: code = 1; break;
                    case MouseButtons.Right: code = 2; break;
                    case MouseButtons.Middle: code = 3; break;
                    default: return false;
                }
                var bytes = Coordinates(args.Location, 10);
                if (bytes == null) return false;
                pointerChanged = false;
                bytes[8] = code;
                bytes[9] = (byte)(up ? 1 : 0);
                return session.Post(Message.MouseButton, bytes);
            }

            private void SendPoint(Message message, Point point, int size)
            {
                var bytes = Coordinates(point, size);
                if (bytes != null) session.Post(message, bytes);
            }

            private byte[] Coordinates(Point point, int size)
            {
                Rectangle bounds = Viewport();
                if (bounds.IsEmpty) return null;
                int x = Math.Min(Math.Max(point.X - bounds.X, 0), bounds.Width - 1);
                int y = Math.Min(Math.Max(point.Y - bounds.Y, 0), bounds.Height - 1);
                var bytes = new byte[size];
                Wire.PutInt(bytes, 0, RemoteInput.NormalizePixel(x, bounds.Width));
                Wire.PutInt(bytes, 4, RemoteInput.NormalizePixel(y, bounds.Height));
                return bytes;
            }

            internal void ReleaseInput()
            {
                if (!ControlEnabled) return;
                held = MouseButtons.None;
                pointerChanged = false;
                if (Capture) Capture = false;
                session.Post(Message.ReleaseInput, new byte[0]);
            }

            protected override void OnLostFocus(EventArgs args)
            {
                ReleaseInput();
                base.OnLostFocus(args);
            }

            protected override bool ProcessKeyMessage(ref System.Windows.Forms.Message message)
            {
                if (SendKey(message)) return true;
                return base.ProcessKeyMessage(ref message);
            }

            public override bool PreProcessMessage(ref System.Windows.Forms.Message message)
            {
                if (SendKey(message)) return true;
                return base.PreProcessMessage(ref message);
            }

            private bool SendKey(System.Windows.Forms.Message message)
            {
                int kind = message.Msg;
                if (kind != 0x100 && kind != 0x101 && kind != 0x104 && kind != 0x105) return false;
                bool up = kind == 0x101 || kind == 0x105;
                int flags = unchecked((int)message.LParam.ToInt64());
                if ((Keys)message.WParam.ToInt32() == Keys.F11)
                {
                    if (!up && (flags & 0x40000000) == 0) FullScreen();
                    return true;
                }
                if (!ControlEnabled || !Focused) return false;
                byte scan = (byte)(flags >> 16);
                if (scan > 0 && scan <= 127)
                    session.Post(Message.Key, new[] { scan, (byte)((flags >> 24) & 1), (byte)(up ? 1 : 0) });
                return true;
            }

            protected override void Dispose(bool releasing)
            {
                if (releasing)
                {
                    refresh.Dispose();
                    lock (frameLock)
                    {
                        disposed = true;
                        if (pending != null) pending.Dispose();
                        if (displayed != null) displayed.Dispose();
                    }
                }
                base.Dispose(releasing);
            }
        }
    }
}
