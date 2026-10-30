# Use a laptop webcam over the local network

Confirmed phone alerts now save snapshots and appear in the notification bell
and Alert center. See [phone alert setup and verification](PHONE_ALERTS.md).

The PC performs inference; the browser on the laptop captures its own webcam.
The PC does not need a webcam. Keep both computers on the same local network.

## Current addresses

- HTTPS application: https://192.168.1.185:3443
- Local CA download: http://192.168.1.185:3080/ai-camera-root-ca.crt

## One-time setup on a Windows laptop

1. Download `ai-camera-root-ca.crt` using the download link above.
2. Open the certificate and select **Install Certificate**.
3. Select **Current User**, then **Place all certificates in the following store**.
4. Select **Trusted Root Certification Authorities**, then finish the wizard.
   The certificate is named `AI Camera Local Development CA`.
5. Open the HTTPS application in Chrome or Edge. It should have no certificate warning.
6. Log in, open live monitoring, select the laptop webcam preview, and allow camera access.

The current application seeds the local account `admin` / `admin`. Use the
changed password if it has already been updated.

CA SHA256 certificate fingerprint:
`ed7cac7df13954b1de476e8722e5ec5f1b72cc816d94335b2f6a3a920844d0bf`

Only the public CA certificate is served on port 3080. The private CA/server
keys remain under `tmp/native/lan-tls`, outside the public directory and Git.
When the development certificate is no longer needed, it can be removed from
the laptop's Current User trusted root certificate store.

## PC startup

From `AI-CAMERA-SYSTEM`, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\start-lan.ps1 -Address 192.168.1.185
```

The script starts missing native services and adds HTTPS on port 3443. The
certificate bootstrap server uses port 3080. A Windows firewall rule named
`AI-Camera-LAN-Webcam` permits those ports from the local subnet. If the PC's
LAN IP changes, update the address, restart only the LAN frontend/bootstrap
processes, and update that firewall rule's local address. The CA remains the
same, so its certificate need not be imported again on the laptop.

Verified on the PC: certificate trust and IP matching, HTTPS login, backend/AI
proxy requests, authenticated secure websocket with actual YOLO inference on
a synthetic image, and public certificate download. Requests for private key
paths return HTTP 404. Access and physical webcam capture from the laptop
still require the laptop-side steps above.
