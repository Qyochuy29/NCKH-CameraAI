import { useState } from 'react';
import { Badge, Button, Empty, Popover, Tooltip } from 'antd';
import { Bell, Volume2, VolumeX } from 'lucide-react';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { api } from '../services/api';
import { alertLink, alertStatus, alertTime, useRecentAlerts } from '../services/alerts';
import { unlockAlertSound } from '../services/alertSound';
import { useAuthStore } from '../store/authStore';

export default function NotificationBell() {
  const navigate = useNavigate();
  const userId = useAuthStore(state => state.user?.id);
  const [open, setOpen] = useState(false);
  const [muted, setMuted] = useState(() => localStorage.getItem('alert-sound-muted') === 'true');
  const recent = useRecentAlerts();
  const unread = useQuery({ queryKey: ['alerts', 'unread', userId], enabled: !!userId,
    queryFn: async () => (await api.get('/alerts?status=Open&pageSize=1')).data.data.total as number,
    refetchInterval: 5000 });
  const go = (path: string) => { setOpen(false); navigate(path); };
  return <Popover placement="bottomRight" trigger="click" open={open} onOpenChange={setOpen} title="Thông báo điện thoại"
    content={<div style={{ width: 350, maxWidth: '80vw' }}>
      <div style={{ maxHeight: 350, overflowY: 'auto' }}>
        {recent.isError ? <p>Chưa tải được thông báo. Hệ thống sẽ tự thử lại.</p> : recent.isPending ? <p>Đang tải thông báo…</p> : !recent.data?.items.length ? <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Chưa có cảnh báo" /> : recent.data.items.slice(0, 8).map(alert =>
          <button key={alert.id} onClick={() => go(alertLink(alert.id))} style={{ display: 'block', textAlign: 'left', width: '100%', padding: 10, border: 0, borderBottom: '1px solid #eee', background: alert.status === 'Open' ? '#fffbe6' : 'white', cursor: 'pointer' }}>
            <strong>{alert.detection?.cameraName || 'Camera'}</strong><div>{alertTime(alert.createdAt)}</div><small>{alertStatus[alert.status]}</small>
          </button>)}
      </div>
      <div style={{ display: 'flex', justifyContent: 'space-between', marginTop: 10 }}>
        <Button onClick={() => go('/alerts')}>Tất cả cảnh báo</Button>
        <Tooltip title={muted ? 'Bật âm cảnh báo' : 'Tắt âm cảnh báo'}><Button aria-label={muted ? 'Bật âm cảnh báo' : 'Tắt âm cảnh báo'} icon={muted ? <VolumeX size={16} /> : <Volume2 size={16} />} onClick={() => {
          const next = !muted; setMuted(next); localStorage.setItem('alert-sound-muted', String(next)); if (!next) unlockAlertSound();
        }} /></Tooltip>
      </div>
      <small>Âm thanh hoạt động sau khi bạn tương tác với trang.</small>
    </div>}>
    <button className="header-icon" aria-label={`Thông báo: ${unread.data || 0} chưa xem`}><Badge count={unread.data || 0} size="small"><Bell size={17} /></Badge></button>
  </Popover>;
}
