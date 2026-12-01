# Kiến trúc RabbitDesk

## Quyết định công nghệ

| Thành phần | Lựa chọn của 0.3.1 | Căn cứ |
| --- | --- | --- |
| Build và UI | C# x64, WinForms, .NET Framework 4.8 | Windows hiện tại có trình biên dịch và các thành phần này. Build ra một EXE và chạy bằng runtime có sẵn trên các bản Windows mục tiêu. Rust, Tokio, Tauri và WebView2 không tham gia bản build này. |
| Capture | Desktop Duplication DXGI trên D3D11 | Lấy surface desktop mới nhất trên adapter của màn hình đã chọn. Giữ một texture staging để đọc về CPU và chuyển BGRA sang NV12. |
| Codec | Microsoft Media Foundation H.264 Baseline | Encoder phần mềm chạy đồng bộ và cấu hình độ trễ thấp. Decoder đưa NV12 về bitmap RGB. Codec sử dụng thành phần Windows. |
| Render | WinForms/GDI+ | Cửa sổ tự co giãn theo tỉ lệ khung hình. Bộ đệm chỉ giữ khung hình đang vẽ và khung hình giải mã mới nhất. |
| Kết nối | TCP với TLS 1.2 qua Schannel | LAN tự tìm đối tác bằng UDP broadcast IPv4 theo token. Hai endpoint tạo kết nối TCP ra relay khi bản cài có relay hoặc người dùng đã cấu hình. |
| Cài đặt | NSIS theo tài khoản Windows | Bàn giao một EXE setup với client, shortcut và uninstaller. Quản trị viên có thể nhúng địa chỉ relay lúc build. |
| Relay | Python asyncio và SSL tiêu chuẩn | Container chạy với tài khoản hạn chế. Relay ghép cặp một lần và chuyển tiếp các bản ghi TLS giữa hai endpoint. |
| Lưu trữ | Nhật ký sự kiện cục bộ có giới hạn | Phiên chỉ giữ mã mời, quyền và nội dung trong bộ nhớ. Không dùng cơ sở dữ liệu. |

[Desktop Duplication](https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/desktop-dup-api) · [Microsoft H.264 Encoder](https://learn.microsoft.com/en-us/windows/win32/medfound/h-264-video-encoder) · [Schannel](https://learn.microsoft.com/en-us/windows/win32/secauthn/protocols-in-tls-ssl--schannel-ssp-)

## Ranh giới mã nguồn

| Tệp | Trách nhiệm |
| --- | --- |
| `MainWindow.cs`, `ViewerWindow.cs` | UI, luồng cấp quyền, báo hiệu chia sẻ, vẽ và chuyển tọa độ viewport |
| `Session.cs`, `FramePacer.cs` | Vòng đời phiên, phân quyền, hàng đợi, điều chỉnh tải, RTT |
| `Protocol.cs`, `LanDiscovery.cs` | ID và mật khẩu, ghim chứng thư, tìm LAN, TCP/TLS/relay handshake, framing |
| `DesktopCapture.cs`, `H264.cs` | DXGI, chọn adapter/màn hình, NV12, encode và decode |
| `RemoteInput.cs` | Ánh xạ tọa độ virtual desktop và giải phóng sự kiện đã tiêm qua SendInput |
| `relay/relay.py` | Ghép cặp qua token, dọn phòng chờ, chuyển tiếp hai chiều |

```mermaid
flowchart LR
    A["DXGI · surface desktop"] --> B["Staging · BGRA → NV12"]
    B --> C["Media Foundation · H.264"]
    C --> D["TLS trực tiếp hoặc TLS bên trong relay"]
    D --> E["Media Foundation · NV12 → RGB"]
    E --> F["Khung hình mới nhất · WinForms"]
    F -->|Sự kiện chuột và phím qua TLS| G["Kiểm tra quyền · SendInput"]
```

Việc đọc input chạy độc lập với capture/encode. Viewer gửi input và ping trên một luồng ghi riêng. Mỗi lớp TLS chỉ có một reader và một writer. Host lấy surface kế tiếp sau khi gửi access unit hiện tại. Khung ảnh đã qua inter-frame encode giữ nguyên thứ tự để decoder giữ được chuỗi tham chiếu. Nếu UI chậm, viewer bỏ bitmap cũ đã giải mã.

## Phiên và giao thức

ID của phiên 0.3.1 là 128 bit đầu của SHA-256 trên chứng thư. Mật khẩu là 128 bit ngẫu nhiên. Hai trường dùng Base32 có nhóm dễ đọc và có thể sao chép chung theo dạng `RD3.<id>.<password>`. Trình đọc tiếp nhận `RD1` Base64url từ phiên bản trước. Video dùng access unit H.264 nhị phân trên TLS. Mỗi message có loại 1 byte, độ dài little-endian 4 byte và payload giới hạn theo loại. Mở phiên sau xác thực và kiểm tra quyền trước khi xử lý các hành động.

Ở chế độ relay, hai endpoint kết nối TLS tới relay đã cấu hình. Lời ghép cặp cố định 37 byte gồm magic, vai trò và token SHA-256 dẫn xuất từ mã mời bằng hàm thư viện. Sau khi relay báo ghép cặp, viewer và host chạy nguyên phiên TLS ghim chứng thư của host bên trong luồng relay. Máy chủ không có khóa riêng của host. Dùng một cặp TCP riêng cho mỗi phiên.

## Hướng mở rộng

- GPU zero-copy cần D3D11 video processing và trao đổi surface với encoder/decoder qua DXGI device manager. Hardware MFT, WGC fallback và render GPU cần ma trận driver riêng.
- Kết nối P2P qua Internet cần một triển khai ICE và transport thời gian thực được kiểm chứng. Giao thức hiện tại vẫn có head-of-line blocking của TCP và chưa tự chuyển tuyến.
- Khi bổ sung reconnect, mỗi phiên phục hồi phải áp dụng lại quyết định chấp thuận hoặc một chính sách tin cậy độc lập có khả năng thu hồi. Dữ liệu phiên cũ và phím đang giữ được xóa khi kết nối hiện tại dừng.
