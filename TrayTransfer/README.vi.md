# Tray Transfer — WinForms C# / .NET 8

Ứng dụng HMI mẫu chạy mô phỏng, không điều khiển phần cứng thật. 6 trục: X/Y/Z (mm), R1/R2/R3 (độ); 3 cylinder và 3 vacuum.

## Chạy trên Windows

Cài Visual Studio 2022 (17.8 trở lên) với workload **.NET desktop development**, hoặc .NET 8 SDK.

```powershell
cd TrayTransfer
dotnet run --project WinForms/WinForms.csproj
```

Có thể mở trực tiếp `WinForms/WinForms.csproj` trong Visual Studio. Giao diện tạo bằng C#, chưa có WinForms Designer.

Xuất bản cho Windows x64, kèm runtime:

```powershell
dotnet publish WinForms/WinForms.csproj -c Release -r win-x64 --self-contained true -o publish
```

Chạy kiểm thử logic, cả Windows và Linux:

```powershell
dotnet run --project Tests/Tests.csproj
```

Tests là executable kiểm thử không cần framework bên ngoài; lỗi trả exit code khác 0. WinForms chỉ mở được trên Windows. Biên dịch chéo Linux không xác thực bố cục cửa sổ.

## Cách dùng

1. MODEL → MODEL MỚI, nhập tên. SETTING → nhập số hàng/cột A/B, picker và pitch theo X/Y của từng khay.
2. Chỉnh 6 điểm mỗi trục. P1: Z an toàn, P2: gốc A và Z lấy, P3: gốc B và Z đặt. P4–P6 để dự phòng, chưa dùng trong Auto.
3. Chọn trục và số điểm, dùng Jog theo bước. TEACH chép vị trí hiện tại vào điểm đang chọn. GO TO chạy riêng trục được chọn.
4. Nhấn Áp dụng để sử dụng thông số chưa lưu; hoặc MODEL → SAVE MODEL để lưu và áp dụng. Khi sửa tên model đã load, Save sẽ đổi tên bản đó. MODEL MỚI tạo bản khác; tên trùng bị từ chối.
5. LOAD MODEL phục hồi kích thước, pitch, picker, toàn bộ điểm và tên. Tối đa 10 bản. Không có xóa model trên giao diện phiên bản này.
6. MAIN → START AUTO. Mỗi lần Start mô phỏng lại từ A đầy, B trống; không tiếp tục chu trình cũ. Xanh: có sản phẩm; xám: trống; vàng: vị trí làm việc. Terminal hiển thị từng bước và picker.
7. STOP hủy chu trình, giữ trạng thái Fault để người vận hành kiểm tra. Reset chỉ xác nhận xóa lỗi, không tự hồi phục sản phẩm hay home máy.

Bản đồ ma trận đi từ trái sang phải, trên xuống dưới; tọa độ bằng gốc + cột × pitchX, hàng × pitchY. Auto kết thúc khi khay nhỏ hơn đầy/hết. Picker được chọn luân phiên 1..N, mỗi lần gắp **một** sản phẩm. Chưa hỗ trợ gắp đồng thời ba sản phẩm, offset tool riêng, tray lỗ trống đầu vào hoặc nối tiếp nhiều tray. Manual cylinder/vacuum có nút điều khiển, chưa có phản hồi cảm biến thật.

## Kiến trúc và hiệu năng

- `Core/Model.cs`: cấu hình, kiểm tra miền dữ liệu, snapshot model, JSON bất đồng bộ; ghi file tạm rồi thay thế, tránh ghi đè file chính nửa chừng. Một tiến trình ứng dụng tại một thời điểm; chưa có khóa liên tiến trình.
- `Core/Machine.cs`: hợp đồng `IMotionController`, driver mô phỏng, chu trình async, khóa độc quyền Auto/Manual, CancellationToken, logger nền.
- `WinForms/MainForm.cs`: các tab, lệnh async, `Progress<T>` chuyển cập nhật về UI thread. Không `.Wait()`, `.Result`, `Thread.Sleep` trên UI. Timer 150 ms chỉ đọc vị trí và cập nhật nhãn.
- `WinForms/TrayView.cs`: vẽ ma trận bằng một control double-buffered, tránh tạo hàng trăm nút.
- `Tests`: fake driver kiểm tra lỗi, cạnh tranh lệnh, hủy, log và lưu model.

Dữ liệu: `%LOCALAPPDATA%\TrayTransfer\models.json`; log: `%LOCALAPPDATA%\TrayTransfer\logs\yyyy-MM-dd.log`. Log có timestamp kèm múi giờ, stack trace lỗi, Start/Complete/Stop/Reset. Nếu ghi log lỗi, thanh trạng thái hiển thị LOG ERROR. Log theo ngày, chưa tự xóa; cần chính sách lưu trữ dung lượng khi triển khai lâu dài. Không sửa tay JSON khi chương trình đang mở.

## Kết nối máy thật — việc còn cần thiết

Thay `new SimulatedController()` bằng adapter triển khai `IMotionController`. Cần biết hãng controller/PLC, giao thức (SDK, Modbus TCP, EtherCAT…), mapping IO và trục, hệ số xung/mm, homing, giới hạn hành trình, tốc độ/gia tốc, offset từng picker và khoảng hở cơ khí.

Adapter phải đợi tín hiệu hoàn thành, đặt timeout, kiểm tra alarm servo, chân không, cylinder up/down, cửa an toàn và điều kiện di chuyển. Hàm đọc Position phải đọc cache nhanh, không gọi mạng chặn UI. SDK chặn cần worker riêng có giới hạn, không chạy trực tiếp trên UI. Lệnh Stop phải hỗ trợ dừng ngoài luồng lệnh motion, giữ vacuum phù hợp khi đang cầm sản phẩm. Chỉ bật điều khiển thật sau đánh giá cơ khí và kiểm thử liên động.

STOP trên HMI không phải emergency stop. Cần mạch E-stop/PLC safety độc lập; giới hạn số ±10000 của bản mẫu không phải giới hạn an toàn máy. GO TO từng trục và Manual trong mô phỏng chưa thực hiện kiểm tra va chạm. Các giá trị điểm mặc định bằng 0 chỉ để chạy mô phỏng.

## Tự kiểm tra giao diện trên Windows

- Resize cửa sổ và kiểm tra DPI 100%, 125%, 150%; chuyển đủ 5 tab.
- Thử A=2×3, B=3×2, 2 picker, pitch khác nhau; Save, đóng/mở, Load và so sánh đủ 36 điểm.
- Chạy Auto, kéo cửa sổ và đổi tab; xem ma trận, terminal, nhãn tọa độ vẫn cập nhật.
- STOP giữa chu trình, kiểm tra Fault và khóa Manual/Start; Reset rồi Start là chu trình mới.
- Jog, Home từng trục; Teach/Go To; test tên trùng và vượt 10 model.
- Kiểm tra log ngày hiện tại và lỗi do model JSON hỏng trong thư mục dữ liệu thử nghiệm.

Ảnh tham khảo chưa được cung cấp nên bố cục là thiết kế mới, chưa được so khớp ảnh.
