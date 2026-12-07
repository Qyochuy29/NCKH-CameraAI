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

## Trạng thái lộ trình

| Mốc | Trạng thái | Kết quả hoặc phần còn thiếu |
| --- | --- | --- |
| 1. Dựng fullstack | Đã chạy | Frontend, backend, PostgreSQL, RabbitMQ và AI chạy trực tiếp trên Windows. |
| 2. Kết nối webcam, RTSP và LAN | Đã thử trên bản demo | Webcam qua HTTPS LAN và RTSP mô phỏng qua MediaMTX/FFmpeg. Còn cần đo trên camera phòng thi thật và nhiều luồng đồng thời. |
| 3. Cảnh báo và ảnh bằng chứng | Đã chạy | Cấu hình triển khai xác nhận **1,5 giây**, chọn khung JPEG và gửi ngay sau khi xác nhận. |
| 4. Kiểm thử YOLO hiện tại | Đã đo | Có kết quả 7 video mẫu, 2.059 khung hình và phép phát lại cảnh báo. |
| 5. Phân biệt điện thoại với máy tính cầm tay | **Đang chuẩn bị dữ liệu** | Đã gán khung nhãn cho 23 khung hình từ 7 clip, gồm 2 khung điện thoại chỉ lộ mép. Đã thu thập ảnh tham khảo Wikimedia Commons, COCO128 và chuẩn bị script tạo dữ liệu, script đánh giá. Còn cần chốt nguồn và nhãn huấn luyện, huấn luyện bổ sung và đo trên tập giữ riêng. |
| 6. Đo tốc độ và chất lượng cảnh báo | Có kết quả thử ban đầu | Đã mô phỏng cấu hình nhanh. Còn thiếu phép đo đến chuông trên laptop và đánh giá tỷ lệ phát hiện đúng, cảnh báo đúng trên dữ liệu độc lập. |
| 7. Pose và phân tích tương tác | Có nguyên mẫu ngoại tuyến | Đã thử người que và liên kết cổ tay–điện thoại theo ID trên video. Còn thiếu kết quả Pose trực tiếp trên website và tập kiểm thử hành động có nhãn. |
| 8. LSTM, hướng quay đầu và mở rộng triển khai | Chưa triển khai | Chưa có mô hình LSTM được huấn luyện và đánh giá. Phân tích hướng quay đầu, tải nhiều camera và phương án cloud là các bước sau. |

Mốc 5 đã có [script tạo tập dữ liệu YOLO](AI-CAMERA-SYSTEM/ai-service/prepare_device_dataset.py) và [script đánh giá hai mô hình](AI-CAMERA-SYSTEM/ai-service/evaluate_device_detector.py) trong repo. Ảnh nguồn và nhãn kiểm thử hiện lưu trên máy nghiên cứu. Chưa chạy huấn luyện bổ sung và chưa có kết quả so sánh mô hình mới với YOLOv8m.

## Các bước triển khai tiếp theo

### A. Hoàn thành bài toán điện thoại và máy tính cầm tay

1. **Rà soát dữ liệu nguồn.** Ghi nguồn, giấy phép hoặc quyền sử dụng cho từng ảnh, clip. Tìm thêm cảnh quay từ góc camera phòng thi có điện thoại, máy tính cầm tay, hai vật cùng khung và điện thoại bị che. Ghi rõ đâu là cảnh thực tế, cảnh mô phỏng và ảnh tổng hợp.
2. **Chốt quy tắc gán nhãn.** Gán ô bao riêng cho `phone` và `calculator`. Với điện thoại, ghi mức nhìn rõ, che một phần, chỉ lộ mép hoặc khuất hoàn toàn. Khi không thể định danh chắc chắn, đánh dấu vùng chưa đủ dữ liệu. Kiểm tra lại 23 khung đã gán nhãn trước khi chốt bộ kiểm thử.
3. **Chia tập theo nguồn.** Giữ nguyên từng clip hoặc buổi quay trong một tập duy nhất. Dùng tập huấn luyện để học, tập xác thực để chọn ngưỡng, tập kiểm thử giữ riêng để so sánh cuối. Ưu tiên bổ sung clip kiểm thử độc lập từ góc lắp camera dự kiến.
4. **Đo YOLOv8m hiện tại và huấn luyện bản thử.** Chạy mô hình hiện tại trên tập đã gán nhãn, lưu số nhận đúng, bỏ sót và nhầm máy tính thành điện thoại. Sau đó huấn luyện bổ sung YOLO cho hai lớp vật thể và lưu cấu hình, trọng số, nhật ký huấn luyện để có thể lặp lại.
5. **So sánh và quyết định tích hợp.** Đo hai bản trên đúng cùng tập kiểm thử. Báo cáo tỷ lệ phát hiện điện thoại, số nhầm máy tính thành điện thoại, kết quả của nhóm chỉ lộ mép và thời gian suy luận. **Đầu ra:** bảng so sánh trước–sau có số mẫu cho từng nhóm. Ưu tiên tích hợp bản mới khi nó giảm nhầm máy tính với mức bỏ sót điện thoại chấp nhận được.

### B. Đo tốc độ cảnh báo trên laptop thật

1. Dùng laptop cùng Wi‑Fi và ghi ba mốc thời gian: khung đầu tiên có điện thoại nhìn thấy, backend ghi nhận cảnh báo và trình duyệt hiển thị cảnh báo.
2. Đo cấu hình **1,5 giây** đang chạy trước. Sau đó thử chế độ nhanh trên cùng kịch bản, với cả cảnh rõ, cảnh vật nhỏ và cảnh có vật dễ nhầm.
3. Báo cáo riêng **tỷ lệ sự kiện thật được phát hiện**, **tỷ lệ cảnh báo phát ra là đúng**, **cảnh báo nhầm mỗi giờ camera** và **độ trễ đầu cuối**. Ghi cả các ca chậm. **Đầu ra:** số liệu để đánh giá đồng thời mục tiêu gần 1 giây và mức 85–95%, cùng điều kiện camera và Wi‑Fi của phép đo.

### C. Tích hợp Pose và phân tích hành vi

1. **Đưa Pose lên web.** Trả tọa độ và độ tin cậy của khớp qua luồng webcam, rồi vẽ người que trên video. Đo ảnh hưởng đến FPS và độ trễ khi chạy cùng YOLO Detection.
2. **Ghép khớp và vật thể theo người.** Dùng ID theo dõi để gom khớp theo thời gian. Kiểm tra các cảnh **viết bài cạnh điện thoại**, **đang thao tác với điện thoại**, **hai người cùng gần một vật** và **cổ tay bị che**. Hiển thị trạng thái thiếu dữ liệu khi chưa xác định được người tương tác.
3. **Đánh giá mô hình chuỗi.** Thu thập clip có nhãn bắt đầu và kết thúc hành động. So sánh YOLO hiện tại, YOLO + Pose + luật theo thời gian và YOLO + Pose + LSTM trên cùng tập kiểm thử. **Đầu ra:** số liệu cho biết Pose và LSTM giúp giảm nhầm lẫn ở tình huống nào.
4. **Mở rộng sau bản đầu.** Thử ghi nhận hướng quay đầu để giám thị xem lại, kiểm thử nhiều camera đồng thời và đánh giá phương án cloud sau khi bản LAN có kết quả ổn định.

## Dữ liệu cục bộ

`.env`, dữ liệu PostgreSQL, ảnh bằng chứng, clip kiểm thử, CSV đầu ra, khóa TLS, môi trường ảo và trọng số mô hình lưu trên máy chạy. Repo cung cấp [mẫu biến môi trường](AI-CAMERA-SYSTEM/.env.example), mã benchmark và tài liệu để dựng lại các phép thử.
