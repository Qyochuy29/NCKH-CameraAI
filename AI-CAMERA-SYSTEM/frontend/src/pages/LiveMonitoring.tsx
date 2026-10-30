import React, { useState, useEffect } from 'react';
import { Row, Col, Card, Select, Button, Badge, message } from 'antd';
import { Play, Pause, Maximize, Settings2, Video, VideoOff } from 'lucide-react';
import { useQuery } from '@tanstack/react-query';
import { api } from '../services/api';
import { useAuthStore } from '../store/authStore';

const { Option } = Select;

import LocalWebcamStream from '../components/LocalWebcamStream';
import { unlockAlertSound } from '../services/alertSound';

// Real-time camera stream component using WebRTC and WebSocket
const CameraStream: React.FC<{ camera: any, active: boolean }> = ({ camera, active }) => {
  const [fps, setFps] = useState(0);
  const [aiRunning, setAiRunning] = useState(false);
  const [startingAi, setStartingAi] = useState(false);
  const [detections, setDetections] = useState<any[]>([]);
  const videoRef = React.useRef<HTMLVideoElement>(null);
  const wsRef = React.useRef<WebSocket | null>(null);
  const pcRef = React.useRef<RTCPeerConnection | null>(null);
  const [videoDims, setVideoDims] = useState({ width: 1280, height: 720 });
  const [error, setError] = useState<string>('');

  const toggleAiStream = async () => {
    if (!camera.rtspUrl) {
      message.warning('Camera này chưa có địa chỉ RTSP để AI xử lý.');
      return;
    }

    setStartingAi(true);
    try {
      const endpoint = aiRunning ? '/ai/api/v1/streams/stop' : '/ai/api/v1/streams/start';
      const body = aiRunning
        ? { camera_id: camera.id }
        : { camera_id: camera.id, rtsp_url: camera.rtspUrl };
      // Lấy token từ store — gửi qua backend để được forward sang AI service
      const token = useAuthStore.getState().accessToken;
      const response = await fetch(endpoint, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          ...(token ? { 'Authorization': `Bearer ${token}` } : {}),
        },
        body: JSON.stringify(body),
      });

      if (!response.ok) {
        throw new Error(`AI service returned ${response.status}`);
      }

      setAiRunning(!aiRunning);
      message.success(aiRunning ? 'Đã dừng AI cho camera.' : 'AI đang xử lý camera.');
    } catch (err: any) {
      message.error(`Không thể ${aiRunning ? 'dừng' : 'khởi động'} AI: ${err.message}`);
    } finally {
      setStartingAi(false);
    }
  };

  useEffect(() => {
    if (!aiRunning) {
      setDetections([]);
      setFps(0);
      if (wsRef.current) wsRef.current.close();
      if (pcRef.current) pcRef.current.close();
      return;
    }

    // 1. Connect WebSocket for Real-time Detections
    const protocol = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    const wsUrl = `${protocol}//${window.location.host}/ai/api/v1/streams/ws/stream/${camera.id}`;
    const ws = new WebSocket(wsUrl);
    wsRef.current = ws;

    ws.onmessage = (event) => {
      try {
        const data = JSON.parse(event.data);
        if (data.detections) setDetections(data.detections);
        if (data.fps) setFps(data.fps);
      } catch (e) {}
    };

    // 2. Connect WebRTC for Live Video (via MediaMTX WHEP)
    const pc = new RTCPeerConnection();
    pcRef.current = pc;
    pc.addTransceiver('video', { direction: 'recvonly' });

    pc.ontrack = (event) => {
      if (videoRef.current && event.streams[0]) {
        videoRef.current.srcObject = event.streams[0];
        videoRef.current.onloadedmetadata = () => {
          setVideoDims({
            width: videoRef.current!.videoWidth,
            height: videoRef.current!.videoHeight
          });
        };
      }
    };

    const startWebRTC = async () => {
      try {
        const offer = await pc.createOffer();
        await pc.setLocalDescription(offer);

        // Dùng protocol hiện tại (http/https) để tránh Mixed Content khi triển khai HTTPS.
        // MediaMTX được proxy qua Nginx tại /whep/<camera-id>/whep.
        // Lưu ý: cần cấu hình MediaMTX path và push stream RTSP vào trước khi WebRTC hoạt động.
        const protocol = window.location.protocol;
        const host = window.location.host;
        const res = await fetch(`${protocol}//${host}/whep/${camera.id}/whep`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/sdp' },
          body: offer.sdp
        });
        
        if (res.ok) {
          const answerSdp = await res.text();
          await pc.setRemoteDescription({ type: 'answer', sdp: answerSdp });
        } else {
          console.warn('Could not connect to WebRTC stream', res.status);
        }
      } catch (err) {
        console.error('WebRTC error', err);
        setError('Không thể kết nối WebRTC. Kiểm tra MediaMTX và camera.');
      }
    };

    startWebRTC();

    return () => {
      if (ws.readyState === WebSocket.OPEN) ws.close();
      pc.close();
    };
  }, [aiRunning, camera.id]);

  return (
    <Card 
      bodyStyle={{ padding: 0 }} 
      className="border-[#303030] overflow-hidden group relative bg-black h-[300px] flex flex-col"
    >
      <div className="relative flex-1 w-full h-full bg-[#0a0a0a]">
        {error && <div className="absolute inset-0 z-50 flex items-center justify-center text-ai-red bg-black/80">{error}</div>}
        
        {aiRunning ? (
          <div className="relative flex items-center justify-center w-full h-full">
            <div className="relative max-h-full max-w-full" style={{ aspectRatio: `${videoDims.width}/${videoDims.height}`, height: '100%' }}>
              <video ref={videoRef} autoPlay playsInline muted className="object-contain w-full h-full" />
              
              <div className="absolute inset-0 pointer-events-none">
                {detections.map((d, idx) => {
                  const [x1, y1, x2, y2] = d.bbox;
                  const left = `${(x1 / videoDims.width) * 100}%`;
                  const top = `${(y1 / videoDims.height) * 100}%`;
                  const width = `${((x2 - x1) / videoDims.width) * 100}%`;
                  const height = `${((y2 - y1) / videoDims.height) * 100}%`;
                  
                  return (
                    <div key={idx} className="absolute border-2 border-ai-cyan bg-ai-cyan/10 pointer-events-none" style={{ left, top, width, height }}>
                      <div className="absolute top-0 left-0 px-1 text-xs text-black whitespace-nowrap -translate-y-full bg-ai-cyan">
                        {d.label} {(d.confidence * 100).toFixed(0)}%
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>
          </div>
        ) : (
          <div className="absolute inset-0 flex items-center justify-center">
            <span className="text-gray-600">{active ? 'Stream Online - Press Play to Start AI' : 'Stream Offline'}</span>
          </div>
        )}

        <div className="absolute top-0 left-0 right-0 flex items-center justify-between p-2 bg-gradient-to-b from-black/80 to-transparent">
          <div className="flex items-center gap-2">
            <Badge status={aiRunning ? "processing" : active ? "success" : "default"} />
            <span className="text-sm font-medium text-white shadow-black drop-shadow-md">
              {camera.name}
            </span>
          </div>
          <span className="px-2 py-0.5 text-xs font-mono text-ai-cyan bg-black/60 rounded">
            {aiRunning ? `${fps} FPS` : '0 FPS'}
          </span>
        </div>

        <div className="absolute bottom-0 left-0 right-0 flex justify-end gap-2 p-2 transition-opacity opacity-0 bg-gradient-to-t from-black/80 to-transparent group-hover:opacity-100">
          <Button
            type="text"
            loading={startingAi}
            icon={aiRunning ? <Pause size={16} /> : <Play size={16} />}
            onClick={toggleAiStream}
            className="text-white hover:text-ai-blue"
          />
          <Button type="text" icon={<Maximize size={16} />} className="text-white hover:text-ai-blue" />
        </div>
      </div>
    </Card>
  );
};

const LiveMonitoringPage: React.FC = () => {
  const [layout, setLayout] = useState<number>(4);
  const [useWebcam, setUseWebcam] = useState<boolean>(false);

  // Fetch cameras
  const { data: camerasResponse, isLoading: camerasLoading, isError: camerasError } = useQuery({
    queryKey: ['cameras'],
    queryFn: async () => {
      const res = await api.get('/cameras?pageSize=12');
      return res.data.data;
    }
  });

  // Safe access: camerasResponse có thể undefined khi React Query chưa fetch xong
  const cameras = (camerasResponse?.items ?? []).filter((camera: { sourceType?: string }) => camera.sourceType !== 'Webcam');

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold text-white">Live Monitoring</h1>
        <div className="flex items-center gap-4">
          <Select 
            value={layout} 
            onChange={setLayout}
            className="w-32"
          >
            <Option value={1}>Single View</Option>
            <Option value={4}>2x2 Grid</Option>
            <Option value={6}>3x2 Grid</Option>
            <Option value={9}>3x3 Grid</Option>
          </Select>
          <Button 
            type={useWebcam ? "primary" : "default"} 
            danger={useWebcam}
            icon={useWebcam ? <VideoOff size={16} /> : <Video size={16} />}
            onClick={() => { unlockAlertSound(); setUseWebcam(!useWebcam); }}
          >
            {useWebcam ? "Stop Webcam" : "Test Webcam"}
          </Button>
          <Button type="primary" icon={<Settings2 size={16} />}>
            AI Overlays
          </Button>
        </div>
      </div>

      {!useWebcam && camerasLoading && <p>Đang tải danh sách camera…</p>}
      {!useWebcam && camerasError && <p>Không tải được danh sách camera. Bạn vẫn có thể chọn Test Webcam.</p>}
      {useWebcam ? (
        <Row>
          <Col span={24} className="flex justify-center">
            <LocalWebcamStream active={useWebcam} onClose={() => setUseWebcam(false)} />
          </Col>
        </Row>
      ) : (
        <Row gutter={[16, 16]}>
          {cameras.slice(0, layout).map((camera: any) => (
            <Col 
              key={camera.id} 
              xs={24} 
              sm={layout === 1 ? 24 : 12} 
              xl={layout === 1 ? 24 : layout === 4 ? 12 : 8}
            >
              <CameraStream camera={camera} active={camera.status === 'Online'} />
            </Col>
          ))}
        </Row>
      )}
    </div>
  );
};

export default LiveMonitoringPage;
