import { useEffect, useState } from 'react';
import { Alert, Modal, Spin } from 'antd';
import { useAuthStore } from '../store/authStore';

const maxFrameBytes = 2 * 1024 * 1024;

async function readFrames(reader: ReadableStreamDefaultReader<Uint8Array>, show: (frame: Blob) => void) {
  const decoder = new TextDecoder();
  let pending = new Uint8Array();

  for (;;) {
    const { value, done } = await reader.read();
    if (done) return;
    const joined = new Uint8Array(pending.length + value.length);
    joined.set(pending);
    joined.set(value, pending.length);
    pending = joined;
    for (;;) {
      const header = decoder.decode(pending.subarray(0, 256));
      const headerEnd = header.indexOf('\r\n\r\n');
      if (headerEnd < 0 && pending.length < 256) break;
      const length = Number(header.slice(0, headerEnd).match(/content-length:\s*(\d+)/i)?.[1]);
      if (headerEnd < 0 || !length || length > maxFrameBytes) throw new Error('Khung hình không hợp lệ.');
      const frameStart = headerEnd + 4;
      const frameEnd = frameStart + length;
      if (pending.length < frameEnd) break;
      show(new Blob([pending.slice(frameStart, frameEnd)], { type: 'image/jpeg' }));
      pending = pending.slice(frameEnd);
    }
  }
}

export interface PreviewCamera { id: string; name: string }

export function ExamCameraPreview({ camera, onClose }: { camera: PreviewCamera; onClose: () => void }) {
  const token = useAuthStore(state => state.accessToken);
  const [frame, setFrame] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    const abort = new AbortController();
    let currentFrame = '';
    setError('');
    setFrame('');
    const base = import.meta.env.VITE_API_BASE_URL || '/api';

    async function connect() {
      const response = await fetch(`${base}/exams/cameras/${camera.id}/stream`, {
        signal: abort.signal, headers: { Authorization: `Bearer ${token}` },
      });
      if (response.status === 401 || response.status === 403) throw new Error('Bạn hiện không có quyền xem camera này.');
      if (response.status === 429) throw new Error('Máy chủ đang phục vụ nhiều luồng. Hãy thử lại sau.');
      if (!response.ok || !response.body) throw new Error('Không kết nối được camera.');
      const reader = response.body.getReader();
      try {
        await readFrames(reader, image => {
          URL.revokeObjectURL(currentFrame);
          currentFrame = URL.createObjectURL(image);
          setFrame(currentFrame);
        });
      } finally {
        await reader.cancel().catch(() => {});
      }
      throw new Error('Luồng đã kết thúc. Hãy kiểm tra kết nối camera và quyền xem.');
    }
    void connect().catch((failure: unknown) => {
      if (abort.signal.aborted) return;
      URL.revokeObjectURL(currentFrame);
      setFrame('');
      setError(failure instanceof Error ? failure.message : 'Không kết nối được camera.');
    });
    return () => {
      abort.abort();
      URL.revokeObjectURL(currentFrame);
    };
  }, [camera.id, token]);

  return <Modal open title={camera.name} onCancel={onClose} footer={null} width={900}>
    {error ? <Alert type="warning" showIcon message={error} />
      : frame ? <img src={frame} alt={`Hình ảnh trực tiếp từ ${camera.name}`} style={{ width: '100%' }} />
      : <div className="py-5 text-center"><Spin aria-label="Đang kết nối camera" /></div>}
  </Modal>;
}
