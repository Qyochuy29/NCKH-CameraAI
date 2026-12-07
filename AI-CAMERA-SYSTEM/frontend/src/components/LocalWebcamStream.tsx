import { useEffect, useRef, useState } from 'react';
import { Button, Card } from 'antd';
import { useAuthStore } from '../store/authStore';
import { api } from '../services/api';
import { Link } from 'react-router-dom';
import { alertLink } from '../services/alerts';
import { unlockAlertSound } from '../services/alertSound';

type Detection = { bbox: [number, number, number, number]; label: string; confidence: number };
type PerformanceSample = { encode: number; roundtrip: number; decode: number; queue: number; inference: number; outsideServer: number; cycle: number; payloadBytes: number };
type Incident = { state: 'idle' | 'confirming' | 'saving' | 'alerted' | 'cooldown' | 'unavailable'; alert_id?: string; confirmed_seconds?: number; cooldown_seconds?: number; message?: string };
type FrameResponse = { detections: Detection[]; frame_width: number; frame_height: number; frame_id: number; session_id?: string; incident?: Incident; timings?: { decode_ms: number; queue_ms: number; inference_ms: number; server_ms: number } };
type ClientMetrics = { type: string; frame_id: number; encode_ms: number; roundtrip_ms: number; cycle_ms: number };

export default function LocalWebcamStream({ active, onClose }: { active: boolean; onClose: () => void }) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const token = useAuthStore(s => s.accessToken);
  const [error, setError] = useState('');
  const [status, setStatus] = useState('Đang mở webcam…');
  const [detections, setDetections] = useState<Detection[]>([]);
  const [dims, setDims] = useState({ width: 640, height: 480 });
  const [latency, setLatency] = useState(0);
  const [performanceStats, setPerformanceStats] = useState<PerformanceSample | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [incident, setIncident] = useState<Incident>();
  const [confirmationSeconds, setConfirmationSeconds] = useState(2);
  const [sourceName, setSourceName] = useState('');

  useEffect(() => {
    if (!active) return;
    let disposed = false;
    let stream: MediaStream | undefined;
    let socket: WebSocket | undefined;
    let timer: ReturnType<typeof setTimeout> | undefined;
    let watchdog: ReturnType<typeof setTimeout> | undefined;
    let sentAt = 0;
    let capturedAt = 0;
    let previousCapturedAt = 0;
    let encodeMs = 0;
    let payloadBytes = 0;
    let useHttpsFrames = false;
    let httpsSessionId: string | undefined;
    let sourceId: string | undefined;
    let lastClientMetrics: ClientMetrics | undefined;
    let frameRequest: AbortController | undefined;
    const samples: PerformanceSample[] = [];
    setError('');
    setStatus('Đang kiểm tra AI…');
    setDetections([]);
    setPerformanceStats(null);
    setIncident(undefined);
    const stop = () => {
      clearTimeout(timer);
      clearTimeout(watchdog);
      frameRequest?.abort();
      stream?.getTracks().forEach(track => track.stop());
      if (socket && socket.readyState < WebSocket.CLOSING) socket.close();
    };
    const fail = (text: string) => {
      if (disposed) return;
      disposed = true;
      setError(text);
      setStatus('Đã dừng');
      setDetections([]);
      stop();
    };
    const receiveFrame = (data: FrameResponse) => {
      if (disposed) return;
      clearTimeout(watchdog);
      if (!Array.isArray(data.detections) || typeof data.frame_width !== 'number' || typeof data.frame_height !== 'number') return fail('Phản hồi AI không hợp lệ.');
      setDetections(data.detections);
      setIncident(data.incident);
      setDims({ width: data.frame_width, height: data.frame_height });
      const roundtrip = performance.now() - sentAt;
      setLatency(Math.round(roundtrip));
      if (data.session_id) httpsSessionId = data.session_id;
      if (data.timings) {
        samples.push({ encode: encodeMs, roundtrip, decode: data.timings.decode_ms,
          queue: data.timings.queue_ms, inference: data.timings.inference_ms,
          outsideServer: Math.max(0, roundtrip - data.timings.server_ms),
          cycle: previousCapturedAt ? capturedAt - previousCapturedAt : Math.max(100, encodeMs + roundtrip),
          payloadBytes });
        if (samples.length > 30) samples.shift();
        const mean = (key: keyof PerformanceSample) => samples.reduce((sum, sample) => sum + sample[key], 0) / samples.length;
        setPerformanceStats({ encode: mean('encode'), roundtrip: mean('roundtrip'),
          decode: mean('decode'), queue: mean('queue'), inference: mean('inference'),
          outsideServer: mean('outsideServer'), cycle: mean('cycle'), payloadBytes: mean('payloadBytes') });
        lastClientMetrics = { type: 'client_metrics', frame_id: data.frame_id,
          encode_ms: encodeMs, roundtrip_ms: roundtrip, cycle_ms: samples[samples.length - 1].cycle };
        if (!useHttpsFrames && socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify(lastClientMetrics));
      }
      setStatus('AI đang nhận diện');
      timer = setTimeout(capture, Math.max(0, 100 - (performance.now() - capturedAt)));
    };
    const capture = () => {
      if (disposed || (!useHttpsFrames && socket?.readyState !== WebSocket.OPEN)) return;
      const video = videoRef.current;
      const canvas = canvasRef.current;
      if (!video || !canvas || video.readyState < 2 || !video.videoWidth) {
        timer = setTimeout(capture, 100);
        return;
      }
      const scale = Math.min(1, 1280 / video.videoWidth, 720 / video.videoHeight);
      canvas.width = Math.round(video.videoWidth * scale);
      canvas.height = Math.round(video.videoHeight * scale);
      const context = canvas.getContext('2d');
      if (!context) return fail('Không thể đọc hình ảnh webcam.');
      previousCapturedAt = capturedAt;
      capturedAt = performance.now();
      context.drawImage(video, 0, 0, canvas.width, canvas.height);
      const payload = canvas.toDataURL('image/jpeg', 0.85);
      encodeMs = performance.now() - capturedAt;
      payloadBytes = payload.length;
      sentAt = performance.now();
      watchdog = setTimeout(() => fail('AI phản hồi quá lâu. Đóng và mở lại webcam để thử lại.'), 30000);
      if (useHttpsFrames) {
        frameRequest = new AbortController();
        void fetch('/ai/api/v1/streams/webcam/frame', {
          method: 'POST', headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
          body: JSON.stringify({ image: payload, session_id: httpsSessionId, source_id: sourceId, client_metrics: lastClientMetrics }),
          signal: frameRequest.signal,
        }).then(async response => {
          if (disposed) return;
          if (response.status === 401) return fail('Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.');
          if (!response.ok) return fail(`AI chưa xử lý được ảnh webcam (HTTP ${response.status}).`);
          receiveFrame(await response.json());
        }).catch(() => { if (!disposed) fail('Không gửi được ảnh tới AI. Kiểm tra kết nối Wi-Fi và chứng chỉ HTTPS.'); });
      } else {
        socket?.send(payload);
      }
    };
    const fallbackToHttps = () => {
      if (disposed || useHttpsFrames) return;
      useHttpsFrames = true;
      clearTimeout(watchdog);
      clearTimeout(timer);
      if (socket) {
        socket.onmessage = socket.onerror = socket.onclose = null;
        if (socket.readyState < WebSocket.CLOSING) socket.close();
      }
      setStatus('Đang kết nối lại AI…');
      capture();
    };
    const start = async () => {
      try {
        if (!token) return fail('Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.');
        try {
          await api.get('/auth/profile');
        } catch {
          return fail('Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.');
        }
        if (disposed) return;
        if (!navigator.mediaDevices?.getUserMedia) return fail('Hãy mở trang bằng localhost hoặc HTTPS để sử dụng webcam.');
        try {
          const response = await fetch('/ai/health', { signal: AbortSignal.timeout(10000) });
          const health = response.ok ? await response.json() : null;
          if (health?.webcam_preview !== 'ready') return fail('Dịch vụ AI chưa sẵn sàng. Vui lòng thử lại sau.');
          if (health?.phone_alerts !== 'ready') return fail('AI nhận diện đã sẵn sàng nhưng dịch vụ lưu cảnh báo chưa được cấu hình.');
          if (typeof health.phone_confirmation_seconds === 'number' && health.phone_confirmation_seconds > 0) {
            setConfirmationSeconds(health.phone_confirmation_seconds);
          }
        } catch {
          return fail('Không kết nối được AI qua địa chỉ web hiện tại.');
        }
        setStatus('AI sẵn sàng · Đang chờ quyền camera trên laptop…');
        stream = await navigator.mediaDevices.getUserMedia({ audio: false, video: { width: { ideal: 1280 }, height: { ideal: 720 } } });
        if (disposed) { stop(); return; }
        const video = videoRef.current;
        if (!video) { stop(); return; }
        video.srcObject = stream;
        await video.play();
        if (disposed) return;
        const storageKey = 'webcam-source-key-v1';
        let sourceKey = localStorage.getItem(storageKey);
        if (!sourceKey || !/^[a-f0-9-]{36}$/i.test(sourceKey)) { sourceKey = crypto.randomUUID(); localStorage.setItem(storageKey, sourceKey); }
        try {
          const registered = await api.post('/webcam/sources', { sourceKey, name: `Webcam laptop (${sourceKey.substring(0, 4)})` });
          if (disposed) return;
          sourceId = registered.data.data.cameraId;
          setSourceName(registered.data.data.name);
        } catch { return fail('Không đăng ký được nguồn webcam để lưu cảnh báo. Hãy kết nối lại.'); }
        setDims({ width: video.videoWidth, height: video.videoHeight });
        setStatus('Đang kết nối AI…');
        socket = new WebSocket(`${location.protocol === 'https:' ? 'wss:' : 'ws:'}//${location.host}/ai/api/v1/streams/ws/webcam?source_id=${sourceId}`);
        watchdog = setTimeout(fallbackToHttps, 5000);
        socket.onopen = () => { if (!disposed) socket?.send(useAuthStore.getState().accessToken || token); };
        socket.onmessage = event => {
          if (disposed) return;
          clearTimeout(watchdog);
          try {
            const data = JSON.parse(event.data);
            if (data.type === 'ready') { setStatus('AI đã kết nối'); capture(); return; }
            if (data.error) return fail(data.error);
            receiveFrame(data);
          } catch { fail('Phản hồi AI không hợp lệ.'); }
        };
        socket.onerror = fallbackToHttps;
        socket.onclose = event => event.code === 1008
          ? fail('AI không xác minh được phiên đăng nhập hoặc nguồn webcam. Hãy kết nối lại webcam.') : fallbackToHttps();
      } catch (err) {
        const name = err instanceof DOMException ? err.name : '';
        fail(name === 'NotAllowedError'
          ? 'Quyền camera bị từ chối. Cho phép camera trong trình duyệt rồi thử lại.'
          : name === 'NotFoundError'
            ? 'Laptop không tìm thấy webcam. Kiểm tra camera trong Device Manager.'
            : name === 'NotReadableError'
              ? 'Webcam đang bị ứng dụng khác chiếm hoặc Windows chặn. Đóng ứng dụng camera khác rồi thử lại.'
              : 'Không mở được webcam. Kiểm tra camera và quyền truy cập trên laptop.');
      }
    };
    void start();
    return () => { disposed = true; stop(); };
  }, [active, token, attempt]);

  if (!active) return null;
  const phone = detections.some(d => d.label === 'cell phone');
  return <Card className="w-full" title="Thử AI bằng webcam laptop" extra={<Button danger onClick={onClose}>Đóng webcam</Button>}>
    <p role="status">{status}{latency > 0 && !error ? ` · Phản hồi ${latency} ms` : ''}</p>
    {performanceStats && !error && <div className="text-sm mb-3" aria-label="Tốc độ xử lý webcam">
      <p>Trung bình tối đa 30 khung gần nhất: { (1000 / performanceStats.cycle).toFixed(1) } khung AI/giây · Phản hồi {performanceStats.roundtrip.toFixed(1)} ms</p>
      <p>Mã hóa ảnh {performanceStats.encode.toFixed(1)} ms · Giải mã {performanceStats.decode.toFixed(1)} ms · Chờ AI {performanceStats.queue.toFixed(1)} ms · Suy luận {performanceStats.inference.toFixed(1)} ms</p>
      <p>Ngoài máy chủ (ước tính) {performanceStats.outsideServer.toFixed(1)} ms · {(performanceStats.payloadBytes / 1024).toFixed(1)} KiB/khung · Tải lên ước tính {(performanceStats.payloadBytes * 8 / performanceStats.cycle / 1000).toFixed(2)} Mbps</p>
    </div>}
    <p>{sourceName && <strong>{sourceName} · </strong>}Điện thoại xuất hiện ổn định {confirmationSeconds} giây sẽ tạo cảnh báo và lưu một ảnh bằng chứng. Không lưu video.</p>
    {error && <div className="mb-3">
      <p role="alert" className="text-red-400">{error}</p>
      <Button onClick={() => { unlockAlertSound(); setAttempt(value => value + 1); }}>Kết nối lại webcam</Button>
    </div>}
    {!error && <div role="status" aria-label="Trạng thái cảnh báo điện thoại">
      {incident?.state === 'confirming' && <p>Đang xác nhận điện thoại… {incident.confirmed_seconds?.toFixed(1)}/{confirmationSeconds} giây</p>}
      {incident?.state === 'saving' && <p>Đã xác nhận điện thoại. Đang gửi và lưu cảnh báo…</p>}
      {incident?.state === 'alerted' && <p>Đã lưu cảnh báo và ảnh bằng chứng. {incident.alert_id && <Link to={alertLink(incident.alert_id)}>Xem cảnh báo</Link>}</p>}
      {incident?.state === 'cooldown' && <p>Sự kiện đã kết thúc. Chờ {incident.cooldown_seconds?.toFixed(0)} giây trước cảnh báo tiếp theo.</p>}
      {incident?.state === 'unavailable' && <p role="alert">{incident.message}</p>}
      {phone && (!incident || incident.state === 'idle') && <p>Phát hiện điện thoại trong khung hình.</p>}
    </div>}
    <canvas ref={canvasRef} hidden />
    <div className="relative w-full bg-black" style={{ aspectRatio: `${dims.width}/${dims.height}` }}>
      <video ref={videoRef} autoPlay playsInline muted className="w-full h-full object-contain" />
      {detections.map((d, index) => <div key={index} className={`absolute border-2 pointer-events-none ${d.label === 'cell phone' ? 'border-yellow-400' : 'border-cyan-400'}`} style={{ zIndex: d.label === 'cell phone' ? 2 : 1, left: `${100*d.bbox[0]/dims.width}%`, top: `${100*d.bbox[1]/dims.height}%`, width: `${100*(d.bbox[2]-d.bbox[0])/dims.width}%`, height: `${100*(d.bbox[3]-d.bbox[1])/dims.height}%` }}>
        <span className="bg-black/80 text-white text-xs">{d.label === 'person' ? 'Người' : 'Điện thoại'} {(d.confidence*100).toFixed(0)}%</span>
      </div>)}
    </div>
  </Card>;
}
