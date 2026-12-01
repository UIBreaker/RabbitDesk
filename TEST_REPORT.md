# Báo cáo kiểm thử RabbitDesk 0.3.1

Ngày 01/12/2026. Môi trường kiểm thử có một máy Windows 11 25H2 x64 build 26200.9974, AMD Ryzen 5 5600H 12 luồng, .NET Framework 4.8.1 và Python 3.14.5. Mọi socket kiểm thử chạy trên `127.0.0.1`. Desktop được DXGI chụp từ phiên Windows đang hoạt động và chỉ dùng trong bộ nhớ.

## Các kiểm tra đã chạy

| Kiểm tra | Kết quả |
| --- | --- |
| Build client AMD64 và Setup Windows x64 với warning-as-error | Đạt, sinh EXE và checksum SHA-256 |
| Parser ID/mật khẩu và mã cũ, hướng packet, kích thước sai và payload thiếu | Đạt |
| Setup, EXE cài đúng SHA-256, shortcut Start, đăng ký gỡ và gỡ cài đặt | Đạt trong thư mục thử trên tài khoản chưa cài RabbitDesk |
| Nhúng địa chỉ relay lúc đóng gói | Đạt với địa chỉ mẫu trong resource; bản Setup mặc định được kiểm tra không chứa địa chỉ relay |
| Công thức tọa độ chuột với khung và desktop rộng | Đạt |
| Điều chỉnh FPS/bitrate dưới áp lực đo mô phỏng và thay đổi bitrate trên Media Foundation thật | Đạt |
| H.264 encode/decode ảnh NV12 mẫu | Đạt, giải mã 12/12 khung và xác minh độ sáng theo vùng |
| TLS 1.2 và từ chối sai pin | Đạt qua TCP loopback |
| Mật khẩu sai, từ chối tại host và chỉ hiển thị yêu cầu sau xác thực | Đạt |
| Tìm LAN theo ID và mật khẩu, từ chối sai mật khẩu, DXGI tới video và Unicode chat/clipboard | Đạt qua UDP và TCP loopback |
| Relay Python, phòng không tồn tại, từ chối đăng ký trùng, hai lớp TLS, DXGI tới video và Unicode chat/clipboard | Đạt qua TCP loopback |
| Khởi tạo UI, xem ảnh giao diện và kiểm tra giới hạn bố cục | Đạt trên cấu hình kiểm thử |
| Benchmark codec | Đạt, [300 mẫu và bảng đo](BENCHMARK_RESULTS.md) |
| Chuỗi xác minh chữ ký | File hiện tại chưa ký Authenticode |

Tái hiện bằng `.\scripts\package.ps1`, `.\scripts\test-setup.ps1` và `.\scripts\test.ps1 -Desktop -Relay -Layout`. Bộ test nhận video thực từ DXGI qua loopback. Test harness xác nhận quyền thử nghiệm mà không gửi input thực vào ứng dụng khác.

## Các kiểm tra cần lab

| Môi trường | Kịch bản và tiêu chí |
| --- | --- |
| Hai máy, một LAN offline | Rút đường Internet của lab, mở hai EXE, kết nối qua IPv4, xác nhận chỉ xem, rồi tạo mã mới với quyền điều khiển. Gõ văn bản tiếng Việt, cuộn và kéo thả trong một ứng dụng thử. Thả cửa sổ viewer khi đang giữ phím và kiểm tra host nhả phím. |
| Hai mạng độc lập | Dùng relay được duyệt, thử máy cơ quan và máy tại nhà. Xác minh cả hai route đi qua relay, thao tác trên desktop, mất Internet, phiên được ngắt an toàn và có thể tạo lại mã mới. |
| Windows 10 và Windows 11 sạch | Chạy artifact nguyên trạng từ Explorer, xác minh .NET Framework và Media Foundation của hệ điều hành. Kiểm tra startup, LocalAppData, DPI, màn hình xoay, độ phân giải và điều kiện Windows N. |
| Thay đổi trạng thái host | Thử sleep, lock, mất Ethernet, đổi Wi-Fi, rút màn hình, cắm lại, lỗi thiết bị đồ họa và dừng đột ngột relay. Kiểm tra kết thúc phiên, tài nguyên và trạng thái phím. |
| Dài hạn và an ninh | Đo sử dụng RAM/CPU 8–24 giờ. Chạy fuzzing parser, audit độc lập, scan container và kiểm tra hàng đợi dưới tải. |
| So sánh UltraViewer | Dùng phương pháp trong [kết quả benchmark](BENCHMARK_RESULTS.md). |

Docker Compose, relay qua Internet, kiểm thử hai máy, SendInput đầu cuối, Windows sạch, soak test và UltraViewer còn chờ môi trường phù hợp.
