import axios from 'axios';
import { useAuthStore } from '../store/authStore'; // We will create this

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || '/api';
let refreshing: Promise<string> | null = null;

export const api = axios.create({
  baseURL: API_BASE_URL,
  timeout: 15000,
  headers: {
    'Content-Type': 'application/json',
  },
});

// Request interceptor to attach JWT token
api.interceptors.request.use(
  (config) => {
    const token = useAuthStore.getState().accessToken;
    if (token && config.headers) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
  },
  (error) => Promise.reject(error)
);

// Response interceptor to handle 401s and token refresh logic
api.interceptors.response.use(
  (response) => response,
  async (error) => {
    const originalRequest = error.config;
    
    // If error is 401 and we haven't retried yet
    const isAuthRequest = /\/auth\/(login|refresh)(?:\?|$)/.test(originalRequest?.url ?? '');
    if (error.response?.status === 401 && originalRequest && !isAuthRequest && !originalRequest._retry) {
      originalRequest._retry = true;
      
      try {
        const refreshToken = useAuthStore.getState().refreshToken;
        if (!refreshToken) throw new Error('No refresh token');

        // Polling, profile and evidence requests may expire together. Rotate once.
        if (!refreshing) {
          refreshing = axios.post(`${API_BASE_URL}/auth/refresh`, { refreshToken }).then(response => {
            const { accessToken, refreshToken: newRefresh, user } = response.data.data;
            useAuthStore.getState().setAuth(accessToken, newRefresh, user);
            return accessToken as string;
          }).finally(() => { refreshing = null; });
        }
        const accessToken = await refreshing;

        // Retry the original request with new token
        originalRequest.headers.Authorization = `Bearer ${accessToken}`;
        return api(originalRequest);
        
      } catch (refreshError) {
        // If refresh fails, log out the user
        useAuthStore.getState().logout();
        window.location.href = '/login';
        return Promise.reject(refreshError);
      }
    }
    
    return Promise.reject(error);
  }
);
