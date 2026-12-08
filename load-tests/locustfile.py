"""HTTP-профиль нагрузки Rider Online для Locust."""

from __future__ import annotations

import itertools
import json
import os
import re
import threading
from pathlib import Path

import urllib3
from locust import HttpUser, between, task

urllib3.disable_warnings(urllib3.exceptions.InsecureRequestWarning)

TOKEN_PATTERN = re.compile(
    r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"'
)
USERS_FILE = Path(os.getenv("LOAD_USERS_FILE", "users.json"))
BASE_URL = os.getenv("LOAD_BASE_URL", "https://127.0.0.1:7001")

_USER_INDEX = itertools.count()
_USER_LOCK = threading.Lock()


def next_user(users: list[dict[str, str]]) -> dict[str, str]:
    with _USER_LOCK:
        index = next(_USER_INDEX)
    return users[index % len(users)]


def load_users() -> list[dict[str, str]]:
    if not USERS_FILE.exists():
        raise RuntimeError(
            f"Файл пользователей не найден: {USERS_FILE}. "
            "Сначала выполните prepare_users.py."
        )
    return json.loads(USERS_FILE.read_text(encoding="utf-8"))


class RiderHttpUser(HttpUser):
    host = BASE_URL
    wait_time = between(1, 3)

    def on_start(self) -> None:
        self.client.verify = False
        self.client.trust_env = False
        self.user_data = next_user(load_users())
        page = self.client.get("/Registration/Login", name="AUTH GET /Registration/Login")
        match = TOKEN_PATTERN.search(page.text)
        if page.status_code != 200 or not match:
            raise RuntimeError("Login page or antiforgery token is unavailable")

        response = self.client.post(
            "/Registration/Login",
            data={
                "Name": self.user_data["name"],
                "Password": self.user_data["password"],
                "__RequestVerificationToken": match.group(1),
            },
            name="AUTH POST /Registration/Login",
            allow_redirects=True,
        )
        if response.status_code != 200 or "game-canvas" not in response.text:
            raise RuntimeError(
                f"Login failed for {self.user_data['name']}: {response.status_code}"
            )

    @task(4)
    def game_page(self) -> None:
        with self.client.get(
            "/",
            name="GET / (game)",
            catch_response=True,
        ) as response:
            if response.status_code != 200:
                response.failure(f"status {response.status_code}")
            elif "game-canvas" not in response.text:
                response.failure("game canvas is absent")

    @task(2)
    def negotiate(self) -> None:
        with self.client.post(
            "/GameHub/negotiate?negotiateVersion=1",
            name="POST /GameHub/negotiate",
            catch_response=True,
        ) as response:
            if response.status_code != 200:
                response.failure(f"status {response.status_code}")
                return

            try:
                payload = response.json()
            except ValueError:
                response.failure("response is not JSON")
                return

            if not payload.get("connectionToken"):
                response.failure("connectionToken is absent")

    @task(1)
    def static_css(self) -> None:
        with self.client.get(
            "/css/game.css",
            name="GET /css/game.css",
            catch_response=True,
        ) as response:
            if response.status_code != 200:
                response.failure(f"status {response.status_code}")

    @task(1)
    def static_js(self) -> None:
        with self.client.get(
            "/js/game.js",
            name="GET /js/game.js",
            catch_response=True,
        ) as response:
            if response.status_code != 200:
                response.failure(f"status {response.status_code}")
