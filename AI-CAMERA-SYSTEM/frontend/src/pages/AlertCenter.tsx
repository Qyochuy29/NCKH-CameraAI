import { useState } from 'react';
import { App, Table, Tag, Button, Modal, Space, Select, Alert, Descriptions, Input, List } from 'antd';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import { api } from '../services/api';
import { useAuthStore } from '../store/authStore';
import { AlertPage, AlertRecord, alertStatus, alertTime } from '../services/alerts';
import AlertEvidence from '../components/AlertEvidence';

export default function AlertCenterPage() {
  const user = useAuthStore(state => state.user);
  const canManage = user?.role === 'Admin' || user?.role === 'Manager';
  const invigilator = user?.role === 'Invigilator';
  const queryClient = useQueryClient();
  const { message, modal } = App.useApp();
  const [params, setParams] = useSearchParams();
  const selectedId = params.get('alertId');
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState<string>();
  const [busy, setBusy] = useState(false);
  const list = useQuery({ queryKey: ['alerts', 'list', user?.id, page, status],
    queryFn: async ({ signal }) => (await api.get('/alerts', { signal, params: { page, pageSize: 10, status } })).data.data as AlertPage,
    refetchInterval: 5000 });
  const detail = useQuery({ queryKey: ['alerts', 'detail', user?.id, selectedId], enabled: !!selectedId,
    queryFn: async ({ signal }) => (await api.get(`/alerts/${selectedId}`, { signal })).data.data as AlertRecord,
    refetchInterval: 5000 });
  const select = (id?: string) => setParams(previous => { const next = new URLSearchParams(previous); if (id) next.set('alertId', id); else next.delete('alertId'); return next; });

  const act = async (id: string, action: 'acknowledge' | 'resolve' | 'dismiss', exam = false) => {
    setBusy(true);
    try {
      await api.put(`/alerts/${id}/${action}`, action === 'resolve' ? {
        resolutionNote: exam ? 'Admin xác nhận vi phạm' : 'Đã xử lý qua trung tâm cảnh báo',
      } : {});
      void message.success(action === 'dismiss' ? 'Đã đánh dấu nhận diện nhầm' : action === 'acknowledge' ? 'Đã xác nhận xem cảnh báo' : 'Đã xử lý cảnh báo');
      await Promise.all([queryClient.invalidateQueries({ queryKey: ['alerts'] }), queryClient.invalidateQueries({ queryKey: ['dashboard'] })]);
    } catch { void message.error('Không cập nhật được cảnh báo. Hãy thử lại.'); }
    finally { setBusy(false); }
  };
  const dismiss = (id: string) => modal.confirm({ title: 'Đánh dấu nhận diện nhầm?', content: 'Ảnh và sự kiện vẫn được giữ lại để kiểm tra.', okText: 'Nhận diện nhầm', cancelText: 'Hủy', onOk: () => act(id, 'dismiss') });
  const review = (alert: AlertRecord, verdict: 'Violation' | 'FalseAlarm') => {
    let note = alert.reviews?.[0]?.note || '';
    modal.confirm({
      title: verdict === 'Violation' ? 'Gửi xác minh có vi phạm' : 'Gửi xác minh báo nhầm',
      content: <Input.TextArea aria-label="Ghi chú xác minh" placeholder="Ghi chú cho Admin (không bắt buộc)"
        defaultValue={note} maxLength={1000} onChange={event => { note = event.target.value; }} />,
      okText: 'Gửi Admin', cancelText: 'Hủy',
      onOk: async () => {
        try {
          await api.put(`/alerts/${alert.id}/review`, { verdict, note });
          await queryClient.invalidateQueries({ queryKey: ['alerts'] });
          void message.success('Đã gửi xác minh cho Admin.');
        } catch {
          void message.error('Không gửi được. Ca có thể đã kết thúc hoặc Admin đã kết luận.');
        }
      },
    });
  };
  const confirmViolation = (alert: AlertRecord) => alert.examRoomName
    ? modal.confirm({ title: 'Xác nhận vi phạm?', okText: 'Xác nhận', cancelText: 'Hủy', onOk: () => act(alert.id, 'resolve', true) })
    : void act(alert.id, 'resolve');
  const actions = (alert: AlertRecord) => <Space wrap>
    {canManage && alert.status === 'Open' && <Button loading={busy} onClick={() => void act(alert.id, 'acknowledge')}>Đã xem</Button>}
    {canManage && ['Open', 'Acknowledged'].includes(alert.status) && <><Button loading={busy} onClick={() => void dismiss(alert.id)}>Nhận diện nhầm</Button><Button type="primary" loading={busy} onClick={() => void confirmViolation(alert)}>{alert.examRoomName ? 'Xác nhận vi phạm' : 'Đã xử lý'}</Button></>}
    {invigilator && ['Open', 'Acknowledged'].includes(alert.status) && <>
      <Button onClick={() => review(alert, 'FalseAlarm')}>Báo nhầm</Button>
      <Button type="primary" onClick={() => review(alert, 'Violation')}>Có vi phạm</Button>
    </>}
  </Space>;
  const detection = detail.data?.detection;
  const duration = detection?.startedAt && detection.lastSeenAt ? Math.max(0, (new Date(detection.lastSeenAt).getTime()-new Date(detection.startedAt).getTime())/1000) : null;
  const statusLabel = (alert: AlertRecord) => alert.examRoomName && alert.status === 'Resolved'
    ? 'Đã xác nhận vi phạm' : alertStatus[alert.status];

  return <div className="space-y-4">
    <div className="flex items-center justify-between"><h1 className="text-2xl font-bold">Trung tâm cảnh báo</h1>
      <Select aria-label="Lọc trạng thái cảnh báo" allowClear placeholder="Tất cả trạng thái" value={status} style={{ width: 210 }} onChange={value => { setStatus(value); setPage(1); }} options={Object.entries(alertStatus).map(([value, label]) => ({ value, label }))} />
    </div>
    <p>Cảnh báo điện thoại được xác nhận sau 2 giây và lưu kèm ảnh. AI hỗ trợ người vận hành kiểm tra; độ tin cậy không phải kết luận vi phạm.</p>
    {list.isError && <Alert type="error" message="Chưa tải được cảnh báo. Hệ thống sẽ tự thử lại." action={<Button onClick={() => void list.refetch()}>Thử lại</Button>} />}
    <Table<AlertRecord> rowKey="id" loading={list.isPending} dataSource={list.data?.items || []} scroll={{ x: 850 }}
      pagination={{ current: page, pageSize: 10, total: list.data?.total || 0, showSizeChanger: false, onChange: setPage }}
      columns={[
        { title: 'Thời gian', dataIndex: 'createdAt', render: alertTime },
        { title: 'Nguồn camera', render: (_, alert) => <>{alert.detection?.cameraName || 'Camera không còn tồn tại'}
          {alert.examRoomName && <div>{alert.examRoomName}</div>}</> },
        { title: 'Độ tin cậy', render: (_, alert) => alert.detection ? `${(alert.detection.confidence*100).toFixed(0)}%` : '—' },
        { title: 'Trạng thái', render: (_, alert) => alert.reviews?.length && ['Open', 'Acknowledged'].includes(alert.status)
          ? <Tag color="blue">Chờ Admin duyệt</Tag>
          : <Tag color={alert.status === 'Open' ? 'gold' : alert.status === 'Resolved' ? 'green' : 'default'}>{statusLabel(alert)}</Tag> },
        { title: 'Thao tác', render: (_, alert) => <Space wrap><Button onClick={() => select(alert.id)}>Xem bằng chứng</Button>{!invigilator && actions(alert)}</Space> },
      ]} />
    <Modal title="Chi tiết cảnh báo điện thoại" open={!!selectedId} onCancel={() => select()} width={900} destroyOnClose footer={detail.data && !detail.isError ? actions(detail.data) : null}>
      {detail.isPending ? <p>Đang tải cảnh báo…</p> : detail.isError ? <Alert type="error" message="Không tải được cảnh báo này." /> : detail.data && <>
        <Descriptions column={2} size="small" items={[
          { key: 'source', label: 'Nguồn', children: detection?.cameraName || '—' },
          ...(detail.data.examRoomName ? [{ key: 'room', label: 'Phòng lúc phát sinh', children: detail.data.examRoomName }] : []),
          { key: 'status', label: 'Trạng thái', children: statusLabel(detail.data) },
          { key: 'time', label: 'Thời gian lưu cảnh báo', children: alertTime(detail.data.createdAt) },
          { key: 'confidence', label: 'Độ tin cậy ảnh', children: detection ? `${(detection.confidence*100).toFixed(1)}%` : '—' },
          { key: 'start', label: 'Bắt đầu nhìn thấy', children: detection?.startedAt ? alertTime(detection.startedAt) : '—' },
          { key: 'snapshot', label: 'Thời điểm chụp ảnh', children: detection ? alertTime(detection.timestamp) : '—' },
          { key: 'duration', label: 'Thời gian quan sát', children: duration !== null ? `${duration.toFixed(1)} giây${detection?.endedAt ? ' · đã kết thúc' : ' · đang theo dõi'}` : '—' },
          { key: 'note', label: 'Ghi chú xử lý', children: detail.data.resolutionNote || '—' },
          ...(detail.data.resolvedAt ? [{
            key: 'resolved', label: 'Người kết luận',
            children: `${detail.data.resolvedBy || '—'} · ${alertTime(detail.data.resolvedAt)}`,
          }] : []),
        ]} />
        {detection ? <AlertEvidence detection={detection} /> : <p>Cảnh báo không có dữ liệu nhận diện.</p>}
        {!!detail.data.reviews?.length && <List className="mt-3" header="Kết quả giám thị gửi" dataSource={detail.data.reviews}
          renderItem={item => <List.Item><List.Item.Meta
            title={`${item.reviewerName} · ${item.verdict === 'Violation' ? 'Có vi phạm' : 'Báo nhầm'}`}
            description={<>{alertTime(item.reviewedAt)}{item.note && <div>{item.note}</div>}</>} /></List.Item>} />}
        <p className="mt-3 text-sm">Ảnh tĩnh ghi lại lúc phát hiện; phiên bản này chưa lưu video.</p>
      </>}
    </Modal>
  </div>;
}
