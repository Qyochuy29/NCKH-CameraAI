import React, { useState } from 'react';
import { Table, Tag, Modal, DatePicker, Select, Button } from 'antd';
import { Filter, Download } from 'lucide-react';
import { useQuery } from '@tanstack/react-query';
import { format } from 'date-fns';
import { api } from '../services/api';
import { Loading, ErrorState } from '../components/UIStates';
import AlertEvidence from '../components/AlertEvidence';
import type { AlertRecord } from '../services/alerts';

const { RangePicker } = DatePicker;

const DetectionHistoryPage: React.FC = () => {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [evidence, setEvidence] = useState<NonNullable<AlertRecord['detection']>>();
  
  const { data, isLoading, isError } = useQuery({
    queryKey: ['detections', page, pageSize],
    queryFn: async () => {
      const res = await api.get(`/detections?page=${page}&pageSize=${pageSize}`);
      return res.data.data;
    }
  });

  const columns = [
    {
      title: 'Time',
      dataIndex: 'aiDetectedAt',
      key: 'aiDetectedAt',
      render: (val: string) => format(new Date(val), 'MMM dd, yyyy HH:mm:ss'),
      width: 200,
    },
    {
      title: 'Camera',
      dataIndex: 'cameraName',
      key: 'cameraName',
    },
    {
      title: 'Object Detected',
      dataIndex: 'objectType',
      key: 'objectType',
      render: (val: string) => (
        <Tag color="cyan" className="uppercase">{val}</Tag>
      ),
    },
    {
      title: 'AI Confidence',
      dataIndex: 'confidence',
      key: 'confidence',
      render: (val: number) => {
        const percent = (val * 100).toFixed(1);
        const color = val > 0.9 ? '#13c2c2' : val > 0.8 ? '#177ddc' : '#d87a16';
        return <span style={{ color }}>{percent}%</span>;
      },
    },
    {
      title: 'Snapshot',
      dataIndex: 'imageUrl',
      key: 'imageUrl',
      render: (val: string, record: { id: string; cameraId: string; cameraName: string; cameraLocation: string; confidence: number; boundingBox: string; aiDetectedAt: string }) => (
        val ? <Button size="small" onClick={() => setEvidence({ detectionId: record.id, cameraId: record.cameraId,
          cameraName: record.cameraName, cameraLocation: record.cameraLocation, confidence: record.confidence,
          boundingBox: record.boundingBox, timestamp: record.aiDetectedAt, imageUrl: val })}>Xem ảnh</Button> : <span className="text-gray-500">N/A</span>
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
      <Modal title="Ảnh bằng chứng" open={!!evidence} onCancel={() => setEvidence(undefined)} footer={null} width={900} destroyOnClose>
        {evidence && <AlertEvidence detection={evidence} />}
      </Modal>
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold text-white">Detection History</h1>
        <Button icon={<Download size={16} />}>Export CSV</Button>
      </div>

      <div className="p-4 bg-[#141414] rounded-lg border border-[#303030] flex flex-wrap gap-4 items-center">
        <div className="flex items-center gap-2">
          <Filter size={16} className="text-gray-400" />
          <span className="text-gray-400">Filters:</span>
        </div>
        <RangePicker className="bg-[#1d1d1d] border-[#303030]" />
        <Select 
          placeholder="Select Camera" 
          className="w-48"
          allowClear
          options={[
            { value: '1', label: 'Main Lobby' },
            { value: '2', label: 'Corridor A' },
          ]}
        />
        <Button type="primary">Apply Filters</Button>
      </div>

      <Table 
        columns={columns} 
        dataSource={data?.items || []} 
        rowKey="id"
        pagination={{
          current: page,
          pageSize: pageSize,
          total: data?.total || 0,
          showSizeChanger: true,
          onChange: (p, s) => { setPage(p); setPageSize(s); }
        }}
        className="border border-[#303030] rounded-lg"
      />
    </div>
  );
};

export default DetectionHistoryPage;
