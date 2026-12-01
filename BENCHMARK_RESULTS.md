# Kết quả benchmark

## Codec cục bộ ngày 01/12/2026

Máy đo dùng AMD Ryzen 5 5600H với Radeon Graphics, 12 bộ xử lý logic, Windows 11 25H2 build 26200.9974 x64 và .NET Framework 4.8.1. Encoder Microsoft H.264 phần mềm. Mỗi cấu hình chạy 24 khung làm nóng và 150 khung đo. Dữ liệu NV12 sinh trong bộ nhớ gồm họa tiết tương phản và một ô di chuyển. Capture, mạng và thao tác người dùng nằm ngoài phép đo.

Đơn vị mili giây. Mỗi ô là median / P95 / P99, lấy theo nearest rank.

| Cấu hình | Encode | Decode và chuyển sang RGB | Tổng theo từng khung |
| --- | ---: | ---: | ---: |
| 1280 × 720 · 30 FPS · 2,4 Mb/s | 1,70 / 2,31 / 2,68 | 4,03 / 5,32 / 5,96 | 5,77 / 7,03 / 8,08 |
| 1920 × 1072 · 30 FPS · 4,5 Mb/s | 3,10 / 4,42 / 4,80 | 8,75 / 10,24 / 13,84 | 11,89 / 14,03 / 17,92 |

Lần chạy trước khi tối ưu chuyển NV12 sang RGB cho median bước decode và chuyển màu là 8,69 ms ở 720p và 23,65 ms ở 1920 × 1072. Sau khi xử lý màu chung theo cụm 2 × 2, hai số đo là 4,03 ms và 8,75 ms. Hai phép đo dùng cùng máy và dữ liệu. Biến động giữa các lần chạy của hệ điều hành chưa được tách riêng.

Chạy lại bằng `.\scripts\test.ps1 -Benchmark`. [CSV dữ liệu đo](benchmarks/codec-local.csv) gồm 300 mẫu.

## Đối chiếu UltraViewer

Chưa chạy UltraViewer và chưa đo độ trễ đầu cuối giữa hai máy. Chưa có kết quả để đánh giá mục tiêu giảm độ trễ 10 lần.

Quy trình đối chiếu dùng cùng hai máy, OS/driver, màn hình, độ phân giải, nội dung và chất lượng hình ảnh. Dùng một tín hiệu vật lý được ghi hình đồng thời với ảnh phản hồi trên viewer, hoặc công cụ đo đã đồng bộ đồng hồ và xác định được mốc render. Thu tối thiểu 200 lần cho mỗi thao tác và cấu hình để tính median, P95, P99. Báo riêng thời gian kết nối, RTT và phục hồi. Chụp điều kiện mạng, băng thông hai chiều, loss, jitter, CPU/GPU/RAM, mức chất lượng tương đương và số mẫu hợp lệ.

Lặp với Gigabit Ethernet, Ethernet 100 Mbps, Wi-Fi, internet qua hai nhà mạng và hồ sơ giới hạn băng thông/loss/jitter trong lab. Thử cuộn web/Excel, gõ, di chuột, kéo cửa sổ, video và IDE. Chạy 8–24 giờ để quan sát rò rỉ tài nguyên và kiểm tra mất mạng. Chạy trên máy có Intel iGPU, NVIDIA và máy cấu hình thấp. Chỉ ghi tỉ lệ cải thiện khi hai bộ dữ liệu cùng điều kiện và cùng định nghĩa chỉ số.
