"""Run the webcam detector on local videos and export per-frame predictions."""

import argparse
import asyncio
import base64
import csv
import json
import math
import subprocess
from pathlib import Path
from types import SimpleNamespace

import cv2

from app.core.config import settings
from app.core.cuda_driver import prepare_cuda_driver
from app.services.webcam_inference import infer_webcam_frame


PREDICTION_COLUMNS = [
    "clip", "frame", "time_seconds", "inference_ms", "label", "confidence",
    "x1", "y1", "x2", "y2",
]


def parse_args():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--weights", type=Path, required=True)
    parser.add_argument("--ffmpeg", type=Path, required=True)
    parser.add_argument("--device", default=settings.yolo_device)
    parser.add_argument("--image-size", type=int, default=settings.inference_image_size)
    parser.add_argument("--phone-threshold", type=float, default=settings.phone_confidence_threshold)
    parser.add_argument("--person-threshold", type=float, default=settings.person_confidence_threshold)
    return parser.parse_args()


def encode_frame(frame):
    height, width = frame.shape[:2]
    scale = min(1, settings.max_frame_width / width, settings.max_frame_height / height)
    if scale < 1:
        frame = cv2.resize(frame, (max(1, int(width * scale)), max(1, int(height * scale))))
    success, jpeg = cv2.imencode(".jpg", frame, [cv2.IMWRITE_JPEG_QUALITY, 85])
    if not success:
        raise RuntimeError("Could not encode video frame.")
    return base64.b64encode(jpeg).decode("ascii")


def draw_detection(frame, result, detection):
    height, width = frame.shape[:2]
    x_scale = width / result["frame_width"]
    y_scale = height / result["frame_height"]
    x1, y1, x2, y2 = detection["bbox"]
    box = tuple(round(value, 2) for value in (x1*x_scale, y1*y_scale, x2*x_scale, y2*y_scale))
    left, top, right, bottom = (round(value) for value in box)
    color = (0, 220, 255) if detection["label"] == "cell phone" else (255, 225, 55)
    cv2.rectangle(frame, (left, top), (right, bottom), color, 2)
    caption = f'{detection["label"]} {detection["confidence"]:.2f}'
    cv2.putText(frame, caption, (left, max(15, top - 5)), cv2.FONT_HERSHEY_SIMPLEX, .5, color, 2)
    return box


async def run_clip(source, destination, ffmpeg, app, predictions):
    capture = cv2.VideoCapture(str(source))
    try:
        fps = capture.get(cv2.CAP_PROP_FPS)
        success, frame = capture.read()
        if not success or not math.isfinite(fps) or fps <= 0:
            raise ValueError(f"Could not read video and frame rate: {source}")
        height, width = frame.shape[:2]
        command = [
            str(ffmpeg), "-v", "error", "-nostdin", "-n",
            "-f", "rawvideo", "-pixel_format", "bgr24", "-video_size", f"{width}x{height}",
            "-framerate", str(fps), "-i", "pipe:0",
            "-c:v", "libx264", "-preset", "fast", "-crf", "22", "-pix_fmt", "yuv420p",
            "-movflags", "+faststart", str(destination),
        ]
        frame_index = 0
        phone_frames = 0
        phone_boxes = 0
        person_frames = 0
        with subprocess.Popen(command, stdin=subprocess.PIPE) as encoder:
            while success:
                timestamp = frame_index / fps
                result = await infer_webcam_frame(app, encode_frame(frame))
                detections = result["detections"]
                phones = sum(detection["label"] == "cell phone" for detection in detections)
                phone_frames += bool(phones)
                phone_boxes += phones
                person_frames += any(detection["label"] == "person" for detection in detections)
                prefix = [source.name, frame_index, f"{timestamp:.6f}", result["inference_ms"]]
                if not detections:
                    predictions.writerow(prefix + [""] * 6)
                for detection in detections:
                    box = draw_detection(frame, result, detection)
                    predictions.writerow(prefix + [detection["label"], detection["confidence"], *box])
                cv2.putText(frame, f"{timestamp:.3f}s  phones: {phones}", (8, height - 12),
                            cv2.FONT_HERSHEY_SIMPLEX, .55, (255, 255, 255), 2)
                encoder.stdin.write(frame.tobytes())
                frame_index += 1
                success, frame = capture.read()
            encoder.stdin.close()
            if encoder.wait():
                raise RuntimeError(f"FFmpeg could not encode {destination}.")
        return {
            "clip": source.name, "frames": frame_index, "fps": round(fps, 6),
            "phone_frames": phone_frames, "phone_boxes": phone_boxes, "person_frames": person_frames,
        }
    finally:
        capture.release()


async def main():
    args = parse_args()
    clips = sorted(args.input.glob("*.mp4"))
    if not clips:
        raise ValueError(f"No MP4 files in {args.input}")
    if not args.weights.is_file() or not args.ffmpeg.is_file():
        raise ValueError("Provide paths to an installed FFmpeg executable and local YOLO weights.")

    prepare_cuda_driver()
    from app.model.yolo_detector import YoloDetector

    settings.yolo_device = args.device
    settings.inference_image_size = args.image_size
    detector = YoloDetector(
        str(args.weights), settings.yolo_confidence_threshold, args.person_threshold, args.phone_threshold
    )
    detector.load(args.device, args.image_size)
    app = SimpleNamespace(state=SimpleNamespace(pipeline_engine=SimpleNamespace(detector=detector)))
    args.output.mkdir(parents=True, exist_ok=False)
    videos = args.output / "annotated-videos"
    videos.mkdir()
    summaries = []
    with (args.output / "predictions.csv").open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.writer(handle)
        writer.writerow(PREDICTION_COLUMNS)
        for clip in clips:
            summary = await run_clip(clip, videos / f"{clip.stem}-annotated.mp4", args.ffmpeg, app, writer)
            summaries.append(summary)
            print(json.dumps(summary), flush=True)
    with (args.output / "summary.csv").open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.DictWriter(handle, fieldnames=list(summaries[0]))
        writer.writeheader()
        writer.writerows(summaries)
    metadata = {
        "weights": args.weights.name, "device": args.device, "image_size": args.image_size,
        "phone_threshold": args.phone_threshold, "person_threshold": args.person_threshold,
        "jpeg_quality": 85, "max_input_width": settings.max_frame_width,
        "max_input_height": settings.max_frame_height, "timestamps": "frame index / source FPS",
        "method": "webcam inference, all decoded frames",
    }
    (args.output / "settings.json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    asyncio.run(main())
