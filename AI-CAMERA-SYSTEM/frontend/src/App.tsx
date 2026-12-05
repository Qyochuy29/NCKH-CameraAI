import React from 'react';
import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { ConfigProvider, App as AntApp } from 'antd';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { antThemeConfig } from './theme/config';
import { useAuthStore } from './store/authStore';

import { DashboardLayout } from './layouts/DashboardLayout';

// Pages (to be implemented)
import LoginPage from './pages/Login';
import DashboardPage from './pages/Dashboard';
import LiveMonitoringPage from './pages/LiveMonitoring';
import DetectionHistoryPage from './pages/DetectionHistory';
import AlertCenterPage from './pages/AlertCenter';
import CameraManagementPage from './pages/CameraManagement';
import UserManagementPage from './pages/UserManagement';
import SettingsPage from './pages/Settings';
import ExamWorkspace from './pages/ExamWorkspace';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
      retry: 1,
    },
  },
});

// Guarded route wrapper
const ProtectedRoute = ({ children }: { children: React.ReactNode }) => {
  const isAuthenticated = useAuthStore((state) => state.isAuthenticated);
  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }
  return <>{children}</>;
};

function WorkspaceRoute({ children, exams = false, allowInvigilator = false }:
  { children: React.ReactNode; exams?: boolean; allowInvigilator?: boolean }) {
  const role = useAuthStore(state => state.user?.role);
  if (exams) return role === 'Admin' || role === 'Invigilator' ? children : <Navigate to="/" replace />;
  return role === 'Invigilator' && !allowInvigilator ? <Navigate to="/exams" replace /> : children;
}

function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <ConfigProvider theme={antThemeConfig}>
        {/* AntApp provides context for notification, message, modal hooks */}
        <AntApp> 
          <BrowserRouter>
            <Routes>
              {/* Public Route */}
              <Route path="/login" element={<LoginPage />} />

              {/* Protected Routes */}
              <Route path="/" element={<ProtectedRoute><DashboardLayout /></ProtectedRoute>}>
                <Route index element={<WorkspaceRoute><DashboardPage /></WorkspaceRoute>} />
                <Route path="exams" element={<WorkspaceRoute exams><ExamWorkspace /></WorkspaceRoute>} />
                <Route path="live" element={<WorkspaceRoute><LiveMonitoringPage /></WorkspaceRoute>} />
                <Route path="history" element={<WorkspaceRoute><DetectionHistoryPage /></WorkspaceRoute>} />
                <Route path="alerts" element={<WorkspaceRoute allowInvigilator><AlertCenterPage /></WorkspaceRoute>} />
                <Route path="cameras" element={<WorkspaceRoute><CameraManagementPage /></WorkspaceRoute>} />
                <Route path="users" element={<WorkspaceRoute><UserManagementPage /></WorkspaceRoute>} />
                <Route path="settings" element={<WorkspaceRoute><SettingsPage /></WorkspaceRoute>} />
              </Route>

              {/* Fallback */}
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </BrowserRouter>
        </AntApp>
      </ConfigProvider>
    </QueryClientProvider>
  );
}

export default App;
