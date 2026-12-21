#!/usr/bin/env python3
"""Generate Assets/Resources/Data/adjacency.json: which municipalities border each other.

Inputs (all committed):
  municipality_source.csv        ids and codes of the 62 municipalities
  municipality_land_borders.csv  land borders found by build_adjacency.py from
                                 国土数値情報 行政区域データ (国土交通省, 2025-01-01)
  sea_routes.csv                 regular passenger ship routes to the islands (島しょ部).
                                 Each link joins consecutive ports of call; 竹芝桟橋 is in 港区.
                                 Routes and stop order: 東京都 GO TOKYO「東京の島々へは船や
                                 飛行機でアクセス」(2026-05) and each operator's timetable.

The islands have no land border, so they are reached only by these sea links. Every
municipality must be reachable from every other through land and sea links.

Usage: python3 Unity/Tools/generate_adjacency.py
"""

import csv
import json
from collections import defaultdict
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
SOURCE_PATH = TOOLS_DIR / "municipality_source.csv"
LAND_PATH = TOOLS_DIR / "municipality_land_borders.csv"
SEA_PATH = TOOLS_DIR / "sea_routes.csv"
OUTPUT_PATH = TOOLS_DIR.parent / "Assets" / "Resources" / "Data" / "adjacency.json"

LAND_SOURCE = "国土数値情報 行政区域データ（国土交通省）2025年1月1日時点の境界から算出"
SEA_SOURCE = "東海汽船・伊豆諸島開発・小笠原海運の定期旅客航路（東京都 GO TOKYO 2026年5月時点）"


def read_csv(path):
    with path.open(encoding="utf-8", newline="") as source:
        return list(csv.DictReader(source))


def main():
    ids = {row["code"]: row["id"] for row in read_csv(SOURCE_PATH)}
    links = []
    seen = set()

    def add(code_a, code_b, entry):
        if code_a not in ids or code_b not in ids or code_a == code_b:
            raise SystemExit(f"Invalid link {code_a}-{code_b}")
        key = frozenset((code_a, code_b))
        if key in seen:
            raise SystemExit(f"Duplicate link {code_a}-{code_b}")
        seen.add(key)
        links.append({"a": ids[code_a], "b": ids[code_b], **entry})

    for row in read_csv(LAND_PATH):
        add(row["code_a"], row["code_b"], {"kind": "land", "boundaryMeters": int(row["boundary_m"]), "route": ""})
    for row in read_csv(SEA_PATH):
        add(row["code_a"], row["code_b"], {"kind": "sea", "boundaryMeters": 0, "route": f"{row['operator']} {row['route']}"})

    graph = defaultdict(set)
    for link in links:
        graph[link["a"]].add(link["b"])
        graph[link["b"]].add(link["a"])
    start = next(iter(ids.values()))
    reached, stack = {start}, [start]
    while stack:
        for neighbor in graph[stack.pop()] - reached:
            reached.add(neighbor)
            stack.append(neighbor)
    unreachable = sorted(set(ids.values()) - reached)
    if unreachable:
        raise SystemExit(f"Not reachable from {start}: {unreachable}")

    catalog = {"landSource": LAND_SOURCE, "seaSource": SEA_SOURCE, "links": links}
    OUTPUT_PATH.write_text(json.dumps(catalog, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    land = sum(link["kind"] == "land" for link in links)
    print(f"Wrote {land} land and {len(links) - land} sea links to {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
