"""Inspect tracked wrist visibility and phone proximity in the offline video benchmark."""

import argparse
import asyncio
import csv
import math
import subprocess
from collections import defaultdict
from datetime import datetime, timedelta, timezone
from pathlib import Path

import cv2

from app.core.cuda_driver import prepare_cuda_driver
from evaluate_video_benchmark import OfflineIncidents, group_predictions, read_csv, write_csv


# COCO keypoint indexes for shoulders, elbows, wrists and hips.
LIMBS = ((5, 6), (5, 7), (7, 9), (6, 8), (8, 10), (5, 11), (6, 12), (11, 12))
WRISTS = (9, 10)
COLUMNS = (
    "clip", "frame", "time_seconds", "person_tracks", "tracks_with_visible_wrist",
    "phone_candidates", "phone_candidates_near_one_track", "ambiguous_phone_candidates",
    "nearest_track_ids", "status",
)


def track_points(model, frame, device):
    result = model.track(
        frame, persist=True, tracker="bytetrack.yaml", device=device,
        half=device.startswith("cuda"), imgsz=640, verbose=False,
    )[0]
    if result.boxes.id is None or result.keypoints is None or result.keypoints.conf is None:
        return []
    ids = result.boxes.id.int().cpu().tolist()
    points = result.keypoints.xy.cpu().tolist()
    confidence = result.keypoints.conf.cpu().tolist()
    return [
        (track_id, {
            i: (round(x), round(y))
            for i, ((x, y), score) in enumerate(zip(joints, scores))
            if score >= .5 and x > 0 and y > 0
        })
        for track_id, joints, scores in zip(ids, points, confidence)
    ]


def near_box(wrist, box):
    x, y = wrist
    x1, y1, x2, y2 = box
    distance = math.hypot(max(x1 - x, 0, x - x2), max(y1 - y, 0, y - y2))
    return distance <= .25 * math.hypot(x2 - x1, y2 - y1)


def evaluate_sample(tracks, phones):
    wrists = {
        track_id: [points[index] for index in WRISTS if index in points]
        for track_id, points in tracks
        if any(index in points for index in WRISTS)
    }
    associations = [
        {track_id for track_id, points in wrists.items()
         if any(near_box(point, phone["bbox"]) for point in points)}
        for phone in phones
    ]
    unique = [next(iter(ids)) for ids in associations if len(ids) == 1]
    ambiguous = sum(len(ids) > 1 for ids in associations)
    if not phones:
        status = "no_phone_candidate"
    elif ambiguous:
        status = "ambiguous_track"
    elif unique:
        status = "wrist_near_candidate"
    elif wrists:
        status = "no_wrist_proximity"
    else:
        status = "insufficient_wrist_visibility"
    return [
        len(tracks), len(wrists), len(phones), len(unique), ambiguous,
        "|".join(str(i) for i in sorted(set(unique))), status,
    ]


def overlay(frame, tracks, phones, status):
    for track_id, points in tracks:
        for a, b in LIMBS:
            if a in points and b in points:
                cv2.line(frame, points[a], points[b], (0, 220, 75), 2)
        for index, point in points.items():
            cv2.circle(frame, point, 4 if index in WRISTS else 2, (0, 220, 75), -1)
        if points:
            cv2.putText(frame, f"ID {track_id}", min(points.values(), key=lambda p: p[1]),
                        cv2.FONT_HERSHEY_SIMPLEX, .5, (0, 220, 75), 2)
    for phone in phones:
        x1, y1, x2, y2 = (round(value) for value in phone["bbox"])
        cv2.rectangle(frame, (x1, y1), (x2, y2), (0, 220, 255), 2)
    cv2.putText(frame, status, (8, frame.shape[0] - 12),
                cv2.FONT_HERSHEY_SIMPLEX, .55, (255, 255, 255), 2)


def inspect_video(source, destination, model, predictions, writer, args):
    predictor = model.predictor
    for tracker in getattr(predictor, "trackers", []):
        tracker.reset()
    capture = cv2.VideoCapture(str(source))
    try:
        fps = capture.get(cv2.CAP_PROP_FPS)
        success, frame = capture.read()
        if not success or not math.isfinite(fps) or fps <= 0:
            raise ValueError(f"Video could not be decoded: {source}")
        h, w = frame.shape[:2]
        command = [
            str(args.ffmpeg), "-v", "error", "-nostdin", "-n",
            "-f", "rawvideo", "-pixel_format", "bgr24", "-video_size", f"{w}x{h}",
            "-framerate", str(fps), "-i", "pipe:0", "-c:v", "libx264",
            "-preset", "fast", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(destination),
        ]
        count = index = 0
        with subprocess.Popen(command, stdin=subprocess.PIPE) as encoder:
            while success:
                timestamp, phones = predictions[index]
                if index % args.stride == 0:
                    tracks = track_points(model, frame, args.device)
                    sample = evaluate_sample(tracks, phones)
                    writer.writerow([source.name, index, timestamp, *sample])
                    count += 1
                overlay(frame, tracks, phones, sample[-1])
                encoder.stdin.write(frame.tobytes())
                index += 1
                success, frame = capture.read()
            encoder.stdin.close()
            if encoder.wait():
                raise RuntimeError(f"Could not encode {destination}")
        if index != len(predictions):
            raise ValueError(f"Frame count differs from the detector benchmark: {source}")
        return count
    finally:
        capture.release()


async def replay_pose_alerts(samples_path, output):
    """Replay the incident rule with unambiguous wrist proximity per track."""
    clips = defaultdict(list)
    for row in read_csv(samples_path):
        clips[row["clip"]].append(row)
    epoch = datetime(2020, 1, 1, tzinfo=timezone.utc)
    timestamp = 0.0
    results = []
    for clip, rows in clips.items():
        engine = OfflineIncidents(
            "http://127.0.0.1", "", ".", clock=lambda: timestamp,
            wall_clock=lambda: epoch + timedelta(seconds=timestamp),
        )
        tracks = set()
        confirmations = []
        try:
            for row in rows:
                timestamp = float(row["time_seconds"])
                eligible = (
                    set(row["nearest_track_ids"].split("|"))
                    if row["status"] == "wrist_near_candidate" else set()
                )
                tracks.update(eligible)
                for track in sorted(tracks):
                    job_count = len(engine.jobs)
                    # The replay measures event timing. The box and confidence carry no evidence.
                    candidates = []
                    if track in eligible:
                        candidates.append({"label": "cell phone", "confidence": 1, "bbox": [0, 0, 1, 1]})
                    await engine.observe(track, None, {
                        "detections": candidates, "frame_width": 1, "frame_height": 1,
                    })
                    if len(engine.jobs) > job_count:
                        confirmations.append(timestamp)
        finally:
            await engine.client.aclose()
        results.append({
            "clip": clip, "pose_samples": len(rows),
            "samples_with_tracked_wrist": sum(int(row["tracks_with_visible_wrist"]) > 0 for row in rows),
            "wrist_near_samples": sum(row["status"] == "wrist_near_candidate" for row in rows),
            "ambiguous_samples": sum(row["status"] == "ambiguous_track" for row in rows),
            "pose_gated_alarms": len(confirmations),
            "first_confirmation_seconds": confirmations[0] if confirmations else "",
        })
    write_csv(output, results)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, required=True)
    parser.add_argument("--predictions", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--weights", type=Path, required=True)
    parser.add_argument("--ffmpeg", type=Path, required=True)
    parser.add_argument("--device", default="cuda:0")
    parser.add_argument("--stride", type=int, default=3)
    args = parser.parse_args()
    if args.stride < 1 or not args.weights.is_file() or not args.ffmpeg.is_file():
        parser.error("Provide local weights, an FFmpeg executable and a positive stride.")
    clips = group_predictions(read_csv(args.predictions))
    prepare_cuda_driver()
    from ultralytics import YOLO

    model = YOLO(str(args.weights))
    args.output.mkdir(parents=True, exist_ok=False)
    videos = args.output / "pose-videos"
    videos.mkdir()
    samples_path = args.output / "pose_samples.csv"
    with samples_path.open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.writer(handle)
        writer.writerow(COLUMNS)
        for clip, predictions in clips.items():
            source = args.input / clip
            count = inspect_video(source, videos / f"{source.stem}-pose.mp4", model, predictions, writer, args)
            print(f"{clip}: {count} pose samples", flush=True)
    asyncio.run(replay_pose_alerts(samples_path, args.output / "pose_event_replay.csv"))


if __name__ == "__main__":
    main()
