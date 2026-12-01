# Pipeline và hiệu năng

## Cấu hình hiện tại

| Cấu hình tại máy chia sẻ | Trần khung ảnh | FPS mục tiêu | Bitrate H.264 mục tiêu |
| --- | ---: | ---: | ---: |
| Rabbit Turbo | 1280 × 720 | 30 | 2,4 Mb/s |
| Smooth | 1920 × 1088 | 60 | 7,5 Mb/s |
| Balanced mặc định | 1920 × 1088 | 30 | 4,5 Mb/s |
| Crystal Clear | 1920 × 1088 | 30 | 10 Mb/s |
| Low Bandwidth | 960 × 544 | 15 | 0,9 Mb/s |
| Auto | 1920 × 1088 | 15–60 | 0,7–6,5 Mb/s |

Độ phân giải thực giữ gần tỉ lệ màn hình và căn xuống bội số 16. Desktop 1920 × 1080 có thể cho luồng 1920 × 1072. FPS còn phụ thuộc số lần desktop thay đổi. Auto bắt đầu ở 30 FPS, giảm khi chi phí xử lý hoặc thời gian ghi TLS tăng liên tục và tăng lại sau khi có đủ khung ổn định. Media Foundation điều chỉnh bitrate bằng ICodecAPI khi được hỗ trợ. Thời gian ghi TCP phản ánh backpressure tại endpoint, có thể chậm phản ánh băng thông đường truyền. [Cấu hình encoder Media Foundation](https://learn.microsoft.com/en-us/windows/win32/medfound/h-264-video-encoder)

## Số liệu trong phiên

- Host đếm khung đã lấy từ DXGI và đã gửi. Viewer đếm khung đã giải mã, khung mới đã vẽ và bitmap bị thay trước khi vẽ.
- Bitrate viewer tính theo kích thước access unit thực nhận trong cửa sổ đo. Số liệu bỏ qua byte của TLS và lớp giao thức.
- RTT là thời gian ping–pong trên kênh ứng dụng. Nó có thể gồm chi phí xếp hàng hoặc chờ capture ở host. Delay từ thao tác đến ảnh thay đổi cần đo riêng.
- Thời gian encode và decode là thời gian khung gần nhất. Decode gồm chuyển NV12 sang RGB. Cửa sổ hiện tại dùng D3D11 cho capture, sau đó encode, decode và render bằng CPU hoặc thành phần đồ họa Windows tương ứng.

Các mục tiêu 90/120 FPS, 1440p/4K, adaptive resolution, GPU encoder/renderer, CPU/GPU/RAM theo phiên và số liệu packet loss/jitter chưa được xác nhận hoặc triển khai trong bản này. Xem [kết quả codec thực đo](BENCHMARK_RESULTS.md).
