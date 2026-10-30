import { useEffect, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { useAuthStore } from '../store/authStore';

const HUB_URL = `${(import.meta.env.VITE_API_BASE_URL || '/api').replace(/\/$/, '')}/hubs/alerts`;

export const useSignalR = () => {
  const [connection, setConnection] = useState<signalR.HubConnection | null>(null);
  const [isConnected, setIsConnected] = useState(false);
  const accessToken = useAuthStore(state => state.accessToken);

  useEffect(() => {
    if (!accessToken) { setConnection(null); setIsConnected(false); return; }
    let disposed = false;
    let retry: ReturnType<typeof setTimeout> | undefined;
    const hub = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, { accessTokenFactory: () => useAuthStore.getState().accessToken || '' })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();
    setConnection(hub);
    setIsConnected(false);
    const start = async () => {
      if (disposed) return;
      try {
        await hub.start();
        if (disposed) { await hub.stop(); return; }
        setIsConnected(true);
      } catch {
        if (!disposed) retry = setTimeout(start, 5000);
      }
    };
    hub.onreconnecting(() => { if (!disposed) setIsConnected(false); });
    hub.onreconnected(() => { if (!disposed) setIsConnected(true); });
    hub.onclose(() => {
      if (!disposed) { setIsConnected(false); clearTimeout(retry); retry = setTimeout(start, 5000); }
    });
    void start();
    return () => { disposed = true; clearTimeout(retry); void hub.stop(); };
  }, [accessToken]);
  return { connection, isConnected };
};
