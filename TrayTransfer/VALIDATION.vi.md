# Kết quả xác thực

Môi trường: Linux, .NET SDK 8.0.426; build chéo net8.0-windows.

- `dotnet build WinForms/WinForms.csproj`: thành công, 0 lỗi, 0 cảnh báo.
- `dotnet run --project Tests/Tests.csproj`: 16 kiểm tra thành công; các kiểm tra lỗi cố ý dùng assertion bắt exception, không phải lỗi suite.
- Đã kiểm tra: roundtrip JSON; đổi tên; tên trùng; giới hạn 10; kích thước sai; sao chép snapshot; giới hạn số sản phẩm theo dung lượng B; luân phiên picker; trạng thái hoàn tất; lỗi driver; chốt Fault; chặn Manual trong Fault; chặn Manual trong Auto; hủy chu trình; lưu lỗi ra file; phát hiện JSON hỏng.
- Chưa kiểm tra: mở cửa sổ WinForms trên Windows, DPI, tương tác bằng chuột thực, controller/PLC, cảm biến, tính an toàn và độ chính xác cơ khí.

Thư mục Tests dùng fake driver; các phép kiểm tra này xác thực logic phần mềm, không xác thực chuyển động thiết bị thật. Các bước kiểm tra Windows nằm trong README.vi.md.
