# Cảnh báo điện thoại và ảnh bằng chứng

Đã triển khai và kiểm tra trên Windows native, AI YOLOv8m chạy GPU RTX 3060.
Web laptop hiện tại: `https://192.168.1.185:3443/live`.

## Sử dụng

1. Tải lại trang bằng **Ctrl+F5**, đăng nhập và chọn **Test Webcam**.
2. Cho phép camera, giữ điện thoại rõ trong khung hình ít nhất 2 giây.
3. Khung webcam lần lượt hiển thị **Đang xác nhận**, **Đang gửi và lưu**,
   rồi **Đã lưu cảnh báo và ảnh bằng chứng**.
4. Web hiện thông báo với tên nguồn, giờ lưu và độ tin cậy. Bấm **Xem bằng chứng**
   hoặc mở chuông thông báo / **Alert center** để xem lại.
5. Trong chi tiết cảnh báo có ảnh, khung đánh dấu điện thoại, thời điểm chụp,
   thời điểm bắt đầu thấy điện thoại và thời gian quan sát.
6. Admin/Manager có thể chọn **Đã xem**, **Nhận diện nhầm** hoặc **Đã xử lý**.
   Viewer có quyền xem. Đánh dấu nhầm vẫn giữ ảnh và không tự huấn luyện AI.

Âm cảnh báo phát một lần cho mỗi cảnh báo mới sau khi người dùng tương tác với
trang. Có thể tắt/bật âm trong chuông thông báo. Đây là thông báo trong website;
chưa có thông báo hệ điều hành khi đóng website, email hay SMS.

## Quy tắc sự kiện

- Xác nhận điện thoại trong ít nhất 2 giây, tối thiểu 3 khung hình; khoảng cách
  giữa các lần phát hiện trước khi xác nhận không quá 0,75 giây.
- Một nguồn chỉ có một sự kiện khi điện thoại tiếp tục xuất hiện. Nhiều điện
  thoại trong cùng khung vẫn là một sự kiện của nguồn.
- Không thấy điện thoại hoặc không nhận thêm khung hình trong 3 giây thì kết
  thúc quan sát. Chờ thêm 10 giây trước khi xác nhận sự kiện kế tiếp.
- Kết thúc quan sát không tự chuyển cảnh báo sang **Đã xử lý**; người vận hành
  quyết định trạng thái xử lý.
- Lưu một ảnh JPEG có độ tin cậy tốt nhất trong giai đoạn xác nhận và các khung
  tọa độ tương ứng. Chưa lưu video hoặc hình ảnh trước/sau sự kiện.
- Cảnh báo mới ở mức **Medium**. Độ tin cậy không quyết định mức độ vi phạm.
  Chức năng xác nhận có điện thoại trong khung, không kết luận một người cụ thể
  đang sử dụng điện thoại hoặc vi phạm nội quy.

## Lưu trữ và phục hồi

- Nguồn webcam gắn với tài khoản và mã trình duyệt ổn định trong localStorage.
  Chuyển WebSocket sang HTTPS hoặc tải lại trang dùng chung nguồn/trạng thái AI.
- Backend lưu Detection và Alert trong PostgreSQL; `event_id` duy nhất chống
  tạo trùng. Gửi lại cũng cập nhật thời điểm kết thúc mới nhất.
- Ảnh ở `local-data/evidence` khi chạy native. API `/api/evidence/{eventId}`
  yêu cầu đăng nhập, trả `Cache-Control: private, no-store`. Giao diện tải ảnh
  bằng JWT rồi tạo blob URL tạm; ảnh không ở thư mục public.
- AI lưu hàng đợi ở `local-data/ai-outbox`, gửi lại khi backend phục hồi. Hàng
  đợi không lưu JWT người dùng và giữ nguyên UUID mỗi lần gửi lại. Lỗi của một
  nguồn không chặn nguồn khác. Tối đa 1.000 sự kiện chờ; webcam hiển thị lỗi nếu
  không thể lưu thay vì báo thành công.
- SignalR gửi tức thời; truy vấn định kỳ 5 giây phục hồi thông báo khi realtime
  gián đoạn. Lưu mã cảnh báo đã thông báo theo tài khoản để tránh lặp sau tải lại.
- Script native tự tạo khóa ngẫu nhiên `AI_EVENT_INGEST_SECRET` trong `.env` nếu
  thiếu, truyền riêng cho AI/backend; không truyền khóa vào frontend.
- Dữ liệu và bản sao lưu bị loại khỏi Git. Chưa có tự xóa ảnh theo hạn lưu trữ;
  cần sao lưu và quản lý dung lượng trên PC.

Docker Compose có volume riêng cho ảnh/outbox và khóa nội bộ. Production AI dùng
một worker để chia sẻ trạng thái nguồn. Chưa kiểm thử Docker trên PC này vì
daemon chưa chạy; bản native không cần reboot. Camera RTSP dùng cùng bộ xác nhận
khi bật AI, nhưng chưa có camera RTSP vật lý để kiểm thử. Các kết quả dưới đây
dành cho webcam.

## Kiểm chứng ngày 31/10/2026

- Backend build và frontend production build thành công.
- **8 kiểm thử Python đạt**: xác thực/ảnh webcam, trả người và điện thoại cùng
  lúc, HTTP fallback, ngưỡng theo lớp; xác nhận, chống lặp, kết thúc/cooldown;
  chọn ảnh tốt nhất; phục hồi outbox khi mất phản hồi; lỗi nguồn độc lập.
- **20 kiểm tra API đạt** trên nguồn KIỂM THỬ: ảnh COCO qua YOLOv8m GPU thực,
  chuyển WebSocket → HTTPS không trùng; JPEG riêng tư, phân quyền nguồn/Viewer;
  từ chối khóa nội bộ/ảnh/sự kiện sai; kết thúc khi không còn khung hình.
- **12 kiểm tra Chrome đạt** trên HTTPS LAN với video tham chiếu làm camera:
  SignalR giữ kết nối, đúng một cảnh báo/một tiếng bíp, chuông tăng số, mở ảnh
  có khung đánh dấu, Đã xem/Nhận diện nhầm, không có lỗi JavaScript runtime.
- **14 kiểm tra Chrome dự phòng đạt** khi chặn SignalR và WebSocket webcam:
  HTTPS nhận diện, polling thông báo, tắt âm, tải lại không lặp, mở chuông và
  xử lý ảnh/cảnh báo.
- Phiên đăng nhập hết hạn trong lúc nhiều truy vấn thông báo chạy: làm mới token
  thành công; webcam tiếp tục nhận diện qua HTTPS khi chủ động chặn WebSocket.
- Khởi động lại riêng backend: cảnh báo, JPEG và trạng thái Nhận diện nhầm còn
  nguyên. Năm callback gửi lại đồng thời chỉ tạo một cảnh báo và cập nhật đúng
  thời điểm kết thúc. Không cho chuyển Nhận diện nhầm thành Đã xử lý.
- Sao lưu DB trước migration tại `local-data/backups`; migration chỉ bổ sung
  thông tin nguồn/thời gian và chỉ mục. Đã dọn ảnh/sự kiện kiểm thử theo UUID
  đã ghi nhận. Không khởi động lại PC.

Ảnh tham chiếu xác nhận chức năng, không thay cho phép đo độ chính xác trên
webcam thật. Góc đặt, kích thước điện thoại và ánh sáng vẫn ảnh hưởng nhận diện.
