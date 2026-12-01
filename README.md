# RabbitDesk

**Fast. Smooth. Connected.**

RabbitDesk 0.2.1 là bản thử nghiệm điều khiển desktop Windows. Cùng một EXE có thể chia sẻ màn hình hoặc kết nối tới máy khác. Phiên LAN dùng IPv4 và hoạt động không cần Internet. Hai máy ở hai mạng có thể dùng cùng một relay do tổ chức quản lý.

## Tải và dùng

[Release 0.2.1](https://github.com/UIBreaker/RabbitDesk/releases/tag/v0.2.1) · [RabbitDesk.exe](https://github.com/UIBreaker/RabbitDesk/releases/download/v0.2.1/RabbitDesk.exe) · [SHA-256](https://github.com/UIBreaker/RabbitDesk/releases/download/v0.2.1/RabbitDesk.exe.sha256) · [Hướng dẫn sử dụng](USER_GUIDE_VI.md)

Mở EXE trên hai máy Windows x64 có .NET Framework 4.8 hoặc mới hơn và Media Foundation. Windows 11 và bản Windows 10 22H2 thông thường đã có .NET Framework phù hợp. Bản Windows N cần thành phần Media Foundation của hệ điều hành. Bản build hiện tại chưa ký Authenticode và đã được kiểm thử trên Windows 11 25H2. [Tương thích .NET Framework theo phiên bản Windows](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-10)

1. Trên máy chia sẻ, chọn IPv4, màn hình và chất lượng, rồi bấm **Tạo mã mời**.
2. Gửi riêng mã mời và IPv4 cho người được phép. Người đó dán mã và bấm **Kết nối** trên máy của họ.
3. Người ở máy chia sẻ chọn quyền và bấm **Chấp thuận**. Quyền mặc định là chỉ xem. Nếu bật điều khiển, người bên kia có thể dùng chuột, kéo thả và nhập bàn phím trong cửa sổ phiên.
4. Khi dùng relay, nhập cùng địa chỉ relay trên hai máy trước bước 1 và để trống IPv4 của máy nhận. Xem [triển khai relay](SERVER_DEPLOYMENT.md).

## Phạm vi bản build

| Trạng thái | Phạm vi |
| --- | --- |
| Có trong mã nguồn và bản build | DXGI, H.264 phần mềm, LAN IPv4, relay TLS tự lưu trữ, chấp thuận từng phiên, chọn màn hình trước khi chia sẻ, quyền chuột và bàn phím, toàn màn hình, chế độ chỉ xem, 5 cấu hình chất lượng và Auto, chat, chia sẻ văn bản clipboard, tiếng Việt/Anh, giao diện sáng/tối, số liệu thực trong phiên |
| Kiểm thử tự động trên một máy | TLS và mã mời, yêu cầu chấp thuận, luồng màn hình thật qua loopback ở chế độ LAN và relay, H.264, văn bản Unicode có cấp quyền, chuyển giao diện và đo codec |
| Chưa kiểm thử ngoài môi trường hiện tại | Hai máy LAN, hai mạng Internet, thao tác SendInput đầu cuối trên máy thứ hai, màn hình xoay và nhiều DPI, Windows 10 sạch, tải kéo dài |
| Chưa triển khai | ICE/STUN/TURN và tự chuyển tuyến, reconnect tự động, tự phát hiện LAN, video hardware encoder và GPU renderer, WGC fallback, đổi màn hình hoặc độ phân giải trong phiên, truyền tệp, thiết bị yêu thích và tin cậy, truy cập không người trực và 2FA, chẩn đoán nâng cao, dashboard đầy đủ |

## Phát triển

```powershell
.\scripts\build.ps1
.\scripts\test.ps1
.\scripts\test.ps1 -Desktop -Relay -Layout
.\scripts\test.ps1 -Benchmark
```

Build dùng C# compiler x64 của .NET Framework trên Windows. Bộ test dùng loopback. `-Desktop` chụp desktop thật để kiểm tra pipeline và không ghi khung hình. `-Relay` dùng Python và OpenSSL để chạy relay TLS tạm thời trên loopback. `-Layout` chỉ lưu ảnh cửa sổ giao diện kiểm thử dưới `build/`.

[Kiến trúc](ARCHITECTURE.md) · [Bảo mật](SECURITY.md) · [Hiệu năng](PERFORMANCE.md) · [Kết quả benchmark](BENCHMARK_RESULTS.md) · [Báo cáo kiểm thử](TEST_REPORT.md) · [Giấy phép thành phần](THIRD_PARTY_LICENSES.md) · [Changelog](CHANGELOG.md)
