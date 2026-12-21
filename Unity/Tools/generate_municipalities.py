#!/usr/bin/env python3
"""Generate Assets/Resources/Data/municipalities.json from official statistics.

Inputs (both committed):
  municipality_source.csv  code, name, type, region and current population
                           (東京都「東京都の人口（推計）」2026-11-01).
  municipality_stats.csv   official statistics extracted by build_municipality_stats.py
                           (e-Stat「統計でみる市区町村のすがた2026」, 国土数値情報, 警視庁).

Each game rating (0-100) comes from one or two official indicators, scaled across the
62 municipalities to 10-95 (see RATING_INDICATORS). Finance is FY2022 revenue in 億円.

Usage: python3 Unity/Tools/generate_municipalities.py
"""

import csv
import json
import math
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
SOURCE_PATH = TOOLS_DIR / "municipality_source.csv"
STATS_PATH = TOOLS_DIR / "municipality_stats.csv"
OUTPUT_PATH = TOOLS_DIR.parent / "Assets" / "Resources" / "Data" / "municipalities.json"

POPULATION_AS_OF = "2026-11-01"
POPULATION_SOURCE = "東京都の人口（推計）令和8年11月1日現在"
STATS_SOURCE = "e-Stat 統計でみる市区町村のすがた2026・国土数値情報・警視庁統計から算出"

RATING_MIN = 10.0
RATING_MAX = 95.0


def ratio(numerator, denominator):
    return lambda s: s[numerator] / s[denominator] if s[denominator] > 0 else 0.0


# rating -> list of (indicator, scale, higher_is_better). Indicators are averaged.
RATING_INDICATORS = {
    # 課税対象所得 / 納税義務者数 (総務省 市町村税課税状況等の調, 2024) and
    # 民営事業所の従業者数 / 人口 (経済センサス-活動調査, 2021)
    "economy": [
        (ratio("taxable_income_million_yen_2024", "taxpayers_2024"), "log", True),
        (ratio("private_employees_2021", "census_population_2020"), "log", True),
    ],
    # 製造品出荷額等 (経済構造実態調査, 2023)
    "industry": [
        (lambda s: s["manufacturing_shipments_million_yen_2023"], "log1p", True),
    ],
    # 鉄道駅数 / 可住地面積 (国土数値情報 鉄道2024, 社会・人口統計体系 2024) and
    # 人口集中地区人口比率 (国勢調査, 2020)
    "infrastructure": [
        (lambda s: s["stations_2024"] / s["inhabitable_area_km2_2024"], "log1p", True),
        (ratio("did_population_2020", "census_population_2020"), "linear", True),
    ],
    # 刑法犯認知件数 / 人口 (警視庁, 2025): fewer crimes = higher security
    "security": [
        (lambda s: 1000.0 * s["crimes_2025"] / s["census_population_2020"], "log1p", False),
    ],
    # 15～64歳人口 (国勢調査, 2020): manpower for the fictional militia
    "military": [
        (lambda s: s["working_age_population_2020"], "log", True),
    ],
    # 昼夜間人口比率 (国勢調査, 2020): how many people the area draws in
    "diplomacy": [
        (ratio("daytime_population_2020", "census_population_2020"), "log", True),
    ],
    # 完全失業率 (国勢調査, 2020) and 転出率 (住民基本台帳人口移動報告, 2024): lower = more stable
    "stability": [
        (ratio("unemployed_2020", "labour_force_2020"), "linear", False),
        (ratio("moved_out_2024", "census_population_2020"), "linear", False),
    ],
}


def transform(value, scale):
    if scale == "log":
        return math.log(max(value, 1e-9))
    if scale == "log1p":
        return math.log1p(max(value, 0.0))
    return value


def scaled_ratings(stats_rows, indicators):
    totals = [0.0] * len(stats_rows)
    for indicator, scale, higher_is_better in indicators:
        values = [transform(indicator(row), scale) for row in stats_rows]
        low, high = min(values), max(values)
        for index, value in enumerate(values):
            share = 0.5 if high == low else (value - low) / (high - low)
            totals[index] += share if higher_is_better else 1.0 - share
    return [round(RATING_MIN + (RATING_MAX - RATING_MIN) * total / len(indicators), 1) for total in totals]


def load_stats(codes):
    with STATS_PATH.open(encoding="utf-8", newline="") as source:
        stats = {}
        for row in csv.DictReader(source):
            stats[row["code"]] = {key: float(value) for key, value in row.items() if key not in ("code", "name")}
    missing = [code for code in codes if code not in stats]
    if missing:
        raise SystemExit(f"municipality_stats.csv is missing codes {missing}")
    return [stats[code] for code in codes]


def main():
    with SOURCE_PATH.open(encoding="utf-8", newline="") as source:
        rows = list(csv.DictReader(source))

    ids = [row["id"] for row in rows]
    if len(rows) != 62 or len(set(ids)) != len(ids):
        raise SystemExit(f"Expected 62 unique municipalities, got {len(rows)} rows / {len(set(ids))} ids.")

    stats_rows = load_stats([row["code"] for row in rows])
    ratings = {name: scaled_ratings(stats_rows, indicators) for name, indicators in RATING_INDICATORS.items()}

    municipalities = []
    for index, row in enumerate(rows):
        entry = {
            "id": row["id"],
            "code": row["code"],
            "name": row["name"],
            "type": row["type"],
            "region": row["region"],
            "population": int(row["population"]),
            "economy": ratings["economy"][index],
            "industry": ratings["industry"][index],
            # 歳入決算総額 (地方財政状況調査, FY2022) in 億円
            "finance": round(stats_rows[index]["revenue_million_yen_fy2022"] / 100.0),
            "infrastructure": ratings["infrastructure"][index],
            "security": ratings["security"][index],
            "military": ratings["military"][index],
            # 15～64歳人口 (国勢調査, 2020): the pool that troops are raised from
            "workingAgePopulation": int(stats_rows[index]["working_age_population_2020"]),
            "diplomacy": ratings["diplomacy"][index],
            "stability": ratings["stability"][index],
            "ownerId": row["id"],
        }
        municipalities.append(entry)

    catalog = {
        "populationAsOf": POPULATION_AS_OF,
        "populationSource": POPULATION_SOURCE,
        "statsSource": STATS_SOURCE,
        "municipalities": municipalities,
    }
    OUTPUT_PATH.write_text(json.dumps(catalog, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(rows)} municipalities to {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
