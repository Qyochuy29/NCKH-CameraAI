# NCKH CameraAI

Hệ thống giám sát phòng thi bằng webcam và camera RTSP, ứng dụng YOLO để phát hiện điện thoại, lưu ảnh bằng chứng và hỗ trợ giám thị xác minh cảnh báo.

Mã nguồn chính nằm trong [AI-CAMERA-SYSTEM](AI-CAMERA-SYSTEM). Bản đã kiểm tra chạy trực tiếp trên Windows, truy cập qua localhost hoặc HTTPS trong LAN.

## Hiện hệ thống làm được gì?

| Phần | Trạng thái đã kiểm tra |
| --- | --- |
| Website và quản lý | Đăng nhập, phân quyền, dashboard, quản lý camera, phòng thi, ca thi và xem lịch sử cảnh báo. |
| Nguồn video | Webcam qua trình duyệt và luồng RTSP. Đã kiểm tra giao diện và WebSocket qua HTTPS LAN, cùng đường truyền RTSP mô phỏng qua MediaMTX và FFmpeg. |
| Phát hiện đối tượng | YOLOv8m nhận diện người và điện thoại trên RTX 3060. ByteTrack được tích hợp vào luồng RTSP. |
| Cảnh báo và bằng chứng | Cấu hình Windows đã thử với cửa sổ xác nhận **1,5 giây**, tối thiểu 3 khung phát hiện. Hệ thống chọn một ảnh JPEG có độ tin cậy cao, gửi ngay sau xác nhận và thông báo qua SignalR. |
| Kiểm thử ngoại tuyến | Đã gán 19 đoạn nhãn cho 7 clip mẫu, chạy YOLO qua 2.059 khung hình và xuất CSV cùng video có khung nhận diện. |
| Pose và tương tác | Nguyên mẫu YOLO Pose + ByteTrack chạy ngoại tuyến trên 688 mẫu khung hình, xuất 7 video có người que và ID. Quy tắc thử nghiệm dùng khoảng cách cổ tay–vùng điện thoại để phát lại cảnh báo. |

**Phạm vi cảnh báo hiện tại** là phát hiện sự xuất hiện của điện thoại trong vùng giám sát. Giám thị xem ảnh và xác minh tình huống. Nhận diện chuỗi hành động bằng LSTM, vẽ Pose trực tiếp trên website và phân tích hướng quay đầu nằm trong lộ trình bên dưới.

## Chạy hệ thống

Sau khi cài môi trường và cấu hình cục bộ, mở PowerShell trong thư mục repo:

```powershell
Set-Location AI-CAMERA-SYSTEM
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\start-native.ps1
```

Mở **http://localhost:3000**. Với laptop cùng mạng, chạy `scripts/start-lan.ps1` để bật HTTPS và dùng địa chỉ LAN do script in ra. Trên laptop, đội phát triển có thể mở **Live Monitoring → Test Webcam** sau khi tin cậy chứng chỉ cục bộ của dự án.

Cài đặt cho máy mới, yêu cầu môi trường, cổng dịch vụ và lệnh kiểm thử nằm trong [README kỹ thuật](AI-CAMERA-SYSTEM/README.md).

## Kết quả đo và giới hạn

| Phép thử | Kết quả quan sát được |
| --- | --- |
| Nhận diện trên các clip mẫu ở khoảng 10 khung/giây | Cấu hình YOLO hiện tại báo có điện thoại ở **233/246 khung** đã gán nhãn có điện thoại nhìn thấy. Đây là phép đo sự hiện diện theo khung hình trên bộ mẫu, chưa phải độ chính xác cảnh báo trong phòng thi. |
| Nhầm vật thể | Clip máy tính cầm tay có dự đoán điện thoại trên **761/761 khung** ở lượt chạy nguyên FPS. Khi điện thoại chỉ lộ mép trong clip thử, YOLO tìm được **0/3 khung**. |
| Xác nhận nhanh | Thử cửa sổ **0,8 giây** với bộ lọc bổ sung. Một cảnh rõ gửi ảnh tới backend mô phỏng sau **0,992 giây**. Bộ lọc loại được cảnh báo nhầm ở clip máy tính, đồng thời chỉ giữ **185/246 khung** có điện thoại nhìn thấy ở cấu hình lọc tốt nhất đã thử. Cấu hình 0,8 giây vẫn ở bước thử nghiệm. |
| Pose và ID | Quy tắc cổ tay gần điện thoại xác nhận được một sự kiện trong phép phát lại. Clip dùng điện thoại rõ chỉ có cổ tay theo dõi được ở **11/76 mẫu**, nên quy tắc thử nghiệm bỏ sót cảnh đó. |

Kết quả trên dùng clip mẫu. Cần kiểm thử độc lập trên camera phòng thi thật, nhiều khoảng cách và ánh sáng. Mốc 1,5 giây là thời gian xác nhận cấu hình. Độ trễ đến chuông trên laptop gồm thêm các bước gửi ảnh, lưu sự kiện và hiển thị.

## Lộ trình từ đầu dự án đến các bước tiếp theo

| Bước | Trạng thái | Việc đã làm hoặc cần thực hiện |
| --- | --- | --- |
| 1. Dựng fullstack | Đã kiểm tra | Cài Node.js, .NET, Python, PostgreSQL, RabbitMQ, FFmpeg và MediaMTX. Chạy frontend, API và AI trên Windows. |
| 2. Kết nối webcam, RTSP và LAN | Đã kiểm tra trên bản demo | Chạy suy luận qua WebSocket, mở HTTPS trên LAN và đọc RTSP mô phỏng. Tiếp theo kiểm thử camera RTSP thật và nhiều luồng song song. |
| 3. Cảnh báo và ảnh bằng chứng | Đã triển khai | Xác nhận theo thời gian, chọn ảnh JPEG, lưu trong luồng cảnh báo hiện có và giảm thời gian chờ gửi ảnh. Kiểm tra cấu hình 1,5 giây giữa AI, API và web. |
| 4. Chuẩn bị và chấm 7 video mẫu | Đã thực hiện | Gán nhãn theo thời gian, chạy YOLO, đối chiếu phát hiện theo khung và phát lại quy tắc cảnh báo. So sánh độ phân giải, ngưỡng và thử bộ lọc nhanh. |
| 5. Phân biệt điện thoại với vật tương tự | Đang nghiên cứu | Thu thập clip điện thoại, máy tính cầm tay và điện thoại bị che một phần từ góc camera mục tiêu. Giữ riêng bộ kiểm thử, gán khung cho hai loại vật và đo trước/sau khi huấn luyện bổ sung. |
| 6. Đo mục tiêu khoảng 1 giây và 85–95% | Đang nghiên cứu | Đo từ lúc điện thoại nhìn thấy đến lúc chuông hiện trên laptop. Báo cáo tỷ lệ phát hiện đúng sự kiện, tỷ lệ cảnh báo đúng và độ trễ trên clip độc lập. So sánh bản 1,5 giây với cấu hình nhanh. |
| 7. Đưa Pose và người que lên website | Có nguyên mẫu ngoại tuyến | Trả tọa độ khớp qua WebSocket, vẽ lên video và liên kết với ID theo dõi. Kiểm thử tay bị che và nhiều người gần cùng một vật thể. |
| 8. Phân tích chuỗi hành động | Dự kiến | Gán nhãn đoạn viết bài và đoạn tương tác với điện thoại. Dùng vị trí tay, vật thể và ID để so sánh bộ luật theo thời gian với LSTM. Hiển thị trạng thái thiếu dữ liệu khi tín hiệu không đủ. |
| 9. Mở rộng phạm vi triển khai | Dự kiến | Thử thêm tín hiệu quay đầu để hỗ trợ xem lại, đo tải nhiều camera và đánh giá phương án cloud sau khi bản LAN đã được kiểm thử. |

## Dữ liệu cục bộ

`.env`, dữ liệu PostgreSQL, ảnh bằng chứng, clip kiểm thử, CSV đầu ra, khóa TLS, môi trường ảo và trọng số mô hình lưu trên máy chạy. Repo cung cấp [mẫu biến môi trường](AI-CAMERA-SYSTEM/.env.example), mã benchmark và tài liệu để dựng lại các phép thử.
