"""Compare two YOLO detectors against manually annotated held-out images or video frames."""

import argparse
from collections import Counter
import json
from pathlib import Path

import cv2

from app.core.cuda_driver import prepare_cuda_driver


def iou(a, b):
    w = max(0, min(a[2], b[2]) - max(a[0], b[0]))
    h = max(0, min(a[3], b[3]) - max(a[1], b[1]))
    union = (a[2]-a[0])*(a[3]-a[1]) + (b[2]-b[0])*(b[3]-b[1]) - w*h
    return w*h / union if union > 0 else 0.0


def load_cases(path, media):
    for index, case in enumerate(json.loads(path.read_text(encoding="utf-8"))):
        source = media / case["source"]
        if "frame" in case:
            cap = cv2.VideoCapture(str(source))
            try:
                cap.set(cv2.CAP_PROP_POS_FRAMES, case["frame"])
                ok, frame = cap.read()
                if not ok:
                    raise ValueError(f'Could not read {source}, frame {case["frame"]}')
            finally:
                cap.release()
        else:
            frame = cv2.imread(str(source))
            if frame is None:
                raise ValueError(f"Could not read {source}")
        height, width = frame.shape[:2]
        truth = []
        for entry in case["objects"]:
            x1, y1, x2, y2 = entry["box"]
            if not (0 <= x1 < x2 <= 1 and 0 <= y1 < y2 <= 1):
                raise ValueError(f'Invalid normalized box in {case["source"]}')
            truth.append({**entry, "box": (x1*width, y1*height, x2*width, y2*height)})
        ignored = [(x1*width, y1*height, x2*width, y2*height)
                   for x1, y1, x2, y2 in case.get("ignore", [])]
        yield index, case, frame, truth, ignored


def score(truth, predictions, ignored):
    counts = Counter()
    unmatched = set(range(len(truth)))
    calculators = [obj["box"] for obj in truth if obj["label"] == "calculator"]
    for detection in predictions:
        label = detection["label"]
        options = [(iou(detection["box"], truth[i]["box"]), i) for i in unmatched if truth[i]["label"] == label]
        overlap, match = max(options, default=(0.0, -1))
        if overlap >= .5:
            unmatched.remove(match)
            counts[label + "_tp"] += 1
            if truth[match].get("visibility") == "edge_only":
                counts["edge_hit"] += 1
        else:
            x1, y1, x2, y2 = detection["box"]
            cx, cy = (x1+x2)/2, (y1+y2)/2
            if any(left <= cx <= right and top <= cy <= bottom
                   for left, top, right, bottom in ignored):
                counts["ignored_predictions"] += 1
                continue
            counts[label + "_fp"] += 1
            if label == "phone" and any(iou(detection["box"], box) >= .25 for box in calculators):
                counts["calculator_as_phone"] += 1
    for index in unmatched:
        counts[truth[index]["label"] + "_fn"] += 1
    counts["edge_total"] = sum(obj.get("visibility") == "edge_only" for obj in truth)
    return counts


def detections(model, image, names, args):
    result = model.predict(image, classes=list(names), device=args.device,
                           conf=args.threshold, half=args.device.startswith("cuda"),
                           imgsz=args.imgsz, verbose=False)[0]
    return [
        {"label": names[int(row[5])], "score": float(row[4]), "box": row[:4]}
        for row in result.boxes.data.cpu().tolist()
    ]


def draw(image, entries, ground_truth=False):
    canvas = image.copy()
    for item in entries:
        x1, y1, x2, y2 = (round(value) for value in item["box"])
        color = (50, 220, 50) if item["label"] == "phone" else (0, 170, 255)
        label = item["label"] if ground_truth else f'{item["label"]} {item["score"]:.2f}'
        cv2.rectangle(canvas, (x1, y1), (x2, y2), color, 2)
        cv2.putText(canvas, label, (x1, max(16, y1-4)), cv2.FONT_HERSHEY_SIMPLEX, .5, color, 2)
    return canvas


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("annotations", "media", "baseline", "candidate", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--device", default="cuda:0")
    parser.add_argument("--threshold", type=float, default=.20)
    parser.add_argument("--imgsz", type=int, default=768)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    (args.output / "samples").mkdir()
    prepare_cuda_driver()
    from ultralytics import YOLO

    models = {"baseline": (YOLO(str(args.baseline)), {67: "phone"}),
              "candidate": (YOLO(str(args.candidate)), {0: "phone", 1: "calculator"})}
    totals = {name: Counter() for name in models}
    cases = []
    for index, case, image, truth, ignored in load_cases(args.annotations, args.media):
        record = {"source": case["source"], "frame": case.get("frame"), "truth": truth}
        panels = [draw(image, truth, ground_truth=True)]
        for name, (model, names) in models.items():
            predictions = detections(model, image, names, args)
            counts = score(truth, predictions, ignored)
            totals[name].update(counts)
            record[name] = {"counts": dict(counts), "predictions": predictions}
            panels.append(draw(image, predictions))
        cv2.imwrite(str(args.output / "samples" / f"{index:02d}.jpg"), cv2.hconcat(panels))
        cases.append(record)
    report = {"threshold": args.threshold, "imgsz": args.imgsz, "cases": len(cases),
              "summary": {name: dict(counts) for name, counts in totals.items()}, "details": cases}
    (args.output / "results.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report["summary"], indent=2))


if __name__ == "__main__":
    main()
