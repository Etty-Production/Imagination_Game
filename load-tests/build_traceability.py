"""Строит матрицу трассируемости требований, тест-кейсов и работ."""

from __future__ import annotations

import csv
import json
import re
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REQS = json.loads((ROOT / "load-tests" / "requirements.json").read_text(encoding="utf-8"))
VERIFICATION = json.loads(
    (ROOT / "load-tests" / "verification.json").read_text(encoding="utf-8")
)
CASE_TEXT = (ROOT / "docs" / "testing" / "test-cases.md").read_text(encoding="utf-8")

# Разбор тест-кейсов и их прямых ссылок на требования.
cases = []
blocks = re.split(r"^### (TC-\d+):", CASE_TEXT, flags=re.M)
for index in range(1, len(blocks), 2):
    case_id = blocks[index]
    body = blocks[index + 1]
    reqs = sorted(set(re.findall(r"(?:BR|UR|FR|NFR)-\d{2}", body.split("**Статус:**")[0])))
    status = re.search(r"\*\*Статус:\*\*\s*([^\n.]+)", body)
    cases.append(
        {
            "id": case_id,
            "reqs": reqs,
            "status": status.group(1).strip() if status else "?",
        }
    )

tc_by_req: dict[str, list[str]] = {}
for case in cases:
    for requirement in case["reqs"]:
        tc_by_req.setdefault(requirement, []).append(case["id"])

verification = {row[0]: row[3].replace("✅ ", "").replace("❌ ", "") for row in VERIFICATION}

# Дочерние FR для UR и BR.
ur_children: dict[str, list[str]] = {}
for line in (ROOT / "docs" / "requirements.md").read_text(encoding="utf-8").splitlines():
    match = re.match(r"\| (UR-\d{2}) \| (FR-\d{2}(?:, FR-\d{2})*) \|", line)
    if match:
        ur_children[match.group(1)] = re.findall(r"FR-\d{2}", match.group(2))

fr_reqs = {req["id"]: req for req in REQS if req["type"] == "FR"}
br_children: dict[str, list[str]] = {}
for req in fr_reqs.values():
    source = re.search(r"(?:BR|UR)-\d{2}", req.get("source", ""))
    if source and source.group(0).startswith("BR-"):
        br_children.setdefault(source.group(0), []).append(req["id"])

AUTO = {
    "BR-01": "GameServiceTests, GameRoomTests, UI GameData",
    "BR-02": "WorldTests, GameRoomTests, SignalR probe T5",
    "BR-03": "AuthenticationHttpTests, MouseControllerHubTests, SecurityUiTests",
    "BR-04": "PlayerFlushServiceTests, PlayerRepositoryTests, manual DB failure",
    "BR-05": "build, static analysis, requirements/verification",
    "UR-01": "AuthenticationHttpTests, UI Login/Register",
    "UR-02": "GameHubTests, GameServiceTests, UI rooms",
    "UR-03": "GameRoomTests, UI game",
    "UR-04": "UI GameData, HUD checks",
    "UR-05": "GameRoomTests, UI game",
    "UR-06": "manual TC-24, UI game",
    "UR-07": "GameRoomTests, GameServiceTests",
    "UR-08": "GameRoomTests",
    "FR-01": "AuthenticationHttpTests.Register_*",
    "FR-02": "AuthenticationHttpTests.Login_*",
    "FR-03": "MouseControllerHubTests, SecurityUiTests",
    "FR-04": "GameHubTests.JoinRoom, GameServiceTests",
    "FR-05": "GameHubTests.CreateRoom/GetRooms, UI rooms",
    "FR-06": "GameRoomTests, GameServiceTests capacity",
    "FR-07": "GameRoomTests.Update_Countdown",
    "FR-08": "GameRoomTests round-over",
    "FR-09": "WorldTests",
    "FR-10": "GameRoomTests.SetInput",
    "FR-11": "GameRoomTests.Collision",
    "FR-12": "GameRoomTests last-life",
    "FR-13": "manual spectator TC-24",
    "FR-14": "GameRoomTests.DriveOffRoad",
    "FR-15": "GameServiceTests snapshot, UI negotiate, SignalR probe",
    "FR-16": "UI GameData/Responsive",
    "FR-17": "GameServiceTests.Leave",
    "FR-18": "PlayerRepositoryTests, PlayerFlushServiceTests",
    "FR-19": "нет реализации, ISSUE-002",
    "FR-20": "AuthenticationHttpTests, manual database failure",
    "FR-21": "MouseControllerHubTests",
    "NFR-01": "SignalR probe T5, GameServiceTests",
    "NFR-02": "SecurityUiTests, Postman security, MouseControllerHubTests",
    "NFR-03": "PlayerFlushServiceTests, manual database failure",
    "NFR-04": "dotnet build, static analysis T5",
    "NFR-05": "Test_LR1.Tests, 94 tests",
    "NFR-06": "нет теста, ISSUE-002",
    "NFR-07": "TC-30 FAIL, legacy rate-limit tests, ISSUE-003",
    "NFR-08": "Playwright UI 15 tests, 4 browsers, mobile emulation",
}

T4 = {
    "FR-01": "API registration",
    "FR-02": "API login/logout",
    "FR-03": "SEC identity",
    "FR-05": "UI rooms",
    "FR-13": "UI observer",
    "FR-15": "API negotiate",
    "FR-16": "UI HUD",
    "BR-03": "SEC",
    "UR-01": "UI auth",
    "UR-02": "UI rooms",
    "UR-04": "UI HUD",
    "UR-06": "UI observer",
    "NFR-02": "SEC",
    "NFR-08": "UI compatibility",
}

T5 = {
    "FR-15": "SignalR probe",
    "NFR-01": "load + SignalR probe",
    "NFR-04": "static analysis",
    "NFR-07": "SignalR input load",
    "BR-05": "static analysis",
}

DEFECTS = {
    "FR-19": "ISSUE-002 (Open); TC-28 FAIL",
    "NFR-06": "ISSUE-002 (Open)",
    "NFR-07": "ISSUE-003 (Open); TC-30 FAIL",
    "NFR-05": "ISSUE-001 (Resolved)",
    "NFR-08": "T4-001 (Resolved); T4-002 (Resolved)",
    "NFR-02": "T4-003 (Resolved)",
    "NFR-01": "T5-001 (Resolved)",
}


def direct_coverage(requirement: str) -> bool:
    return bool(tc_by_req.get(requirement))


def transitive_coverage(requirement: str) -> bool:
    if requirement.startswith("UR-"):
        return any(direct_coverage(child) for child in ur_children.get(requirement, []))
    if requirement.startswith("BR-"):
        return any(direct_coverage(child) for child in br_children.get(requirement, []))
    return False


def coverage_label(requirement: str) -> str:
    if direct_coverage(requirement):
        return "TC"
    if transitive_coverage(requirement):
        return "TC через FR"
    if AUTO.get(requirement) and AUTO[requirement] not in {"нет теста, ISSUE-002", "нет реализации, ISSUE-002"}:
        return "Работы"
    return "Нет"


def short(text: str, limit: int = 90) -> str:
    text = text.replace("|", "\\|")
    return text if len(text) <= limit else text[: limit - 1].rstrip() + "…"


rows = []
for req in REQS:
    rid = req["id"]
    tc = ", ".join(sorted(tc_by_req.get(rid, []), key=lambda value: int(value.split("-")[1]))) or "-"
    auto = AUTO.get(rid, "-")
    coverage = coverage_label(rid)
    rows.append(
        {
            "ID": rid,
            "Тип": req["type"],
            "Требование": short(req["text"]),
            "TC": tc,
            "Автотесты": auto,
            "Задание 4": T4.get(rid, "-"),
            "Задание 5": T5.get(rid, "-"),
            "Верификация": verification.get(rid, "-"),
            "Дефекты": DEFECTS.get(rid, "-"),
            "Покрытие": coverage,
        }
    )

direct = [row for row in rows if row["Покрытие"] == "TC"]
covered = [row for row in rows if row["Покрытие"] != "Нет"]
by_type = Counter(row["Тип"] for row in rows)
direct_by_type = Counter(row["Тип"] for row in direct)
covered_by_type = Counter(row["Тип"] for row in covered)
tc_orphans = [case["id"] for case in cases if not case["reqs"]]

uncovered = [row["ID"] for row in rows if row["Покрытие"] == "Нет"]
direct_missing = [row["ID"] for row in rows if row["Покрытие"] != "TC"]

summary = {
    "total": len(rows),
    "byType": dict(by_type),
    "directCoverage": len(direct),
    "directCoveragePercent": round(len(direct) / len(rows) * 100, 2),
    "directByType": dict(direct_by_type),
    "coveredWithTransitiveOrWorks": len(covered),
    "coveredWithTransitiveOrWorksPercent": round(len(covered) / len(rows) * 100, 2),
    "coveredByType": dict(covered_by_type),
    "uncovered": uncovered,
    "directlyUncovered": direct_missing,
    "testCaseOrphans": tc_orphans,
    "defectCounts": {
        "FR-19": 2,
        "NFR-07": 2,
        "NFR-08": 2,
        "NFR-05": 1,
        "NFR-06": 1,
        "NFR-02": 1,
        "NFR-01": 1,
    },
}

OUT = ROOT / "docs" / "testing-task-5"
OUT.mkdir(parents=True, exist_ok=True)

with (OUT / "traceability-matrix.csv").open("w", encoding="utf-8-sig", newline="") as stream:
    writer = csv.DictWriter(stream, fieldnames=list(rows[0].keys()))
    writer.writeheader()
    writer.writerows(rows)

(OUT / "traceability-summary.json").write_text(
    json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8"
)

lines = [
    "# Матрица трассируемости Rider Online",
    "",
    "Матрица связывает 42 требования, 32 тест-кейса, 94 автотеста, "
    "UI/API-проверки задания 4 и нагрузочные работы задания 5.",
    "",
    "Колонки: `TC`: тест-кейсы задания 3; `Автотесты`: `Test_LR1.Tests` "
    "задания 2; `Задание 4`: UI/API/security; `Задание 5`: нагрузка и "
    "линтер. Требования и верификация созданы в задании 1.",
    "",
    "## Сводка",
    "",
    f"- Всего требований: **{len(rows)}** "
    f"(BR {by_type['BR']}, UR {by_type['UR']}, FR {by_type['FR']}, NFR {by_type['NFR']}).",
    f"- Прямое покрытие тест-кейсами: **{len(direct)}/{len(rows)} "
    f"({summary['directCoveragePercent']}%)**.",
    f"- Покрытие с учётом дочерних FR и других работ: **{len(covered)}/{len(rows)} "
    f"({summary['coveredWithTransitiveOrWorksPercent']}%)**.",
    f"- Тест-кейсы без требования: **{len(tc_orphans)}**.",
    f"- Требования без покрытия: **{len(uncovered)}**"
    + (f" ({', '.join(uncovered)})." if uncovered else "."),
    "",
    "### Прямое покрытие по типам",
    "",
    "| Тип | Всего | Покрыто TC | Доля |",
    "|---|---:|---:|---:|",
]
for req_type in ("BR", "UR", "FR", "NFR"):
    total = by_type[req_type]
    covered_count = direct_by_type[req_type]
    percent = round(covered_count / total * 100, 1) if total else 0
    lines.append(f"| {req_type} | {total} | {covered_count} | {percent}% |")

lines += [
    "",
    "FR покрыты тест-кейсами полностью: 21/21. NFR покрыты напрямую только "
    "на 1/8 (TC-30), остальные подтверждаются автотестами, нагрузочным "
    "стендом, статическим анализом или ручной проверкой.",
    "",
    "## Матрица",
    "",
    "| ID | Требование | TC | Автотесты | Задание 4 | Задание 5 | Верификация | Дефекты | Покрытие |",
    "|---|---|---|---|---|---|---|---|---|",
]
for row in rows:
    lines.append(
        f"| {row['ID']} | {row['Требование']} | {row['TC']} | {row['Автотесты']} | "
        f"{row['Задание 4']} | {row['Задание 5']} | {row['Верификация']} | "
        f"{row['Дефекты']} | {row['Покрытие']} |"
    )

lines += [
    "",
    "## Требования без прямого тест-кейса",
    "",
    "Прямых тест-кейсов нет у 20 требований: "
    + ", ".join(direct_missing)
    + ".",
    "",
    "Из них 19 покрыты через дочерние FR, автотесты, UI/API-проверки или "
    "нагрузочный стенд. Единственное требование без тестовой проверки: "
    "**NFR-06**. Состояние комнат хранится в памяти и не переживает рестарт "
    "(ISSUE-002).",
    "",
    "## Тесты без требования",
    "",
    f"Тест-кейсов без требования: **{len(tc_orphans)}**. Все 32 кейса имеют "
    "поле «Связанное требование».",
    "",
    "В автотестах найден один сценарий вне SRS: "
    "`AuthenticationHttpTests.PrivacyPage_ReturnsContent`. Страница "
    "`/Home/Privacy` является шаблонной заглушкой и не описана в требованиях; "
    "тест можно считать избыточным или требующим отдельного требования.",
    "",
    "## Зоны риска по дефектам",
    "",
    "| Требование | Дефекты и падения | Статус | Риск |",
    "|---|---|---|---|",
    "| FR-19 | ISSUE-002, TC-28 FAIL | Open | Высокий: результаты заездов не сохраняются |",
    "| NFR-06 | ISSUE-002 | Open | Высокий: состояние комнат теряется при рестарте |",
    "| NFR-07 | ISSUE-003, TC-30 FAIL | Open | Средний: нет rate limit в GameHub |",
    "| NFR-08 | T4-001, T4-002 | Resolved | Средний: мобильная вёрстка и консоль SignalR |",
    "| NFR-02 | T4-003 | Resolved | Низкий: аудит аутентификации добавлен |",
    "| NFR-01 | T5-001 | Resolved | Средний: частота снимков была 21,6 Гц |",
    "| NFR-05 | ISSUE-001 | Resolved | Низкий: тесты добавлены в задании 2 |",
    "",
    "Больше всего записей у FR-19, NFR-07 и NFR-08 (по 2). Открытые "
    "риски сосредоточены в FR-19/NFR-06 (долговечность) и NFR-07 "
    "(ограничение частоты).",
]

(OUT / "traceability-matrix.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
print(json.dumps(summary, ensure_ascii=False, indent=2))
