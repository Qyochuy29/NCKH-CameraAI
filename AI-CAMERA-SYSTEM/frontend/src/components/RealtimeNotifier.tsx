import { useCallback, useEffect, useRef } from 'react';
import { App, Button } from 'antd';
import { useNavigate } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { useSignalR } from '../hooks/useSignalR';
import { useAuthStore } from '../store/authStore';
import { AlertRecord, alertLink, alertTime, useRecentAlerts } from '../services/alerts';
import { beepForAlert, unlockAlertSound } from '../services/alertSound';

export const RealtimeNotifier = () => {
  const { connection, isConnected } = useSignalR();
  const { notification, message } = App.useApp();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const userId = useAuthStore(state => state.user?.id);
  const recent = useRecentAlerts();
  const tracker = useRef({ userId, ids: new Set<string>(), initialized: false, watermark: Date.now() });

  useEffect(() => {
    const unlock = () => unlockAlertSound();
    window.addEventListener('pointerdown', unlock, { passive: true });
    window.addEventListener('keydown', unlock);
    return () => { window.removeEventListener('pointerdown', unlock); window.removeEventListener('keydown', unlock); };
  }, []);

  const notify = useCallback((alert: AlertRecord, baseline = false) => {
    if (!userId) return;
    const key = `alert-seen-v1:${userId}`;
    if (tracker.current.userId !== userId || !tracker.current.initialized) {
      let stored: { ids?: string[]; watermark?: number } = {};
      try { stored = JSON.parse(localStorage.getItem(key) || '{}'); } catch { /* Reset invalid state. */ }
      tracker.current = { userId, initialized: true, ids: new Set(stored.ids || []), watermark: stored.watermark || tracker.current.watermark };
    }
    const current = tracker.current;
    if (current.ids.has(alert.id)) return;
    current.ids.add(alert.id);
    const createdAt = new Date(alert.createdAt).getTime();
    const shouldNotify = alert.status === 'Open' && (!baseline || createdAt > current.watermark);
    if (current.ids.size > 300) current.ids.delete(current.ids.values().next().value!);
    localStorage.setItem(key, JSON.stringify({ ids: [...current.ids], watermark: current.watermark }));
    if (!shouldNotify) return;
    notification.open({
      key: alert.id, type: 'warning', placement: 'topRight', duration: 10,
      message: `Phát hiện điện thoại · ${alert.detection?.cameraName || 'Camera'}`,
      description: <div>{alertTime(alert.createdAt)}{alert.detection && <div>Độ tin cậy {(alert.detection.confidence * 100).toFixed(0)}%</div>}</div>,
      btn: <Button type="primary" size="small" onClick={() => { notification.destroy(alert.id); navigate(alertLink(alert.id)); }}>Xem bằng chứng</Button>,
    });
    beepForAlert();
  }, [userId, notification, navigate]);

  useEffect(() => {
    recent.data?.items.slice().reverse().forEach(alert => notify(alert, true));
  }, [recent.data, notify]);

  useEffect(() => {
    if (!connection) return;
    const invalidate = () => {
      void queryClient.invalidateQueries({ queryKey: ['alerts'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
      void queryClient.invalidateQueries({ queryKey: ['detections'] });
    };
    const receive = (alert: AlertRecord) => { notify(alert); invalidate(); };
    const system = (text: string) => { void message.info(text); };
    connection.on('ReceiveAlert', receive); connection.on('AlertUpdated', invalidate); connection.on('SystemNotification', system);
    return () => { connection.off('ReceiveAlert', receive); connection.off('AlertUpdated', invalidate); connection.off('SystemNotification', system); };
  }, [connection, notify, queryClient, message]);

  useEffect(() => { if (isConnected) void queryClient.invalidateQueries({ queryKey: ['alerts'] }); }, [isConnected, queryClient]);
  return null;
};
