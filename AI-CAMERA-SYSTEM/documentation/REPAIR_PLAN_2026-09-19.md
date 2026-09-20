# Rà soát và kế hoạch sửa lỗi — 19/09/2026

## Phạm vi và kết quả kiểm chứng

Đã rà soát các luồng chính frontend, controller/service backend, schema/migration, pipeline AI, RabbitMQ, xác thực, Compose và Nginx. Đây là kế hoạch sửa, chưa thay đổi mã nguồn ứng dụng. Không coi báo cáo WEBSITE_AUDIT_2026-09-19.md là trạng thái hiện hành: nhiều lỗi trong đó đã được sửa.

Kiểm tra thực hiện trong lượt này:

- `npm.cmd run build`: thành công; còn cảnh báo bundle lớn (charts khoảng 1,05 MB, index khoảng 1,23 MB trước gzip).
- `npm.cmd run lint`: thất bại vì thiếu cấu hình ESLint.
- `npm.cmd run test -- --run`: thất bại vì không có test.
- `docker compose exec -T backend dotnet build --no-restore --nologo`: thành công, 0 warning/error.
- Parse AST 9 file Python trong container AI: thành công; chỉ xác nhận cú pháp, không xác nhận inference.
- Compose production `config --quiet`: thành công; còn cảnh báo thuộc tính version lỗi thời.
- Docker: 10 container đang chạy, đã có MediaMTX. Trạng thái Up không chứng minh video hoạt động.

Các sửa đổi đã thấy trong mã: Live Monitoring dùng `camerasResponse?.items ?? []`; camera backend gọi `/api/v1/streams`, forward Authorization; Compose truyền JWT cho AI; AI đọc issuer/audience từ settings; frontend gửi JWT khi bật AI; Docker builder dùng npm ci, frontend/nginx.conf đã tồn tại; Vite có proxy AI/WHEP; Nginx production giữ tiền tố API; đã bỏ container_name backend.

Giới hạn: chưa chạy lại trình duyệt, chưa kiểm thử CRUD/role đầy đủ, chưa chạy camera vật lý hoặc luồng video thử, chưa triển khai production, chưa đo tải hoặc kiểm chứng mô hình. Các kết luận runtime trong báo cáo cũ không được mặc nhiên coi là đã tái hiện trong lượt này. Thư mục hiện không có Git repository để đối chiếu diff/commit.

## Lỗi còn tồn tại và bằng chứng

| Mức | Vấn đề | Bằng chứng hiện tại | Hệ quả |
|---|---|---|---|
| P0 | Xóa queue mỗi lần backend khởi động | `backend/src/API/Services/RabbitMqConsumerService.cs`: QueueDelete với ifUnused=false, ifEmpty=false | Mất sự kiện đang chờ; replica mới có thể xóa queue đang dùng |
| P0 | Một số endpoint AI chưa xác thực | `ai-service/app/api/stream.py`: settings, validate-rtsp, list streams, WS stream không có verify_token | Người chưa đăng nhập có đường truy cập qua gateway; settings có thể bị thay đổi |
| P0 | Hai nguồn tạo schema không tương đương | SQL init không có event_id, EF Initial có; `Program.cs` nuốt lỗi 42P07 | Database mới có thể thiếu cột dù ứng dụng tiếp tục startup; không được giả định schema đúng |
| P0 | Tạo admin với mật khẩu cố định | `backend/src/API/Program.cs`: seed admin/admin nếu users rỗng, không giới hạn môi trường | Cấu hình khởi tạo production không an toàn |
| P1 | Retry sự kiện thiếu chống trùng | Consumer lưu DB rồi broadcast, lỗi broadcast đi vào retry; EventId không có unique index | Có thể tạo nhiều detection/alert cho một sự kiện |
| P1 | Retry publish chưa bảo đảm bền vững | Consumer tạo properties mới, publish rồi ack, không có confirm; EventSender bắt lỗi publish rồi chỉ log | Nguy cơ mất sự kiện khi broker lỗi |
| P1 | MediaMTX chưa được nối nguồn camera | Compose chỉ có image và additionalHosts=localhost; không thấy cấu hình path hay API đăng ký path | Có container nhưng URL WHEP theo camera ID chưa có nguồn; ICE/UDP cho máy khác chưa được cấu hình |
| P1 | Trạng thái AI riêng trên từng trang | LiveMonitoring.tsx dùng useState(false), gọi trực tiếp AI; CameraManagement gọi backend | Reload/chuyển trang dễ sai trạng thái; cần một API điều khiển và trạng thái thực |
| P1 | SignalR tự dừng sau khi cập nhật connection | useSignalR.ts effect phụ thuộc connection, setConnection trong effect, cleanup stop; retry timer không clear | Kết nối/reconnect/logout không ổn định; token factory giữ giá trị cũ |
| P1 | Refresh token có thể tranh chấp | services/api.ts refresh riêng cho từng request 401; backend xoay refresh token | Nhiều request đồng thời có thể làm phiên hợp lệ bị logout; cần test tái hiện |
| P1 | Settings vẫn báo thành công sai mức độ | Backend trả 200 kèm thông báo đồng bộ lỗi, Settings.tsx bỏ qua thông báo và luôn message.success | Người dùng không biết AI chưa áp dụng cấu hình |
| P1 | Settings không nhất quán khi restart/scale | Backend ghi file riêng; AI sửa bộ nhớ; EventGenerator chụp threshold/cooldown khi tạo; webcam cố định 0.6/3 giây | Cấu hình hiển thị và hành vi thực có thể khác nhau |
| P1 | Stream đọc OpenCV chặn event loop | stream_reader.py gọi VideoCapture/read trực tiếp trong async, stop chờ task | Camera mất kết nối có thể làm HTTP/WS và shutdown chậm/treo |
| P1 | Trạng thái tracking dùng chung model | main.py tạo ByteTracker(self.detector) cho mọi camera; track(...persist=True) | Cần kiểm thử cô lập track giữa camera và inference đồng thời |
| P1 | Webcam khác hợp đồng sự kiện RTSP | stream.py dùng camera UUID cố định, bbox là JSON string, timestamp khác, thiếu event_id; consumer đòi camera tồn tại | Sự kiện webcam có thể vào DLQ; bbox/thời gian không đồng nhất |
| P1 | Overlay giữ kết quả cũ | main.py chỉ gửi WS khi detections không rỗng; fps ghi cố định 25 | Khung nhận diện không được xóa khi vật thể biến mất; FPS sai |
| P1 | Production chưa phục vụ được app hoàn chỉnh | nginx.prod.conf phục vụ html tại gateway nhưng Compose không mount build và không proxy frontend; SSL chỉ có .gitkeep | Config hợp lệ không đồng nghĩa deployment chạy được |
| P1 | Scale production không phù hợp state hiện tại | AI 4 workers với dict trong process; backend 2 replicas, AddSignalR không có backplane; settings file cục bộ | start/stop/WS có thể vào worker khác; cảnh báo không tới mọi client |
| P2 | Chức năng giao diện chưa nối | History: Export/Apply Filters, camera options cố định; Alerts: Details/Mass Acknowledge không handler | Nút hiện ra nhưng không làm việc |
| P2 | Health hiển thị cố định | DashboardLayout.tsx: All services connected / AI engine online | Giao diện báo tốt ngay cả khi dịch vụ lỗi |
| P2 | Logout mới xóa store | DashboardLayout.tsx; backend có endpoint revoke riêng | Phiên refresh chưa được thu hồi qua UI; cần dọn query cache khi đổi người dùng |
| P2 | Thiếu kiểm tra tự động | Lint/test thất bại; chưa có backend/tests và ai-service/tests | Lỗi tích hợp dễ quay lại |

P0: xử lý trước khi dùng dữ liệu thật hoặc public. P1: chặn luồng nghiệp vụ/triển khai tin cậy. P2: hoàn thiện sử dụng và bảo trì. Các nguy cơ suy từ mã cần test tái hiện, không coi là đã xảy ra trên dữ liệu hiện tại.

## Kế hoạch thực hiện từng bước

### 1. Chốt mốc hiện tại và tạo kiểm thử hồi quy tối thiểu

- Tạo bản sao/snapshot source, sao lưu PostgreSQL và cấu hình; ghi phiên bản image/model. Không reset database/volume hiện tại.
- Bổ sung cấu hình ESLint phù hợp; tạo test cho các lỗi thực: loading Live, refresh đồng thời, Settings sync fail, xử lý sự kiện trùng.
- Dùng môi trường test riêng cho camera giả, broker failure, restart và migration.
- Nghiệm thu: build hiện tại giữ xanh; lint chạy được; test có thể tái hiện đúng lỗi trước khi sửa. Không biến thiếu test thành kết quả pass giả.

### 2. Ngăn mất dữ liệu sự kiện

- Bỏ QueueDelete khi startup; chuyển thay đổi queue arguments sang migration queue có kế hoạch chuyển dữ liệu.
- Sử dụng consumer async có quản lý vòng đời, reconnect và xử lý shutdown rõ ràng; kiểm soát sử dụng channel đồng thời.
- Chuẩn hóa event_id; rà soát dữ liệu trùng trước khi thêm unique constraint; xử lý redelivery theo event_id.
- Tách lưu DB và phát realtime bằng outbox/retry phù hợp; publish retry có confirm và persistent properties; không ack trước khi bước bền vững hoàn tất.
- Nghiệm thu: restart không mất backlog; gửi cùng event hai lần chỉ tạo một detection/alert; broker/SignalR lỗi không làm mất hoặc nhân bản dữ liệu; poison message vào DLQ đúng chính sách.

### 3. Thống nhất database và bootstrap

- Chọn EF migrations làm nguồn schema chính; SQL init chỉ giữ phần hạ tầng/extension và seed được quản lý.
- So sánh database hiện tại với model, viết migration/baseline chuyển tiếp; bỏ cách nuốt 42P07 rồi coi schema đã đúng.
- Tạo tài khoản ban đầu qua cấu hình/bước bootstrap an toàn, bỏ mật khẩu cố định cho production.
- Nghiệm thu: cài DB mới và nâng DB có dữ liệu đều thành công; đủ cột/index/FK, lịch sử migration đúng; restart không lặp lỗi; dữ liệu cũ được giữ.

### 4. Hoàn thiện xác thực và hợp đồng API

- Bảo vệ settings, validate-rtsp, danh sách stream và WS bằng quyền phù hợp; xác thực WS có timeout trước khi nhận dữ liệu.
- Tập trung gọi AI qua client cấu hình chung; dùng backend làm đầu mối điều khiển camera, thống nhất lỗi và timeout.
- Kiểm tra validation giá trị settings, role, paging và URL RTSP; không chỉ đăng ký validator mà phải xác minh nó được thực thi.
- Frontend dùng một cơ chế refresh dùng chung promise; loại bỏ/thu gọn client localStorage cũ sau khi kiểm tra nơi sử dụng. Logout gọi revoke, đóng kết nối và xóa query cache.
- Nghiệm thu: ma trận anonymous/Viewer/Manager/Admin cho HTTP và WS; sai/hết hạn token bị từ chối; nhiều request 401 chỉ refresh một lần; đổi tài khoản không thấy cache tài khoản trước.

### 5. Nối luồng video và trạng thái camera

- Thêm ánh xạ camera ID → nguồn RTSP trong MediaMTX; đồng bộ khi thêm/sửa/xóa camera; cấu hình ICE, địa chỉ LAN/public và cổng media theo môi trường.
- Tách xem video khỏi bật AI để quyền Viewer có thể xem theo chính sách; lấy trạng thái AI từ server, không suy từ state ban đầu false.
- Xử lý WHEP lỗi non-2xx, handshake ICE, kết thúc session và retry; hiển thị trạng thái camera mất tín hiệu rõ ràng.
- Nghiệm thu: clip RTSP thử phát được qua WHEP, sau đó kiểm thử camera thật; xem từ máy thứ hai; reload/chuyển trang không sai trạng thái; start/stop nhiều lần không tạo pipeline trùng.

### 6. Sửa pipeline AI và hợp đồng sự kiện

- Đưa đọc OpenCV ra worker/thread có timeout, bounded queue và cơ chế dừng; xử lý reconnect mà không chặn event loop.
- Cô lập trạng thái tracker theo camera; giới hạn concurrency model. Kiểm chứng bằng hai video khác nhau, không kết luận chỉ từ việc build thành công.
- Chuẩn hóa webcam và RTSP chung schema event_id/camera_id/bbox/timestamp; quyết định webcam là camera đăng ký hay chỉ inference preview.
- Gửi cả danh sách detection rỗng, kích thước frame inference và FPS đo thật; frontend đổi tọa độ bbox theo kích thước video thực.
- Nghiệm thu: hai camera không lẫn track; ngắt nguồn không treo API; box biến mất đúng lúc; event hợp lệ đi hết AI → RabbitMQ → DB → SignalR → History/Alerts.

### 7. Đồng bộ Settings và realtime

- Lưu settings tập trung, có version và trạng thái đồng bộ; startup/restart AI tải lại cấu hình đã lưu.
- Cập nhật generator đang chạy và webcam theo cùng cấu hình; validate threshold/cooldown/frame_skip trước khi lưu.
- API trả trạng thái applied/pending/failed rõ ràng; UI hiển thị phản hồi thật, không success vô điều kiện. Những tùy chọn chưa có tác dụng phải ghi rõ hoặc hoàn thiện.
- Viết lại vòng đời SignalR bằng ref/provider ổn định, clear timer, đọc token mới trong factory, cleanup cả khi đang connecting.
- Nghiệm thu: AI tắt thì UI báo pending/error; bật lại tự đồng bộ; cấu hình áp dụng không cần tạo lại camera; reconnect/logout/refresh không sinh kết nối trùng.

### 8. Hoàn thiện các thao tác trên giao diện

- Nối bộ lọc ngày/camera vào query và reset trang; camera lấy từ API; Export CSV theo bộ lọc với phạm vi xuất được xác định rõ.
- Thêm Alert Details, chọn hàng và acknowledge hàng loạt có xử lý kết quả từng phần; kiểm tra overlay/fullscreen.
- Thay health cố định bằng trạng thái kết nối và health thật; bổ sung error boundary và route theo quyền.
- Nghiệm thu: từng nút có hiệu quả quan sát được; empty/loading/error nhất quán; người không có quyền không thấy thao tác quản trị và API vẫn tự bảo vệ.

### 9. Hoàn thiện production sau khi luồng đơn instance ổn định

- Ban đầu chạy 1 backend + 1 AI worker để khớp kiến trúc state hiện tại; chỉ scale sau khi có ownership pipeline, shared settings và SignalR backplane/routing phù hợp.
- Gateway proxy frontend production hoặc nhận static artifact đúng cách; cấp TLS theo môi trường; kiểm tra CSP với WebSocket, ảnh và âm thanh thực dùng.
- Build image sạch, kiểm tra nginx config, route sâu SPA, /api, /ai, /whep và WS qua HTTPS; pin MediaMTX thay latest.
- Nghiệm thu: môi trường staging sạch chạy được toàn luồng; restart giữ cấu hình/dữ liệu; truy cập từ máy khác có video và realtime; không chỉ dùng compose config làm điều kiện đạt.

### 10. Nghiệm thu và cập nhật tài liệu

- Chạy build/lint/test, role matrix, CRUD, token expiry, replay event, broker outage, mất camera, restart, DB upgrade, HTTPS và thử tải theo số camera dự kiến.
- Kiểm tra backup/restore trong môi trường riêng; cập nhật README và audit theo kết quả thực tế.
- Tối ưu bundle bằng lazy load sau khi chức năng ổn định; đánh giá độ chính xác mô hình với dữ liệu gán nhãn riêng, không đồng nhất person+phone trong một frame với bằng chứng chắc chắn về hành vi sử dụng điện thoại.
- Điều kiện hoàn tất: P0 được đóng bằng bằng chứng kiểm thử; toàn luồng có kiểm thử tái lập; giới hạn còn lại được ghi rõ.

Thứ tự phụ thuộc: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10. Mỗi bước nên là một thay đổi nhỏ có kiểm chứng và phương án quay lại; không triển khai tất cả trong một lần.
