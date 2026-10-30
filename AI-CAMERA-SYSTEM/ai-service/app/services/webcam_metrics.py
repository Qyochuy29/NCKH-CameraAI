"""Bounded numeric telemetry; webcam images and tokens are never retained."""
from collections import deque
from math import isfinite
from time import perf_counter
from uuid import uuid4

import numpy as np


class WebcamMetrics:
    def __init__(self, source="webcam"):
        self.id = str(uuid4())
        self.source = source
        self.active = True
        self.frames = 0
        self.phone_frames = 0
        self.max_phone_confidence = 0.0
        self.samples = deque(maxlen=120)
        self.client_samples = deque(maxlen=120)
        self.last_client_frame = 0
        self.started = perf_counter()
        self.finished = None

    def record(self, timings, detections):
        self.frames += 1
        phones = [d["confidence"] for d in detections if d["label"] == "cell phone"]
        self.phone_frames += bool(phones)
        self.max_phone_confidence = max([self.max_phone_confidence] + phones)
        self.samples.append(timings)

    def close(self):
        self.active = False
        self.finished = perf_counter()

    def record_client(self, data):
        if data.get("frame_id") != self.frames or self.frames == self.last_client_frame or not self.samples:
            return
        values = [data.get(key) for key in ("encode_ms", "roundtrip_ms", "cycle_ms")]
        if any(type(value) not in (int, float) or not isfinite(value) or not 0 <= value <= 60000 for value in values):
            return
        self.client_samples.append({"encode_ms": values[0], "roundtrip_ms": values[1],
                                    "cycle_ms": values[2],
                                    "outside_server_ms": max(0, values[1] - self.samples[-1]["server_ms"])})
        self.last_client_frame = self.frames

    def snapshot(self):
        metrics = {}
        if self.samples:
            for key in self.samples[0]:
                values = [sample[key] for sample in self.samples]
                metrics[key] = {"mean": round(float(np.mean(values)), 3),
                                "p95": round(float(np.percentile(values, 95)), 3)}
        client_metrics = {}
        if self.client_samples:
            for key in self.client_samples[0]:
                values = [sample[key] for sample in self.client_samples]
                client_metrics[key] = {"mean": round(float(np.mean(values)), 3),
                                       "p95": round(float(np.percentile(values, 95)), 3)}
        duration = max(0.001, (self.finished or perf_counter()) - self.started)
        return {"session_id": self.id, "source": self.source, "active": self.active,
                "transport": getattr(self, "transport", "websocket"),
                "frames": self.frames, "phone_frames": self.phone_frames,
                "duration_seconds": round(duration, 3), "observed_fps": round(self.frames / duration, 3),
                "max_phone_confidence": round(self.max_phone_confidence, 4),
                "window_frames": len(self.samples), "metrics": metrics,
                "client_window_frames": len(self.client_samples), "client_metrics": client_metrics}
