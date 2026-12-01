# Bảo mật RabbitDesk

## Mô hình cấp quyền

- Host bắt đầu lắng nghe khi người dùng tạo mã mời. Mã mời hợp lệ tối đa 5 phút trong giai đoạn chờ. LAN giới hạn 5 lần xác thực thất bại cho mỗi mã mời. Relay chỉ ghép cặp một lần cho một token.
- Viewer đối chiếu fingerprint SHA-256 của chứng thư phiên trước khi gửi bí mật ngẫu nhiên 128 bit qua TLS. Host xác thực quyền sở hữu mã mời rồi cần người ở máy chia sẻ bấm chấp thuận trong 30 giây. Người dùng phải trao mã qua một kênh riêng đã xác minh người nhận. RabbitDesk ID là fingerprint theo phiên.
- Mặc định chỉ xem. Chuột/bàn phím, chat và clipboard văn bản phải được cấp riêng. Receiver chủ động bấm sao chép nếu muốn ghi văn bản đã nhận vào clipboard Windows. Giữ tùy chọn clipboard tắt nếu chính sách tổ chức cấm.
- Host hiện thanh chia sẻ nổi và có nút ngắt kết nối. Khóa phiên Windows, suspend hoặc thay đổi cấu hình màn hình dừng phiên. Khi ngắt, ứng dụng giải phóng phím và nút chuột đã tiêm. `Ctrl+Alt+F12` là phím ngắt bổ sung nếu Windows cấp được tổ hợp.
- Chạy ở quyền của người mở EXE. Manifest dùng `asInvoker`. SendInput bị giới hạn bởi UIPI, Windows secure desktop và phiên đăng nhập. [Microsoft SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)

## Kênh dữ liệu và lưu trữ

- Schannel TLS 1.2 mã hóa và xác thực dữ liệu phiên. Ứng dụng kiểm tra kết nối đã mã hóa, đã ký và có cipher từ 128 bit. Windows quyết định chính sách cipher suite. Bí mật chỉ có trong bộ nhớ của ứng dụng và clipboard khi người dùng bấm sao chép mã. Clipboard History và đồng bộ clipboard thuộc cấu hình Windows.
- Relay có TLS ngoài được xác thực bằng CA Windows hoặc pin được cấu hình; TLS bên trong ghim chứng thư phiên. Relay thấy IP kết nối, thời gian, lượng dữ liệu và token phòng tạm thời. Video, clipboard, chat và input nằm trong TLS đầu cuối.
- Parser kiểm tra chiều, loại và độ dài trước cấp phát. Access unit tối đa 2 MiB. Tin nhắn UTF-8 tối đa 4 KiB. Giới hạn tần suất input và tin nhắn, hàng đợi gửi tối đa 64 gói. Dữ liệu giải mã dựa vào Media Foundation của Windows.
- Nhật ký `%LOCALAPPDATA%\RabbitDesk\sessions.log` giữ thời gian UTC, vai trò, loại sự kiện, quyền khi được cấp và mã lỗi. Giới hạn xoay vòng khoảng 512 KiB mỗi tệp. Nhật ký bỏ qua địa chỉ, mã mời, hình ảnh, phím, chat và clipboard.

## Trạng thái kiểm tra

Đã chạy kiểm thử ghim sai fingerprint, bí mật sai, từ chối tại host, loại/kích thước gói sai, gói bị cắt, relay với TLS bên trong và giới hạn parser cơ bản. Xem [báo cáo kiểm thử](TEST_REPORT.md).

Bản thử nghiệm chưa qua audit độc lập, kiểm thử parser dài hạn hoặc rà soát CVE của image bằng scanner. Triển khai relay trong hạ tầng được tổ chức duyệt và giới hạn IP hoặc VPN tại ingress. Với hệ thống bệnh viện, cần đánh giá quy trình và chính sách tại tổ chức trước khi dùng với dữ liệu bệnh nhân. Bản hiện tại chưa có truy cập không người trực, 2FA, identity theo tài khoản, danh sách thiết bị được phép hoặc policy cưỡng chế theo tổ chức.

Khi báo lỗi, cung cấp phiên bản, OS, kiểu kết nối và mã lỗi. Loại bỏ mã mời, tên nội bộ và dữ liệu quan sát trên desktop khỏi báo cáo.
