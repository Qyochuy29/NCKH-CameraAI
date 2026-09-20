import React from 'react';
import { Row, Col, Card, Statistic, List, Tag } from 'antd';
import { Video, AlertTriangle, Activity, Eye } from 'lucide-react';
import ReactECharts from 'echarts-for-react';
import { useQuery } from '@tanstack/react-query';
import { api } from '../services/api';
import { Loading, ErrorState, EmptyState } from '../components/UIStates';

const DashboardPage: React.FC = () => {
  // Fetch dashboard statistics
  const { data: statsData, isLoading, isError } = useQuery({
    queryKey: ['dashboard-stats'],
    queryFn: async () => {
      const res = await api.get('/dashboard/statistics');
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

  if (isLoading) {
    return <Loading />;
  }

  if (isError) {
    return <ErrorState message="Không thể tải dữ liệu" />;
  }

  if (!statsData) {
    return <EmptyState message="Chưa có dữ liệu" />;
  }

  // ECharts Configuration
  const trendChartOptions = {
    backgroundColor: 'transparent',
    tooltip: { trigger: 'axis' },
    xAxis: {
      type: 'category',
      data: statsData.detectionTrend?.map((d: any) => d.date) || [],
      axisLine: { lineStyle: { color: '#444' } },
      axisLabel: { color: '#888' }
    },
    yAxis: {
      type: 'value',
      splitLine: { lineStyle: { color: '#222' } },
      axisLabel: { color: '#888' }
    },
    series: [
      {
        data: statsData.detectionTrend?.map((d: any) => d.count) || [],
        type: 'line',
        smooth: true,
        symbol: 'circle',
        symbolSize: 8,
        itemStyle: { color: '#177ddc' },
        areaStyle: {
          color: {
            type: 'linear', x: 0, y: 0, x2: 0, y2: 1,
            colorStops: [
              { offset: 0, color: 'rgba(23, 125, 220, 0.5)' },
              { offset: 1, color: 'rgba(23, 125, 220, 0.0)' }
            ]
          }
        }
      }
    ]
  };

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold text-white">System Overview</h1>
        <div className="flex items-center gap-2">
          <span className="relative flex w-3 h-3">
            <span className="absolute inline-flex w-full h-full rounded-full opacity-75 animate-ping bg-ai-cyan"></span>
            <span className="relative inline-flex w-3 h-3 rounded-full bg-ai-cyan"></span>
          </span>
          <span className="text-sm text-gray-400">System Active</span>
        </div>
      </div>

      {/* KPI Cards */}
      <Row gutter={[24, 24]}>
        <Col xs={24} sm={12} lg={6}>
          <Card bordered={false} className="border border-[#303030]">
            <Statistic 
              title={<span className="text-gray-400">Total Cameras</span>} 
              value={statsData.totalCameras} 
              prefix={<Video className="mr-2 text-gray-500" size={20} />} 
              valueStyle={{ color: '#fff' }}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card bordered={false} className="border border-[#303030]">
            <Statistic 
              title={<span className="text-gray-400">Online Cameras</span>} 
              value={statsData.onlineCameras} 
              suffix={`/ ${statsData.totalCameras}`}
              prefix={<Activity className="mr-2 text-ai-cyan" size={20} />} 
              valueStyle={{ color: '#13c2c2' }}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card bordered={false} className="border border-[#303030]">
            <Statistic 
              title={<span className="text-gray-400">Detections Today</span>} 
              value={statsData.todayDetections} 
              prefix={<Eye className="mr-2 text-ai-blue" size={20} />} 
              valueStyle={{ color: '#177ddc' }}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card bordered={false} className="border border-[#303030]">
            <Statistic 
              title={<span className="text-gray-400">Active Alerts</span>} 
              value={statsData.activeAlerts} 
              prefix={<AlertTriangle className="mr-2 text-ai-red" size={20} />} 
              valueStyle={{ color: '#d32029' }}
            />
          </Card>
        </Col>
      </Row>

      <Row gutter={[24, 24]}>
        {/* Chart */}
        <Col xs={24} xl={16}>
          <Card 
            title="Detection Trend (Last 7 Days)" 
            bordered={false} 
            className="border border-[#303030] h-full"
          >
            <ReactECharts option={trendChartOptions} style={{ height: '350px' }} />
          </Card>
        </Col>

        {/* Recent Alerts Feed */}
        <Col xs={24} xl={8}>
          <Card 
            title="Recent Critical Alerts" 
            bordered={false} 
            className="border border-[#303030] h-full"
            extra={<a href="/alerts" className="text-ai-blue">View All</a>}
          >
            <List
              itemLayout="horizontal"
              dataSource={statsData.recentAlerts}
              renderItem={(item: any) => (
                <List.Item className="border-b border-[#222] last:border-0">
                  <List.Item.Meta
                    avatar={<AlertTriangle className="mt-1" color={item.severity === 'Critical' ? '#d32029' : '#d87a16'} size={20} />}
                    title={
                      <div className="flex justify-between w-full">
                        <span className="text-white">{item.message}</span>
                        <Tag color={getSeverityColor(item.severity)}>{item.severity}</Tag>
                      </div>
                    }
                    description={
                      <div className="flex justify-between mt-1 text-xs text-gray-500">
                        <span>{item.cameraName}</span>
                        <span>{item.time || item.createdAt}</span>
                      </div>
                    }
                  />
                </List.Item>
              )}
            />
          </Card>
        </Col>
      </Row>
    </div>
  );
};

export default DashboardPage;
