import React, { useState } from 'react';
import { Table, Button, Space, Tag, Modal, Form, Input, InputNumber, message, Popconfirm, Spin } from 'antd';
import { Cctv, Plus, Edit, Trash2, Play, Square } from 'lucide-react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../services/api';
import { useAuthStore } from '../store/authStore';
import { Loading, ErrorState } from '../components/UIStates';

const CameraManagementPage: React.FC = () => {
  const [isModalVisible, setIsModalVisible] = useState(false);
  const [form] = Form.useForm();
  const user = useAuthStore(s => s.user);
  const isAdmin = user?.role === 'Admin';

  const queryClient = useQueryClient();
  const [editingId, setEditingId] = useState<string | null>(null);
  const [isValidatingRtsp, setIsValidatingRtsp] = useState(false);

  const { data, isLoading, isError } = useQuery({
    queryKey: ['cameras-admin'],
    queryFn: async () => {
      const res = await api.get('/cameras?pageSize=100');
      return res.data.data;
    },
  });

  const handleAdd = () => {
    setEditingId(null);
    form.resetFields();
    setIsModalVisible(true);
  };

  const handleEdit = (record: any) => {
    setEditingId(record.id);
    form.setFieldsValue(record);
    setIsModalVisible(true);
  };

  const handleDelete = async (id: string) => {
    try {
      await api.delete(`/cameras/${id}`);
      message.success('Camera deleted');
      queryClient.invalidateQueries({ queryKey: ['cameras-admin'] });
      queryClient.invalidateQueries({ queryKey: ['cameras'] });
    } catch (e: any) {
      message.error(e.response?.data?.message || 'Delete failed');
    }
  };

  const handleStartAi = async (id: string) => {
    try {
      await api.post(`/cameras/${id}/start-ai`);
      message.success('AI processing started');
      queryClient.invalidateQueries({ queryKey: ['cameras-admin'] });
    } catch (e: any) {
      message.error(e.response?.data?.message || 'Failed to start AI');
    }
  };

  const handleStopAi = async (id: string) => {
    try {
      await api.post(`/cameras/${id}/stop-ai`);
      message.success('AI processing stopped');
      queryClient.invalidateQueries({ queryKey: ['cameras-admin'] });
    } catch (e: any) {
      message.error(e.response?.data?.message || 'Failed to stop AI');
    }
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      
      // Validate RTSP first
      setIsValidatingRtsp(true);
      try {
        await api.post('/cameras/validate-rtsp', { rtspUrl: values.rtspUrl });
      } catch (e: any) {
        setIsValidatingRtsp(false);
        message.error(e.response?.data?.message || 'Invalid RTSP stream');
        return;
      }
      setIsValidatingRtsp(false);

      if (editingId) {
        await api.put(`/cameras/${editingId}`, values);
        message.success('Camera updated successfully');
      } else {
        await api.post('/cameras', values);
        message.success('Camera added successfully');
      }
      
      setIsModalVisible(false);
      queryClient.invalidateQueries({ queryKey: ['cameras-admin'] });
      queryClient.invalidateQueries({ queryKey: ['cameras'] });
    } catch (e: any) {
      setIsValidatingRtsp(false);
      message.error(e.response?.data?.message || 'Validation failed');
    }
  };

  const columns = [
    { title: 'Name', dataIndex: 'name', key: 'name' },
    { title: 'Location', dataIndex: 'location', key: 'location' },
    { title: 'Nguồn', dataIndex: 'sourceType', render: (value: string) => value === 'Webcam' ? 'Webcam trình duyệt' : 'Camera RTSP' },
    { title: 'RTSP URL', dataIndex: 'rtspUrl', key: 'rtspUrl', render: (val: string) => <span className="font-mono text-xs text-gray-400">{val}</span> },
    { title: 'FPS', dataIndex: 'fps', key: 'fps' },
    { 
      title: 'Status', 
      dataIndex: 'status', 
      key: 'status',
      render: (val: string) => (
        <Tag color={val === 'Online' ? 'success' : 'error'}>{val}</Tag>
      )
    },
    {
      title: 'Actions',
      key: 'actions',
      render: (_: unknown, record: any) => (
        <Space>
          <Button 
            type="text" 
            icon={<Play size={16} />} 
            className="text-green-500" 
            title="Start AI"
            disabled={record.sourceType === 'Webcam'}
            onClick={() => handleStartAi(record.id)} 
          />
          <Button 
            type="text" 
            icon={<Square size={16} />} 
            className="text-yellow-500" 
            title="Stop AI"
            disabled={record.sourceType === 'Webcam'}
            onClick={() => handleStopAi(record.id)} 
          />
          <Button 
            type="text" 
            icon={<Edit size={16} />} 
            disabled={record.sourceType === 'Webcam'}
            className="text-ai-blue" 
            onClick={() => handleEdit(record)} 
          />
          {isAdmin && (
            <Popconfirm title="Delete this camera?" onConfirm={() => handleDelete(record.id)}>
              <Button type="text" danger icon={<Trash2 size={16} />} />
            </Popconfirm>
          )}
        </Space>
      ),
    }
  ];

  if (isLoading) {
    return <Loading />;
  }

  if (isError) {
    return <ErrorState message="Không thể tải dữ liệu" />;
  }


  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3">
          <Cctv size={24} className="text-white" />
          <h1 className="text-2xl font-bold text-white">Camera Management</h1>
        </div>
        {(user?.role === 'Admin' || user?.role === 'Manager') && (
          <Button type="primary" icon={<Plus size={16} />} onClick={handleAdd}>
            Add Camera
          </Button>
        )}
      </div>

      <Table 
        columns={columns} 
        dataSource={data?.items || []} 
        rowKey="id"
        className="border border-[#303030] rounded-lg"
      />

      <Modal
        title={editingId ? "Edit Camera" : "Add New Camera"}
        open={isModalVisible}
        onOk={handleSave}
        onCancel={() => setIsModalVisible(false)}
        okText={isValidatingRtsp ? "Testing..." : "Save"}
        okButtonProps={{ disabled: isValidatingRtsp }}
      >
        <Spin spinning={isValidatingRtsp} tip="Connecting to RTSP stream...">
          <Form form={form} layout="vertical" className="mt-4">
          <Form.Item name="name" label="Camera Name" rules={[{ required: true }]}>
            <Input />
          </Form.Item>
          <Form.Item name="location" label="Location" rules={[{ required: true }]}>
            <Input />
          </Form.Item>
          <Form.Item name="rtspUrl" label="RTSP URL" rules={[{ required: true, type: 'url' }]}>
            <Input placeholder="rtsp://" />
          </Form.Item>
          <Form.Item name="fps" label="FPS Target" initialValue={25}>
            <InputNumber min={1} max={60} className="w-full" />
          </Form.Item>
        </Form>
        </Spin>
      </Modal>
    </div>
  );
};

export default CameraManagementPage;
