import { useQuery } from '@tanstack/react-query';
import { api } from './api';
import { useAuthStore } from '../store/authStore';

export interface AlertRecord {
  id: string;
  createdAt: string;
  severity: string;
  message: string;
  status: 'Open' | 'Acknowledged' | 'Resolved' | 'Dismissed';
  acknowledgedAt?: string;
  resolvedBy?: string;
  resolvedAt?: string;
  resolutionNote?: string;
  examRoomName?: string;
  reviews: {
    reviewerId: string; reviewerName: string; verdict: 'Violation' | 'FalseAlarm'; note?: string; reviewedAt: string;
  }[];
  detection?: {
    detectionId: string; cameraId: string; cameraName: string; cameraLocation: string;
    confidence: number; imageUrl?: string; boundingBox: string; timestamp: string;
    startedAt?: string; lastSeenAt?: string; endedAt?: string;
  };
}
export interface AlertPage { items: AlertRecord[]; total: number; page: number; pageSize: number }
export const alertStatus = { Open: 'Chưa xem', Acknowledged: 'Đã xem', Resolved: 'Đã xử lý', Dismissed: 'Nhận diện nhầm' };
export const alertTime = (value: string) => new Date(value).toLocaleString('vi-VN');
export const alertLink = (id: string) => `/alerts?alertId=${encodeURIComponent(id)}`;
export const useRecentAlerts = () => {
  const userId = useAuthStore(state => state.user?.id);
  return useQuery({
    queryKey: ['alerts', 'recent', userId], enabled: !!userId,
    queryFn: async ({ signal }) => (await api.get('/alerts?page=1&pageSize=100', { signal })).data.data as AlertPage,
    refetchInterval: 5000, refetchIntervalInBackground: true,
  });
};
