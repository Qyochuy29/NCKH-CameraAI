import asyncio
import base64
from datetime import datetime, timedelta, timezone
import json
from types import SimpleNamespace
from uuid import uuid4

import cv2
import httpx
import numpy as np
import pytest

from app.services.phone_incidents import PhoneIncidents


class Clock:
    value = 100.0
    def monotonic(self):
        return self.value
    def wall(self):
        return datetime(2026, 10, 31, tzinfo=timezone.utc) + timedelta(seconds=self.value)


def frame(phone=True, confidence=.8):
    return {'detections': [{'label': 'cell phone', 'confidence': confidence, 'bbox': [10, 10, 30, 50]}] if phone else [],
            'frame_width': 64, 'frame_height': 64}


def service(tmp_path, clock):
    tmp_path.mkdir(exist_ok=True)
    return PhoneIncidents('http://backend.test', 'x'*48, tmp_path, clock.monotonic, clock.wall)


async def confirm(incidents, clock, camera, data):
    for _ in range(5):
        result = await incidents.observe(camera, data, frame())
        clock.value += .5
    return result


@pytest.mark.asyncio
async def test_fast_confirmation_verifies_boxes_and_signals_delivery(tmp_path):
    clock = Clock()
    incidents = PhoneIncidents(
        'http://backend.test', 'x'*48, tmp_path, clock.monotonic, clock.wall,
        confirmation_seconds=.8,
        phone_verifier=SimpleNamespace(verify=lambda image, boxes: [box for box in boxes if box['confidence'] >= .9]),
    )
    camera, data = str(uuid4()), np.zeros((64, 64, 3), np.uint8)
    try:
        assert (await incidents.observe(camera, data, frame(confidence=.8)))['state'] == 'idle'
        started = clock.value
        for elapsed in (0, .21, .41, .61, .79):
            clock.value = started + elapsed
            assert (await incidents.observe(camera, data, frame(confidence=.95)))['state'] == 'confirming'
            assert not incidents.delivery_ready.is_set()
        clock.value = started + .81
        result = await incidents.observe(camera, data, frame(confidence=.95))
        assert result['state'] == 'saving'
        assert result['confirmed_seconds'] == .8
        assert incidents.delivery_ready.is_set()
        assert len(incidents.jobs) == 1
    finally:
        await incidents.stop()


@pytest.mark.asyncio
async def test_confirmation_no_repeat_gap_end_and_cooldown(tmp_path):
    clock = Clock()
    incidents = service(tmp_path, clock)
    camera, data = str(uuid4()), np.zeros((64, 64, 3), np.uint8)
    try:
        for _ in range(4):
            assert (await incidents.observe(camera, data, frame()))['state'] == 'confirming'
            clock.value += .5
        assert not incidents.jobs
        assert (await incidents.observe(camera, data, frame()))['state'] == 'saving'
        assert len(incidents.jobs) == 1
        original_id = next(iter(incidents.jobs))
        for _ in range(30):
            clock.value += .2
            await incidents.observe(camera, data, frame())
        assert list(incidents.jobs) == [original_id]
        # Brief misses and a transport handover retain the same source incident.
        clock.value += 1
        await incidents.observe(camera, data, frame(False))
        clock.value += 1
        await incidents.observe(camera, data, frame())
        assert list(incidents.jobs) == [original_id]
        clock.value += 3
        assert (await incidents.observe(camera, data, frame(False)))['state'] == 'cooldown'
        assert incidents.jobs[original_id]['ended_at'] == incidents.jobs[original_id]['last_seen_at']
        for _ in range(19):
            clock.value += .5
            assert (await incidents.observe(camera, data, frame()))['state'] == 'cooldown'
        assert len(incidents.jobs) == 1
        clock.value += .5
        await confirm(incidents, clock, camera, data)
        assert len(incidents.jobs) == 2
    finally:
        await incidents.stop()


@pytest.mark.asyncio
async def test_intermittent_candidate_resets_and_snapshot_matches_best_frame(tmp_path):
    clock = Clock()
    incidents = service(tmp_path, clock)
    camera = str(uuid4())
    dark, light = np.zeros((64,64,3), np.uint8), np.full((64,64,3), 230, np.uint8)
    try:
        await incidents.observe(camera, dark, frame())
        clock.value += 1
        await incidents.observe(camera, dark, frame())
        clock.value += 1
        await incidents.observe(camera, dark, frame())
        assert not incidents.jobs
        for index in range(5):
            clock.value += .5
            result = await incidents.observe(camera, light if index == 1 else dark, frame(confidence=.95 if index == 1 else .7))
        assert result['state'] == 'saving'
        job = next(iter(incidents.jobs.values()))
        image = cv2.imdecode(np.frombuffer(base64.b64decode(job['event']['imageBase64']), np.uint8), cv2.IMREAD_COLOR)
        assert image.mean() > 220
        assert job['event']['confidence'] == .95
        assert job['event']['boundingBoxes'][0]['confidence'] == .95
        assert incidents.states[camera]['best_data'] is None
    finally:
        await incidents.stop()


@pytest.mark.asyncio
async def test_delivery_retry_durable_restart_and_stable_event_id(tmp_path):
    clock = Clock()
    incidents = service(tmp_path, clock)
    camera, data = str(uuid4()), np.zeros((64,64,3), np.uint8)
    await confirm(incidents, clock, camera, data)
    event_id = next(iter(incidents.jobs))
    await incidents.stop()
    restored = service(tmp_path, clock)
    requests, accepted = [], set()
    def backend(request):
        payload = json.loads(request.content)
        requests.append((request.method, payload))
        if len(requests) == 1:
            # The server committed but its response was lost. Retry is idempotent.
            accepted.add(payload['eventId'])
            raise httpx.ReadError('response lost', request=request)
        if request.method == 'POST':
            accepted.add(payload['eventId'])
            return httpx.Response(200, json={'alert': {'id': 'alert-1'}, 'created': False})
        return httpx.Response(200, json={'eventId': event_id})
    await restored.client.aclose()
    restored.client = httpx.AsyncClient(base_url='http://backend.test', transport=httpx.MockTransport(backend))
    try:
        await restored.start()
        assert restored.states[camera]['event_id'] == event_id
        await asyncio.sleep(.65)
        assert (tmp_path/f'{event_id}.json').exists()
        clock.value += 2.1
        await asyncio.sleep(.65)
        assert restored.jobs[event_id]['delivered']
        assert accepted == {event_id}
        assert requests[0][1]['eventId'] == requests[1][1]['eventId'] == event_id
        clock.value += 3
        await asyncio.sleep(.65)
        assert requests[-1][0] == 'PUT'
        assert requests[-1][1]['endedAt'] is not None
        assert not restored.jobs
        assert not (tmp_path/f'{event_id}.json').exists()
    finally:
        await restored.stop()


@pytest.mark.asyncio
async def test_failed_source_does_not_block_other_sources(tmp_path):
    clock = Clock()
    incidents = service(tmp_path, clock)
    bad, good = str(uuid4()), str(uuid4())
    data = np.zeros((64,64,3), np.uint8)
    await confirm(incidents, clock, bad, data)
    await confirm(incidents, clock, good, data)
    def backend(request):
        payload = json.loads(request.content)
        if payload['cameraId'] == bad:
            return httpx.Response(404, json={'message':'Source deleted'})
        return httpx.Response(200, json={'alert':{'id':'good-alert'}})
    await incidents.client.aclose()
    incidents.client = httpx.AsyncClient(base_url='http://backend.test', transport=httpx.MockTransport(backend))
    try:
        await incidents.start()
        await asyncio.sleep(.65)
        jobs = {job['event']['cameraId']: job for job in incidents.jobs.values()}
        assert jobs[good]['delivered']
        assert not jobs[bad]['delivered']
        assert (tmp_path/(jobs[bad]['event']['eventId']+'.json')).exists()
    finally:
        await incidents.stop()
