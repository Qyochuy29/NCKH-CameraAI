# AI Camera System

Tài liệu kỹ thuật cho [NCKH CameraAI](../README.md). README ở gốc repo ghi trạng thái triển khai, kết quả đo và lộ trình nghiên cứu.

## Luồng xử lý đang dùng

| Thành phần | Vai trò |
| --- | --- |
| React, TypeScript, Vite | Đăng nhập, quản lý camera và phòng thi, xem luồng trực tiếp, nhận cảnh báo và xem bằng chứng. |
| ASP.NET Core 8, EF Core, SignalR | API, xác thực, phân quyền, quản lý dữ liệu và thông báo thời gian thực. |
| Python 3.11, FastAPI, YOLO, OpenCV | Nhận ảnh webcam qua WebSocket hoặc HTTPS, xử lý RTSP, phát hiện người và điện thoại. |
| PostgreSQL | Lưu tài khoản, camera, ca thi, nhận diện và cảnh báo. |
| MediaMTX, FFmpeg | Gateway video RTSP/WebRTC và xử lý xem trước camera. |
| RabbitMQ | Broker cho luồng sự kiện. Luồng lưu ảnh bằng chứng hiện gửi qua API nội bộ từ hàng đợi bền vững của AI. |

Webcam trên laptop gửi ảnh tới AI trên PC. Khi một nguồn đủ điều kiện cảnh báo, AI chọn ảnh bằng chứng, ghi hàng đợi cục bộ và gửi sự kiện sang backend. API lưu thông tin vào PostgreSQL và phát thông báo qua SignalR. Truy cập ảnh bằng chứng yêu cầu đăng nhập và có quyền xem cảnh báo.

## Chuẩn bị máy Windows

1. Cài **Node.js 22**, **.NET SDK 8**, **Python 3.11** và **PostgreSQL 16**, cùng các công cụ **Erlang, RabbitMQ, MediaMTX, FFmpeg**. Bản Windows đã kiểm tra dùng RabbitMQ **4.4.0**. Xem [bố trí các dịch vụ native](documentation/runbooks/WINDOWS_SETUP_STATUS.md).
2. Tạo `.env` từ [mẫu](.env.example), thay các giá trị mẫu bằng thông tin cục bộ. Tạo database và tài khoản PostgreSQL khớp với cấu hình, bật extensions `uuid-ossp` và `pgcrypto` trong database. Backend áp dụng EF Core migrations khi khởi động.
3. Đặt trọng số YOLO tại `ai-service/weights/`. Bản GPU đã kiểm tra dùng [YOLOv8m](https://github.com/ultralytics/assets/releases/download/v8.2.0/yolov8m.pt) với PyTorch CUDA 12.4. Trong `.env`, đặt `YOLO_MODEL_PATH=/app/weights/yolov8m.pt` và `YOLO_DEVICE=cuda:0`.
4. Từ thư mục `AI-CAMERA-SYSTEM`, cài phụ thuộc và build:

```powershell
Push-Location frontend
npm.cmd ci
npm.cmd run build
Pop-Location

dotnet build .\backend\src\API\API.csproj

Push-Location ai-service
python -m venv .venv-gpu
.\.venv-gpu\Scripts\python.exe -m pip install -r requirements-gpu.txt -r requirements-dev.txt
Pop-Location
```

Với CPU, dùng `.venv`, `requirements.txt` và đặt `YOLO_DEVICE=cpu`. Script Windows chọn môi trường Python theo cấu hình thiết bị.

### Khởi động và kiểm tra

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\start-native.ps1
```

| Thành phần | Địa chỉ native |
| --- | --- |
| Frontend | http://localhost:3000 |
| Backend health | http://127.0.0.1:5000/health |
| Swagger | http://127.0.0.1:5000/swagger |
| AI health qua frontend | http://localhost:3000/ai/health |

Để truy cập từ laptop cùng LAN, chạy `scripts/start-lan.ps1 -Address <IP-LAN-của-PC>`. Đọc địa chỉ HTTPS và đường dẫn chứng chỉ công khai mà script in ra. Hướng dẫn tin cậy CA trên laptop và cấu hình tường lửa nằm trong [runbook webcam LAN](documentation/runbooks/LAPTOP_WEBCAM_LAN.md).

## Cấu hình cảnh báo

| Biến môi trường | Giá trị mẫu và cách dùng |
| --- | --- |
| `PHONE_CONFIRMATION_SECONDS` | Mặc định chung là `2.0`. Đặt `1.5` trong `.env` để tái lập cấu hình Windows đã kiểm tra. Script native và Compose chuyển cùng giá trị cho AI và backend. |
| `PHONE_CONFIDENCE_THRESHOLD` | `0.20` ở bản đã kiểm tra trên Windows. |
| `INFERENCE_IMAGE_SIZE` | `768` ở bản đã kiểm tra trên Windows. |
| `PHONE_VERIFIER_MODEL_PATH` | Để trống ở cấu hình hiện tại. Bộ lọc MobileNet được dùng trong thử nghiệm ngoại tuyến. |
| `AI_EVENT_INGEST_SECRET` | Khóa ngẫu nhiên dùng giữa AI và API nội bộ. Script Windows có thể sinh khóa khi thiếu. |

Khởi động lại AI và backend sau khi đổi thời gian xác nhận để cả hai dịch vụ áp dụng cùng giá trị.

## Chạy lại kiểm thử

```powershell
Push-Location ai-service
.\.venv-gpu\Scripts\python.exe -m pytest -q
Pop-Location

Push-Location frontend
npm.cmd run typecheck
Pop-Location
```

Các script kiểm thử video nằm trong `ai-service/`:

- [benchmark_videos.py](ai-service/benchmark_videos.py) chạy YOLO trên thư mục MP4 và xuất video kèm khung, CSV dự đoán và cấu hình.
- [evaluate_video_benchmark.py](ai-service/evaluate_video_benchmark.py) đối chiếu CSV dự đoán với nhãn thủ công và phát lại quy tắc xác nhận cảnh báo theo thời điểm video.
- [benchmark_pose.py](ai-service/benchmark_pose.py) chạy YOLO Pose và ByteTrack ngoại tuyến, xuất video khung xương và số liệu khoảng cách cổ tay–vùng điện thoại.

Chạy từng script với `--help` để xem cách truyền thư mục video, file nhãn và đường dẫn trọng số. Bản thử dùng clip Pexels của các tình huống [dùng điện thoại](https://www.pexels.com/video/a-person-scrolling-up-and-down-the-photos-stored-on-a-smartphone-3245303/), [dùng máy tính cầm tay](https://www.pexels.com/video/a-person-using-a-calculator-8276001/), [viết bài](https://www.pexels.com/video/person-writing-on-notebook-8731583/), [điện thoại bị giấy che](https://www.pexels.com/video/student-hiding-her-smartphone-7092092/), [một người dùng điện thoại trong giờ thi](https://www.pexels.com/video/a-student-cheating-during-an-exam-7092065/), [hai người trong cảnh thi](https://www.pexels.com/video/students-cheating-during-an-exam-7092271/) và [điện thoại cạnh máy tính cầm tay](https://www.pexels.com/video/student-hiding-his-smartphone-with-a-scientific-calculator-7092117/). File MP4 và kết quả sinh ra được lưu cục bộ dưới `local-data/`.

Repo cũng có cấu hình [Docker Compose](docker-compose.yml) và các lệnh [Makefile](Makefile). Xem [hướng dẫn Docker](documentation/03_Docker_Deployment.md), [thiết kế mạng](documentation/architecture/NETWORK_DESIGN.md) và [tài liệu cảnh báo](documentation/runbooks/PHONE_ALERTS.md). Các runbook viết ở những đợt kiểm thử trước phản ánh cấu hình và địa chỉ của từng đợt.
