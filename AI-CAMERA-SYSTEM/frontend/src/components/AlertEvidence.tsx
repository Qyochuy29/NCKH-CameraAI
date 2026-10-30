import { useEffect, useState } from 'react';
import { Alert, Spin } from 'antd';
import { api } from '../services/api';
import { AlertRecord } from '../services/alerts';

type Box = { bbox: [number, number, number, number]; confidence: number };

export default function AlertEvidence({ detection }: { detection: NonNullable<AlertRecord['detection']> }) {
  const [image, setImage] = useState('');
  const [error, setError] = useState('');
  const [size, setSize] = useState({ width: 1, height: 1 });
  const url = detection.imageUrl;
  let boxes: Box[] = [];
  try {
    const parsed: unknown = JSON.parse(detection.boundingBox);
    if (Array.isArray(parsed)) boxes = parsed.filter((box): box is Box => !!box && Array.isArray(box.bbox) && box.bbox.length === 4 && box.bbox.every(Number.isFinite));
  } catch { /* Older detections may not have multiple boxes. */ }

  useEffect(() => {
    setImage(''); setError('');
    if (!url || !/^\/api\/evidence\/[a-f0-9-]{36}$/i.test(url)) return;
    const abort = new AbortController();
    let objectUrl = '';
    let disposed = false;
    void api.get(url.substring(4), { responseType: 'blob', signal: abort.signal }).then(response => {
      if (disposed) return;
      objectUrl = URL.createObjectURL(response.data); setImage(objectUrl);
    }).catch(() => { if (!disposed) setError('Không tải được ảnh bằng chứng. Thử đóng và mở lại cảnh báo.'); });
    return () => { disposed = true; abort.abort(); if (objectUrl) URL.revokeObjectURL(objectUrl); };
  }, [url]);

  if (!url || !/^\/api\/evidence\/[a-f0-9-]{36}$/i.test(url)) return <Alert type="info" message="Cảnh báo này chưa có ảnh bằng chứng." />;
  if (error) return <Alert type="error" message={error} />;
  if (!image) return <Spin tip="Đang tải ảnh bằng chứng…"><div style={{ height: 120 }} /></Spin>;
  return <div style={{ position: 'relative', lineHeight: 0, marginTop: 16 }}>
    <img src={image} alt="Ảnh bằng chứng tại thời điểm phát hiện điện thoại" style={{ width: '100%', height: 'auto' }} onLoad={event => setSize({ width: event.currentTarget.naturalWidth, height: event.currentTarget.naturalHeight })} />
    <svg aria-label="Vị trí điện thoại được AI nhận diện" viewBox={`0 0 ${size.width} ${size.height}`} style={{ position: 'absolute', inset: 0, width: '100%', height: '100%', pointerEvents: 'none' }}>
      {boxes.map((box, index) => <g key={index}><rect x={box.bbox[0]} y={box.bbox[1]} width={box.bbox[2]-box.bbox[0]} height={box.bbox[3]-box.bbox[1]} fill="none" stroke="#ffcf00" strokeWidth={3} /><text x={box.bbox[0]} y={Math.max(18, box.bbox[1]-6)} fill="#ffcf00" fontSize={18} stroke="#111" strokeWidth={.5}>Điện thoại {(box.confidence*100).toFixed(0)}%</text></g>)}
    </svg>
  </div>;
}
