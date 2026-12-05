import { useState } from 'react';
import { Alert, Button, Form, Input, Modal, Popconfirm, Select, Space, Table, Tabs, Tag, message } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { isAxiosError } from 'axios';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router-dom';
import { ExamCameraPreview, type PreviewCamera } from '../components/ExamCameraPreview';
import { api } from '../services/api';
import { useAuthStore } from '../store/authStore';

interface Room { id: string; name: string }
interface Invigilator { id: string; fullName: string; username?: string }
interface Camera extends PreviewCamera {
  status: string; lastSeenAt?: string; examRoomId?: string; location?: string; sourceType?: string;
}
interface Session {
  id: string; roomId: string; roomName: string; subject: string; startsAt: string; endsAt: string;
  isActive: boolean; invigilators: Invigilator[]; cameras: Camera[];
}
interface SessionForm {
  roomId: string; subject: string; startsAt: string; endsAt: string; invigilatorIds: string[];
}

const vietnamTime = 'Asia/Ho_Chi_Minh';
const displayTime = new Intl.DateTimeFormat('vi-VN', {
  timeZone: vietnamTime, dateStyle: 'short', timeStyle: 'short',
});
const localInput = new Intl.DateTimeFormat('sv-SE', {
  timeZone: vietnamTime, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit',
});
const inputTime = (value: string) => localInput.format(new Date(value)).replace(' ', 'T');
const today = () => inputTime(new Date().toISOString()).slice(0, 10);
const toOffset = (value: string) => `${value}+07:00`;
const oneDay = 86_400_000;
const errorMessage = (error: unknown) => isAxiosError(error)
  ? error.response?.data?.message || 'Không thể lưu thay đổi. Vui lòng kiểm tra thông tin.'
  : 'Không thể lưu thay đổi.';
const cameraStatus = (status: string) => status === 'Online' ? <Tag color="green">Trực tuyến</Tag>
  : status === 'Maintenance' ? <Tag color="gold">Bảo trì</Tag> : <Tag color="red">Mất kết nối</Tag>;
async function get<T>(path: string, params?: object) {
  return (await api.get<T>(path, { params })).data;
}

export default function ExamWorkspace() {
  const user = useAuthStore(state => state.user);
  const admin = user?.role === 'Admin';
  const [params] = useSearchParams();
  const cameraView = !admin && params.get('view') === 'cameras';
  const queryClient = useQueryClient();
  const [date, setDate] = useState(today);
  const [roomFilter, setRoomFilter] = useState<string>();
  const [preview, setPreview] = useState<PreviewCamera>();
  const [sessionEdit, setSessionEdit] = useState<Session | 'new'>();
  const [roomEdit, setRoomEdit] = useState<Room | 'new'>();
  const [saving, setSaving] = useState(false);
  const [assigning, setAssigning] = useState<string>();
  const [sessionForm] = Form.useForm<SessionForm>();
  const [roomForm] = Form.useForm<{ name: string }>();
  const from = toOffset(`${date}T00:00`);
  const to = new Date(Date.parse(from) + (admin ? 1 : 31) * oneDay).toISOString();

  const sessions = useQuery({
    queryKey: ['exam-sessions', user?.id, admin, date],
    queryFn: () => get<Session[]>(admin ? '/exams/sessions' : '/exams/my-sessions', { from, to }),
    refetchInterval: admin ? 15_000 : 3000,
  });
  const rooms = useQuery({ queryKey: ['exam-rooms', user?.id], queryFn: () => get<Room[]>('/exams/rooms'), enabled: admin });
  const invigilators = useQuery({
    queryKey: ['exam-invigilators', user?.id],
    queryFn: () => get<Invigilator[]>('/exams/invigilators'), enabled: admin, staleTime: 0,
  });
  const cameras = useQuery({
    queryKey: ['exam-cameras', user?.id], queryFn: () => get<Camera[]>('/exams/cameras'),
    enabled: admin, refetchInterval: 5000,
  });
  const roomOptions = (rooms.data || []).map(item => ({ value: item.id, label: item.name }));
  const refreshSessions = () => queryClient.invalidateQueries({ queryKey: ['exam-sessions'] });

  function editSession(session: Session | 'new') {
    sessionForm.setFieldsValue(session === 'new' ? {
      subject: '', roomId: '', startsAt: `${date}T07:30`, endsAt: `${date}T09:00`, invigilatorIds: [],
    } : {
      subject: session.subject, roomId: session.roomId, startsAt: inputTime(session.startsAt),
      endsAt: inputTime(session.endsAt), invigilatorIds: session.invigilators.map(item => item.id),
    });
    setSessionEdit(session);
    void invigilators.refetch();
  }

  async function saveSession(values: SessionForm) {
    if (!sessionEdit) return;
    setSaving(true);
    try {
      const body = { ...values, startsAt: toOffset(values.startsAt), endsAt: toOffset(values.endsAt) };
      if (sessionEdit === 'new') await api.post('/exams/sessions', body);
      else await api.put(`/exams/sessions/${sessionEdit.id}`, body);
      setSessionEdit(undefined);
      await refreshSessions();
      message.success('Đã lưu ca thi.');
    } catch (error) { message.error(errorMessage(error)); }
    finally { setSaving(false); }
  }

  async function deleteSession(id: string) {
    try {
      await api.delete(`/exams/sessions/${id}`);
      await refreshSessions();
      message.success('Đã hủy ca thi.');
    } catch (error) { message.error(errorMessage(error)); }
  }

  async function saveRoom(values: { name: string }) {
    if (!roomEdit) return;
    setSaving(true);
    try {
      if (roomEdit === 'new') await api.post('/exams/rooms', values);
      else await api.put(`/exams/rooms/${roomEdit.id}`, values);
      setRoomEdit(undefined);
      await Promise.all([queryClient.invalidateQueries({ queryKey: ['exam-rooms'] }), refreshSessions()]);
      message.success('Đã lưu phòng thi.');
    } catch (error) { message.error(errorMessage(error)); }
    finally { setSaving(false); }
  }

  async function assignRoom(cameraId: string, roomId?: string) {
    setAssigning(cameraId);
    try {
      await api.put(`/exams/cameras/${cameraId}/room`, { roomId: roomId ?? null });
      await Promise.all([queryClient.invalidateQueries({ queryKey: ['exam-cameras'] }), refreshSessions()]);
    } catch (error) { message.error(errorMessage(error)); }
    finally { setAssigning(undefined); }
  }

  const sessionColumns: ColumnsType<Session> = [
    { title: 'Môn thi', dataIndex: 'subject' },
    { title: 'Phòng', dataIndex: 'roomName' },
    { title: 'Bắt đầu (giờ Việt Nam)', render: (_, item) => displayTime.format(new Date(item.startsAt)) },
    { title: 'Kết thúc (giờ Việt Nam)', render: (_, item) => displayTime.format(new Date(item.endsAt)) },
    { title: 'Trạng thái', render: (_, item) => item.isActive ? <Tag color="green">Đang diễn ra</Tag>
      : Date.parse(item.endsAt) <= Date.now() ? <Tag>Đã kết thúc</Tag> : <Tag color="blue">Sắp tới</Tag> },
  ];
  if (admin) sessionColumns.push(
    { title: 'Giám thị', render: (_, item) => item.invigilators.map(person => person.fullName).join(', ') || 'Chưa phân công' },
    { title: 'Thao tác', render: (_, item) => <Space>
      <Button onClick={() => editSession(item)}>Sửa</Button>
      <Popconfirm title="Hủy ca thi này?" okText="Hủy ca" cancelText="Quay lại" onConfirm={() => deleteSession(item.id)}>
        <Button danger>Hủy ca</Button>
      </Popconfirm>
    </Space> },
  );
  else sessionColumns.push({
    title: 'Camera', render: (_, item) => <Space direction="vertical">
      {item.cameras.length ? item.cameras.map(camera => <Space key={camera.id} wrap>
        <Button disabled={!item.isActive} onClick={() => setPreview(camera)}>{camera.name}</Button>
        {cameraStatus(camera.status)}
      </Space>) : 'Phòng chưa gắn camera'}
    </Space>,
  });

  const schedule = <>
    <Space className="mb-3" wrap>
      {admin && <>
        <label htmlFor="exam-date">Ngày thi</label>
        <Input id="exam-date" type="date" value={date} onChange={event => setDate(event.target.value || today())} />
        <Button type="primary" onClick={() => editSession('new')}>Tạo ca thi</Button>
      </>}
    </Space>
    {sessions.isError && <Alert className="mb-3" showIcon type="error" message="Không tải được lịch thi." />}
    <Table rowKey="id" columns={sessionColumns} dataSource={sessions.data || []} loading={sessions.isLoading}
      scroll={{ x: 'max-content' }} locale={{ emptyText: 'Chưa có ca thi' }} />
  </>;

  return <div className="space-y-4">
    <h1>{admin ? 'Quản lý coi thi' : cameraView ? 'Camera phòng thi' : 'Lịch coi thi của tôi'}</h1>
    {admin ? <Tabs items={[
      { key: 'schedule', label: 'Lịch thi', children: schedule },
      { key: 'rooms', label: 'Phòng thi', children: <>
        <Button type="primary" className="mb-3" onClick={() => {
          roomForm.setFieldsValue({ name: '' });
          setRoomEdit('new');
        }}>Thêm phòng thi</Button>
        {rooms.isError && <Alert showIcon type="error" message="Không tải được phòng thi." />}
        <Table rowKey="id" loading={rooms.isLoading} dataSource={rooms.data || []} columns={[
          { title: 'Phòng thi', dataIndex: 'name' },
          { title: 'Thao tác', render: (_, room) => <Button onClick={() => {
            roomForm.setFieldsValue({ name: room.name });
            setRoomEdit(room);
          }}>Đổi tên</Button> },
        ]} />
      </> },
      { key: 'cameras', label: 'Giám sát camera', children: <>
        <Space className="mb-3" wrap>
          <Select aria-label="Lọc theo phòng thi" style={{ minWidth: 200 }} allowClear placeholder="Tất cả phòng"
            options={roomOptions} value={roomFilter} onChange={setRoomFilter} />
          <Link to="/cameras">Quản lý nguồn camera</Link>
        </Space>
        {cameras.isError && <Alert showIcon type="error" message="Không tải được danh sách camera." />}
        <Table rowKey="id" loading={cameras.isLoading} scroll={{ x: 'max-content' }}
          dataSource={(cameras.data || []).filter(c => !roomFilter || c.examRoomId === roomFilter)} columns={[
            { title: 'Camera', dataIndex: 'name' },
            { title: 'Phòng thi', render: (_, camera) => <Select aria-label={`Phòng thi của ${camera.name}`}
              style={{ minWidth: 160 }} value={camera.examRoomId} options={roomOptions} allowClear
              disabled={camera.sourceType !== 'Rtsp' || !!assigning} loading={assigning === camera.id}
              placeholder="Chưa gắn phòng" onChange={value => assignRoom(camera.id, value)} /> },
            { title: 'Trạng thái', render: (_, camera) => cameraStatus(camera.status) },
            { title: 'Tín hiệu lần cuối', render: (_, camera) => camera.lastSeenAt
              ? displayTime.format(new Date(camera.lastSeenAt)) : 'Chưa nhận tín hiệu' },
            { title: 'Luồng trực tiếp', render: (_, camera) => <Button disabled={camera.sourceType !== 'Rtsp'}
              onClick={() => setPreview(camera)}>Xem camera</Button> },
          ]} />
      </> },
    ]} /> : cameraView ? <>
      {sessions.isError && <Alert type="error" showIcon message="Không tải được camera phòng thi." />}
      <Table rowKey={item => `${item.roomName}-${item.id}`} loading={sessions.isLoading}
        dataSource={(sessions.data || []).filter(item => item.isActive).flatMap(item =>
          item.cameras.map(camera => ({ ...camera, roomName: item.roomName })))}
        locale={{ emptyText: 'Ca đang diễn ra chưa có camera hoặc hiện bạn chưa có ca coi thi.' }}
        columns={[
          { title: 'Phòng thi', dataIndex: 'roomName' },
          { title: 'Camera', dataIndex: 'name' },
          { title: 'Trạng thái', render: (_, camera) => cameraStatus(camera.status) },
          { title: 'Tín hiệu lần cuối', render: (_, camera) => camera.lastSeenAt
            ? displayTime.format(new Date(camera.lastSeenAt)) : 'Chưa nhận tín hiệu' },
          { title: 'Luồng trực tiếp', render: (_, camera) => <Button onClick={() => setPreview(camera)}>Xem camera</Button> },
        ]} />
    </> : schedule}
    {admin && <>
      <Modal title={sessionEdit === 'new' ? 'Tạo ca thi' : 'Sửa ca thi'} open={!!sessionEdit}
        okText="Lưu ca thi" cancelText="Đóng" confirmLoading={saving} onOk={() => sessionForm.submit()}
        onCancel={() => setSessionEdit(undefined)}>
        <Form layout="vertical" form={sessionForm} onFinish={saveSession}>
          <Form.Item name="subject" label="Môn thi" rules={[{ required: true, whitespace: true, max: 160 }]}><Input /></Form.Item>
          <Form.Item name="roomId" label="Phòng thi" rules={[{ required: true }]}>
            <Select options={roomOptions} loading={rooms.isLoading} />
          </Form.Item>
          <Form.Item name="startsAt" label="Bắt đầu (giờ Việt Nam)" rules={[{ required: true }]}><Input type="datetime-local" /></Form.Item>
          <Form.Item name="endsAt" label="Kết thúc (giờ Việt Nam)" rules={[{ required: true }]}><Input type="datetime-local" /></Form.Item>
          <Form.Item name="invigilatorIds" label="Giám thị">
            <Select mode="multiple" loading={invigilators.isFetching} optionFilterProp="label" options={
              (invigilators.data || []).map(item => ({ value: item.id, label: `${item.fullName} (${item.username})` }))
            } />
          </Form.Item>
          {invigilators.isError && <Alert showIcon type="error" message="Không tải được danh sách giám thị." />}
        </Form>
      </Modal>
      <Modal title={roomEdit === 'new' ? 'Thêm phòng thi' : 'Đổi tên phòng thi'} open={!!roomEdit}
        okText="Lưu phòng" cancelText="Đóng" confirmLoading={saving} onOk={() => roomForm.submit()}
        onCancel={() => setRoomEdit(undefined)}>
        <Form layout="vertical" form={roomForm} onFinish={saveRoom}>
          <Form.Item name="name" label="Tên phòng" rules={[{ required: true, whitespace: true, max: 100 }]}><Input /></Form.Item>
        </Form>
      </Modal>
    </>}
    {preview && <ExamCameraPreview key={preview.id} camera={preview} onClose={() => setPreview(undefined)} />}
  </div>;
}
