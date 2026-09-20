# Kết quả kiểm tra website ngày 19/09/2026

Kiểm tra bản đang chạy trên máy local, mã nguồn, Docker, API và Chrome headless với tài khoản admin. Đây là báo cáo chẩn đoán; chưa sửa mã nguồn ứng dụng hay cấu hình dịch vụ.

## Kết luận

Website không ngừng hoạt động hoàn toàn. Đăng nhập, Dashboard, Cameras, History, Alerts, Users và Settings mở được. Trang Live Monitoring trắng trang. Luồng AI/camera bị chặn bởi nhiều lỗi độc lập; cấu hình production hiện không triển khai được.

## Những lỗi cần sửa trước

### 1. Live Monitoring trắng toàn bộ trang — đã tái hiện bằng Chrome

- Vị trí: `frontend/src/pages/LiveMonitoring.tsx:357`.
- `const cameras = camerasResponse.items || [];` đọc `items` khi React Query chưa có dữ liệu.
- Chrome báo `TypeError: Cannot read properties of undefined (reading 'items')`; nội dung trang `/live` rỗng. Lỗi xảy ra ngay khi mở trang, trước khi sử dụng camera.
- Cần kiểm tra loading/error và dùng giá trị an toàn như `camerasResponse?.items ?? []`. Có thể bổ sung error boundary để một trang lỗi không làm mất toàn bộ giao diện.

### 2. Backend gọi sai đường dẫn AI — đã kiểm chứng HTTP

- `backend/src/API/Controllers/CamerasController.cs:127`, `:157`, `:189` gọi `/api/streams/start`, `/stop`, `/validate-rtsp`.
- AI đăng ký router tại `/api/v1/streams/...` trong `ai-service/app/main.py:171`.
- Gọi `/api/streams/start` trả 404. Gọi kiểm tra RTSP qua backend trả 400 với thông báo `RTSP validation failed: {"detail":"Not Found"}`.
- Form thêm/sửa camera luôn kiểm tra RTSP trước khi lưu, vì vậy bị chặn ở bước này. Nút bật/tắt AI trong Camera Management cũng dùng đường dẫn sai.
- Cần thống nhất tiền tố `/api/v1` và sử dụng địa chỉ AI từ cấu hình.

### 3. JWT của backend không được AI chấp nhận — đã kiểm chứng HTTP và log

- Token vừa đăng nhập gọi API backend thành công, nhưng gọi AI trả 401 `Invalid token`.
- Log AI xác nhận `Signature verification failed.`
- Compose truyền `JWT_SECRET_KEY` sang backend nhưng không truyền khóa tương ứng vào ai-service; AI có khóa mặc định riêng tại `ai-service/app/core/config.py:14`.
- Ngoài khóa, issuer/audience của AI được viết cố định tại `ai-service/app/api/stream.py:28`, khác giá trị token thực tế. Cần đồng bộ cả khóa ký, issuer và audience giữa hai dịch vụ.

### 4. Frontend không gửi thông tin xác thực cần thiết cho AI — xác nhận qua mã nguồn

- `LiveMonitoring.tsx:190`: fetch bật/tắt AI chỉ có Content-Type, thiếu Authorization. Endpoint AI đúng trả 403 `Not authenticated` khi không có token.
- `LiveMonitoring.tsx:48`: khi mở WebSocket webcam chỉ ghi log. Frame gửi đầu tiên là JPEG ở dòng 88.
- `ai-service/app/api/stream.py:159` yêu cầu thông điệp đầu tiên phải là JWT; nhận ảnh tại bước này sẽ đóng kết nối với mã 1008.
- Backend cũng chưa chuyển token khi gọi start/stop AI. Sửa đường dẫn đơn thuần chưa đủ; cần sửa cả xác thực.

### 5. Thiếu dịch vụ phục vụ video WebRTC — đã kiểm tra trạng thái chạy

- `docker compose ps -a` không có container MediaMTX. Kết nối `127.0.0.1:8889` thất bại.
- Frontend gọi `http://<host>:8889/<camera-id>/whep` tại `LiveMonitoring.tsx:254`.
- Repository chưa có cấu hình nguồn RTSP/path tương ứng cho từng camera hoặc logic đẩy video vào MediaMTX. Chỉ chạy container chưa đảm bảo có luồng video.
- URL được viết cố định bằng HTTP cũng cần đổi khi triển khai website HTTPS.
- Chưa kiểm chứng hình ảnh với camera vật lý: cơ sở dữ liệu hiện có 0 camera.

### 6. Không build được frontend — đã chạy lệnh

`npm run build` thất bại với 12 lỗi:

| File | Dòng | Lỗi |
| --- | --- | --- |
| `src/components/UIStates.tsx` | 1 | React không được dùng |
| `src/pages/AlertCenter.tsx` | 8 | EmptyState không được dùng |
| `src/pages/CameraManagement.tsx` | 4, 7, 118 | useMutation, EmptyState không được dùng; tham số `_` implicit any |
| `src/pages/Dashboard.tsx` | 2 | Spin không được dùng |
| `src/pages/DetectionHistory.tsx` | 7 | EmptyState không được dùng |
| `src/pages/LiveMonitoring.tsx` | 174 | setError không được dùng |
| `src/pages/Settings.tsx` | 3 | Database không được dùng |
| `src/pages/UserManagement.tsx` | 4, 7, 96 | useMutation, EmptyState không được dùng; tham số `_` implicit any |

Vite dev server vẫn chạy được dù build TypeScript thất bại. Không nên nhầm hai trạng thái này.

### 7. Production Compose không hợp lệ — đã chạy kiểm tra cấu hình

`docker compose -f docker-compose.yml -f docker-compose.prod.yml config --quiet` thất bại:

`services.deploy.replicas: can't set container_name and backend as container name must be unique: invalid compose project`

Nguyên nhân: `docker-compose.yml:115` đặt tên cố định `acs_backend`, trong khi `docker-compose.prod.yml:44` yêu cầu 2 replicas. Cần bỏ tên cố định khi nhân bản hoặc chọn một instance phù hợp.

### 8. Dockerfile và Nginx production còn các điểm chặn — xác nhận cấu hình, chưa triển khai production

- `frontend/Dockerfile:26` chạy `npm install --omit=dev` trước build, nhưng TypeScript và Vite nằm trong devDependencies. Bản build sạch sẽ thiếu công cụ build.
- `frontend/Dockerfile:38` COPY `nginx.conf` nhưng file `frontend/nginx.conf` không tồn tại.
- Gateway dùng image Nginx riêng và phục vụ `/usr/share/nginx/html`; Compose không copy/mount bản build frontend vào gateway, cũng không proxy sang container frontend. Gateway không có ứng dụng đã build ở đường dẫn này.
- `docker/nginx/nginx.prod.conf:103` loại bỏ tiền tố `/api`, trong khi controller backend yêu cầu tiền tố đó. API production sẽ đi sai route.
- Nginx production không có location `/ai/` để chuyển tiếp HTTP/WebSocket AI của frontend.
- Cấu hình TLS yêu cầu `server.crt` và `server.key`; thư mục SSL hiện chỉ có `.gitkeep`.

### 9. Settings báo lưu thành công dù AI không nhận cấu hình — xác nhận mã nguồn và đường dẫn

`backend/src/API/Controllers/SettingsController.cs:61` gửi đến `/api/streams/settings`, thiếu `/v1`. Backend lưu file rồi vẫn trả thành công nếu AI trả lỗi. Người dùng có thể thấy đã lưu nhưng ngưỡng AI chưa được cập nhật. Cần sửa route và phản hồi rõ kết quả đồng bộ.

### 10. Mở bằng cổng 3000 làm mất đường đi AI — đã kiểm chứng HTTP

`frontend/vite.config.ts` chỉ proxy `/api` và `/hubs`, không proxy `/ai`. `http://127.0.0.1:3000/ai/health` trả HTML frontend, trong khi cùng đường dẫn qua gateway cổng 80 trả JSON AI. Cần bổ sung proxy AI và WebSocket nếu hỗ trợ dùng trực tiếp cổng 3000.

## Các vấn đề chức năng khác

- Detection History: Export CSV và Apply Filters chưa có handler; bộ lọc camera đang dùng lựa chọn viết sẵn, chưa nối vào query.
- Alert Center: Details và Mass Acknowledge chưa có handler.
- Live Monitoring: AI Overlays và nút phóng to chưa có handler.
- `DashboardLayout.tsx:79,89` luôn hiển thị All services connected / AI engine online; đây là nội dung cố định, không phản ánh health check thật.
- `useSignalR.ts`: effect phụ thuộc vào `connection` nhưng lại cập nhật chính state đó và stop trong cleanup; timer retry không được dọn và token factory giữ token cũ. Chrome ghi nhận lỗi negotiation lúc khởi tạo, sau khoảng 5 giây kết nối lại thành công. Chưa kết luận realtime ngừng hoàn toàn; cần sửa vòng đời và kiểm chứng tiếp tình huống refresh token, chuyển trang, logout.
- `npm run test -- --run` không tìm thấy test. `npm run lint` thất bại vì thiếu cấu hình ESLint. Đây là thiếu sót kiểm tra chất lượng, không phải nguyên nhân trực tiếp gây trắng trang.

## Những phần đã kiểm tra thành công và giới hạn

- Backend build trong container: 0 warnings, 0 errors.
- Gateway, frontend, backend health và AI health phản hồi qua `127.0.0.1`.
- Đăng nhập và 7 API đọc (profile, statistics, cameras, detections, alerts, users, settings) trả 200.
- Chrome mở được trang đăng nhập và 6 trang sau đăng nhập ngoài Live Monitoring.
- Database hiện có 0 camera, 0 detection, 0 alert; danh sách trống là dữ liệu thực tế tại thời điểm kiểm tra.
- Một số request PowerShell dùng `localhost` ban đầu timeout, nhưng kiểm chứng lại bằng Node/curl qua IPv4 và Chrome thành công. Không xem những timeout ban đầu là bằng chứng Nginx đang hỏng.
- Log cũ có lỗi startup/dashboard/login, nhưng backend hiện build và các endpoint tương ứng chạy thành công; không đưa lỗi lịch sử vào danh sách lỗi hiện hành.
- Chưa kiểm thử đầy đủ CRUD, tài khoản Manager/Viewer, camera vật lý, tải đồng thời hoặc production thực tế. Không thay đổi dữ liệu nghiệp vụ để thử xóa/sửa; đăng nhập kiểm tra có cập nhật phiên và nhật ký theo cơ chế ứng dụng, các phiên thử đã logout.

Bằng chứng giao diện: `C:/NCKH/website-audit-browser-results.json`; kiểm tra realtime: `C:/NCKH/website-audit-realtime-results.json`.

Thứ tự xử lý đề xuất: lỗi trắng trang → route và JWT AI → webcam/MediaMTX → build frontend → Compose/Dockerfile/Nginx production → chức năng chưa nối xử lý và kiểm thử.
