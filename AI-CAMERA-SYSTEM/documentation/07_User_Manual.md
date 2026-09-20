# User Manual

Welcome to the AI Camera Monitoring System Dashboard. This manual is designed for Security Operators and System Managers.

## 1. Logging In
Navigate to the web interface. You must log in using your authorized credentials.
- **Admin/Manager Roles**: Full access to settings and camera configuration.
- **Viewer Role**: Read-only access to live streams and alerts.

## 2. Dashboard Overview
Upon login, you will see the **System Overview**:
- **KPI Cards**: A quick glance at online cameras, total detections, and active alerts.
- **Detection Trend**: A 7-day chart showing the volume of phone-usage infractions.
- **Recent Alerts**: A feed of the latest high-priority incidents.

## 3. Live Monitoring
Navigate to the **Live Monitoring** tab on the left sidebar.
- You will see a grid of active RTSP camera feeds.
- The AI automatically draws a red box around detected cell phones and a cyan box around the person holding it.
- **Grid Controls**: Use the dropdown in the top right to switch between 1x1, 2x2, or 3x3 layouts depending on your screen size.

## 4. Handling Alerts (Alert Center)
When the AI detects a violation with high confidence, a popup will appear on your screen accompanied by a warning beep.
1. Click the popup or navigate to the **Alert Center**.
2. Locate the `Open` alert in the table.
3. Click **Acknowledge** to indicate you are investigating the incident.
4. Once resolved (e.g., dispatching a guard or verifying a false positive), click **Resolve**.

## 5. Camera Management (Admins Only)
Navigate to **Cameras**.
- Click **Add Camera** to attach a new RTSP stream.
- Provide the exact `rtsp://` URL provided by your IP Camera hardware.
- The AI engine will automatically pick up the new stream and begin processing within 5 seconds.
