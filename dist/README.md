# RabbitDesk portable

- `RabbitDesk.exe` là bản build thử nghiệm x64.
- `RabbitDesk.exe.sha256` chứa checksum của tệp đang bàn giao.
- Xem [hướng dẫn](../USER_GUIDE_VI.md) và [báo cáo kiểm thử](../TEST_REPORT.md).

## Quy trình ký bản phát hành

Khi có chứng thư code signing và dịch vụ ký được phép, build và test artifact. Bước ký chạy từ môi trường phát hành có Windows SDK SignTool. Đặt `$PublisherThumbprint` và `$TimestampUrl` bằng thông số do đơn vị cấp chứng thư cung cấp.

```powershell
signtool sign /sha1 $PublisherThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 .\dist\RabbitDesk.exe
signtool verify /pa /v .\dist\RabbitDesk.exe
$hash = (Get-FileHash -Algorithm SHA256 .\dist\RabbitDesk.exe).Hash.ToLowerInvariant()
"$hash  RabbitDesk.exe" | Set-Content -Encoding ascii .\dist\RabbitDesk.exe.sha256
```

`/sha1` chọn thumbprint chứng thư Windows. `/fd SHA256` và `/td SHA256` đặt digest của file và timestamp. Chỉ phát hành cặp EXE/hash sau khi xác minh chữ ký và chạy kiểm thử artifact đã ký. [Microsoft SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/signtool)
