"""Пробник реального SignalR-обмена: подключение, JoinRoom и SendInput."""

from __future__ import annotations

import argparse
import asyncio
import json
import re
import ssl
import statistics
import time
from pathlib import Path
from urllib.parse import quote, urlparse

import requests
import urllib3
import websockets

urllib3.disable_warnings(urllib3.exceptions.InsecureRequestWarning)

TOKEN_PATTERN = re.compile(
    r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"'
)
RECORD_SEPARATOR = "\x1e"


def login_and_negotiate(
    base_url: str,
    user: dict[str, str],
) -> tuple[str, str, float]:
    started = time.perf_counter()
    session = requests.Session()
    session.verify = False
    page = session.get(f"{base_url}/Registration/Login", timeout=20)
    page.raise_for_status()
    match = TOKEN_PATTERN.search(page.text)
    if not match:
        raise RuntimeError("Antiforgery token is absent")

    login = session.post(
        f"{base_url}/Registration/Login",
        data={
            "Name": user["name"],
            "Password": user["password"],
            "__RequestVerificationToken": match.group(1),
        },
        timeout=20,
        allow_redirects=True,
    )
    login.raise_for_status()
    if "game-canvas" not in login.text:
        raise RuntimeError(f"Login failed for {user['name']}")

    negotiate = session.post(
        f"{base_url}/GameHub/negotiate?negotiateVersion=1",
        timeout=20,
    )
    negotiate.raise_for_status()
    token = negotiate.json().get("connectionToken")
    if not token:
        raise RuntimeError("connectionToken is absent")

    cookie = "; ".join(f"{item.name}={item.value}" for item in session.cookies)
    return cookie, token, (time.perf_counter() - started) * 1000.0


def parse_messages(raw: str) -> list[dict]:
    messages = []
    for record in raw.split(RECORD_SEPARATOR):
        if not record.strip():
            continue
        try:
            messages.append(json.loads(record))
        except json.JSONDecodeError:
            messages.append({"type": -1, "raw": record})
    return messages


async def wait_for_join(websocket, timeout: float = 10.0) -> float:
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        remaining = max(0.1, deadline - time.monotonic())
        raw = await asyncio.wait_for(websocket.recv(), timeout=remaining)
        for message in parse_messages(raw):
            if message.get("type") == 3 and message.get("invocationId") == "join":
                if message.get("error"):
                    raise RuntimeError(f"JoinRoom failed: {message['error']}")
                return time.perf_counter()
    raise TimeoutError("JoinRoom completion did not arrive")


async def send_inputs(websocket, stop: asyncio.Event) -> int:
    sent = 0
    while not stop.is_set():
        payload = {
            "type": 1,
            "target": "SendInput",
            "arguments": [{"steer": 0, "throttle": True, "brake": False}],
        }
        await websocket.send(json.dumps(payload, separators=(",", ":")) + RECORD_SEPARATOR)
        sent += 1
        try:
            await asyncio.wait_for(stop.wait(), timeout=0.1)
        except TimeoutError:
            pass
    return sent


async def run_connection(
    base_url: str,
    websocket_base_url: str,
    user: dict[str, str],
    duration: float,
    ssl_context: ssl.SSLContext,
) -> dict:
    result = {
        "user": user["name"],
        "setupMs": None,
        "activeSeconds": 0.0,
        "snapshots": 0,
        "messages": 0,
        "inputs": 0,
        "errors": [],
        "snapshotIntervalsMs": [],
    }
    websocket = None
    stop = asyncio.Event()
    sender = None
    try:
        cookie, token, auth_ms = await asyncio.to_thread(
            login_and_negotiate, base_url, user
        )
        uri = f"{websocket_base_url}/GameHub?id={quote(token, safe='')}"
        setup_started = time.perf_counter()
        websocket = await websockets.connect(
            uri,
            additional_headers={"Cookie": cookie},
            ssl=ssl_context,
            open_timeout=10,
            ping_interval=20,
            max_size=4 * 1024 * 1024,
        )
        await websocket.send('{"protocol":"json","version":1}' + RECORD_SEPARATOR)
        await asyncio.wait_for(websocket.recv(), timeout=10)
        await websocket.send(
            json.dumps(
                {
                    "type": 1,
                    "target": "JoinRoom",
                    "arguments": [None],
                    "invocationId": "join",
                },
                separators=(",", ":"),
            )
            + RECORD_SEPARATOR
        )
        await wait_for_join(websocket)
        result["setupMs"] = auth_ms + (time.perf_counter() - setup_started) * 1000.0

        sender = asyncio.create_task(send_inputs(websocket, stop))
        active_started = time.perf_counter()
        deadline = time.monotonic() + duration
        last_snapshot = None
        while time.monotonic() < deadline:
            timeout = max(0.05, min(1.0, deadline - time.monotonic()))
            try:
                raw = await asyncio.wait_for(websocket.recv(), timeout=timeout)
            except TimeoutError:
                if time.monotonic() >= deadline:
                    break
                continue
            result["messages"] += 1
            for message in parse_messages(raw):
                if message.get("type") == 1 and message.get("target") == "Snapshot":
                    now = time.perf_counter()
                    result["snapshots"] += 1
                    if last_snapshot is not None:
                        result["snapshotIntervalsMs"].append(
                            (now - last_snapshot) * 1000.0
                        )
                    last_snapshot = now
                elif message.get("type") == 7:
                    result["errors"].append("close message")
        result["activeSeconds"] = round(time.perf_counter() - active_started, 2)
    except Exception as error:  # noqa: BLE001 - пробник должен собрать все ошибки
        result["errors"].append(f"{type(error).__name__}: {error}")
    finally:
        stop.set()
        if sender is not None:
            try:
                result["inputs"] = await sender
            except Exception as error:  # noqa: BLE001 - ошибка отправки входит в результат
                result["errors"].append(f"send: {type(error).__name__}: {error}")
        if websocket is not None:
            try:
                await websocket.close()
            except Exception:
                pass

    intervals = result["snapshotIntervalsMs"]
    active_seconds = max(0.001, result["activeSeconds"])
    if intervals:
        ordered = sorted(intervals)
        result["snapshotMeanMs"] = round(statistics.mean(intervals), 2)
        result["snapshotP95Ms"] = round(ordered[min(len(ordered) - 1, int(len(ordered) * 0.95))], 2)
        result["snapshotsPerSecond"] = round(result["snapshots"] / active_seconds, 2) if active_seconds else 0.0
    else:
        result["snapshotMeanMs"] = None
        result["snapshotP95Ms"] = None
        result["snapshotsPerSecond"] = 0.0
    result["snapshotIntervalsMs"] = [round(value, 2) for value in intervals]
    return result


async def run(args: argparse.Namespace) -> dict:
    users = json.loads(Path(args.users_file).read_text(encoding="utf-8"))
    if not users:
        raise RuntimeError("Файл пользователей пуст")

    ssl_context = ssl.create_default_context()
    ssl_context.check_hostname = False
    ssl_context.verify_mode = ssl.CERT_NONE

    parsed = urlparse(args.base_url)
    websocket_base_url = ("wss" if parsed.scheme == "https" else "ws") + f"://{parsed.netloc}"

    started = time.perf_counter()
    results = await asyncio.gather(
        *[
            run_connection(
                args.base_url,
                websocket_base_url,
                users[index % len(users)],
                args.duration,
                ssl_context,
            )
            for index in range(args.users)
        ]
    )
    total_seconds = time.perf_counter() - started

    snapshots = sum(item["snapshots"] for item in results)
    messages = sum(item["messages"] for item in results)
    inputs = sum(item["inputs"] for item in results)
    errors = [error for item in results for error in item["errors"]]
    setup = [item["setupMs"] for item in results if item["setupMs"] is not None]
    active_seconds = sum(item["activeSeconds"] for item in results)
    intervals = [
        value for item in results for value in item["snapshotIntervalsMs"]
    ]

    ordered = sorted(intervals)
    summary = {
        "users": args.users,
        "durationSeconds": args.duration,
        "actualSeconds": round(total_seconds, 2),
        "connectionCount": len(results),
        "connectionsWithErrors": sum(1 for item in results if item["errors"]),
        "errors": errors,
        "setupMsMean": round(statistics.mean(setup), 2) if setup else None,
        "setupMsP95": round(ordered_setup(setup), 2) if setup else None,
        "snapshots": snapshots,
        "snapshotsPerSecond": round(snapshots / active_seconds, 2) if active_seconds else 0.0,
        "messages": messages,
        "messagesPerSecond": round(messages / active_seconds, 2) if active_seconds else 0.0,
        "inputs": inputs,
        "snapshotMeanMs": round(statistics.mean(intervals), 2) if intervals else None,
        "snapshotP95Ms": round(ordered[min(len(ordered) - 1, int(len(ordered) * 0.95))], 2)
        if ordered
        else None,
        "connectionDetails": results,
    }
    return summary


def ordered_setup(values: list[float]) -> float:
    ordered = sorted(values)
    return ordered[min(len(ordered) - 1, int(len(ordered) * 0.95))]


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base-url", default="https://127.0.0.1:7001")
    parser.add_argument("--users", type=int, default=10)
    parser.add_argument("--duration", type=float, default=20)
    parser.add_argument("--users-file", default="users.json")
    parser.add_argument("--output", default="signalr-probe.json")
    args = parser.parse_args()

    summary = asyncio.run(run(args))
    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
    print(
        json.dumps(
            {
                key: summary[key]
                for key in (
                    "users",
                    "connectionCount",
                    "connectionsWithErrors",
                    "snapshotsPerSecond",
                    "messagesPerSecond",
                    "snapshotMeanMs",
                    "snapshotP95Ms",
                    "setupMsMean",
                )
            },
            ensure_ascii=False,
        )
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
