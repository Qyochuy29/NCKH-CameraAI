"""Optional second opinion for the phone boxes proposed by YOLO."""

import math

import cv2
from PIL import Image, ImageOps
import torch
from torchvision.models import MobileNet_V3_Small_Weights, mobilenet_v3_small


class PhoneVerifier:
    def __init__(self, weights_path, device, threshold):
        reference = MobileNet_V3_Small_Weights.DEFAULT
        self.transform = reference.transforms()
        self.phone_classes = [
            index for index, label in enumerate(reference.meta["categories"])
            if label in {"cellular telephone", "hand-held computer", "iPod"}
        ]
        self.device = device
        self.threshold = threshold
        self.model = mobilenet_v3_small()
        self.model.load_state_dict(torch.load(weights_path, map_location="cpu", weights_only=True))
        self.model.eval().to(device)

    def scores(self, frame, detections):
        height, width = frame.shape[:2]
        scores = [0.0] * len(detections)
        crops, indexes = [], []
        for index, detection in enumerate(detections):
            x1, y1, x2, y2 = detection["bbox"]
            pad = max(4, round(.08 * max(x2 - x1, y2 - y1)))
            crop = frame[max(0, math.floor(y1) - pad):min(height, math.ceil(y2) + pad),
                         max(0, math.floor(x1) - pad):min(width, math.ceil(x2) + pad)]
            if not crop.size:
                continue
            image = Image.fromarray(cv2.cvtColor(crop, cv2.COLOR_BGR2RGB))
            crops.append(self.transform(ImageOps.pad(image, (256, 256), color=(114, 114, 114))))
            indexes.append(index)
        if crops:
            with torch.inference_mode():
                probabilities = self.model(torch.stack(crops).to(self.device)).softmax(dim=1)
                values = probabilities[:, self.phone_classes].sum(dim=1).tolist()
            for index, score in zip(indexes, values):
                scores[index] = score
        return scores

    def verify(self, frame, detections):
        return [detection for detection, score in zip(detections, self.scores(frame, detections))
                if score >= self.threshold]
