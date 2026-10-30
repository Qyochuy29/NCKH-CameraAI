# NCKH CameraAI

Hệ thống camera AI nhận diện điện thoại, giám sát trực tiếp và lưu cảnh báo kèm
ảnh bằng chứng. Mã nguồn chính nằm trong [`AI-CAMERA-SYSTEM`](AI-CAMERA-SYSTEM).

- [Tài liệu dự án](AI-CAMERA-SYSTEM/README.md)
- [Chạy trên Windows](AI-CAMERA-SYSTEM/documentation/runbooks/WINDOWS_SETUP_STATUS.md)
- [Dùng webcam laptop qua Wi-Fi](AI-CAMERA-SYSTEM/documentation/runbooks/LAPTOP_WEBCAM_LAN.md)
- [Chức năng cảnh báo và kết quả kiểm thử](AI-CAMERA-SYSTEM/documentation/runbooks/PHONE_ALERTS.md)

Frontend: React/TypeScript. Backend: ASP.NET Core/PostgreSQL.
AI: FastAPI/Ultralytics YOLO, hỗ trợ GPU NVIDIA.

Các tệp `.env`, khóa riêng, dữ liệu database, ảnh bằng chứng, hồ sơ trình duyệt,
môi trường Python và trọng số mô hình được lưu cục bộ, không đưa vào phiên bản
mã nguồn hiện tại. Dùng `.env.example` làm mẫu cấu hình khi thiết lập máy mới.
