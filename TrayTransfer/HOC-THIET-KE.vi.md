# Học cách tự thiết kế HMI này

Nên học theo luồng dữ liệu: thao tác người dùng → lệnh → controller → trạng thái → giao diện. Đừng bắt đầu bằng việc đặt toàn bộ code vào sự kiện Click.

## Bài 1 — C# và WinForms

Ôn class, enum, interface, event, exception, List, Dictionary. Tạo một Form có Button, Label, NumericUpDown. Nhấn nút để cập nhật số. Dùng TableLayoutPanel cho vùng chia hàng/cột, FlowLayoutPanel cho dãy nút. Đọc `BuildMain`, `BuildManual` rồi tự thêm nhãn đơn vị.

Bài tập: thêm nhãn giải thích P4–P6 mà không sửa Core.

## Bài 2 — Dữ liệu model

Đọc `Recipe`, tự giải thích vì sao kích thước hàng/cột phải được Validate trước khi vẽ hoặc chạy. `Copy()` tạo snapshot để người dùng chỉnh editor không làm thay đổi chu trình đang chạy.

Bài tập: thêm một thuộc tính tốc độ, quy định miền hợp lệ, viết kiểm thử roundtrip trước khi đưa lên giao diện. Tốc độ thực phải được adapter chấp nhận, không chỉ thêm ô nhập.

## Bài 3 — Tách thiết bị khỏi UI

`IMotionController` là hợp đồng. Form không biết đang điều khiển controller hãng nào. `SimulatedController` phục vụ học tập; `FakeController` cho kiểm thử. Adapter thật là một implementation khác.

Bài tập: tạo fake mô phỏng mất chân không và quan sát Fault + logfile. Không sửa MainForm để tạo lỗi giả.

## Bài 4 — Async và UI thread

WinForms có một UI thread. `await` nhường quyền xử lý trong lúc chờ tác vụ I/O; bản thân async không làm phép tính CPU nặng chạy ở thread khác. Không dùng Thread.Sleep, Wait hoặc Result trên UI.

`Progress<CycleUpdate>` được tạo trên UI thread nên callback có thể vẽ lại control an toàn. `SemaphoreSlim` bảo đảm không có hai lệnh độc quyền chạy cùng lúc. Nút bị disable chỉ hỗ trợ thao tác; khóa trong Core mới bảo vệ logic.

Bài tập: chạy test Concurrent manual rejected, bỏ khóa trong một nhánh thử rồi xem kiểm thử phát hiện thế nào. Không đem nhánh đó lên máy thật.

## Bài 5 — Chu trình và phục hồi

Vẽ các bước: cylinder lên → Z an toàn → tới A → xuống lấy → hút → nâng → xoay → tới B → đặt → nâng. Giải thích từng điều kiện cảm biến còn thiếu trước khi thay driver thật. Chương trình mẫu tuần tự dễ đọc; khi quy trình lớn hơn, tách từng state và kế hoạch chuyển động ra lớp riêng.

Bài tập: thiết kế bảng trạng thái Idle / Running / Fault, định nghĩa chính xác lệnh được phép trong mỗi trạng thái và cách xử lý sản phẩm đang cầm. Reset không đồng nghĩa mọi trục đã an toàn.

## Bài 6 — Lưu trữ và kiểm thử

Đọc `ModelStore`: validate → lấy khóa → đọc → cập nhật bản sao → ghi tạm → thay file. Hiểu vì sao lỗi JSON phải báo lỗi thay vì âm thầm trả model mặc định.

Đọc từng kiểm thử trong Tests. Chạy lệnh ở README; thử đổi giới hạn model thành 9 để thấy test thất bại. Tiếp theo viết test vị trí cuối, góc picker, lỗi cylinder và stop lỗi. Dùng fake không delay để kiểm thử nhanh, driver mô phỏng có delay cho quan sát giao diện.

Hoàn thành khi bạn có thể thêm một chức năng, giải thích lớp chịu trách nhiệm, viết test lỗi của nó và chạy lại ứng dụng mà không sửa các phần không liên quan.
