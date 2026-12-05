import React, { useState } from 'react';
import { Table, Tag, Button, Space, Modal, Form, Input, Select, message, Popconfirm } from 'antd';
import { Users, UserPlus } from 'lucide-react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuthStore } from '../store/authStore';
import { api } from '../services/api';
import { Loading, ErrorState } from '../components/UIStates';

const UserManagementPage: React.FC = () => {
  const user = useAuthStore(s => s.user);
  const queryClient = useQueryClient();
  const [isAddModalOpen, setIsAddModalOpen] = useState(false);
  const [isRoleModalOpen, setIsRoleModalOpen] = useState(false);
  const [selectedUser, setSelectedUser] = useState<any>(null);
  const [addForm] = Form.useForm();
  const [roleForm] = Form.useForm();
  
  const { data, isLoading, isError } = useQuery({
    queryKey: ['users'],
    queryFn: async () => {
      const res = await api.get('/users?page=1&pageSize=100');
      return res.data.data;
    }
  });

  const handleAdd = async () => {
    try {
      const values = await addForm.validateFields();
      await api.post('/users', values);
      message.success('User added successfully');
      setIsAddModalOpen(false);
      addForm.resetFields();
      queryClient.invalidateQueries({ queryKey: ['users'] });
    } catch (e: any) {
      if (e.response?.data?.message) {
        message.error(e.response.data.message);
      }
    }
  };

  const handleRoleUpdate = async () => {
    try {
      const values = await roleForm.validateFields();
      await api.put(`/users/${selectedUser.id}/role`, { role: values.role });
      message.success('Role updated');
      setIsRoleModalOpen(false);
      queryClient.invalidateQueries({ queryKey: ['users'] });
    } catch (e: any) {
      message.error(e.response?.data?.message || 'Update failed');
    }
  };

  const handleToggleStatus = async (id: string) => {
    try {
      await api.put(`/users/${id}/status`);
      message.success('Status updated');
      queryClient.invalidateQueries({ queryKey: ['users'] });
    } catch (e: any) {
      message.error(e.response?.data?.message || 'Operation failed');
    }
  };

  const handleDelete = async (id: string) => {
    try {
      await api.delete(`/users/${id}`);
      message.success('User deleted');
      queryClient.invalidateQueries({ queryKey: ['users'] });
    } catch (e: any) {
      message.error(e.response?.data?.message || 'Delete failed');
    }
  };

  const columns = [
    { title: 'Full Name', dataIndex: 'fullName', key: 'fullName' },
    { title: 'Username', dataIndex: 'username', key: 'username' },
    { 
      title: 'Role', 
      dataIndex: 'role', 
      key: 'role',
      render: (val: string) => {
        let color = 'blue';
        if (val === 'Admin') color = 'purple';
        if (val === 'Manager') color = 'cyan';
        return <Tag color={color}>{val === 'Invigilator' ? 'Giám thị' : val}</Tag>;
      }
    },
    { 
      title: 'Status', 
      dataIndex: 'status', 
      key: 'status',
      render: (val: string) => <Tag color={val === 'Active' ? 'success' : 'error'}>{val}</Tag>
    },
    {
      title: 'Actions',
      key: 'actions',
      render: (_: unknown, record: any) => (
        <Space>
          <Button 
            type="link" 
            onClick={() => {
              setSelectedUser(record);
              roleForm.setFieldsValue({ role: record.role });
              setIsRoleModalOpen(true);
            }}
          >
            Edit Role
          </Button>
          <Button 
            type="link" 
            danger={record.status === 'Active'} 
            className={record.status !== 'Active' ? 'text-green-500' : ''}
            onClick={() => handleToggleStatus(record.id)}
          >
            {record.status === 'Active' ? 'Suspend' : 'Activate'}
          </Button>
          <Popconfirm title="Delete user?" onConfirm={() => handleDelete(record.id)}>
            <Button type="link" danger>Delete</Button>
          </Popconfirm>
        </Space>
      )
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
          <Users size={24} className="text-white" />
          <h1 className="text-2xl font-bold text-white">User Management</h1>
        </div>
        {user?.role === 'Admin' && (
          <Button type="primary" icon={<UserPlus size={16} />} onClick={() => setIsAddModalOpen(true)}>
            Add User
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
        title="Add New User"
        open={isAddModalOpen}
        onOk={handleAdd}
        onCancel={() => setIsAddModalOpen(false)}
      >
        <Form form={addForm} layout="vertical" className="mt-4">
          <Form.Item name="username" label="Username" rules={[{ required: true }]}>
            <Input />
          </Form.Item>
          <Form.Item name="fullName" label="Full Name" rules={[{ required: true }]}>
            <Input />
          </Form.Item>
          <Form.Item name="password" label="Password" rules={[{ required: true, min: 6 }]}>
            <Input.Password />
          </Form.Item>
          <Form.Item name="role" label="Role" initialValue="Viewer">
            <Select>
              <Select.Option value="Admin">Admin</Select.Option>
              <Select.Option value="Manager">Manager</Select.Option>
              <Select.Option value="Viewer">Viewer</Select.Option>
              <Select.Option value="Invigilator">Giám thị</Select.Option>
            </Select>
          </Form.Item>
        </Form>
      </Modal>

      <Modal
        title={`Edit Role for ${selectedUser?.username}`}
        open={isRoleModalOpen}
        onOk={handleRoleUpdate}
        onCancel={() => setIsRoleModalOpen(false)}
      >
        <Form form={roleForm} layout="vertical" className="mt-4">
          <Form.Item name="role" label="Role" rules={[{ required: true }]}>
            <Select>
              <Select.Option value="Admin">Admin</Select.Option>
              <Select.Option value="Manager">Manager</Select.Option>
              <Select.Option value="Viewer">Viewer</Select.Option>
              <Select.Option value="Invigilator">Giám thị</Select.Option>
            </Select>
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
};

export default UserManagementPage;
