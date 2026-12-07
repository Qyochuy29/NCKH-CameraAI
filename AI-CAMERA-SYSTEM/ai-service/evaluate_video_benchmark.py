"""Score frame-level phone presence and replay the production alert rule offline."""

import argparse
import asyncio
import csv
from collections import Counter, defaultdict
from datetime import datetime, timedelta, timezone
from pathlib import Path

from app.services.phone_incidents import PhoneIncidents


class OfflineIncidents(PhoneIncidents):
    """Use the real incident state machine without storing or delivering evidence."""

    def _write(self, event_id):
        pass

    @staticmethod
    def _snapshot(data, width, height):
        return ""


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle))


def write_csv(path, rows):
    with path.open("x", encoding="utf-8-sig", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def expand_labels(rows):
    labels = defaultdict(dict)
    for row in rows:
        frames = labels[row["clip"]]
        for index in range(int(row["start_frame"]), int(row["end_frame_exclusive"])):
            if index in frames:
                raise ValueError(f'Overlapping labels: {row["clip"]}, frame {index}')
            frames[index] = row
    return labels


def group_predictions(rows):
    clips = defaultdict(dict)
    for row in rows:
        clip_frames = clips[row["clip"]]
        index = int(row["frame"])
        if index not in clip_frames:
            clip_frames[index] = (float(row["time_seconds"]), [])
        if row["label"] == "cell phone":
            clip_frames[index][1].append({
                "label": "cell phone",
                "confidence": float(row["confidence"]),
                "bbox": [float(row[key]) for key in ("x1", "y1", "x2", "y2")],
            })
    return clips


async def evaluate_clip(frames, labels, threshold):
    if frames.keys() != labels.keys():
        raise ValueError("Frame indexes differ between predictions and labels.")
    counts = Counter()
    alerts = []
    epoch = datetime(2020, 1, 1, tzinfo=timezone.utc)
    timestamp = 0
    engine = OfflineIncidents(
        "http://127.0.0.1", "", ".", clock=lambda: timestamp,
        wall_clock=lambda: epoch + timedelta(seconds=timestamp),
    )
    try:
        for index, (timestamp, boxes) in sorted(frames.items()):
            tag = labels[index]
            visibility = tag["phone_visibility"]
            detections = [box for box in boxes if box["confidence"] >= threshold]
            detected = bool(detections)
            counts["frames"] += 1
            counts["phone_prediction_frames"] += detected
            if int(tag["confirmed_visible_phones"]):
                counts["visible_phone_frames"] += 1
                counts["visible_phone_hit_frames"] += detected
            elif visibility == "absent":
                counts["confirmed_absence_frames"] += 1
                counts["confirmed_absence_prediction_frames"] += detected
            else:
                counts["uncertain_or_occluded_prediction_frames"] += detected
            if visibility == "edge_only":
                counts["edge_only_frames"] += 1
                counts["edge_only_hit_frames"] += detected

            previous_jobs = len(engine.jobs)
            await engine.observe("clip", None, {
                "detections": detections, "frame_width": 1, "frame_height": 1,
            })
            if len(engine.jobs) > previous_jobs:
                alerts.append({
                    "frame": index,
                    "time_seconds": timestamp,
                    "visibility_at_confirmation": visibility,
                    "activity_at_confirmation": tag["observed_activity"],
                })
    finally:
        await engine.client.aclose()
    return counts, alerts


METRICS = (
    "frames", "phone_prediction_frames", "visible_phone_frames", "visible_phone_hit_frames",
    "confirmed_absence_frames", "confirmed_absence_prediction_frames",
    "uncertain_or_occluded_prediction_frames", "edge_only_frames", "edge_only_hit_frames",
)


async def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--labels", type=Path, required=True)
    parser.add_argument("--runs", type=Path, nargs="+", required=True)
    parser.add_argument("--thresholds", type=float, nargs="+", required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    labels = expand_labels(read_csv(args.labels))
    results, all_alerts = [], []
    for run in args.runs:
        clips = group_predictions(read_csv(run / "predictions.csv"))
        if clips.keys() != labels.keys():
            raise ValueError(f"Clip names differ between predictions and labels: {run}")
        for threshold in args.thresholds:
            for clip, frames in clips.items():
                counts, alerts = await evaluate_clip(frames, labels[clip], threshold)
                base = {"run": run.name, "threshold": threshold, "clip": clip}
                results.append({**base, **{key: counts[key] for key in METRICS}, "alarms": len(alerts)})
                all_alerts.extend({**base, **alarm} for alarm in alerts)
    args.output.mkdir(parents=True, exist_ok=False)
    write_csv(args.output / "frame_and_event_scores.csv", results)
    if all_alerts:
        write_csv(args.output / "alerts_replayed.csv", all_alerts)
    print(f"Scored {len(results)} clip/configuration combinations and replayed {len(all_alerts)} alarms.")


if __name__ == "__main__":
    asyncio.run(main())
