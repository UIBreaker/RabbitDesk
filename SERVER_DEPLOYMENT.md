# Triển khai RabbitDesk Relay

Relay RabbitDesk ghép cặp một host với một viewer bằng token mời một lần. Hai máy tự tạo kết nối TCP đi ra. Relay chuyển tiếp TLS bên trong và sử dụng chứng thư TLS riêng cho tuyến tới server.

## Cấu hình hạ tầng

Chuẩn bị Linux x86-64 có Docker và Compose, tên DNS được phép, đường dẫn full chain và private key ở dạng PEM. Chứng thư phải được Windows tin cậy theo tên máy chủ. Quản trị viên có thể dùng pin SHA-256 DER đã xác minh cho PKI riêng. Dành riêng cổng TCP, mặc định 4433. Relay không phục vụ HTTP và cần có một đường TCP tới container. Giới hạn truy cập qua mạng riêng, VPN hoặc danh sách IP ở ingress của tổ chức.

1. Dùng một thư mục riêng chứa `fullchain.pem` và `privkey.pem`. Cấp quyền đọc cho container UID/GID 10001, giữ private key khỏi người dùng khác và mount chỉ đọc. Ví dụ một group Linux có GID 10001 với quyền thư mục `0750` và quyền tệp khóa `0440`.
2. Tạo `.env` trong thư mục chứa Compose. Đặt đường dẫn chứng thư và giá trị cổng. Mặc định chỉ publish loopback để kiểm tra tại VPS. Để phục vụ qua VPN hoặc mạng được cấp phép, đặt IP cụ thể của interface được duyệt.

```dotenv
RABBITDESK_CERT_DIR=/srv/rabbitdesk/certs
RABBITDESK_BIND_IP=127.0.0.1
RABBITDESK_PORT=4433
```

```sh
docker compose config
docker compose up --build -d
docker compose logs --tail=50 relay
```

3. Dùng bộ cài đã nhúng địa chỉ relay hoặc nhập `dns-cua-to-chuc:4433` trong **Cài đặt → Relay cho kết nối qua Internet** trên hai máy. Khi dùng pin, dùng dạng `dns-cua-to-chuc:4433#64-ky-tu-hex`. Kiểm tra fingerprint của chứng thư trực tiếp với quản trị viên.
4. Lấy ID và mật khẩu từ máy chia sẻ rồi bấm **Kết nối** trên máy điều khiển. Xác nhận trạng thái hiển thị **Relay**, quyền chỉ xem hoặc điều khiển được áp dụng và nút ngắt kết nối hoạt động.

Lấy fingerprint từ chứng thư do quản trị viên quản lý.

```sh
openssl x509 -in /srv/rabbitdesk/certs/fullchain.pem -outform DER | openssl dgst -sha256
```

Khi đổi chứng thư, cập nhật pin lưu ngoài ứng dụng nếu có và khởi động lại container. Thao tác restart cắt các kết nối đang chạy. Relay mặc định giới hạn 64 kết nối sau bắt tay TLS và 32 phòng chờ. Phòng hết hạn sau 5 phút. Cần kiểm soát kết nối trước TLS ở lớp ingress nếu mở ra nhiều mạng.

## Đóng sẵn relay vào Setup 0.3.1

Sau khi xác minh hai máy truy cập được máy chủ TLS, chạy lệnh trên máy build Windows. Bản cài dùng relay đã nhúng khi người dùng chưa lưu cấu hình riêng. Chỉ nhúng tên máy chủ, cổng và pin công khai nếu dùng. Khóa TLS ở máy chủ.

```powershell
.\scripts\package.ps1 -NsisCompiler 'C:\Path\to\makensis.exe' -RelayAddress 'relay.example.com:4433'
```

Container dùng Python 3.13.18 và image linux/amd64 khóa digest. Khi cập nhật, quét image mới, cập nhật digest và chạy lại kiểm thử. Docker Compose chưa được chạy trong workspace này. Relay chạy bằng Python trên loopback đã qua kiểm thử. [Docker Official Image đã chọn](https://hub.docker.com/layers/library/python/3.13.18-slim-bookworm/images/sha256-1284ed9f6807edb3fb05db99bce501971395b964ea445bc6d19d4eb5712ffeb6)
