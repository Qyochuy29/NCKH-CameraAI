import React from 'react';
import { Table, Tag, Button, Modal, Space, message, Badge } from 'antd';
import { ShieldAlert, Info } from 'lucide-react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { format } from 'date-fns';
import { api } from '../services/api';
import { useAuthStore } from '../store/authStore';
import { Loading, ErrorState } from '../components/UIStates';

const AlertCenterPage: React.FC = () => {
  const user = useAuthStore(s => s.user);
  const canManage = user?.role === 'Admin' || user?.role === 'Manager';
  const queryClient = useQueryClient();

  const { data, isLoading, isError } = useQuery({
    queryKey: ['alerts'],
    queryFn: async () => {
      const res = await api.get('/alerts?page=1&pageSize=10');
      return res.data.data;
    }
  });

  const getSeverityColor = (severity: string) => {
    switch (severity.toLowerCase()) {
      case 'critical': return 'red';
      case 'high': return 'orange';
      case 'medium': return 'gold';
      case 'low': return 'blue';
      default: return 'default';
    }
  };

  const getStatusColor = (status: string) => {
    switch (status.toLowerCase()) {
      case 'open': return 'error';
      case 'acknowledged': return 'warning';
      case 'resolved': return 'success';
      case 'dismissed': return 'default';
      default: return 'default';
    }
  };

  const handleAction = (id: string, action: 'acknowledge' | 'resolve') => {
    if (!canManage) return message.error('Insufficient permissions');
    Modal.confirm({
      title: `Confirm ${action}`,
      content: `Are you sure you want to ${action} this alert?`,
      onOk: async () => {
        try {
          await api.put(`/alerts/${id}/${action}`, action === 'resolve' ? { resolutionNote: 'Resolved via dashboard' } : {});
          message.success(`Alert ${action}d successfully`);
          queryClient.invalidateQueries({ queryKey: ['alerts'] });
          queryClient.invalidateQueries({ queryKey: ['dashboard'] });
        } catch (e) {
          message.error(`Failed to ${action} alert`);
        }
      },
      okButtonProps: { type: 'primary', danger: action === 'resolve' }
    });
  };

  const columns = [
    {
      title: 'Time',
      dataIndex: 'createdAt',
      key: 'createdAt',
      render: (val: string) => format(new Date(val), 'MMM dd, yyyy HH:mm'),
    },
    {
      title: 'Severity',
      dataIndex: 'severity',
      key: 'severity',
      render: (val: string) => <Tag color={getSeverityColor(val)}>{val}</Tag>,
    },
    {
      title: 'Message',
      dataIndex: 'message',
      key: 'message',
    },
    {
      title: 'Status',
      dataIndex: 'status',
      key: 'status',
      render: (val: string) => <Badge status={getStatusColor(val) as any} text={val} />,
    },
    {
      title: 'Actions',
      key: 'actions',
      render: (_: any, record: any) => (
        <Space>
          <Button size="small" icon={<Info size={14} />}>Details</Button>
          {canManage && record.status === 'Open' && (
            <Button size="small" onClick={() => handleAction(record.id, 'acknowledge')}>Ack</Button>
          )}
          {canManage && (record.status === 'Open' || record.status === 'Acknowledged') && (
            <Button size="small" type="primary" onClick={() => handleAction(record.id, 'resolve')}>Resolve</Button>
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
        <h1 className="text-2xl font-bold text-white">Alert Center</h1>
        <Button danger icon={<ShieldAlert size={16} />}>Mass Acknowledge</Button>
      </div>
      <Table 
        columns={columns} 
        dataSource={data?.items || []} 
        rowKey="id"
        className="border border-[#303030] rounded-lg"
      />
    </div>
  );
};

export default AlertCenterPage;
