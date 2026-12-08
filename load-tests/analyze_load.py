"""Строит сводку и графики по CSV-отчётам Locust."""

from __future__ import annotations

import csv
import json
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt

ROOT = Path(__file__).resolve().parents[1]
EVIDENCE = ROOT / "docs" / "testing-task-5" / "evidence" / "load"

RUNS = [
    ("recovery-1u", 1, "1 (прогрев)"),
    ("baseline-1u", 1, "1 (холодный старт)"),
    ("load-10u", 10, "10"),
    ("stress-20u", 20, "20"),
    ("stress-30u", 30, "30"),
    ("stress-40u", 40, "40"),
    ("stress-80u", 80, "80"),
    ("stress-120u", 120, "120"),
    ("stress-200u", 200, "200"),
]


def read_run(name: str) -> dict | None:
    path = EVIDENCE / f"{name}_stats.csv"
    if not path.exists():
        return None
    with path.open(encoding="utf-8") as stream:
        rows = list(csv.DictReader(stream))

    def pick(endpoint: str) -> dict | None:
        return next((row for row in rows if row["Name"] == endpoint), None)

    aggregate = pick("Aggregated")
    if aggregate is None:
        return None

    def p95(row: dict | None) -> float | None:
        if row is None or not row.get("95%"):
            return None
        return float(row["95%"])

    request_count = int(aggregate["Request Count"])
    failure_count = int(aggregate["Failure Count"])
    return {
        "name": name,
        "users": None,
        "requests": request_count,
        "failures": failure_count,
        "errorRatePercent": round(failure_count / request_count * 100, 4)
        if request_count
        else 0.0,
        "requestsPerSecond": round(float(aggregate["Requests/s"]), 2),
        "aggregateP95Ms": p95(aggregate),
        "gameP95Ms": p95(pick("GET / (game)")),
        "negotiateP95Ms": p95(pick("POST /GameHub/negotiate")),
        "authP95Ms": p95(pick("AUTH POST /Registration/Login")),
    }


def main() -> None:
    runs = []
    for name, users, _ in RUNS:
        run = read_run(name)
        if run is not None:
            run["users"] = users
            runs.append(run)

    summary = {
        "runs": runs,
        "steadyStateP95ThresholdMs": 100,
        "authP95ThresholdMs": 500,
        "degradationRun": next(
            (
                run
                for run in runs
                if run["users"] >= 10
                and run["gameP95Ms"] is not None
                and run["gameP95Ms"] > 100
                and run["negotiateP95Ms"] is not None
                and run["negotiateP95Ms"] > 100
            ),
            None,
        ),
        "maxRequestsPerSecond": max((run["requestsPerSecond"] for run in runs), default=0),
    }
    (EVIDENCE / "summary.json").write_text(
        json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8"
    )

    # Для графика используется прогретый baseline 1u; холодный старт остаётся в таблице.
    chart_runs = [run for run in runs if run["name"] != "baseline-1u"]
    users = [run["users"] for run in chart_runs]

    plt.figure(figsize=(10, 6))
    for key, label, color in [
        ("aggregateP95Ms", "Все запросы", "#4c78a8"),
        ("authP95Ms", "Вход", "#e45756"),
        ("gameP95Ms", "Игровая страница", "#54a24b"),
        ("negotiateP95Ms", "SignalR negotiate", "#b279a2"),
    ]:
        plt.plot(users, [run[key] for run in chart_runs], marker="o", label=label, color=color)
    plt.axhline(100, color="#999999", linestyle="--", linewidth=1, label="Порог 100 мс")
    plt.title("Время отклика p95 в зависимости от числа пользователей")
    plt.xlabel("Виртуальные пользователи")
    plt.ylabel("p95, мс")
    plt.xticks(users)
    plt.grid(alpha=0.25)
    plt.legend()
    plt.tight_layout()
    plt.savefig(EVIDENCE / "response-time-vs-users.png", dpi=160)
    plt.close()

    plt.figure(figsize=(10, 5))
    plt.bar([str(run["users"]) for run in chart_runs], [run["requestsPerSecond"] for run in chart_runs],
            color="#4c78a8")
    plt.title("Пропускная способность HTTP-профиля")
    plt.xlabel("Виртуальные пользователи")
    plt.ylabel("Запросов в секунду")
    plt.grid(axis="y", alpha=0.25)
    for index, run in enumerate(chart_runs):
        plt.text(index, run["requestsPerSecond"] + 2, f'{run["requestsPerSecond"]:.1f}',
                 ha="center", fontsize=9)
    plt.tight_layout()
    plt.savefig(EVIDENCE / "throughput-vs-users.png", dpi=160)
    plt.close()

    signalr = []
    for name, users in [
        ("signalr-1u", 1),
        ("signalr-10u", 10),
        ("signalr-20u", 20),
        ("signalr-30u", 30),
        ("signalr-40u", 40),
        ("signalr-80u", 80),
        ("signalr-120u", 120),
    ]:
        path = EVIDENCE / f"{name}.json"
        if not path.exists():
            continue
        payload = json.loads(path.read_text(encoding="utf-8"))
        signalr.append(
            {
                "users": users,
                "snapshotsPerSecond": payload["snapshotsPerSecond"],
                "snapshotP95Ms": payload["snapshotP95Ms"],
                "setupMsMean": payload["setupMsMean"],
                "errors": payload["connectionsWithErrors"],
            }
        )
    (EVIDENCE / "signalr-summary.json").write_text(
        json.dumps(signalr, ensure_ascii=False, indent=2), encoding="utf-8"
    )

    figure, axis = plt.subplots(figsize=(10, 5))
    axis.plot(
        [item["users"] for item in signalr],
        [item["snapshotsPerSecond"] for item in signalr],
        marker="o",
        color="#54a24b",
        label="Снимков в секунду",
    )
    axis.set_xlabel("SignalR-соединения")
    axis.set_ylabel("Снимков в секунду на соединение", color="#54a24b")
    axis.tick_params(axis="y", labelcolor="#54a24b")
    axis.grid(alpha=0.25)
    axis2 = axis.twinx()
    axis2.plot(
        [item["users"] for item in signalr],
        [item["setupMsMean"] for item in signalr],
        marker="s",
        color="#4c78a8",
        label="Установка соединения, мс",
    )
    axis2.set_ylabel("Установка соединения, мс", color="#4c78a8")
    axis2.tick_params(axis="y", labelcolor="#4c78a8")
    axis.set_title("SignalR: частота снимков и стоимость подключения")
    figure.tight_layout()
    figure.savefig(EVIDENCE / "signalr-vs-users.png", dpi=160)
    plt.close(figure)

    print(json.dumps({
        "runs": len(runs),
        "maxRequestsPerSecond": summary["maxRequestsPerSecond"],
        "degradation": summary["degradationRun"],
    }, ensure_ascii=False))


if __name__ == "__main__":
    main()
