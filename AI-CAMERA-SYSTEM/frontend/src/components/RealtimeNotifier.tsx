import React, { useEffect } from 'react';
import { App } from 'antd';
import { useSignalR } from '../hooks/useSignalR';

// Matches the DTOs from the backend
interface DetectionDto {
  id: string;
  eventId: string;
  cameraName?: string;
  cameraLocation: string;
  objectType: string;
  confidence: number;
  aiDetectedAt: string;
  rabbitPublishedAt: string;
  backendReceivedAt: string;
  dbSavedAt: string;
  signalRSentAt: string;
}

interface AlertDto {
  id: string;
  severity: string;
  message: string;
  detection: DetectionDto;
}

export const RealtimeNotifier: React.FC = () => {
  const { connection, isConnected } = useSignalR();
  const { notification, message } = App.useApp();

  useEffect(() => {
    if (!connection || !isConnected) return;

    // Listen for new high-priority alerts
    const handleAlert = (alert: AlertDto) => {
      const isCritical = alert.severity === 'Critical';
      
      notification.open({
        message: `${alert.severity} Alert: ${alert.detection?.cameraName || 'Unknown Camera'}`,
        description: alert.message,
        type: isCritical ? 'error' : 'warning',
        duration: isCritical ? 0 : 5, // Critical alerts stay open until dismissed
        placement: 'topRight',
        className: isCritical ? 'border-l-4 border-ai-red bg-[#1a0a0a]' : 'border-l-4 border-ai-orange bg-[#1a140a]',
      });
      
      // Play a sound for critical alerts
      if (isCritical) {
        try {
          // Using a valid online beep sound instead of broken base64
          const audio = new Audio('https://actions.google.com/sounds/v1/alarms/beep_short.ogg');
          audio.play().catch(() => console.log('Audio playback blocked by browser policy'));
        } catch {}
      }
    };

    // Listen for raw detections (could be used to update live stats without popups)
    const handleDetection = (detection: DetectionDto) => {
      // Calculate End-to-End Latency
      const frontendReceivedAt = Date.now();
      const aiTime = new Date(detection.aiDetectedAt).getTime();
      const backendTime = new Date(detection.backendReceivedAt).getTime();
      const dbTime = new Date(detection.dbSavedAt).getTime();
      const signalRTime = new Date(detection.signalRSentAt).getTime();

      const aiToBackend = backendTime - aiTime;
      const backendToDb = dbTime - backendTime;
      const backendToFrontend = frontendReceivedAt - signalRTime;
      const total = frontendReceivedAt - aiTime;

      console.group(`[Latency] camera=${detection.cameraName}`);
      console.log(`event_id=${detection.eventId}`);
      console.log(`ai_to_backend=${aiToBackend}ms`);
      console.log(`backend_to_db=${backendToDb}ms`);
      console.log(`backend_to_frontend=${backendToFrontend}ms`);
      console.log(`total=${total}ms`);
      console.groupEnd();
    };

    // Listen for generic system notifications
    const handleSystemNotification = (msg: string) => {
      message.info(msg);
    };

    connection.on('ReceiveAlert', handleAlert);
    connection.on('ReceiveDetection', handleDetection);
    connection.on('SystemNotification', handleSystemNotification);

    return () => {
      connection.off('ReceiveAlert', handleAlert);
      connection.off('ReceiveDetection', handleDetection);
      connection.off('SystemNotification', handleSystemNotification);
    };
  }, [connection, isConnected, notification, message]);

  // This component doesn't render anything visible directly
  return null;
};
