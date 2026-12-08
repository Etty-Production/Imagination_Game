"""Создаёт пул тестовых пользователей для нагрузочных прогонов."""

from __future__ import annotations

import argparse
import json
import re
import sys
import uuid
from datetime import datetime, timezone
from pathlib import Path

import requests
import urllib3

urllib3.disable_warnings(urllib3.exceptions.InsecureRequestWarning)

TOKEN_PATTERN = re.compile(
    r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"'
)
DEFAULT_PASSWORD = "Load5!2026"


def extract_token(html: str) -> str:
    match = TOKEN_PATTERN.search(html)
    if not match:
        raise RuntimeError("Antiforgery token not found on register page")
    return match.group(1)


def register_user(base_url: str, name: str, email: str, password: str) -> None:
    session = requests.Session()
    session.verify = False
    page = session.get(f"{base_url}/Registration/Register", timeout=20)
    page.raise_for_status()
    token = extract_token(page.text)
    response = session.post(
        f"{base_url}/Registration/Register",
        data={
            "Email": email,
            "DisplayName": name,
            "Password": password,
            "ConfirmPassword": password,
            "__RequestVerificationToken": token,
        },
        timeout=20,
        allow_redirects=True,
    )
    response.raise_for_status()
    if "game-canvas" not in response.text:
        raise RuntimeError(
            f"Registration for {name} did not reach the game page: {response.url}"
        )


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base-url", default="https://127.0.0.1:7001")
    parser.add_argument("--count", type=int, default=40)
    parser.add_argument("--output", default="load-tests/users.json")
    args = parser.parse_args()

    run_id = datetime.now(timezone.utc).strftime("%m%d%H%M%S")
    users = []
    for index in range(1, args.count + 1):
        suffix = uuid.uuid4().hex[:4]
        name = f"load5_{run_id}_{index:02d}_{suffix}"
        email = f"{name}@example.test"
        register_user(args.base_url, name, email, DEFAULT_PASSWORD)
        users.append(
            {
                "name": name,
                "email": email,
                "password": DEFAULT_PASSWORD,
            }
        )
        print(f"{index:02d}/{args.count}: {name}")

    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(users, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"users: {output}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
