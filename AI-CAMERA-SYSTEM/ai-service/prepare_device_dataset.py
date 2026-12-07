"""Build a two-class YOLO pilot from annotated, independently split device cutouts."""

import argparse
import csv
import json
from collections import defaultdict
from pathlib import Path

import cv2
import numpy as np
import yaml


CLASSES = ("phone", "calculator")
SIZE = 512


def load_cutouts(manifest, sources):
    collection = defaultdict(list)
    groups = {}
    for row in json.loads(manifest.read_text(encoding="utf-8")):
        if row["split"] not in ("train", "val"):
            raise ValueError("Cutouts must be assigned to train or val.")
        if groups.setdefault(row["group"], row["split"]) != row["split"]:
            raise ValueError(f'Source group appears in both splits: {row["group"]}')
        image = cv2.imread(str(sources / row["asset"]))
        if image is None:
            raise ValueError(f'Could not read {row["asset"]}')
        height, width = image.shape[:2]
        polygon = np.array(row["polygon"], dtype=np.float32)
        if polygon.shape != (4, 2) or (polygon < 0).any() or (polygon > 1).any():
            raise ValueError(f'Expected four normalized corners: {row["asset"]}')
        polygon *= (width - 1, height - 1)
        nw = max(16, round(np.linalg.norm(polygon[1] - polygon[0])))
        nh = max(16, round(np.linalg.norm(polygon[3] - polygon[0])))
        target = np.float32([[0, 0], [nw-1, 0], [nw-1, nh-1], [0, nh-1]])
        transform = cv2.getPerspectiveTransform(polygon, target)
        cutout = cv2.warpPerspective(image, transform, (nw, nh))
        scale = min(1, 320 / max(nw, nh))
        cutout = cv2.resize(cutout, (round(nw*scale), round(nh*scale)), interpolation=cv2.INTER_AREA)
        collection[row["split"], row["label"]].append((row["asset"], cutout))
    for split in ("train", "val"):
        if any(not collection[split, label] for label in CLASSES):
            raise ValueError(f"Both classes need annotated assets in {split}")
    return collection


def desk(rng):
    palettes = ((100, 129, 160), (96, 131, 115), (120, 111, 115), (139, 160, 171), (81, 99, 122))
    base = np.float32(palettes[int(rng.integers(len(palettes)))])
    texture = cv2.resize(rng.normal(0, 7, (32, 12)).astype(np.float32), (SIZE, SIZE))
    background = base + texture[..., None] + rng.normal(0, 3, (SIZE, SIZE, 1))
    image = np.clip(background, 0, 255).astype(np.uint8)
    for _ in range(int(rng.integers(1, 4))):
        x, y = rng.integers(-60, SIZE-40, 2)
        w, h = rng.integers(72, 255, 2)
        shade = int(rng.integers(185, 246))
        cv2.rectangle(image, (x, y), (x+w, y+h), (shade, shade, shade), -1)
        for offset in range(16, h, 11):
            cv2.line(image, (x+5, y+offset), (x+w-5, y+offset), (shade-17,)*3, 1)
    return image


def place(image, cutout, cx, cy, rng):
    oh, ow = cutout.shape[:2]
    size = rng.uniform(47, 186)
    w, h = (max(12., size * n / max(ow, oh)) for n in (ow, oh))
    angle = rng.uniform(-np.pi, np.pi)
    xy = np.float32([[-w/2,-h/2], [w/2,-h/2], [w/2,h/2], [-w/2,h/2]])
    xy += rng.uniform(-.12, .12, (4, 2)).astype(np.float32) * (w, h)
    rotation = np.float32([[np.cos(angle), -np.sin(angle)], [np.sin(angle), np.cos(angle)]])
    quad = xy @ rotation.T + np.float32([cx, cy])
    source = np.float32([[0,0], [ow-1,0], [ow-1,oh-1], [0,oh-1]])
    transform = cv2.getPerspectiveTransform(source, quad)
    layer = cv2.warpPerspective(cutout, transform, (SIZE, SIZE))
    mask = cv2.warpPerspective(np.full((oh, ow), 255, np.uint8), transform, (SIZE, SIZE))
    ys, xs = np.where(mask >= 160)
    if not len(xs):
        raise ValueError("Generated object is outside the frame.")
    original_area = len(xs)
    if rng.random() < .30:
        left, right = int(xs.min()), int(xs.max()) + 1
        top, bottom = int(ys.min()), int(ys.max()) + 1
        shade = int(rng.integers(192, 245))
        if rng.random() < .5:
            edge = int(left + (right-left)*rng.uniform(.18, .65))
            image[max(0,top-5):min(SIZE,bottom+5), max(0,left-8):edge] = shade
            mask[: ,:edge] = 0
        else:
            edge = int(top + (bottom-top)*rng.uniform(.18, .65))
            image[max(0,top-8):edge, max(0,left-5):min(SIZE,right+5)] = shade
            mask[:edge, :] = 0
    image[mask >= 160] = layer[mask >= 160]
    ys, xs = np.where(mask >= 160)
    if len(xs) < original_area*.12 or min(xs.max()-xs.min(), ys.max()-ys.min()) < 7:
        return None
    x1, y1, x2, y2 = xs.min(), ys.min(), xs.max()+1, ys.max()+1
    return ((x1+x2)/(2*SIZE), (y1+y2)/(2*SIZE), (x2-x1)/SIZE, (y2-y1)/SIZE)


def build(manifest, sources, output, train_count, val_count, seed):
    collection = load_cutouts(manifest, sources)
    output = output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    rng = np.random.default_rng(seed)
    with (output / "provenance.csv").open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(("split", "image", "source_assets"))
        for split, count in (("train", train_count), ("val", val_count)):
            images, labels = output / "images" / split, output / "labels" / split
            images.mkdir(parents=True)
            labels.mkdir(parents=True)
            for i in range(count):
                img = desk(rng)
                rows = []
                used = []
                # Include either object alone, both together, and desks with neither.
                selected = ((0,), (1,), (0, 1), (0,), (1,), (0, 1), ())[i % 7]
                for slot, cls in enumerate(selected):
                    pool = collection[split, CLASSES[cls]]
                    asset, cutout = pool[int(rng.integers(len(pool)))]
                    cx = rng.uniform(235, 275) if len(selected) == 1 else 130+slot*245
                    box = place(img, cutout, cx + rng.uniform(-25, 25), rng.uniform(128, 382), rng)
                    if box:
                        rows.append(f"{cls} " + " ".join(f"{v:.6f}" for v in box))
                    used.append(asset)
                if rng.random() < .22:
                    img = cv2.GaussianBlur(img, (3, 3), 0)
                stem = f"{split}-{i:04d}"
                if not cv2.imwrite(str(images / f"{stem}.jpg"), img):
                    raise OSError(f"Could not write {stem}.jpg")
                (labels / f"{stem}.txt").write_text("\n".join(rows), encoding="ascii")
                writer.writerow((split, stem, "|".join(used)))
    definition = {"path": output.as_posix(), "train": "images/train", "val": "images/val", "names": list(CLASSES)}
    (output / "dataset.yaml").write_text(yaml.safe_dump(definition, sort_keys=False), encoding="utf-8")
    print(f"Built {train_count} training and {val_count} validation images in {output}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("manifest", "sources", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--train-count", type=int, default=420)
    parser.add_argument("--val-count", type=int, default=84)
    parser.add_argument("--seed", type=int, default=2026)
    build(**vars(parser.parse_args()))
