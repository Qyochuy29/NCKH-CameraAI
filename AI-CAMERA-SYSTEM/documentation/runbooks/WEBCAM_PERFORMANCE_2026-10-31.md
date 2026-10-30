# Webcam phone detection and performance check

Measured on 2026-10-31 using the running HTTPS site at
`https://192.168.1.185:3443`, authenticated websocket, YOLOv8n and CPU inference.

## Detection result and limits

The webcam inference path can return `cell phone` detections. Five images
containing annotated phones from the public COCO128 reference set were sent
through the real websocket using the browser's resize limits and JPEG quality.
One of those five images produced a phone detection, at confidence 0.3108.
Its predicted box overlaps a labelled phone with IoU 0.7322. This is a small
functional check, not an accuracy evaluation. Recognition was not consistent
across these examples, particularly for small or obscured phones.

Reference source: https://docs.ultralytics.com/datasets/detect/coco128/

The successful image (`000000000395.jpg`) was then repeated for 5 warmup and
60 timed frames. All 60 timed repetitions returned the same phone detection.
Those are repeated frames of one image, not 60 independent accuracy samples.

The PC has no physical webcam. At the time of this measurement, no live laptop
webcam session had reconnected after the instrumentation update. The actual
laptop webcam and Wi-Fi measurements remain pending. The laptop reports that
AI is unavailable, while PC-side HTTPS health, login and inference checks pass.
The exact laptop URL/error is needed to diagnose that difference.

## Measured frame timings

Input: 596 x 540 pixels, JPEG quality 75, one client; warmup excluded.
The benchmark client ran on the same PC as the server, using its LAN address.

| Stage | Mean | P95 |
| --- | ---: | ---: |
| JPEG/base64 encoding in benchmark client | 0.971 ms | 1.063 ms |
| Server image decode | 1.083 ms | 1.214 ms |
| Waiting for inference lock | 0.005 ms | 0.007 ms |
| Inference wall time | 64.714 ms | 70.839 ms |
| Server postprocessing | 0.374 ms | 0.487 ms |
| Total server processing before send | 66.176 ms | 72.662 ms |
| Websocket round trip | 72.209 ms | 79.012 ms |
| Round trip minus server time | 6.033 ms | 6.719 ms |

The last row includes the HTTPS proxy, scheduling, result handling and transport;
it is not a one-way network measurement and does not measure laptop Wi-Fi.
The encoding result uses OpenCV on the PC, not Canvas on the laptop.

JPEG size: 46,018 bytes. Text websocket payload including data-URL prefix:
61,383 bytes (about 59.9 KiB). Base64 increases image transfer size.

The current browser waits 100 ms after each result before sending another frame:

`estimated FPS = 1000 / (0.971 + 72.209 + 100) = 5.774`

`estimated upload payload = 61,383 * 8 * 5.774 / 1,000,000 = 2.836 Mbps`

These estimates use the reference JPEG and local timings. Browser encoding,
Wi-Fi, image complexity, timer scheduling and other clients change the result.
They exclude TLS/websocket protocol overhead, video capture buffering and UI render time.

## Backend data loading

Ten requests per endpoint after one warmup, through HTTPS, from the same PC.
The database was newly initialized with little application data; these are not
large-dataset or concurrent-load results.

| Endpoint | Mean | P95 |
| --- | ---: | ---: |
| Cameras | 4.599 ms | 5.067 ms |
| Detection history | 4.482 ms | 5.056 ms |
| Alerts | 4.812 ms | 5.330 ms |
| Dashboard statistics | 6.469 ms | 7.081 ms |

## Live laptop measurement

The webcam panel now displays a rolling average over up to 30 frames: encoding,
server decode, queue wait, inference, round trip, observed frame interval and
estimated upload payload rate. Round-trip residual is labelled as an estimate.

Administrators/managers can inspect numeric session summaries at
`GET /ai/api/v1/streams/webcam/metrics` using a bearer token. Server state retains
at most 20 sessions, with up to 120 samples per session. Benchmark sessions are
tagged separately. No webcam images or tokens are retained in telemetry.

Raw local benchmark results are in `tmp/ai-benchmark/phone-benchmark.json` and
`tmp/ai-benchmark/api-benchmark.json` (ignored by Git).

To reproduce from `ai-service`, set `WEBCAM_TEST_USERNAME` and
`WEBCAM_TEST_PASSWORD`, then run:

```powershell
.\.venv\Scripts\python.exe benchmark_phone.py --ca ../tmp/native/lan-tls/public/ai-camera-root-ca.crt --dataset ../tmp/ai-benchmark/coco128 --output ../tmp/ai-benchmark/phone-benchmark.json
```

Validation: three AI tests pass, including phone result formatting, timing fields,
authenticated telemetry, duplicate client timing acknowledgements, and HTTPS fallback
authentication/session isolation. Frontend
type checking and production build pass.

## HTTPS fallback added during laptop troubleshooting

The frontend now switches to authenticated HTTPS frame requests if the webcam
websocket fails or its initial handshake takes more than 5 seconds. Both
transports share the same decoder, resize limits, model and inference lock.
The endpoint is `POST /ai/api/v1/streams/webcam/frame`. Preview frames are not
written to History/Alerts. Numeric session telemetry distinguishes `https`
from `websocket`; sessions cannot be reused by another authenticated user.

Verified in a separate headless Chrome profile with a simulated webcam:
the webcam websocket was deliberately routed to a failing URL (HTTP 403
handshake). The browser automatically switched to HTTPS and reached
`AI đang nhận diện`, with no webcam-panel error. This is a browser integration
test, not a measurement from the user's physical laptop webcam.

A repeated public reference image produced phone detections on 20/20 timed
HTTPS frames after five warmups. Mean HTTPS response was 81.81 ms and P95 was
101.27 ms. These are repeated frames from the same positive image, measured
on the PC; they do not establish accuracy or laptop Wi-Fi performance.
