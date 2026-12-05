import React, { useState } from 'react';
import { Layout, Menu, Dropdown, Avatar } from 'antd';
import type { MenuProps } from 'antd';
import { Outlet, useNavigate, useLocation } from 'react-router-dom';
import { 
  LayoutDashboard, 
  Video, 
  History, 
  AlertTriangle, 
  Cctv, 
  CalendarDays,
  Users, 
  Settings,
  LogOut,
  User
  , ChevronRight
} from 'lucide-react';
import { useAuthStore } from '../store/authStore';
import { RealtimeNotifier } from '../components/RealtimeNotifier';
import NotificationBell from '../components/NotificationBell';
import { useQuery } from '@tanstack/react-query';

const { Header, Sider, Content } = Layout;

export const DashboardLayout: React.FC = () => {
  const [collapsed, setCollapsed] = useState(false);
  const navigate = useNavigate();
  const location = useLocation();
  const { user, logout } = useAuthStore();
  const invigilator = user?.role === 'Invigilator';
  const aiHealth = useQuery({
    queryKey: ['ai-health'],
    queryFn: async () => {
      const response = await fetch('/ai/health', { signal: AbortSignal.timeout(5000) });
      if (!response.ok) throw new Error('AI health unavailable');
      return response.json() as Promise<{ webcam_preview: string; event_broker_connected: boolean; device?: string; model?: string }>;
    },
    refetchInterval: 10000,
    retry: false,
    enabled: !invigilator,
  });
  const aiReady = !aiHealth.isError && aiHealth.data?.webcam_preview === 'ready';
  const aiStatus = aiHealth.isPending ? 'Đang kiểm tra AI' : aiReady
    ? `AI sẵn sàng · ${aiHealth.data?.device?.startsWith('cuda') ? 'GPU' : 'CPU'}` : 'Chưa kết nối được AI';

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  const examsItem = { key: '/exams', icon: <CalendarDays size={17} />, label: invigilator ? 'Lịch coi thi của tôi' : 'Quản lý coi thi' };
  const menuItems: MenuProps['items'] = invigilator ? [
    examsItem,
    { key: '/exams?view=cameras', icon: <Video size={17} />, label: 'Camera phòng thi' },
    { key: '/alerts', icon: <AlertTriangle size={17} />, label: 'Trung tâm cảnh báo' },
  ] : [
    { key: '/', icon: <LayoutDashboard size={17} />, label: 'Overview' },
    ...(user?.role === 'Admin' ? [examsItem] : []),
    { key: '/live', icon: <Video size={17} />, label: 'Live monitoring' },
    { key: '/history', icon: <History size={17} />, label: 'Detection history' },
    { key: '/alerts', icon: <AlertTriangle size={17} />, label: 'Alert center' },
    { type: 'divider' } as const,
    { key: '/cameras', icon: <Cctv size={17} />, label: 'Cameras' },
    { key: '/users', icon: <Users size={17} />, label: 'Users' },
    { key: '/settings', icon: <Settings size={17} />, label: 'Settings' },
  ];

  const userMenu: MenuProps = {
    items: [
      { key: 'profile', icon: <User size={16} />, label: 'Profile' },
      { type: 'divider' },
      { key: 'logout', icon: <LogOut size={16} />, label: 'Logout', onClick: handleLogout, danger: true },
    ]
  };

  return (
    <Layout className="app-shell d-flex min-vh-100">
      <RealtimeNotifier />
      <Sider 
        collapsible 
        collapsed={collapsed} 
        onCollapse={(value) => setCollapsed(value)}
        className="app-sidebar"
        width={260}
      >
        <div className="app-brand d-flex align-items-center">
          <img src="/login-logo.png" alt="AI Secure" className="app-brand-logo" />
          {!collapsed && <div><strong>AI Secure</strong><span>camera intelligence</span></div>}
        </div>
        {!collapsed && <div className="sidebar-label">Workspace</div>}
        <div className="sidebar-menu-wrap">
          <Menu
            theme="light"
            mode="inline"
            selectedKeys={[invigilator && location.pathname === '/exams' && location.search === '?view=cameras'
              ? '/exams?view=cameras' : location.pathname]}
            items={menuItems}
            onClick={({ key }) => navigate(key)}
            className="app-menu"
          />
        </div>
        {!collapsed && !invigilator && <div className="sidebar-status">
          <span className={`status-dot ${aiReady ? 'online' : ''}`} />
          <div><strong>{aiStatus}</strong><span>{aiReady ? 'Webcam preview ready' : 'Kiểm tra kết nối máy chủ'}</span></div>
        </div>}
      </Sider>
      
      <Layout className="flex-grow-1">
        <Header className="app-header">
          <div className="header-context">
            <span>Workspace</span><ChevronRight size={14} /><strong>{location.pathname === '/exams'
              ? invigilator && location.search === '?view=cameras' ? 'Camera phòng thi' : examsItem.label
              : location.pathname === '/alerts' ? 'Trung tâm cảnh báo'
              : location.pathname === '/' ? 'Overview' : location.pathname.slice(1).replace('-', ' ')}</strong>
          </div>
          <div className="header-actions">
            {!invigilator && <div className="header-health"><span className={`status-dot ${aiReady ? 'online' : ''}`} /> {aiStatus}</div>}
            <NotificationBell />
            <Dropdown menu={userMenu} placement="bottomRight" arrow>
              <div className="header-user-badge">
                <Avatar size={34} className="user-avatar">{user?.fullName?.charAt(0) || 'A'}</Avatar>
                <div><strong>{user?.fullName || 'Admin User'}</strong><span>{invigilator ? 'Giám thị' : user?.role || 'ADMIN'}</span></div>
              </div>
            </Dropdown>
          </div>
        </Header>
        
        <Content className="app-content container-fluid">
          <Outlet />
        </Content>
      </Layout>
    </Layout>
  );
};
