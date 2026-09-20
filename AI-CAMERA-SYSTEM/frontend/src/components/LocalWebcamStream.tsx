import { useEffect, useRef, useState } from 'react';
import { Button, Card } from 'antd';
import { useAuthStore } from '../store/authStore';

type Detection = { bbox: [number, number, number, number]; label: string; confidence: number };

export default function LocalWebcamStream({ active, onClose }: { active: boolean; onClose: () => void }) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const token = useAuthStore(s => s.accessToken);
  const [error, setError] = useState('');
  const [status, setStatus] = useState('Đang mở webcam…');
  const [detections, setDetections] = useState<Detection[]>([]);
  const [dims, setDims] = useState({ width: 640, height: 480 });
  const [latency, setLatency] = useState(0);

  useEffect(() => {
    if (!active) return;
    let disposed = false;
    let stream: MediaStream | undefined;
    let socket: WebSocket | undefined;
    let timer: ReturnType<typeof setTimeout> | undefined;
    let watchdog: ReturnType<typeof setTimeout> | undefined;
    let sentAt = 0;
    setError('');
    setDetections([]);
    const stop = () => {
      clearTimeout(timer);
      clearTimeout(watchdog);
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
    const capture = () => {
      if (disposed || socket?.readyState !== WebSocket.OPEN) return;
      const video = videoRef.current;
      const canvas = canvasRef.current;
      if (!video || !canvas || video.readyState < 2 || !video.videoWidth) {
        timer = setTimeout(capture, 100);
        return;
      }
      const scale = Math.min(1, 960 / video.videoWidth, 540 / video.videoHeight);
      canvas.width = Math.round(video.videoWidth * scale);
      canvas.height = Math.round(video.videoHeight * scale);
      const context = canvas.getContext('2d');
      if (!context) return fail('Không thể đọc hình ảnh webcam.');
      context.drawImage(video, 0, 0, canvas.width, canvas.height);
      sentAt = performance.now();
      socket.send(canvas.toDataURL('image/jpeg', 0.75));
      watchdog = setTimeout(() => fail('AI phản hồi quá lâu. Đóng và mở lại webcam để thử lại.'), 30000);
    };
    const start = async () => {
      try {
        if (!token) return fail('Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.');
        if (!navigator.mediaDevices?.getUserMedia) return fail('Hãy mở trang bằng localhost hoặc HTTPS để sử dụng webcam.');
        stream = await navigator.mediaDevices.getUserMedia({ audio: false, video: { width: { ideal: 1280 }, height: { ideal: 720 } } });
        if (disposed) { stop(); return; }
        const video = videoRef.current;
        if (!video) { stop(); return; }
        video.srcObject = stream;
        await video.play();
        if (disposed) return;
        setDims({ width: video.videoWidth, height: video.videoHeight });
        setStatus('Đang kết nối AI…');
        socket = new WebSocket(`${location.protocol === 'https:' ? 'wss:' : 'ws:'}//${location.host}/ai/api/v1/streams/ws/webcam`);
        watchdog = setTimeout(() => fail('Không kết nối được AI. Vui lòng thử lại.'), 15000);
        socket.onopen = () => { if (!disposed) socket?.send(token); };
        socket.onmessage = event => {
          if (disposed) return;
          clearTimeout(watchdog);
          try {
            const data = JSON.parse(event.data);
            if (data.type === 'ready') { setStatus('AI đã kết nối'); capture(); return; }
            if (data.error) return fail(data.error);
            if (Array.isArray(data.detections)) {
              setDetections(data.detections);
              setDims({ width: data.frame_width, height: data.frame_height });
              setLatency(Math.round(performance.now() - sentAt));
              setStatus('AI đang nhận diện');
              // Only send the next frame after the previous result arrives.
              timer = setTimeout(capture, 100);
            }
          } catch { fail('Phản hồi AI không hợp lệ.'); }
        };
        socket.onerror = () => fail('Không kết nối được dịch vụ AI.');
        socket.onclose = event => fail(event.code === 1008 ? 'AI từ chối phiên đăng nhập. Vui lòng đăng nhập lại.' : 'Kết nối AI đã đóng. Đóng và mở lại webcam để thử lại.');
      } catch (err) {
        fail(err instanceof DOMException && err.name === 'NotAllowedError'
          ? 'Quyền camera bị từ chối. Cho phép camera trong trình duyệt rồi thử lại.'
          : 'Không mở được webcam. Kiểm tra camera có đang được ứng dụng khác sử dụng không.');
      }
    };
    void start();
    return () => { disposed = true; stop(); };
  }, [active, token]);

  if (!active) return null;
  const phone = detections.some(d => d.label === 'cell phone');
  return <Card className="w-full" title="Thử AI bằng webcam laptop" extra={<Button danger onClick={onClose}>Đóng webcam</Button>}>
    <p role="status">{status}{latency > 0 && !error ? ` · Phản hồi ${latency} ms` : ''}</p>
    <p>Nhận diện người và điện thoại; khung hiển thị nhãn và độ tin cậy. Phiên thử không lưu vào History/Alerts.</p>
    {error && <p role="alert" className="text-red-400">{error}</p>}
    {phone && <p role="alert" className="text-yellow-400">Phát hiện điện thoại trong khung hình.</p>}
    <canvas ref={canvasRef} hidden />
    <div className="relative w-full bg-black" style={{ aspectRatio: `${dims.width}/${dims.height}` }}>
      <video ref={videoRef} autoPlay playsInline muted className="w-full h-full object-contain" />
      {detections.map((d, index) => <div key={index} className="absolute border-2 border-cyan-400 pointer-events-none" style={{ left: `${100*d.bbox[0]/dims.width}%`, top: `${100*d.bbox[1]/dims.height}%`, width: `${100*(d.bbox[2]-d.bbox[0])/dims.width}%`, height: `${100*(d.bbox[3]-d.bbox[1])/dims.height}%` }}>
        <span className="bg-black/80 text-white text-xs">{d.label === 'person' ? 'Người' : 'Điện thoại'} {(d.confidence*100).toFixed(0)}%</span>
      </div>)}
    </div>
  </Card>;
}
