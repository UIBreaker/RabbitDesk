# Hướng dẫn sử dụng RabbitDesk

## Cài RabbitDesk 0.3.1

Chạy `RabbitDesk-Setup-0.3.1-x64.exe` trên cả hai máy rồi mở RabbitDesk từ Start. Cài theo tài khoản Windows đang dùng. Gỡ qua **Cài đặt Windows → Ứng dụng đã cài đặt → RabbitDesk**.

## Kết nối trong cùng mạng nội bộ

1. Máy chia sẻ mở ứng dụng và chờ hiện **ID của bạn** cùng **Mật khẩu phiên**. Bấm **Hiện** để đọc mật khẩu hoặc **Sao chép** để gửi cả hai trong một đoạn văn bản. Gửi riêng cho người bạn cho phép kết nối.
2. Máy điều khiển điền **ID đối tác** và **Mật khẩu đối tác**, hoặc sao chép đoạn văn bản đã nhận rồi bấm **Dán cả hai**. Bấm **Kết nối**.
3. Trên máy chia sẻ, kiểm tra yêu cầu và bấm **Chấp thuận** trong 30 giây. Bật **Điều khiển chuột và bàn phím** nếu cần thao tác. Bật chat hoặc clipboard khi cần và được phép.
4. ID và mật khẩu có hiệu lực tối đa 5 phút và dùng một lần. Bấm **Tạo ID mới** để thay thông tin lúc đang chờ hoặc **Bật nhận kết nối** khi đã hết hạn. Bấm **Dừng nhận** nếu bạn muốn dừng chờ kết nối.

Nếu Windows Firewall yêu cầu xác nhận, áp dụng chính sách của mạng đang dùng. LAN nhận kết nối trên TCP 45321 và trả lời tìm đối tác trên UDP 45322. Nếu mạng chặn broadcast nhưng hai máy vẫn truy cập được trực tiếp, nhập IPv4 của máy chia sẻ vào **Cài đặt** trên máy điều khiển.

## Kết nối giữa hai mạng

Dùng bộ cài có relay do quản trị viên đóng sẵn hoặc nhập cùng địa chỉ được cấp trong **Cài đặt → Relay cho kết nối qua Internet** ở hai máy. Sau đó dùng ID và mật khẩu như trên. Setup mặc định tìm trong LAN. Phiên khác mạng cần một relay có thể truy cập từ cả hai nơi và người ở máy chia sẻ chấp thuận. [Triển khai và đóng gói relay](SERVER_DEPLOYMENT.md)

## Trong phiên

- Bấm **Toàn màn hình** hoặc F11 để bật hoặc rời chế độ toàn màn hình của viewer. Dùng **Chỉ xem** để tạm dừng input khi máy chia sẻ đã cấp quyền điều khiển. Khi người dùng chuyển tiêu điểm khỏi viewer, ứng dụng gửi yêu cầu nhả input.
- Chat và clipboard nằm trong cửa sổ chính khi được phép. **Gửi clipboard** gửi văn bản tối đa 4 KiB. Bên nhận bấm **Chép nội dung nhận được** để ghi vào clipboard cục bộ.
- Chọn chất lượng và màn hình trong **Cài đặt** trước phiên. Để đổi trong lúc đang chia sẻ, ngắt phiên rồi tạo ID mới.
- Máy chia sẻ có thanh nổi **Đang chia sẻ màn hình** với nút **Ngắt kết nối**. Có thể bấm Ctrl+Alt+F12 nếu Windows cấp được phím tắt. Sau khi khóa máy hoặc mất kết nối, người chia sẻ tạo ID và mật khẩu mới để mở phiên khác.

## Xử lý sự cố

| Tình huống | Cách xác minh |
| --- | --- |
| LAN không tìm đối tác | Kiểm tra hai máy cùng mạng, ID và mật khẩu còn hạn, và quyền UDP 45322/TCP 45321 theo chính sách. Wi-Fi khách có thể cô lập thiết bị. |
| Lỗi xác minh máy nhận | Hỏi lại người ở máy chia sẻ rồi nhập ID và mật khẩu mới. |
| Relay không ghép cặp | Kiểm tra hai máy dùng cùng địa chỉ relay, chứng thư hợp lệ, cổng được phép và ID/mật khẩu còn hạn. |
| Lỗi DXGI hoặc Media Foundation | Kiểm tra màn hình đang hoạt động, phiên Windows đang mở khóa, Windows có Media Foundation và driver hỗ trợ Desktop Duplication. |
| Thấy ảnh nhưng thao tác không được | Kiểm tra quyền điều khiển, tùy chọn chỉ xem và cửa sổ viewer đang có tiêu điểm. Hộp thoại UAC hoặc cửa sổ có quyền cao hơn có thể chặn SendInput. |

Xem [báo cáo kiểm thử](TEST_REPORT.md) để biết môi trường đã xác minh.
