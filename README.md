# RabbitDesk

**Fast. Smooth. Connected.**

RabbitDesk 0.3.1 là bản thử nghiệm điều khiển desktop Windows bằng ID và mật khẩu phiên. Cùng một ứng dụng có thể chia sẻ màn hình hoặc kết nối tới máy khác.

## Tải và dùng

[Release 0.3.1](https://github.com/UIBreaker/RabbitDesk/releases/tag/v0.3.1) · [Tải Setup Windows x64](https://github.com/UIBreaker/RabbitDesk/releases/download/v0.3.1/RabbitDesk-Setup-0.3.1-x64.exe) · [SHA-256](https://github.com/UIBreaker/RabbitDesk/releases/download/v0.3.1/RabbitDesk-Setup-0.3.1-x64.exe.sha256) · [Hướng dẫn sử dụng](USER_GUIDE_VI.md)

Chạy `RabbitDesk-Setup-0.3.1-x64.exe` rồi mở RabbitDesk từ Start trên cả hai máy Windows x64. Windows 11 và Windows 10 22H2 thông thường đã có .NET Framework phù hợp. Bản Windows N cần thành phần Media Foundation của hệ điều hành. Setup và EXE chưa ký Authenticode và đã được kiểm thử trên Windows 11 25H2. [Tương thích .NET Framework theo phiên bản Windows](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-10)

1. Trên máy chia sẻ, lấy **ID của bạn** và **Mật khẩu phiên**. Nút **Sao chép** lấy cả hai cùng lúc.
2. Trên máy điều khiển, nhập ID và mật khẩu đối tác hoặc dùng **Dán cả hai**, rồi bấm **Kết nối**.
3. Người ở máy chia sẻ chọn quyền và bấm **Chấp thuận**. Quyền mặc định là chỉ xem.

Setup mặc định tự tìm đối tác trong cùng mạng nội bộ. Kết nối giữa hai mạng cần relay đã triển khai. Quản trị viên có thể đóng sẵn địa chỉ relay vào bộ cài để người dùng chỉ nhập ID và mật khẩu. [Triển khai relay](SERVER_DEPLOYMENT.md)

## Phạm vi bản build

| Trạng thái | Phạm vi |
| --- | --- |
| Có trong mã nguồn và bản build | Setup per-user, ID/mật khẩu, tự tìm theo IPv4 LAN, relay TLS có thể cấu hình sẵn, DXGI, H.264 phần mềm, chấp thuận từng phiên, chọn màn hình trước khi chia sẻ, chuột/bàn phím, toàn màn hình, chỉ xem, 5 cấu hình chất lượng và Auto, chat, clipboard văn bản, tiếng Việt/Anh và giao diện sáng/tối |
| Kiểm thử tự động trên một máy | TLS và mã mời, yêu cầu chấp thuận, luồng màn hình thật qua loopback ở chế độ LAN và relay, H.264, văn bản Unicode có cấp quyền, chuyển giao diện và đo codec |
| Chưa kiểm thử ngoài môi trường hiện tại | Hai máy LAN, hai mạng Internet, thao tác SendInput đầu cuối trên máy thứ hai, màn hình xoay và nhiều DPI, Windows 10 sạch, tải kéo dài |
| Chưa triển khai | ICE/STUN/TURN và tự chuyển tuyến, reconnect tự động, video hardware encoder và GPU renderer, WGC fallback, đổi màn hình hoặc độ phân giải trong phiên, truyền tệp, thiết bị yêu thích và tin cậy, truy cập không người trực và 2FA, chẩn đoán nâng cao, dashboard đầy đủ |

## Phát triển

```powershell
.\scripts\build.ps1
.\scripts\package.ps1 -NsisCompiler 'C:\Path\to\makensis.exe'
.\scripts\test.ps1
.\scripts\test.ps1 -Desktop -Relay -Layout
.\scripts\test-setup.ps1
.\scripts\test.ps1 -Benchmark
```

Build dùng C# compiler x64 của .NET Framework. Đóng gói dùng NSIS 3.13 trên máy phát triển và tạo Setup cùng SHA-256 dưới `dist/`. Máy cài RabbitDesk chỉ cần tệp Setup. Bộ test mạng dùng loopback. `-Desktop` chụp desktop thật để kiểm tra pipeline và không ghi khung hình. `-Relay` dùng Python và OpenSSL để chạy relay TLS tạm thời. `-Layout` lưu ảnh cửa sổ kiểm thử dưới `build/`. `test-setup.ps1` cài tạm vào workspace, kiểm tra mục gỡ cài đặt và shortcut rồi gỡ, với điều kiện tài khoản chưa có RabbitDesk. [Tải NSIS](https://nsis.sourceforge.io/Download)

[Kiến trúc](ARCHITECTURE.md) · [Bảo mật](SECURITY.md) · [Hiệu năng](PERFORMANCE.md) · [Kết quả benchmark](BENCHMARK_RESULTS.md) · [Báo cáo kiểm thử](TEST_REPORT.md) · [Giấy phép thành phần](THIRD_PARTY_LICENSES.md) · [Changelog](CHANGELOG.md)
