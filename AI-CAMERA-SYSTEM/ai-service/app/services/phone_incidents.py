"""Confirmed phone incidents, bounded frame buffers and a durable delivery outbox."""
import asyncio
import base64
import copy
from datetime import datetime, timezone
import json
from pathlib import Path
import time
from uuid import UUID, uuid4

import cv2
import httpx
import numpy as np
from structlog import get_logger

log = get_logger()


def utcnow():
    return datetime.now(timezone.utc)


class PhoneIncidents:
    def __init__(self, base_url, secret, directory, clock=time.monotonic, wall_clock=utcnow,
                 *, confirmation_seconds=2.0, phone_verifier=None):
        self.secret = secret
        self.directory = Path(directory)
        self.clock, self.wall_clock = clock, wall_clock
        self.confirmation_seconds = confirmation_seconds
        self.phone_verifier = phone_verifier
        self.client = httpx.AsyncClient(base_url=base_url.rstrip('/'), timeout=5,
                                       headers={'X-AI-Ingest-Key': secret}, trust_env=False)
        self.states, self.jobs, self.bindings = {}, {}, {}
        self.retries = {}
        self.lock = asyncio.Lock()
        self.delivery_ready = asyncio.Event()
        self.worker = None

    @property
    def enabled(self):
        return len(self.secret) >= 32

    def _write(self, event_id):
        path = self.directory / f'{event_id}.json'
        temporary = path.with_suffix('.tmp')
        temporary.write_text(json.dumps(self.jobs[event_id]), encoding='utf-8')
        temporary.replace(path)

    async def start(self):
        if not self.enabled:
            return
        self.directory.mkdir(parents=True, exist_ok=True)
        now, wall = self.clock(), self.wall_clock()
        for path in sorted(self.directory.glob('*.json'))[:1000]:
            try:
                UUID(path.stem)
                job = json.loads(path.read_text(encoding='utf-8'))
                event = job['event']
                UUID(event['cameraId'])
                self.jobs[path.stem] = job
                if not job['ended_at']:
                    state = self._new_state(now)
                    elapsed = max(0, (wall - datetime.fromisoformat(job['last_seen_at'])).total_seconds())
                    state.update(event_id=path.stem, last_seen=now-elapsed, last_frame=now-elapsed,
                                 last_seen_at=job['last_seen_at'], alert_id=job.get('alert_id'))
                    self.states[event['cameraId']] = state
            except (ValueError, KeyError, TypeError):
                log.warning('Invalid incident outbox record retained', file=path.name)
        self.worker = asyncio.create_task(self._run())

    async def stop(self):
        if self.worker:
            self.worker.cancel()
            try:
                await self.worker
            except asyncio.CancelledError:
                pass
        await self.client.aclose()

    async def bind(self, camera_id, token, subject, webcam=True):
        if not self.enabled:
            raise ValueError('Chức năng lưu cảnh báo chưa được cấu hình.')
        key = (subject, str(camera_id))
        if self.bindings.get(key, 0) > self.clock():
            return
        route = f'/api/webcam/sources/{camera_id}' if webcam else f'/api/cameras/{camera_id}'
        response = await self.client.get(route, headers={'Authorization': f'Bearer {token}'})
        response.raise_for_status()
        if len(self.bindings) >= 128:
            self.bindings.clear()
        self.bindings[key] = self.clock() + 60

    @staticmethod
    def _new_state(now):
        return dict(first_seen=None, last_seen=None, last_seen_at=None, last_frame=now,
                    count=0, best_conf=0, best_data=None, best_boxes=None, best_at=None,
                    best_size=None, event_id=None, alert_id=None, rearm_after=0)

    def _reset_candidate(self, state):
        state.update(first_seen=None, count=0, best_conf=0, best_data=None,
                     best_boxes=None, best_at=None, best_size=None)

    def _close_locked(self, state, now):
        event_id = state['event_id']
        if event_id and event_id in self.jobs:
            job = self.jobs[event_id]
            job['last_seen_at'] = state['last_seen_at']
            job['ended_at'] = state['last_seen_at']
            job['version'] += 1
            self._write(event_id)
        state['event_id'] = None
        state['alert_id'] = None
        state['rearm_after'] = now + 10
        self._reset_candidate(state)

    @staticmethod
    def _image(data, width, height):
        if isinstance(data, np.ndarray):
            image = data
        else:
            raw = base64.b64decode(data.split(',', 1)[-1], validate=True)
            image = cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_COLOR)
        if image is None:
            raise ValueError('Invalid evidence image')
        if image.shape[1] != width or image.shape[0] != height:
            image = cv2.resize(image, (width, height))
        return image

    @staticmethod
    def _snapshot(data, width, height):
        image = PhoneIncidents._image(data, width, height)
        ok, jpeg = cv2.imencode('.jpg', image, [cv2.IMWRITE_JPEG_QUALITY, 85])
        if not ok:
            raise ValueError('Cannot encode evidence')
        return base64.b64encode(jpeg).decode('ascii')

    def _verify_phones(self, data, result, phones):
        image = self._image(data, result['frame_width'], result['frame_height'])
        return self.phone_verifier.verify(image, phones)

    async def observe(self, camera_id, data, result):
        now, wall = self.clock(), self.wall_clock()
        stamp = wall.isoformat()
        phones = [d for d in result['detections'] if d['label'] == 'cell phone']
        if self.phone_verifier is not None and phones:
            phones = await asyncio.to_thread(self._verify_phones, data, result, phones)
        async with self.lock:
            key = str(camera_id)
            if key not in self.states:
                for old_key in list(self.states):
                    old = self.states[old_key]
                    if not old['event_id'] and now-old['last_frame'] > 60:
                        del self.states[old_key]
                if len(self.states) >= 64:
                    return {'state': 'unavailable', 'message': 'Đã đạt giới hạn nguồn cảnh báo.'}
                self.states[key] = self._new_state(now)
            state = self.states[key]
            state['last_frame'] = now
            if state['event_id'] and state['last_seen'] is not None and now-state['last_seen'] >= 3:
                self._close_locked(state, now)
            if phones:
                if state['event_id']:
                    state['last_seen'], state['last_seen_at'] = now, stamp
                    job = self.jobs.get(state['event_id'])
                    if job and (wall-datetime.fromisoformat(job['last_seen_at'])).total_seconds() >= 2:
                        job['last_seen_at'], job['version'] = stamp, job['version']+1
                        self._write(state['event_id'])
                elif now >= state['rearm_after']:
                    if state['last_seen'] is None or now-state['last_seen'] > .75:
                        self._reset_candidate(state)
                    if state['first_seen'] is None:
                        state['first_seen'], state['started_at'] = now, stamp
                    state['last_seen'], state['last_seen_at'] = now, stamp
                    state['count'] += 1
                    confidence = max(d['confidence'] for d in phones)
                    if confidence > state['best_conf']:
                        state.update(best_conf=confidence, best_data=data, best_boxes=copy.deepcopy(phones),
                                     best_at=stamp, best_size=(result['frame_width'], result['frame_height']))
                    elapsed = (wall-datetime.fromisoformat(state['started_at'])).total_seconds()
                    if (now-state['first_seen'] >= self.confirmation_seconds
                            and elapsed >= self.confirmation_seconds and state['count'] >= 3):
                        if len(self.jobs) >= 1000:
                            return {'state': 'unavailable', 'message': 'Hàng đợi cảnh báo đầy; ảnh chưa được lưu.'}
                        event_id = str(uuid4())
                        image = await asyncio.to_thread(self._snapshot, state['best_data'], *state['best_size'])
                        event = dict(eventId=event_id, cameraId=key, startedAt=state['started_at'],
                                     confirmedAt=stamp, detectedAt=state['best_at'], confidence=state['best_conf'],
                                     boundingBoxes=state['best_boxes'], imageBase64=image)
                        self.jobs[event_id] = dict(event=event, last_seen_at=stamp, ended_at=None,
                                                   delivered=False, version=1, sent_version=0, alert_id=None)
                        try:
                            await asyncio.to_thread(self._write, event_id)
                        except OSError:
                            del self.jobs[event_id]
                            raise
                        state['event_id'] = event_id
                        state['best_data'] = None
                        self.delivery_ready.set()
            elif not state['event_id'] and state['last_seen'] is not None and now-state['last_seen'] > .75:
                self._reset_candidate(state)
            job = self.jobs.get(state['event_id']) if state['event_id'] else None
            if job and job.get('alert_id'):
                state['alert_id'] = job['alert_id']
            if state['event_id']:
                status = 'alerted' if job and job['delivered'] else 'saving'
            elif now < state['rearm_after']:
                status = 'cooldown'
            elif state['first_seen'] is not None:
                status = 'confirming'
            else:
                status = 'idle'
            return {'state': status, 'confirmed_seconds': round(min(self.confirmation_seconds, now-state['first_seen']), 1) if state['first_seen'] is not None else 0,
                    'alert_id': state['alert_id'], 'cooldown_seconds': round(max(0, state['rearm_after']-now), 1)}

    async def end(self, camera_id):
        async with self.lock:
            state = self.states.get(str(camera_id))
            if state and state['event_id']:
                self._close_locked(state, self.clock())

    async def _run(self):
        while True:
            try:
                await asyncio.wait_for(self.delivery_ready.wait(), timeout=.5)
            except TimeoutError:
                pass
            self.delivery_ready.clear()
            async with self.lock:
                now = self.clock()
                for state in self.states.values():
                    if state['event_id'] and now-state['last_seen'] >= 3:
                        try:
                            self._close_locked(state, now)
                        except OSError:
                            log.error('Cannot persist incident end; retrying')
                pending = [key for key, job in self.jobs.items()
                           if (job['ended_at'] or not job['delivered'] or job['sent_version'] < job['version'])
                           and self.retries.get(key, (0, 0))[1] <= now]
            for event_id in pending[:10]:
                async with self.lock:
                    job = copy.deepcopy(self.jobs.get(event_id))
                if job is None:
                    continue
                try:
                    if not job['delivered']:
                        payload = {**job['event'], 'lastSeenAt': job['last_seen_at'], 'endedAt': job['ended_at']}
                        response = await self.client.post('/api/ai/incidents', json=payload)
                    else:
                        response = await self.client.put(f'/api/ai/incidents/{event_id}',
                            json={'lastSeenAt': job['last_seen_at'], 'endedAt': job['ended_at']})
                    response.raise_for_status()
                    async with self.lock:
                        current = self.jobs[event_id]
                        current['delivered'], current['sent_version'] = True, job['version']
                        if not job['delivered']:
                            current['alert_id'] = response.json()['alert']['id']
                        if current['ended_at'] and current['sent_version'] == current['version']:
                            (self.directory / f'{event_id}.json').unlink(missing_ok=True)
                            del self.jobs[event_id]
                        else:
                            await asyncio.to_thread(self._write, event_id)
                    self.retries.pop(event_id, None)
                except (httpx.HTTPError, ValueError, KeyError, OSError) as exc:
                    failures = self.retries.get(event_id, (0, 0))[0] + 1
                    self.retries[event_id] = (failures, self.clock() + min(30, 2 ** min(failures, 5)))
                    log.warning('Incident retained for retry', event_id=event_id, error_type=type(exc).__name__)
