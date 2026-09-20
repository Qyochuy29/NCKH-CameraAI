import { useEffect, useRef, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { useAuthStore } from '../store/authStore';

const HUB_URL = import.meta.env.VITE_API_BASE_URL 
  ? `${import.meta.env.VITE_API_BASE_URL}/hubs/alerts` 
  : '/api/hubs/alerts';

export const useSignalR = () => {
  const [connection, setConnection] = useState<signalR.HubConnection | null>(null);
  const [isConnected, setIsConnected] = useState(false);
  const accessToken = useAuthStore((state) => state.accessToken);
  const isConnectingRef = useRef(false);

  useEffect(() => {
    // Only connect if we have a token and aren't already connecting/connected
    if (!accessToken || connection || isConnectingRef.current) return;

    isConnectingRef.current = true;

    const newConnection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, {
        accessTokenFactory: () => accessToken,
        skipNegotiation: false,
        transport: signalR.HttpTransportType.WebSockets
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000]) // Retry logic
      .build();

    newConnection.onreconnecting((error) => {
      console.warn('SignalR reconnecting...', error);
      setIsConnected(false);
    });

    newConnection.onreconnected((connectionId) => {
      console.log('SignalR reconnected. ID:', connectionId);
      setIsConnected(true);
    });

    const startConnection = async () => {
      try {
        await newConnection.start();
        console.log('SignalR connected.');
        setConnection(newConnection);
        setIsConnected(true);
      } catch (err) {
        console.error('SignalR Connection Error: ', err);
        // Retry connection after 5 seconds if initial fails
        setTimeout(startConnection, 5000);
      } finally {
        isConnectingRef.current = false;
      }
    };

    startConnection();

    // Cleanup on unmount or token change
    return () => {
      if (newConnection.state !== signalR.HubConnectionState.Disconnected) {
        newConnection.stop();
      }
    };
  }, [accessToken, connection]);

  return { connection, isConnected };
};
