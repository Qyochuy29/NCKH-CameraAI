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
                <Route index element={<DashboardPage />} />
                <Route path="live" element={<LiveMonitoringPage />} />
                <Route path="history" element={<DetectionHistoryPage />} />
                <Route path="alerts" element={<AlertCenterPage />} />
                <Route path="cameras" element={<CameraManagementPage />} />
                <Route path="users" element={<UserManagementPage />} />
                <Route path="settings" element={<SettingsPage />} />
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
