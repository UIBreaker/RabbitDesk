using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("RabbitDesk")]
[assembly: AssemblyProduct("RabbitDesk")]
[assembly: AssemblyDescription("RabbitDesk Remote Desktop")]
[assembly: AssemblyVersion("0.2.1.0")]
[assembly: AssemblyFileVersion("0.2.1.0")]
[assembly: AssemblyInformationalVersion("0.2.1")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace RabbitDesk
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow());
        }
    }

    internal sealed class MainWindow : Form
    {
        private Session session;
        private ViewerWindow viewer;
        private Permission rights;
        private bool host, closeAfterSession, vi = true, dark = true;
        private ComboBox addresses, screens, presets;
        private TextBox invitation, destination, accessCode, history, compose, relayBox;
        private Button arm, copy, connect, stop, approve, reject, theme, language, send, clipboard, applyClipboard;
        private CheckBox allowInput, allowChat, allowClipboard;
        private Label status, detail, id;
        private Panel approvals, tools, help;
        private Form shareBadge;
        private string incomingClipboard;
        private string L(string vietnamese, string english) { return vi ? vietnamese : english; }
        private Color Back { get { return dark ? Color.FromArgb(16, 17, 25) : Color.FromArgb(240, 241, 247); } }
        private Color Card { get { return dark ? Color.FromArgb(28, 30, 43) : Color.White; } }
        private Color Field { get { return dark ? Color.FromArgb(41, 43, 59) : Color.FromArgb(235, 236, 245); } }
        private Color Ink { get { return dark ? Color.FromArgb(241, 240, 249) : Color.FromArgb(28, 24, 43); } }
        private Color Muted { get { return dark ? Color.FromArgb(182, 185, 206) : Color.FromArgb(80, 83, 105); } }
        private static readonly Color Violet = Color.FromArgb(99, 67, 210);

        internal MainWindow()
        {
            Text = "RabbitDesk";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(998, 711);
            MinimumSize = new Size(810, 730);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10f, GraphicsUnit.Point);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Build();
            SystemEvents.SessionSwitch += SessionChanged;
            SystemEvents.PowerModeChanged += PowerChanged;
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
        }

        private void Build()
        {
            var old = Controls.Cast<Control>().ToArray();
            Controls.Clear();
            foreach (var control in old) control.Dispose();
            BackColor = Back;
            ForeColor = Ink;
            UpdateTitleBar();
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(26, 9, 26, 16) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 83));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 319));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 111));
            heading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            heading.Controls.Add(new Mark { Size = new Size(45, 45), Anchor = AnchorStyles.Left }, 0, 0);
            var brand = new Panel { Dock = DockStyle.Fill };
            brand.Controls.Add(StretchLabel(brand, "RabbitDesk", 24, Ink, 0, 10, 40, true));
            brand.Controls.Add(StretchLabel(brand, "Fast. Smooth. Connected.", 10, Muted, 2, 48, 22, false));
            heading.Controls.Add(brand, 1, 0);
            theme = Button(dark ? L("Sáng", "Light mode") : L("Tối", "Dark mode"), false);
            theme.Name = "theme";
            theme.AccessibleName = dark ? L("Chuyển sang chế độ sáng", "Switch to light mode") : L("Chuyển sang chế độ tối", "Switch to dark mode");
            language = Button(vi ? "English" : "Tiếng Việt", false);
            language.Name = "language";
            heading.Controls.Add(theme, 2, 0);
            heading.Controls.Add(language, 3, 0);
            theme.Click += (sender, args) => Rebuild(true);
            language.Click += (sender, args) => Rebuild(false);
            layout.Controls.Add(heading, 0, 0);

            var route = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                Margin = new Padding(0, 0, 0, 5), BackColor = Card, Padding = new Padding(10, 0, 12, 0) };
            route.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            route.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            route.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var routeLabel = Label(L("Relay (tùy chọn)", "Relay (optional)"), 10, Muted, 0, 0, 221, 24, false);
            routeLabel.Anchor = AnchorStyles.Left;
            route.Controls.Add(routeLabel, 0, 0);
            relayBox = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Field, ForeColor = Ink, MaxLength = 320, AccessibleName = L("Máy chủ relay", "Relay server") };
            route.Controls.Add(relayBox, 1, 0);
            layout.Controls.Add(route, 0, 1);

            var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(cards, 0, 2);
            var local = new Panel { Dock = DockStyle.Fill, BackColor = Card, Margin = new Padding(0, 0, 8, 0) };
            var remote = new Panel { Dock = DockStyle.Fill, BackColor = Card, Margin = new Padding(8, 0, 0, 0) };
            cards.Controls.Add(local, 0, 0);
            cards.Controls.Add(remote, 1, 0);

            local.Controls.Add(StretchLabel(local, L("Máy tính của bạn", "This computer"), 17, Ink, 18, 12, 34, true));
            local.Controls.Add(Label(L("Địa chỉ IPv4 chia sẻ", "Local IPv4 address"), 10, Muted, 20, 58, 315, 21, false));
            addresses = Combo(local, 81, LocalAddresses());
            local.Controls.Add(Label(L("Màn hình · chất lượng", "Display · quality"), 10, Muted, 20, 119, 315, 21, false));
            screens = Combo(local, 143, Screen.AllScreens.OrderByDescending(x => x.Primary).Select(x => (object)new Display(x)).ToArray());
            presets = Combo(local, 175, Quality.Presets);
            presets.SelectedIndex = 2;
            arm = ActionButton(local, L("Tạo mã mời", "Create invitation"), 214, true);
            arm.Click += (sender, args) => StartHost();
            id = StretchLabel(local, "RabbitDesk ID  —", 9, Muted, 20, 257, 22, false);
            local.Controls.Add(id);
            var invitationRow = new TableLayoutPanel
            {
                Location = new Point(20, 276), Height = 36,
                Margin = Padding.Empty, ColumnCount = 2, RowCount = 1
            };
            invitationRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            invitationRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            invitationRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            invitation = TextField(true);
            invitation.Margin = new Padding(0, 0, 7, 0);
            copy = Button(L("Sao chép", "Copy"), false);
            copy.Height = 32;
            copy.Margin = Padding.Empty;
            copy.Enabled = false;
            invitationRow.Controls.Add(invitation, 0, 0);
            invitationRow.Controls.Add(copy, 1, 0);
            local.Controls.Add(invitationRow);
            local.Resize += (sender, args) => invitationRow.Width = Math.Max(100, local.ClientSize.Width - 40);
            invitationRow.Width = Math.Max(100, local.ClientSize.Width - 40);
            copy.Click += (sender, args) => CopyInvitation();

            remote.Controls.Add(StretchLabel(remote, L("Điều khiển máy khác", "Connect to a computer"), 17, Ink, 18, 12, 34, true));
            remote.Controls.Add(Label(L("Địa chỉ IPv4 của máy nhận", "Remote IPv4 address"), 10, Muted, 20, 58, 330, 21, false));
            destination = FieldBox(remote, 81, false);
            destination.AccessibleName = L("Địa chỉ IPv4 của máy nhận", "Remote IPv4 address");
            destination.MaxLength = 15;
            remote.Controls.Add(Label(L("Mã mời một lần", "One-time invitation"), 10, Muted, 20, 121, 330, 21, false));
            accessCode = FieldBox(remote, 145, false);
            accessCode.AccessibleName = L("Mã mời một lần", "One-time invitation");
            accessCode.MaxLength = 100;
            accessCode.UseSystemPasswordChar = true;
            connect = ActionButton(remote, L("Kết nối", "Connect"), 214, true);
            connect.Click += (sender, args) => StartViewer();
            AcceptButton = connect;
            remote.Controls.Add(StretchLabel(remote, L("Người ở máy nhận phải chấp thuận.", "The person at the other computer must approve."),
                9, Muted, 20, 259, 48, false));

            var strip = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 4) };
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 177));
            strip.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var statusBox = new Panel { Dock = DockStyle.Fill };
            status = Label(L("Chờ kết nối", "Ready"), 12, Ink, 0, 0, 540, 25, true);
            detail = Label(L("RabbitDesk chỉ chia sẻ khi bạn tạo mã mời.", "Sharing starts when you create an invitation."), 9, Muted, 0, 26, 645, 21, false);
            status.Dock = DockStyle.Top;
            detail.Dock = DockStyle.Bottom;
            statusBox.Controls.Add(status);
            statusBox.Controls.Add(detail);
            strip.Controls.Add(statusBox, 0, 0);
            stop = Button(L("Dừng / Ngắt kết nối", "Stop / Disconnect"), false);
            stop.BackColor = Color.FromArgb(165, 45, 70);
            stop.ForeColor = Color.White;
            stop.Enabled = false;
            stop.Visible = false;
            stop.Click += (sender, args) => StopSession();
            strip.Controls.Add(stop, 1, 0);
            layout.Controls.Add(strip, 0, 3);

            var lower = new Panel { Dock = DockStyle.Fill };
            layout.Controls.Add(lower, 0, 4);
            approvals = new Panel { Dock = DockStyle.Fill, BackColor = Card, Visible = false };
            allowInput = Check(approvals, L("Điều khiển chuột và bàn phím", "Mouse and keyboard control"), 15, 8, false);
            allowChat = Check(approvals, "Chat", 327, 8, false);
            allowClipboard = Check(approvals, "Clipboard", 402, 8, false);
            approve = Button(L("Chấp thuận", "Approve"), true);
            reject = Button(L("Từ chối", "Decline"), false);
            approve.SetBounds(16, 49, 145, 33);
            reject.SetBounds(173, 49, 120, 33);
            approve.Click += (sender, args) => ApproveSession();
            reject.Click += (sender, args) => { if (session != null) session.Approve(Permission.Denied); approvals.Hide(); };
            approvals.Controls.AddRange(new Control[] { approve, reject });
            lower.Controls.Add(approvals);

            tools = new Panel { Dock = DockStyle.Fill, BackColor = Card, Visible = false };
            history = FieldBox(tools, 7, true);
            history.Multiline = true;
            history.ScrollBars = ScrollBars.Vertical;
            history.Height = 61;
            compose = FieldBox(tools, 75, false);
            compose.Width = tools.Width - 135;
            compose.MaxLength = 1000;
            send = Button(L("Gửi chat", "Send chat"), false);
            send.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            send.SetBounds(tools.Width - 108, 70, 86, 32);
            send.Click += (sender, args) => SendChat();
            clipboard = Button(L("Gửi clipboard", "Send clipboard"), false);
            applyClipboard = Button(L("Chép nội dung nhận được", "Copy received text"), false);
            clipboard.SetBounds(20, 109, 146, 31);
            applyClipboard.SetBounds(178, 109, 222, 31);
            clipboard.Click += (sender, args) => SendClipboard();
            applyClipboard.Click += (sender, args) => ApplyClipboard();
            tools.Controls.AddRange(new Control[] { send, clipboard, applyClipboard });
            lower.Controls.Add(tools);
            help = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 9, 0, 0) };
            var helpText = new Label
            {
                Dock = DockStyle.Top, Height = 60, ForeColor = Muted,
                Text = L("Nếu hai máy cùng mạng nội bộ, để trống ô Relay và kết nối bằng IPv4.\nKhi hai máy ở hai mạng, nhập địa chỉ relay do quản trị viên cung cấp.",
                    "Leave Relay blank when both computers use the same local network.\nWhen they are on different networks, enter the relay address provided by your administrator.")
            };
            help.Controls.Add(helpText);
            lower.Controls.Add(help);
            approvals.BringToFront();
            relayBox.TextChanged += (sender, args) => UpdateRoute();
        }

        private void Rebuild(bool changeTheme)
        {
            string address = destination.Text, code = accessCode.Text, relay = relayBox.Text;
            int selectedPreset = presets.SelectedIndex, selectedScreen = screens.SelectedIndex, selectedAddress = addresses.SelectedIndex;
            if (changeTheme) dark = !dark;
            else vi = !vi;
            SuspendLayout();
            Build();
            destination.Text = address;
            accessCode.Text = code;
            relayBox.Text = relay;
            if (selectedPreset >= 0) presets.SelectedIndex = selectedPreset;
            if (selectedScreen >= 0 && selectedScreen < screens.Items.Count) screens.SelectedIndex = selectedScreen;
            if (selectedAddress >= 0 && selectedAddress < addresses.Items.Count) addresses.SelectedIndex = selectedAddress;
            ResumeLayout(true);
        }

        private void StartHost()
        {
            if (session != null || screens.SelectedItem == null) return;
            RelayAddress relay;
            if (!TryRelay(out relay) || (relay == null && addresses.SelectedItem == null)) return;
            var address = (IPAddress)addresses.SelectedItem;
            var display = (Display)screens.SelectedItem;
            var preset = (Quality)presets.SelectedItem;
            BeginSession(true, relay != null, current => current.RunHost(address, display.Name, preset, relay));
        }

        private void StartViewer()
        {
            if (session != null) return;
            IPAddress address = null;
            RelayAddress relay;
            Invitation invite;
            if (!TryRelay(out relay)) return;
            if (relay == null && (!IPAddress.TryParse(destination.Text.Trim(), out address) || address.AddressFamily != AddressFamily.InterNetwork ||
                address.Equals(IPAddress.Any) || address.Equals(IPAddress.Broadcast) || address.GetAddressBytes()[0] >= 224))
            {
                SetStatus(L("Địa chỉ không hợp lệ", "Invalid address"), L("Nhập địa chỉ IPv4 hiển thị ở máy nhận.", "Enter the IPv4 address shown on the remote computer."));
                return;
            }
            try { invite = Invitation.Parse(accessCode.Text); }
            catch (FormatException)
            {
                SetStatus(L("Mã mời không hợp lệ", "Invalid invitation"), L("Dán toàn bộ mã RD1 từ máy nhận.", "Paste the complete RD1 invitation from the remote computer."));
                return;
            }
            accessCode.Clear();
            BeginSession(false, relay != null, current => current.RunViewer(address, invite, relay));
        }

        private bool TryRelay(out RelayAddress relay)
        {
            relay = null;
            if (string.IsNullOrWhiteSpace(relayBox.Text)) return true;
            try { relay = RelayAddress.Parse(relayBox.Text); return true; }
            catch (FormatException)
            {
                SetStatus(L("Địa chỉ relay không hợp lệ", "Invalid relay address"),
                    L("Nhập tên máy chủ và cổng theo dạng host:port.", "Enter the relay in host:port format."));
                return false;
            }
        }

        private async void BeginSession(bool share, bool relay, Action<Session> run)
        {
            host = share;
            var current = new Session();
            session = current;
            SetBusy(true);
            SetStatus(share ? L("Đang tạo mã mời", "Creating invitation") : L("Đang kết nối", "Connecting"), "");
            current.Ready += invite =>
            {
                string code = invite.Code, fingerprint = invite.Id;
                OnUi(current, () =>
                {
                    id.Text = "RabbitDesk ID  " + fingerprint;
                    invitation.Text = code;
                    copy.Enabled = true;
                    SetStatus(L("Chờ yêu cầu kết nối", "Waiting for a connection"),
                        relay ? L("Gửi riêng địa chỉ relay và mã mời cho người được phép.", "Share your relay address and invitation privately.")
                            : L("Gửi riêng địa chỉ IPv4 và mã mời cho người được phép.", "Share your IPv4 address and invitation privately."));
                });
            };
            current.Consent += endpoint => OnUi(current, () =>
            {
                invitation.Clear();
                copy.Enabled = false;
                allowInput.Checked = false;
                allowClipboard.Checked = allowChat.Checked = false;
                approvals.Show();
                SetStatus(L("Yêu cầu từ ", "Request from ") + endpoint,
                    L("Hãy kiểm tra người yêu cầu rồi chọn quyền và chấp thuận trong 30 giây.", "Verify the requester and approve permissions within 30 seconds."));
            });
            current.Connected += allowed => OnUi(current, () => OpenSession(allowed, relay));
            current.Stats += text => OnUi(current, () =>
            {
                detail.Text = text;
                if (viewer != null && !viewer.IsDisposed) viewer.SetStats(text);
            });
            current.TextReceived += (kind, text) => OnUi(current, () => ShowText(kind, text));
            current.SecurityEvent += outcome => Audit(share, outcome, 0);
            ViewerWindow receiving = null;
            if (!share)
            {
                receiving = new ViewerWindow(current, vi);
                viewer = receiving;
                current.Frame += receiving.Publish;
            }
            string failure = null;
            try { await Task.Run(() => run(current)); }
            catch (Exception error)
            {
                if (!current.Stopped)
                {
                    failure = Describe(error.GetBaseException());
                    Audit(share, "ended_error", error.GetBaseException().HResult);
                }
            }
            finally
            {
                session = null;
                current.Dispose();
                if (receiving != null && !receiving.IsDisposed)
                {
                    receiving.CloseFromHost();
                    receiving.Dispose();
                }
                viewer = null;
                rights = Permission.Denied;
                incomingClipboard = null;
                approvals.Hide();
                tools.Hide();
                invitation.Clear();
                compose.Clear();
                history.Clear();
                id.Text = "RabbitDesk ID  —";
                copy.Enabled = false;
                if (shareBadge != null)
                {
                    shareBadge.Dispose();
                    shareBadge = null;
                }
                SetBusy(false);
                SetStatus(failure == null ? L("Đã kết thúc", "Session ended") : L("Kết nối đã dừng", "Connection ended"),
                    failure ?? L("Tạo mã mời mới cho phiên tiếp theo.", "Create a new invitation for the next session."));
                Audit(share, "ended", 0);
                if (closeAfterSession) Close();
            }
        }

        private void OpenSession(Permission allowed, bool relay)
        {
            rights = allowed;
            approvals.Hide();
            SetStatus(host ? L("ĐANG CHIA SẺ MÀN HÌNH", "SCREEN SHARING ACTIVE") : L("Phiên điều khiển", "Remote session"),
                (relay ? "Relay · " : "LAN · ") + ((allowed & Permission.Control) == 0 ? L("Chỉ xem", "View only") :
                    L("Chuột và bàn phím đã được cấp quyền", "Mouse and keyboard are enabled")));
            if (host) ShowHostIndicator();
            if (viewer != null)
            {
                viewer.EnableInput((allowed & Permission.Control) != 0);
                viewer.Show(this);
            }
            bool chatAllowed = (allowed & Permission.Chat) != 0;
            bool clipboardAllowed = (allowed & Permission.Clipboard) != 0;
            tools.Visible = chatAllowed || clipboardAllowed;
            compose.Enabled = send.Enabled = chatAllowed;
            clipboard.Enabled = clipboardAllowed;
            applyClipboard.Enabled = false;
            Audit(host, "approved_" + ((byte)allowed).ToString(), 0);
        }

        private void ApproveSession()
        {
            if (session == null) return;
            var allowed = Permission.View;
            if (allowInput.Checked) allowed |= Permission.Control;
            if (allowChat.Checked) allowed |= Permission.Chat;
            if (allowClipboard.Checked) allowed |= Permission.Clipboard;
            ShowHostIndicator();
            session.Approve(allowed);
            approvals.Hide();
            SetStatus(L("Đang mở phiên chia sẻ", "Starting screen sharing"), "");
        }

        private void ShowHostIndicator()
        {
            if (shareBadge != null) return;
            var area = Screen.FromControl(this).WorkingArea;
            shareBadge = new Badge
            {
                Text = "RabbitDesk", Font = Font, FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual, TopMost = true, ClientSize = new Size(295, 52),
                Location = new Point(area.Right - 311, area.Top + 16), BackColor = Color.FromArgb(31, 25, 51)
            };
            var label = Label(L("Đang chia sẻ màn hình", "Screen sharing active"), 9, Color.White, 12, 16, 169, 22, true);
            var disconnect = Button(L("Ngắt kết nối", "Disconnect"), false);
            disconnect.ForeColor = Color.White;
            disconnect.BackColor = Color.FromArgb(165, 45, 70);
            disconnect.SetBounds(184, 7, 104, 37);
            disconnect.Click += (sender, args) => StopSession();
            shareBadge.FormClosing += (sender, args) =>
            {
                if (args.CloseReason == CloseReason.UserClosing && session != null) { args.Cancel = true; StopSession(); }
            };
            shareBadge.Controls.AddRange(new Control[] { label, disconnect });
            shareBadge.Show();
        }

        private void StopSession()
        {
            if (session == null) return;
            session.Stop();
            approvals.Hide();
            stop.Enabled = false;
            SetStatus(L("Đang ngắt kết nối", "Disconnecting"), "");
        }

        private void SetBusy(bool busy)
        {
            arm.Enabled = connect.Enabled = screens.Enabled = presets.Enabled =
                relayBox.Enabled = accessCode.Enabled = theme.Enabled = language.Enabled = !busy;
            UpdateRoute();
            stop.Enabled = busy;
            stop.Visible = busy;
            help.Visible = !busy;
        }

        private void UpdateRoute()
        {
            addresses.Enabled = destination.Enabled = session == null && string.IsNullOrWhiteSpace(relayBox.Text);
        }

        private void SetStatus(string headline, string description)
        {
            status.Text = headline;
            detail.Text = description;
        }

        private void OnUi(Session current, Action action)
        {
            try
            {
                BeginInvoke((Action)(() => { if (session == current && !current.Stopped) action(); }));
            }
            catch (InvalidOperationException) { }
        }

        private void CopyInvitation()
        {
            if (invitation.TextLength == 0) return;
            TryClipboard(() => Clipboard.SetText(invitation.Text));
        }

        private void SendChat()
        {
            string text = compose.Text.Trim();
            if (SendText(Message.Chat, text, Permission.Chat))
            {
                Append(L("Bạn: ", "You: ") + text);
                compose.Clear();
            }
        }

        private void SendClipboard()
        {
            TryClipboard(() =>
            {
                if (!Clipboard.ContainsText()) return;
                if (SendText(Message.Clipboard, Clipboard.GetText(), Permission.Clipboard))
                    Append(L("Đã gửi văn bản clipboard.", "Sent clipboard text."));
            });
        }

        private void ApplyClipboard()
        {
            if (incomingClipboard == null) return;
            TryClipboard(() => Clipboard.SetText(incomingClipboard));
        }

        private void TryClipboard(Action action)
        {
            try { action(); }
            catch (ExternalException) { detail.Text = L("Clipboard đang bận. Hãy thử lại.", "The clipboard is busy. Try again."); }
        }

        private bool SendText(Message kind, string text, Permission permission)
        {
            if (session == null || (rights & permission) == 0 || text.Length == 0) return false;
            byte[] bytes;
            try { bytes = text.Length > Wire.MaxTextBytes ? null : Wire.Utf8.GetBytes(text); }
            catch (System.Text.EncoderFallbackException)
            {
                Append(L("Văn bản có ký tự Unicode không hợp lệ.", "The text contains invalid Unicode."));
                return false;
            }
            if (bytes == null || bytes.Length > Wire.MaxTextBytes)
            {
                Append(L("Văn bản vượt quá 4 KB.", "Text exceeds 4 KB."));
                return false;
            }
            return session.Post(kind, bytes);
        }

        private void ShowText(Message kind, string text)
        {
            if (kind == Message.Chat) Append(L("Máy bên kia: ", "Peer: ") + text);
            else
            {
                incomingClipboard = text;
                applyClipboard.Enabled = text.Length > 0;
                Append(L("Đã nhận văn bản clipboard. Xác nhận sao chép để sử dụng.", "Received clipboard text. Select Copy to use it."));
            }
        }

        private void Append(string text)
        {
            if (history.TextLength + text.Length > 16000) history.Clear();
            history.AppendText(text + Environment.NewLine);
        }

        private string Describe(Exception error)
        {
            if (error is AuthenticationException)
                return L("Không xác minh được máy nhận. Kiểm tra địa chỉ và yêu cầu mã mời mới.", "Cannot verify the peer. Check its address and request a new invitation.");
            if (error is SocketException || error is TimeoutException)
                return string.IsNullOrWhiteSpace(relayBox.Text)
                    ? L("Kiểm tra cùng mạng LAN, địa chỉ IPv4 và quyền kết nối của Windows Firewall.", "Check the LAN, IPv4 address, and Windows Firewall permissions.")
                    : L("Kiểm tra địa chỉ, cổng và trạng thái máy chủ relay.", "Check the relay address, port and availability.");
            if (error is DllNotFoundException || error is COMException)
                return L("DXGI hoặc Media Foundation không khả dụng. Kiểm tra driver và bản Windows.", "DXGI or Media Foundation is unavailable. Check the driver and Windows edition.") + " (0x" + error.HResult.ToString("X8") + ")";
            if (error is EndOfStreamException)
                return L("Máy bên kia đã ngắt kết nối.", "The peer disconnected.");
            return error.Message;
        }

        private static void Audit(bool sharing, string outcome, int hresult)
        {
            try
            {
                string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RabbitDesk");
                if (string.IsNullOrEmpty(Path.GetDirectoryName(directory))) return;
                Directory.CreateDirectory(directory);
                string file = Path.Combine(directory, "sessions.log");
                if (File.Exists(file) && new FileInfo(file).Length > 512 * 1024)
                {
                    File.Copy(file, file + ".previous", true);
                    File.WriteAllText(file, "");
                }
                File.AppendAllText(file, DateTime.UtcNow.ToString("o") + " " + (sharing ? "host" : "viewer") + " " +
                    outcome + " " + hresult.ToString("X8") + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static object[] LocalAddresses()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up)
                .SelectMany(x => x.GetIPProperties().UnicastAddresses)
                .Select(x => x.Address).Where(x => x.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(x))
                .Distinct().Concat(new[] { IPAddress.Loopback }).Cast<object>().ToArray();
        }

        private void SessionChanged(object sender, SessionSwitchEventArgs args)
        {
            if (args.Reason == SessionSwitchReason.SessionLock || args.Reason == SessionSwitchReason.ConsoleDisconnect ||
                args.Reason == SessionSwitchReason.RemoteDisconnect || args.Reason == SessionSwitchReason.SessionLogoff)
                SecureStop();
        }

        private void PowerChanged(object sender, PowerModeChangedEventArgs args)
        {
            if (args.Mode == PowerModes.Suspend) SecureStop();
        }

        private void DisplayChanged(object sender, EventArgs args) { SecureStop(); }

        private void SecureStop()
        {
            try { BeginInvoke((Action)StopSession); }
            catch (InvalidOperationException) { }
        }

        protected override void OnHandleCreated(EventArgs args)
        {
            base.OnHandleCreated(args);
            UpdateTitleBar();
            RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.F12);
        }

        private void UpdateTitleBar()
        {
            if (!IsHandleCreated) return;
            int enabled = dark ? 1 : 0;
            DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int));
        }

        protected override void OnHandleDestroyed(EventArgs args)
        {
            UnregisterHotKey(Handle, 1);
            base.OnHandleDestroyed(args);
        }

        protected override void WndProc(ref System.Windows.Forms.Message message)
        {
            if (message.Msg == 0x0312 && message.WParam.ToInt32() == 1) StopSession();
            base.WndProc(ref message);
        }

        protected override void OnFormClosing(FormClosingEventArgs args)
        {
            if (session != null && args.CloseReason == CloseReason.UserClosing)
            {
                args.Cancel = true;
                closeAfterSession = true;
                StopSession();
            }
            else if (session != null) session.Stop();
            base.OnFormClosing(args);
        }

        protected override void OnFormClosed(FormClosedEventArgs args)
        {
            SystemEvents.SessionSwitch -= SessionChanged;
            SystemEvents.PowerModeChanged -= PowerChanged;
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            base.OnFormClosed(args);
        }

        private static Label Label(string text, float size, Color color, int x, int y, int width, int height, bool bold)
        {
            return new Label { Text = text, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = color, Bounds = new Rectangle(x, y, width, height), AutoEllipsis = true };
        }

        private static Label StretchLabel(Control parent, string text, float size, Color color, int x, int y, int height, bool bold)
        {
            var label = Label(text, size, color, x, y, Math.Max(12, parent.ClientSize.Width - x - 8), height, bold);
            label.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            return label;
        }

        private Button Button(string text, bool primary)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Violet : Field, ForeColor = primary ? Color.White : Ink,
                Cursor = Cursors.Hand, Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 36 };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private Button ActionButton(Control parent, string text, int y, bool primary)
        {
            var button = Button(text, primary);
            button.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            button.SetBounds(20, y, Math.Max(40, parent.Width - 40), 35);
            parent.Controls.Add(button);
            return button;
        }

        private TextBox FieldBox(Control parent, int y, bool readOnly)
        {
            var box = TextField(readOnly);
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            box.SetBounds(20, y, Math.Max(40, parent.Width - 40), 25);
            parent.Controls.Add(box);
            return box;
        }

        private TextBox TextField(bool readOnly)
        {
            return new TextBox { BorderStyle = BorderStyle.FixedSingle, BackColor = Field, ForeColor = Ink,
                ReadOnly = readOnly, Anchor = AnchorStyles.Left | AnchorStyles.Right };
        }

        private ComboBox Combo(Control parent, int y, object[] values)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Field, ForeColor = Ink,
                FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 23 };
            box.Bounds = new Rectangle(20, y, Math.Max(40, parent.Width - 40), 25);
            box.DrawItem += (sender, args) =>
            {
                bool selected = (args.State & DrawItemState.Selected) != 0;
                using (var brush = new SolidBrush(selected ? Violet : Field)) args.Graphics.FillRectangle(brush, args.Bounds);
                if (args.Index >= 0)
                {
                    var bounds = Rectangle.Inflate(args.Bounds, -5, 0);
                    TextRenderer.DrawText(args.Graphics, box.GetItemText(box.Items[args.Index]), args.Font, bounds,
                        selected ? Color.White : Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                args.DrawFocusRectangle();
            };
            box.Items.AddRange(values);
            if (values.Length > 0) box.SelectedIndex = 0;
            parent.Controls.Add(box);
            return box;
        }

        private CheckBox Check(Control parent, string text, int x, int y, bool enabled)
        {
            var box = new CheckBox { Text = text, AutoSize = true, Location = new Point(x, y), Checked = enabled, ForeColor = Ink };
            parent.Controls.Add(box);
            return box;
        }

        private sealed class Display
        {
            private readonly Screen screen;
            internal Display(Screen screen) { this.screen = screen; }
            internal string Name { get { return screen.DeviceName; } }
            public override string ToString() { return Name.Replace(@"\\.\", "") + "  ·  " + screen.Bounds.Width + " × " + screen.Bounds.Height; }
        }

        private sealed class Mark : Control
        {
            protected override void OnPaint(PaintEventArgs args)
            {
                var g = args.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(Width / 45f, Height / 45f);
                using (var background = new SolidBrush(Violet))
                using (var ink = new SolidBrush(Color.White))
                {
                    g.FillEllipse(background, 0, 0, 45, 45);
                    g.FillEllipse(ink, 13, 19, 22, 15);
                    g.FillEllipse(ink, 16, 8, 5, 17);
                    g.TranslateTransform(23, 22);
                    g.RotateTransform(26);
                    g.FillEllipse(ink, 0, -15, 5, 17);
                    g.ResetTransform();
                    g.ScaleTransform(Width / 45f, Height / 45f);
                    g.FillEllipse(background, 28, 23, 3, 3);
                }
                base.OnPaint(args);
            }
        }

        private sealed class Badge : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
        }

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
