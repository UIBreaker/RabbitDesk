# Thành phần và giấy phép

| Thành phần | Phân phối trong dự án | Giấy phép và nguồn |
| --- | --- | --- |
| Windows WinForms, .NET Framework, Schannel, DXGI, D3D11, Media Foundation, User32 | RabbitDesk gọi API và dùng bản có sẵn của Windows. EXE chứa mã RabbitDesk và icon riêng. | Các điều khoản Microsoft đi kèm Windows và .NET Framework. |
| Microsoft H.264 MFT | Dùng encoder và decoder của Windows. Dự án không đóng gói DLL codec. | Trước khi phân phối thương mại, đánh giá phạm vi quyền sử dụng H.264 theo sản phẩm và thị trường. Tài liệu này ghi nhận việc sử dụng API của Windows. |
| CPython 3.13.18 | Có trong base image relay. Không được đóng gói trong client. | [Python Software Foundation License](https://docs.python.org/3.13/license.html) |
| OpenSSL và các gói Debian trong image | Thành phần hệ điều hành image, phát sinh khi đóng gói hoặc phân phối image relay. | Kiểm tra các license và thông báo trong image, gồm `/usr/share/doc/*/copyright`. [OpenSSL License](https://www.openssl.org/source/license.html) · [Debian license information](https://www.debian.org/legal/licenses/) |
| OpenSSL CLI của máy phát triển | Công cụ tạo chứng thư thử nghiệm. Script xóa các tệp khóa thử sau khi chạy. | [OpenSSL License](https://www.openssl.org/source/license.html) |
| NSIS 3.13 | Trình tạo Setup. Bộ cài sử dụng module zlib và đặt bản sao `COPYING` thành `NSIS-LICENSE.txt` khi cài. | [NSIS zlib/libpng license](https://nsis.sourceforge.io/License) |

Mã nguồn hiện tại không sử dụng gói NuGet hoặc PyPI, cũng không tích hợp RustDesk, Moonlight, Sunshine, thư viện AGPL/GPL hoặc codec triển khai riêng. Nếu phân phối container đã build, rà soát nghĩa vụ riêng của các package hệ điều hành trong image.
