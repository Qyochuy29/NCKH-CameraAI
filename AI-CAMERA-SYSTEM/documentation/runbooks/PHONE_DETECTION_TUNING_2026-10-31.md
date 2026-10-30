# Phone detection tuning on 2026-10-31

The running native AI service now uses YOLOv8m on RTX 3060 (`cuda:0`), FP16,
inference size 768, phone confidence threshold 0.35 and person threshold 0.45.
The web header reports GPU from the actual health response.

## User-visible changes

- Larger detector replaces YOLOv8n, which frequently missed phones beside people.
- Person/phone thresholds from configuration are passed to the actual detector.
  The candidate threshold no longer prevents a lower class-specific threshold
  from reaching the class filter.
- Webcam uploads retain up to 1280 x 720 pixels, JPEG quality 85 (previously
  960 x 540 and quality 75).
- Frame scheduling targets 10 AI frames/second with one request in flight;
  the previous unconditional 100 ms wait after each result was removed.
- Phone boxes are yellow and appear above cyan person boxes.
- Model fusion and warmup run before the AI reports ready.
- Both HTTPS fallback and websocket preview use the same model and settings.

## Measured results

The actual laptop baseline session before tuning reported 5.924 AI fps,
41.280 ms mean inference, 50.147 ms mean round trip and 11.111 ms mean browser
encoding over its latest 120 frames. Its P95 round trip was 56.355 ms.
Phone-frame counters alone do not establish accuracy because there is no
labelled record of when the user held a phone in view.

Model comparison used the same 30 public reference images (5 with phone labels,
25 without; 8 labelled phone objects total), resize limit 1280 x 720 and JPEG
quality 85. Predicted phone boxes were matched greedily to ground truth at
IoU >= 0.5. This is a small functional comparison using COCO training images,
not a held-out or real webcam accuracy evaluation.

| Model/runtime | Size | Phone threshold | Matched phones | Unmatched predicted boxes | Missed phones | Mean inference |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| YOLOv8n CPU | 768 | .20 | 1 | 0 | 7 | 56.95 ms |
| YOLOv8s GPU | 768 | .20 | 3 | 2 | 5 | 22.49 ms |
| YOLOv8m CPU | 768 | .20 | 5 | 1 | 3 | 309.62 ms |
| YOLOv8m GPU | 768 | .35 | 5 | 0 | 3 | 28.74 ms |
| YOLOv8m GPU | 960 | .35 | 4 | 0 | 4 | 31.29 ms |

Size 768 was chosen because it performed better than 960 in this small check.
Adding person-region crops with YOLOv8s did not improve matched phones and
increased false detections and processing time; it is not enabled in production.

Through the deployed authenticated HTTPS/websocket path, the updated image scan
returned phones in 4/5 positive images. On 60 repeated frames of one positive
image (640 x 491), after 5 warmups, mean inference was 15.848 ms and mean round
trip was 27.997 ms (P95 28.697 ms). The client ran on the PC; these round trips
do not measure laptop Wi-Fi. Repeated-frame detections are not independent
accuracy samples. The new browser target is 10 fps; actual laptop fps still
depends on image encoding and network conditions.

## GPU runtime and machine-specific driver handling

The CPU environment `.venv` is retained. A separate `.venv-gpu` contains PyTorch
2.5.1+cu124, torchvision 0.20.1+cu124, and the common runtime/dev requirements.
`pip check` passed. The reproducible package list is `requirements-gpu.txt`.

Windows reports driver 595.71 and RTX 3060, but its normal System32 CUDA loader
is absent. A signed installed `nvcuda_loader64.dll` from DriverStore was copied
to `tmp/native/cuda-driver/nvcuda.dll` and loaded only inside the AI process.
The launcher sets `AI_CUDA_DRIVER_DLL` when that private copy exists. No Windows
driver files or registry entries were modified, and the PC was not restarted.

This does not repair the NVIDIA installation: a general CUDA matrix multiply
failed at cuBLAS initialization in diagnostics. Standard CPU model fusion before
moving YOLOv8m to GPU avoids that startup operation. GPU allocation, addition,
convolution, the full fused YOLOv8m model and both application preview transports
were verified. Other CUDA applications or model architectures are not validated
with this workaround and may require a proper driver repair later.

## Startup and rollback

Use `scripts/start-native.ps1` or `scripts/start-lan.ps1`; the launcher selects
`.venv-gpu` when root `.env` specifies `YOLO_DEVICE=cuda:0`, maps the configured
model filename to local weights, and passes class thresholds and image size.

The previous complete local configuration is saved privately at
`tmp/native/before-gpu-tuning.env` (contains credentials; excluded from Git and
not served by the certificate HTTP server). To return to CPU, set the root
`.env` device to `cpu` and model to `/app/weights/yolov8n.pt`, then restart only
the AI process via the native launcher. The PC and databases need not restart.

Raw comparison files are under `tmp/ai-benchmark`: `nano-before.json`,
`models-gpu.json`, `medium-gpu-threshold.json`, `phone-benchmark-gpu.json`, and
the anonymized numeric live-session snapshots.

Validation: four tests pass in both Python environments, including detection of
a low-confidence phone alongside a person with independent class thresholds;
frontend production build passes. Staging verified simultaneous person/phone
detections through both HTTPS and websocket before deployment. Deployed health
reports `yolov8m.pt`, `cuda:0`, threshold .35, webcam ready and broker connected.

## Confirmation from the actual laptop after deployment

The user confirmed that the updated service detects a phone while a person
remains in the frame. A new live websocket session contained 537 frames over
57.755 seconds, with observed throughput 9.298 AI fps. Its latest 120 frames
reported the following browser and server measurements:

| Metric | Before tuning | After tuning |
| --- | ---: | ---: |
| Observed session AI fps | 5.924 | 9.298 |
| Mean server inference | 41.280 ms | 12.390 ms |
| P95 server inference | 45.978 ms | 13.117 ms |
| Mean browser round trip | 50.147 ms | 25.225 ms |
| P95 browser round trip | 56.355 ms | 31.895 ms |
| Mean browser JPEG encoding | 11.111 ms | 15.782 ms |
| Mean image decode | 1.704 ms | 3.144 ms |
| Mean inference queue wait | 0.014 ms | 0.012 ms |
| Mean total server processing | 43.191 ms | 16.101 ms |

The higher-quality images increase JPEG encoding/decode cost and transfer
size; GPU inference more than offsets that extra work here. Mean payload was
81,957.6 bytes/frame, and mean frame interval was 108.366 ms, giving an
estimated payload upload rate of 6.05 Mbps before protocol overhead.
These are two live sessions with different content, not a controlled experiment.
No labelled camera dataset was recorded, so no real webcam accuracy percentage
is claimed. Source frames were not saved.

The webcam now also checks the authenticated profile before opening the camera
so the existing token-refresh handler can renew an expired access token. A
separate Chrome test using a deliberately stale token successfully refreshed
the session and reached real GPU inference with a simulated webcam.
