#!/usr/bin/env python3
"""Generate Assets/Resources/Data/municipalities.json from municipality_source.csv.

Official values (code, name, type, population) come from the CSV. Population is the
Tokyo Metropolitan Government estimate "東京都の人口（推計）" as of 2026-11-01.
Game ratings (economy, industry, ...) are provisional balance values derived from
population and a few regional traits; they are fictional and not real statistics.

Usage: python3 Unity/Tools/generate_municipalities.py
"""

import csv
import json
import math
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
SOURCE_PATH = TOOLS_DIR / "municipality_source.csv"
OUTPUT_PATH = TOOLS_DIR.parent / "Assets" / "Resources" / "Data" / "municipalities.json"

POPULATION_AS_OF = "2026-11-01"
POPULATION_SOURCE = "東京都の人口（推計）令和8年11月1日現在"

# Business districts get extra economy, finance and diplomacy.
CENTRAL_BONUS = {
    "tokyo_chiyoda": 1.0,
    "tokyo_chuo": 0.85,
    "tokyo_minato": 0.85,
    "tokyo_shinjuku": 0.5,
    "tokyo_shibuya": 0.5,
    "tokyo_shinagawa": 0.3,
    "tokyo_toshima": 0.25,
    "tokyo_tachikawa": 0.25,
    "tokyo_musashino": 0.2,
}

# Areas known for manufacturing or logistics get extra industry.
INDUSTRIAL_IDS = {
    "tokyo_ota", "tokyo_koto", "tokyo_sumida", "tokyo_katsushika", "tokyo_adachi",
    "tokyo_itabashi", "tokyo_edogawa", "tokyo_arakawa", "tokyo_hachioji", "tokyo_fuchu",
    "tokyo_hino", "tokyo_hamura", "tokyo_mizuho", "tokyo_akishima", "tokyo_musashimurayama",
}

MIN_LOG_POPULATION = math.log10(100)
MAX_LOG_POPULATION = math.log10(1_000_000)


def clamp_rating(value):
    return round(min(100.0, max(0.0, value)), 1)


def population_score(population):
    score = (math.log10(max(population, 1)) - MIN_LOG_POPULATION) / (MAX_LOG_POPULATION - MIN_LOG_POPULATION)
    return min(1.0, max(0.0, score))


def build_entry(row):
    population = int(row["population"])
    region = row["region"]
    municipality_id = row["id"]
    p = population_score(population)
    central = CENTRAL_BONUS.get(municipality_id, 0.0)
    industrial = municipality_id in INDUSTRIAL_IDS
    islands = region == "islands"
    wards = region == "ku"

    infrastructure_base = 58.0 if wards else (20.0 if islands else 32.0)
    return {
        "id": municipality_id,
        "code": row["code"],
        "name": row["name"],
        "type": row["type"],
        "region": region,
        "population": population,
        "economy": clamp_rating(22.0 + 45.0 * p + 25.0 * central),
        "industry": clamp_rating(18.0 + 38.0 * p + (18.0 if industrial else 0.0) - (8.0 if islands else 0.0)),
        "finance": float(round(120.0 + 1.1 * population / 1000.0 + 1000.0 * central)),
        "infrastructure": clamp_rating(infrastructure_base + 30.0 * p + 10.0 * central),
        "security": clamp_rating(78.0 - 18.0 * p + (6.0 if islands else 0.0)),
        "military": clamp_rating(25.0 + 35.0 * p),
        "diplomacy": clamp_rating(45.0 + 20.0 * central + (8.0 if islands else 0.0)),
        "stability": clamp_rating(74.0 - 12.0 * p + (5.0 if islands else 0.0)),
        "ownerId": municipality_id,
    }


def main():
    with SOURCE_PATH.open(encoding="utf-8", newline="") as source:
        rows = list(csv.DictReader(source))

    ids = [row["id"] for row in rows]
    if len(rows) != 62 or len(set(ids)) != len(ids):
        raise SystemExit(f"Expected 62 unique municipalities, got {len(rows)} rows / {len(set(ids))} ids.")

    catalog = {
        "populationAsOf": POPULATION_AS_OF,
        "populationSource": POPULATION_SOURCE,
        "municipalities": [build_entry(row) for row in rows],
    }
    OUTPUT_PATH.write_text(json.dumps(catalog, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(rows)} municipalities to {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
