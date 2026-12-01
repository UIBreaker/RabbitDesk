using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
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
[assembly: AssemblyVersion("0.3.1.0")]
[assembly: AssemblyFileVersion("0.3.1.0")]
[assembly: AssemblyInformationalVersion("0.3.1")]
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
        private readonly bool startReady;
        private bool host, hostWaiting, closeAfterSession, vi = true, dark;
        private int selectedPreset = 2;
        private string selectedScreen, partnerIp = "", relaySetting, preparedCode;
        private Action nextSession;
        private TextBox yourId, invitation, destination, accessCode, history, compose;
        private Button arm, copy, reveal, connect, paste, settings, stop, approve, reject, theme, language, send, clipboard, applyClipboard;
        private CheckBox allowInput, allowChat, allowClipboard;
        private Label status, detail, routeNote;
        private Panel approvals, tools, help;
        private Form shareBadge;
        private string incomingClipboard;
        private string L(string vietnamese, string english) { return vi ? vietnamese : english; }
        private Color Back { get { return dark ? Color.FromArgb(17, 20, 31) : Color.FromArgb(243, 245, 250); } }
        private Color Card { get { return dark ? Color.FromArgb(25, 30, 47) : Color.White; } }
        private Color Field { get { return dark ? Color.FromArgb(38, 44, 65) : Color.FromArgb(238, 241, 249); } }
        private Color Border { get { return dark ? Color.FromArgb(48, 55, 77) : Color.FromArgb(220, 226, 241); } }
        private Color Ink { get { return dark ? Color.FromArgb(241, 240, 249) : Color.FromArgb(28, 24, 43); } }
        private Color Muted { get { return dark ? Color.FromArgb(182, 185, 206) : Color.FromArgb(80, 83, 105); } }
        private static readonly Color Violet = Color.FromArgb(88, 66, 210);

        internal MainWindow(bool startReady = true)
        {
            this.startReady = startReady;
            relaySetting = ReadRelay();
            Text = "RabbitDesk";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(926, 647);
            MinimumSize = new Size(820, 640);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10f, GraphicsUnit.Point);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Build();
            SystemEvents.SessionSwitch += SessionChanged;
            SystemEvents.PowerModeChanged += PowerChanged;
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
        }

        protected override void OnShown(EventArgs args)
        {
            base.OnShown(args);
            if (startReady) StartHost();
        }

        private void Build()
        {
            var old = Controls.Cast<Control>().ToArray();
            Controls.Clear();
            foreach (var control in old) control.Dispose();
            BackColor = Back;
            ForeColor = Ink;
            UpdateTitleBar();
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(25, 12, 25, 15) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 91));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 294));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = Padding.Empty };
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 111));
            heading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            heading.Controls.Add(new Mark { Size = new Size(48, 48), Anchor = AnchorStyles.Left }, 0, 0);
            var brand = new Panel { Dock = DockStyle.Fill };
            brand.Controls.Add(StretchLabel(brand, "RabbitDesk", 25, Ink, 0, 11, 43, true));
            brand.Controls.Add(StretchLabel(brand, L("Hỗ trợ máy tính từ xa", "Remote desktop support"), 10, Muted, 2, 56, 22, false));
            heading.Controls.Add(brand, 1, 0);
            settings = Button(L("Cài đặt", "Settings"), false);
            settings.Click += (sender, args) => OpenSettings();
            heading.Controls.Add(settings, 2, 0);
            theme = Button(dark ? L("Sáng", "Light") : L("Tối", "Dark"), false);
            theme.Name = "theme";
            theme.AccessibleName = dark ? L("Chuyển sang chế độ sáng", "Switch to light mode") : L("Chuyển sang chế độ tối", "Switch to dark mode");
            language = Button(vi ? "English" : "Tiếng Việt", false);
            language.Name = "language";
            heading.Controls.Add(theme, 3, 0);
            heading.Controls.Add(language, 4, 0);
            theme.Click += (sender, args) => Rebuild(true);
            language.Click += (sender, args) => Rebuild(false);
            layout.Controls.Add(heading, 0, 0);

            var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(cards, 0, 1);
            var local = new CardPanel(Border) { Dock = DockStyle.Fill, BackColor = Card, Margin = new Padding(0, 0, 8, 0) };
            var remote = new CardPanel(Border) { Dock = DockStyle.Fill, BackColor = Card, Margin = new Padding(8, 0, 0, 0) };
            cards.Controls.Add(local, 0, 0);
            cards.Controls.Add(remote, 1, 0);

            local.Controls.Add(StretchLabel(local, L("Máy tính của bạn", "This computer"), 17, Ink, 20, 16, 32, true));
            local.Controls.Add(StretchLabel(local, L("ID của bạn", "Your ID"), 10, Muted, 20, 65, 22, true));
            yourId = AddCredential(local, 88, L("ID của bạn", "Your ID"), true, false);
            local.Controls.Add(StretchLabel(local, L("Mật khẩu phiên", "Session password"), 10, Muted, 20, 131, 22, true));
            var passwordRow = ButtonRow(local, 154, 78);
            invitation = Credential(L("Mật khẩu phiên", "Session password"), true, true);
            passwordRow.Controls.Add(invitation, 0, 0);
            reveal = Button(L("Hiện", "Show"), false);
            reveal.Click += (sender, args) =>
            {
                invitation.UseSystemPasswordChar = !invitation.UseSystemPasswordChar;
                reveal.Text = invitation.UseSystemPasswordChar ? L("Hiện", "Show") : L("Ẩn", "Hide");
            };
            passwordRow.Controls.Add(reveal, 1, 0);
            var shareRow = ButtonRow(local, 202, 120);
            arm = Button(L("Bật nhận kết nối", "Allow connections"), false);
            arm.Click += (sender, args) => StartHost();
            shareRow.Controls.Add(arm, 0, 0);
            copy = Button(L("Sao chép", "Copy both"), false);
            copy.Click += (sender, args) => CopyInvitation();
            shareRow.Controls.Add(copy, 1, 0);
            local.Controls.Add(StretchLabel(local, L("Chỉ chia sẻ với người bạn tin cậy.", "Share these details only with someone you trust."), 9, Muted, 20, 254, 27, false));

            remote.Controls.Add(StretchLabel(remote, L("Điều khiển máy khác", "Connect to a partner"), 17, Ink, 20, 16, 32, true));
            remote.Controls.Add(StretchLabel(remote, L("ID đối tác", "Partner ID"), 10, Muted, 20, 65, 22, true));
            destination = AddCredential(remote, 88, L("ID đối tác", "Partner ID"), false, false);
            remote.Controls.Add(StretchLabel(remote, L("Mật khẩu đối tác", "Partner password"), 10, Muted, 20, 131, 22, true));
            accessCode = AddCredential(remote, 154, L("Mật khẩu đối tác", "Partner password"), false, true);
            var connectRow = ButtonRow(remote, 202, 120);
            connect = Button(L("Kết nối", "Connect"), true);
            connect.Click += (sender, args) => StartViewer();
            connectRow.Controls.Add(connect, 0, 0);
            paste = Button(L("Dán cả hai", "Paste both"), false);
            paste.Click += (sender, args) => PasteInvitation();
            connectRow.Controls.Add(paste, 1, 0);
            AcceptButton = connect;
            remote.Controls.Add(StretchLabel(remote, L("Đối tác chấp thuận trên máy của họ.", "Your partner approves on their computer."), 9, Muted, 20, 254, 27, false));

            var strip = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 4) };
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 177));
            strip.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var statusBox = new Panel { Dock = DockStyle.Fill };
            status = Label(L("Chờ kết nối", "Ready"), 12, Ink, 0, 0, 540, 25, true);
            detail = Label(L("Chủ máy chấp thuận từng phiên.", "The host approves every session."), 9, Muted, 0, 26, 645, 21, false);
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
            layout.Controls.Add(strip, 0, 2);

            var lower = new Panel { Dock = DockStyle.Fill };
            layout.Controls.Add(lower, 0, 3);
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
            routeNote = new Label
            {
                Dock = DockStyle.Top, Height = 60, ForeColor = Muted,
                Text = RouteDescription()
            };
            help.Controls.Add(routeNote);
            lower.Controls.Add(help);
            approvals.BringToFront();
            SetBusy(session != null);
        }

        private void Rebuild(bool changeTheme)
        {
            string partnerId = destination.Text, partnerPassword = accessCode.Text;
            string localId = yourId.Text, localPassword = invitation.Text;
            if (changeTheme) dark = !dark;
            else vi = !vi;
            SuspendLayout();
            Build();
            destination.Text = partnerId;
            accessCode.Text = partnerPassword;
            yourId.Text = localId;
            invitation.Text = localPassword;
            SetBusy(session != null);
            if (hostWaiting) SetWaitingStatus();
            ResumeLayout(true);
        }

        private void StartHost()
        {
            if (!CanConnect) return;
            RelayAddress relay;
            if (!TryRelay(out relay)) return;
            ReplaceWaiting(() => BeginSession(true, relay != null, current =>
                current.RunHost(null, selectedScreen ?? Screen.PrimaryScreen.DeviceName, Quality.Presets[selectedPreset], relay)));
        }

        private void StartViewer()
        {
            if (!CanConnect) return;
            IPAddress address = null;
            RelayAddress relay;
            Invitation invite;
            if (!TryRelay(out relay)) return;
            if (relay == null && partnerIp.Length > 0 && !ValidIp(partnerIp, out address))
            {
                SetStatus(L("Địa chỉ không hợp lệ", "Invalid address"), L("Kiểm tra IPv4 trong Cài đặt.", "Check the IPv4 address in Settings."));
                return;
            }
            try { invite = Invitation.ParsePair(destination.Text, accessCode.Text); }
            catch (FormatException)
            {
                SetStatus(L("Kiểm tra ID và mật khẩu", "Check the ID and password"),
                    L("Nhập đủ thông tin mới nhất từ máy đối tác.", "Enter the complete, current details from your partner."));
                return;
            }
            accessCode.Clear();
            ReplaceWaiting(() => BeginSession(false, relay != null, current => current.RunViewer(address, invite, relay)));
        }

        private bool CanConnect { get { return session == null || hostWaiting && !session.Stopped; } }

        private void ReplaceWaiting(Action start)
        {
            if (session == null) { start(); return; }
            nextSession = start;
            CancelCurrent();
        }

        private static bool ValidIp(string value, out IPAddress address)
        {
            return IPAddress.TryParse(value, out address) && address.AddressFamily == AddressFamily.InterNetwork &&
                !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.Broadcast) && address.GetAddressBytes()[0] < 224;
        }

        private bool TryRelay(out RelayAddress relay)
        {
            relay = null;
            if (string.IsNullOrWhiteSpace(relaySetting)) return true;
            try { relay = RelayAddress.Parse(relaySetting); return true; }
            catch (FormatException)
            {
                SetStatus(L("Địa chỉ relay không hợp lệ", "Invalid relay address"),
                    L("Kiểm tra địa chỉ host:port trong Cài đặt.", "Check the host:port address in Settings."));
                return false;
            }
        }

        private string RouteDescription()
        {
            if (!string.IsNullOrWhiteSpace(relaySetting))
                return L("Tuyến kết nối · Relay đã cấu hình", "Connection route · Configured relay");
            if (!string.IsNullOrWhiteSpace(partnerIp))
                return L("Tuyến kết nối · IPv4 thủ công", "Connection route · Manual IPv4");
            return L("Tuyến kết nối · Tự tìm trong mạng nội bộ", "Connection route · Automatic local discovery");
        }

        private static string ReadRelay()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\RabbitDesk"))
                {
                    var saved = key == null ? null : key.GetValue("Relay") as string;
                    if (saved != null) return saved;
                }
            }
            catch (System.Security.SecurityException) { }
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("RabbitDesk.DefaultRelay"))
                return resource == null ? "" : new StreamReader(resource).ReadToEnd().Trim();
        }

        private void OpenSettings()
        {
            if (!CanConnect) return;
            using (var dialog = new Form
            {
                Text = L("Cài đặt RabbitDesk", "RabbitDesk settings"), Font = Font, ClientSize = new Size(520, 310),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = Card, ForeColor = Ink,
                AutoScaleMode = AutoScaleMode.Dpi, Icon = Icon
            })
            {
                dialog.Controls.Add(StretchLabel(dialog, L("Màn hình chia sẻ", "Display to share"), 10, Muted, 20, 14, 22, true));
                var choices = Screen.AllScreens.OrderByDescending(x => x.Primary).Select(x => (object)new Display(x)).ToArray();
                var displays = Combo(dialog, 40, choices);
                for (int i = 0; i < choices.Length; i++)
                    if (((Display)choices[i]).Name == selectedScreen) displays.SelectedIndex = i;
                dialog.Controls.Add(StretchLabel(dialog, L("Chất lượng", "Quality"), 10, Muted, 20, 75, 22, true));
                var qualities = Combo(dialog, 100, Quality.Presets);
                qualities.SelectedIndex = selectedPreset;
                dialog.Controls.Add(StretchLabel(dialog, L("Relay cho kết nối qua Internet", "Relay for internet connections"), 10, Muted, 20, 137, 22, true));
                var relayInput = FieldBox(dialog, 162, false);
                relayInput.Text = relaySetting;
                relayInput.MaxLength = 320;
                dialog.Controls.Add(StretchLabel(dialog, L("IPv4 đối tác (tùy chọn, nếu LAN không tự tìm được)", "Partner IPv4 (optional if discovery fails)"), 10, Muted, 20, 198, 22, true));
                var manualIp = FieldBox(dialog, 222, false);
                manualIp.Text = partnerIp;
                manualIp.MaxLength = 15;
                var save = Button(L("Lưu", "Save"), true);
                var cancel = Button(L("Hủy", "Cancel"), false);
                save.SetBounds(291, 263, 96, 34);
                cancel.SetBounds(403, 263, 96, 34);
                cancel.DialogResult = DialogResult.Cancel;
                dialog.Controls.AddRange(new Control[] { save, cancel });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                save.Click += (sender, args) =>
                {
                    string relayText = relayInput.Text.Trim(), ipText = manualIp.Text.Trim();
                    try { if (relayText.Length > 0) RelayAddress.Parse(relayText); }
                    catch (FormatException)
                    {
                        MessageBox.Show(dialog, L("Nhập relay theo dạng host:port.", "Enter a relay in host:port format."), "RabbitDesk");
                        return;
                    }
                    IPAddress ignored;
                    if (ipText.Length > 0 && !ValidIp(ipText, out ignored))
                    {
                        MessageBox.Show(dialog, L("Địa chỉ IPv4 không hợp lệ.", "The IPv4 address is invalid."), "RabbitDesk");
                        return;
                    }
                    if (!CanConnect) { dialog.DialogResult = DialogResult.Cancel; return; }
                    if (relayText != relaySetting)
                    {
                        try
                        {
                            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\RabbitDesk"))
                                key.SetValue("Relay", relayText);
                        }
                        catch (Exception error)
                        {
                            if (!(error is UnauthorizedAccessException) && !(error is System.Security.SecurityException)) throw;
                            MessageBox.Show(dialog, L("Windows không cấp quyền lưu cài đặt relay.", "Windows did not allow saving relay settings."), "RabbitDesk");
                            return;
                        }
                    }
                    relaySetting = relayText;
                    partnerIp = ipText;
                    selectedPreset = qualities.SelectedIndex;
                    selectedScreen = displays.SelectedItem == null ? null : ((Display)displays.SelectedItem).Name;
                    dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    routeNote.Text = RouteDescription();
                    if (hostWaiting) StartHost();
                }
            }
        }

        private void SetWaitingStatus()
        {
            SetStatus(L("Sẵn sàng nhận kết nối", "Ready to receive a connection"),
                L("ID và mật khẩu dùng một lần, có hiệu lực 5 phút.", "The ID and password are valid once for up to 5 minutes."));
        }

        private async void BeginSession(bool share, bool relay, Action<Session> run)
        {
            host = share;
            hostWaiting = share;
            var current = new Session();
            session = current;
            SetBusy(true);
            SetStatus(share ? L("Đang chuẩn bị ID", "Preparing your ID") : L("Đang kết nối", "Connecting"), "");
            current.Ready += invite =>
            {
                string code = invite.Code, fingerprint = invite.Id, password = invite.Password;
                OnUi(current, () =>
                {
                    preparedCode = code;
                    yourId.Text = fingerprint;
                    invitation.Text = password;
                    SetBusy(true);
                    SetWaitingStatus();
                });
            };
            current.Consent += endpoint => OnUi(current, () =>
            {
                hostWaiting = false;
                ClearInvitation();
                SetBusy(true);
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
                hostWaiting = false;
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
                ClearInvitation();
                compose.Clear();
                history.Clear();
                if (shareBadge != null)
                {
                    shareBadge.Dispose();
                    shareBadge = null;
                }
                SetBusy(false);
                SetStatus(failure == null ? L("Đã kết thúc", "Session ended") : L("Kết nối đã dừng", "Connection ended"),
                    failure ?? L("Bật nhận kết nối để tạo ID và mật khẩu mới.", "Allow connections to generate a new ID and password."));
                Audit(share, "ended", 0);
                var next = nextSession;
                nextSession = null;
                if (closeAfterSession) Close();
                else if (next != null) next();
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
            nextSession = null;
            CancelCurrent();
        }

        private void CancelCurrent()
        {
            if (session == null) return;
            hostWaiting = false;
            ClearInvitation();
            session.Stop();
            approvals.Hide();
            SetBusy(true);
            stop.Enabled = false;
            SetStatus(L("Đang ngắt kết nối", "Disconnecting"), "");
        }

        private void SetBusy(bool busy)
        {
            arm.Enabled = connect.Enabled = destination.Enabled = paste.Enabled = settings.Enabled =
                accessCode.Enabled = theme.Enabled = language.Enabled = CanConnect;
            copy.Enabled = reveal.Enabled = preparedCode != null && hostWaiting;
            arm.Text = hostWaiting && preparedCode != null ? L("Tạo ID mới", "Refresh ID") : L("Bật nhận kết nối", "Allow connections");
            stop.Enabled = busy;
            stop.Visible = busy;
            stop.Text = hostWaiting ? L("Dừng nhận", "Stop receiving") : L("Ngắt kết nối", "Disconnect");
            help.Visible = !busy || hostWaiting;
            routeNote.Text = RouteDescription();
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
            if (preparedCode == null) return;
            TryClipboard(() =>
            {
                Clipboard.SetText(preparedCode);
                detail.Text = L("Đã sao chép ID và mật khẩu.", "ID and password copied.");
            });
        }

        private void PasteInvitation()
        {
            TryClipboard(() =>
            {
                try
                {
                    var invite = Invitation.Parse(Clipboard.GetText());
                    destination.Text = invite.Id;
                    accessCode.Text = invite.Password;
                    Array.Clear(invite.Secret, 0, invite.Secret.Length);
                    connect.Focus();
                }
                catch (FormatException)
                {
                    SetStatus(L("Không tìm thấy thông tin kết nối", "Connection details not found"),
                        L("Dùng nút Sao chép ở máy đối tác hoặc nhập hai ô thủ công.", "Use Copy both on the partner computer or enter both fields."));
                }
            });
        }

        private void ClearInvitation()
        {
            preparedCode = null;
            yourId.Clear();
            invitation.Clear();
            invitation.UseSystemPasswordChar = true;
            reveal.Text = L("Hiện", "Show");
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
                return string.IsNullOrWhiteSpace(relaySetting)
                    ? L("Kiểm tra cùng mạng LAN, địa chỉ IPv4 và quyền kết nối của Windows Firewall.", "Check the LAN, IPv4 address, and Windows Firewall permissions.")
                    : L("Kiểm tra địa chỉ, cổng và trạng thái máy chủ relay.", "Check the relay address, port and availability.");
            if (error is DllNotFoundException || error is COMException)
                return L("DXGI hoặc Media Foundation không khả dụng. Kiểm tra driver và bản Windows.", "DXGI or Media Foundation is unavailable. Check the driver and Windows edition.") + " (0x" + error.HResult.ToString("X8") + ")";
            if (error is EndOfStreamException)
                return L("Máy bên kia đã ngắt kết nối.", "The peer disconnected.");
            if (error.Message == "LAN_PARTNER_NOT_FOUND")
                return L("Kiểm tra hai máy cùng mạng và dùng mã mới. Hai mạng khác nhau cần relay.", "Check that both computers are on the same network and use fresh details. Different networks require a relay.");
            if (error.Message == "The invitation expired.")
                return L("ID và mật khẩu đã hết hạn. Bấm Bật nhận kết nối để tạo lại.", "The details expired. Select Allow connections to generate new ones.");
            if (error.Message == "The relay invitation is unavailable or expired.")
                return L("Kiểm tra hai máy dùng cùng relay và nhập ID, mật khẩu mới nhất.", "Confirm that both computers use the same relay and enter the latest ID and password.");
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

        private TableLayoutPanel ButtonRow(Control parent, int y, int rightWidth)
        {
            var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Height = 44, Location = new Point(20, y), Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, rightWidth));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            parent.Controls.Add(row);
            parent.Resize += (sender, args) => row.Width = Math.Max(rightWidth + 100, parent.ClientSize.Width - 40);
            row.Width = Math.Max(rightWidth + 100, parent.ClientSize.Width - 40);
            return row;
        }

        private TextBox AddCredential(Control parent, int y, string label, bool readOnly, bool password)
        {
            var field = Credential(label, readOnly, password);
            field.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            field.Location = new Point(20, y + 5);
            parent.Controls.Add(field);
            parent.Resize += (sender, args) => field.Width = Math.Max(120, parent.ClientSize.Width - 40);
            field.Width = Math.Max(120, parent.ClientSize.Width - 40);
            return field;
        }

        private TextBox Credential(string label, bool readOnly, bool password)
        {
            var field = TextField(readOnly);
            field.Font = new Font("Consolas", 11.5f, FontStyle.Bold);
            field.AccessibleName = label;
            field.MaxLength = 64;
            field.UseSystemPasswordChar = password;
            return field;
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

        private sealed class CardPanel : Panel
        {
            private readonly Color border;
            internal CardPanel(Color border) { this.border = border; }

            protected override void OnPaint(PaintEventArgs args)
            {
                base.OnPaint(args);
                if (Width > 0 && Height > 0)
                    using (var pen = new Pen(border)) args.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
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
