#!/usr/bin/env python3
"""Virtual multi-vendor attendance device simulator (Python standard library only)."""
import argparse
import json
import random
import time
import urllib.error
import urllib.request
import uuid
from collections import deque
from datetime import datetime, timezone
from pathlib import Path

BRANCHES = [
    {"id": "10000000-0000-4000-8000-000000000001", "code": "BR-RUH", "name": "Riyadh", "employees": range(1, 35)},
    {"id": "10000000-0000-4000-8000-000000000002", "code": "BR-JED", "name": "Jeddah", "employees": range(35, 68)},
    {"id": "10000000-0000-4000-8000-000000000003", "code": "BR-DMM", "name": "Dammam", "employees": range(68, 101)},
]
DEVICES = [
    (0,"RUH-ZK-01","ZKTeco","K40",["fingerprint"]),
    (0,"RUH-ZK-02","ZKTeco","SpeedFace",["fingerprint","face","card"]),
    (0,"RUH-HK-01","Hikvision","MinMoe",["face","card","pin"]),
    (0,"RUH-SP-01","Suprema","BioStation",["fingerprint","face","card"]),
    (1,"JED-ZK-01","ZKTeco","K40",["fingerprint"]),
    (1,"JED-AN-01","Anviz","FaceDeep",["face","fingerprint"]),
    (1,"JED-HK-01","Hikvision","MinMoe",["face","card","pin"]),
    (2,"DMM-ZK-01","ZKTeco","SpeedFace",["fingerprint","face","card"]),
    (2,"DMM-SP-01","Suprema","BioStation",["fingerprint","face","card"]),
    (2,"DMM-AN-01","Anviz","FaceDeep",["face","fingerprint"]),
]

class Simulator:
    def __init__(self, args):
        self.args = args
        self.queue = deque()
        self.outfile = open(args.output, "a", encoding="utf-8") if args.output else None
        self.sent = 0
        self.failed = 0

    def make_event(self):
        branch_idx, device_code, vendor, model, methods = random.choice(DEVICES)
        branch = BRANCHES[branch_idx]
        emp_num = random.choice(list(branch["employees"]))
        method = random.choice(methods)
        event_type = random.choice(["check_in", "check_out"])
        event_time = datetime.now(timezone.utc).isoformat()
        event_id = str(uuid.uuid4())
        return {
            "BranchId": branch["id"],
            "DeviceCode": device_code,
            "EmployeeCode": f"EMP-{emp_num:03d}",
            "EventTimeUtc": event_time,
            "VerificationMethod": method,
            "EventType": event_type,
            "VendorEventId": event_id,
            "RawPayload": json.dumps({"simulated": True, "vendor": vendor, "model": model,
                                       "branch": branch["code"], "deviceEventId": event_id}),
        }

    def deliver(self, event):
        if not self.args.api_url:
            if self.outfile:
                self.outfile.write(json.dumps(event, ensure_ascii=False) + "\n")
                self.outfile.flush()
            print(f"[SIMULATED] {event['DeviceCode']} | {event['EmployeeCode']} | {event['VerificationMethod']} | {event['EventType']}")
            self.sent += 1
            return True
        body = json.dumps(event).encode("utf-8")
        request = urllib.request.Request(self.args.api_url.rstrip("/") + "/api/v1/device-events", data=body,
                                         headers={"Content-Type": "application/json", "X-Agent-Key": self.args.api_key or ""},
                                         method="POST")
        try:
            with urllib.request.urlopen(request, timeout=10) as response:
                if response.status in (200, 202, 204):
                    self.sent += 1
                    print(f"[SENT] {event['DeviceCode']} -> {event['EmployeeCode']}")
                    return True
                raise RuntimeError(f"Unexpected HTTP status {response.status}")
        except (urllib.error.URLError, TimeoutError, RuntimeError) as exc:
            self.failed += 1
            print(f"[QUEUED] {event['DeviceCode']}: {exc}")
            return False

    def run(self):
        print("Virtual attendance simulator started: 3 branches / 10 devices / 100 employees")
        print("No real biometric data is collected; all events are synthetic. Ctrl+C to stop.")
        try:
            while True:
                for _ in range(self.args.events_per_cycle):
                    self.queue.append(self.make_event())
                if self.args.simulate_outage and int(time.time()) % 60 < 15:
                    print(f"[OUTAGE SIMULATION] holding {len(self.queue)} events for retry")
                else:
                    pending = len(self.queue)
                    for _ in range(pending):
                        event = self.queue[0]
                        if self.deliver(event):
                            self.queue.popleft()
                        else:
                            break
                print(f"Stats: delivered={self.sent}, queued={len(self.queue)}, failed_attempts={self.failed}")
                time.sleep(self.args.interval)
        except KeyboardInterrupt:
            print("\nStopped. Remaining queued events:", len(self.queue))
        finally:
            if self.outfile:
                self.outfile.close()

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Simulate 10 biometric devices across 3 branches")
    parser.add_argument("--api-url", help="Cloud API base URL; omit to write local synthetic events only")
    parser.add_argument("--api-key", help="Value configured as INGEST_API_KEY on the API")
    parser.add_argument("--interval", type=float, default=5, help="Seconds between event batches (default: 5)")
    parser.add_argument("--events-per-cycle", type=int, default=3, help="Synthetic events per cycle (default: 3)")
    parser.add_argument("--output", default="simulated-events.jsonl", help="Local JSONL output when --api-url is omitted")
    parser.add_argument("--simulate-outage", action="store_true", help="Hold events for 15 seconds of each minute")
    args = parser.parse_args()
    if args.interval < 0.2 or args.events_per_cycle < 1:
        parser.error("interval must be >= 0.2 and events-per-cycle must be >= 1")
    Simulator(args).run()
