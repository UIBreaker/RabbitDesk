# Hướng dẫn sử dụng RabbitDesk

## Kết nối trong cùng mạng nội bộ

1. Mở `RabbitDesk.exe` trên cả hai máy. Giữ trống ô **Relay**.
2. Trên máy chia sẻ, chọn địa chỉ IPv4 của card mạng đang dùng, màn hình và cấu hình chất lượng. Bấm **Tạo mã mời**. Mã mời hết hạn sau khoảng 5 phút và dùng một lần khi người được mời kết nối.
3. Gửi riêng địa chỉ IPv4 và toàn bộ mã mời `RD1.…` cho người đã được cấp phép. **Sao chép** lấy mã mời đầy đủ. Dòng RabbitDesk ID hiển thị fingerprint theo phiên và nằm trong mã mời.
4. Trên máy điều khiển, nhập IPv4 và dán mã mời rồi bấm **Kết nối**. Trên máy chia sẻ, kiểm tra yêu cầu và bấm **Chấp thuận** trong 30 giây. Bật **Điều khiển chuột và bàn phím** nếu cần thao tác. Bật chat hoặc clipboard khi cần và được phép.

Nếu Windows Firewall yêu cầu xác nhận, áp dụng chính sách của mạng đang dùng. LAN dùng TCP 45321 trên địa chỉ IPv4 được chọn. Tùy chọn `127.0.0.1` dành cho kiểm thử trên chính máy đang chạy.

## Kết nối giữa hai mạng

Nhập cùng địa chỉ relay hợp lệ vào ô **Relay** trên hai máy. Dùng địa chỉ do quản trị viên cung cấp. Người chia sẻ tạo mã mời và người điều khiển chỉ nhập mã mời. Mọi quyền vẫn được quyết định ở máy chia sẻ. Xem [yêu cầu và cách cấu hình relay](SERVER_DEPLOYMENT.md).

## Trong phiên

- Bấm **Toàn màn hình** hoặc F11 để bật hoặc rời chế độ toàn màn hình của viewer. Dùng **Chỉ xem** để tạm dừng input khi máy chia sẻ đã cấp quyền điều khiển. Khi người dùng chuyển tiêu điểm khỏi viewer, ứng dụng gửi yêu cầu nhả input.
- Chat và clipboard nằm trong cửa sổ chính khi được phép. **Gửi clipboard** gửi văn bản tối đa 4 KiB. Bên nhận bấm **Chép nội dung nhận được** để ghi vào clipboard cục bộ.
- Chất lượng và màn hình được chọn trước khi tạo mã mời. Để đổi chúng, ngắt phiên và tạo lại mã mời.
- Máy chia sẻ có thanh nổi **Đang chia sẻ màn hình** với nút **Ngắt kết nối**. Có thể bấm Ctrl+Alt+F12 nếu Windows cấp được phím tắt. Sau khi khóa máy hoặc mất kết nối, người chia sẻ tạo mã mời mới để mở phiên khác.

## Xử lý sự cố

| Tình huống | Cách xác minh |
| --- | --- |
| LAN không kết nối | Kiểm tra hai máy cùng mạng, chọn IPv4 đúng card mạng và xác nhận quyền TCP 45321 theo chính sách. Wi-Fi khách có thể cô lập thiết bị. |
| Lỗi xác minh máy nhận | Kiểm tra địa chỉ và mã mời với chính người ở máy chia sẻ, rồi tạo mã mới. |
| Relay không ghép cặp | Kiểm tra cả hai máy dùng cùng địa chỉ, relay có chứng thư hợp lệ, cổng cho phép và phiên chưa hết hạn. |
| Lỗi DXGI hoặc Media Foundation | Kiểm tra màn hình đang hoạt động, phiên Windows đang mở khóa, Windows có Media Foundation và driver hỗ trợ Desktop Duplication. |
| Thấy ảnh nhưng thao tác không được | Kiểm tra quyền điều khiển, tùy chọn chỉ xem và cửa sổ viewer đang có tiêu điểm. Hộp thoại UAC hoặc cửa sổ có quyền cao hơn có thể chặn SendInput. |

Xem [báo cáo kiểm thử](TEST_REPORT.md) để biết môi trường đã xác minh.
