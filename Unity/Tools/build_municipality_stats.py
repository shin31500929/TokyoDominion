#!/usr/bin/env python3
"""Extract official statistics for Tokyo's 62 municipalities into municipality_stats.csv.

The raw files are large and are not committed. Download them first:

  ssds/      e-Stat「統計でみる市区町村のすがた2026」(総務省統計局, 2026-06-19)
             Excel tables A-J: https://www.e-stat.go.jp/stat-search/files?toukei=00200502&tstat=000001244297
             statInfId 000040463584 (A) ... 000040463593 (J), saved as A.xls ... J.xls
  N03.geojson 国土数値情報 行政区域データ 東京都 2025-01-01 (国土交通省)
             https://nlftp.mlit.go.jp/ksj/gml/data/N03/N03-2025/N03-20250101_13_GML.zip
  N02_Station.geojson 国土数値情報 鉄道データ 2024 (国土交通省), file UTF-8/N02-24_Station.geojson
             https://nlftp.mlit.go.jp/ksj/gml/data/N02/N02-24/N02-24_GML.zip
  crime.csv  警視庁「区市町村の町丁別、罪種別及び手口別認知件数」令和7年 (CSV, Shift_JIS)
             https://www.keishicho.metro.tokyo.lg.jp/about_mpd/jokyo_tokei/jokyo/ninchikensu.html

Usage: python3 Unity/Tools/build_municipality_stats.py <raw-data-directory>
Requires: xlrd, shapely
"""

import collections
import csv
import io
import json
import sys
from pathlib import Path

import xlrd
from shapely.geometry import shape
from shapely.ops import unary_union
from shapely.strtree import STRtree

TOOLS_DIR = Path(__file__).resolve().parent
SOURCE_PATH = TOOLS_DIR / "municipality_source.csv"
OUTPUT_PATH = TOOLS_DIR / "municipality_stats.csv"

# e-Stat item code -> output column. Survey years are those of the 2026 edition.
SSDS_ITEMS = {
    "A1101": "census_population_2020",
    "A1302": "working_age_population_2020",
    "A1801": "did_population_2020",
    "A6107": "daytime_population_2020",
    "A5104": "moved_out_2024",
    "B1101": "area_km2_2024",
    "B1103": "inhabitable_area_km2_2024",
    "C120110": "taxable_income_million_yen_2024",
    "C120120": "taxpayers_2024",
    "C2208": "private_employees_2021",
    "C3401": "manufacturing_shipments_million_yen_2023",
    "D3201": "revenue_million_yen_fy2022",
    "F1101": "labour_force_2020",
    "F1107": "unemployed_2020",
}
SSDS_FILES = "ABCDEFGHIJ"
HEADER_ROW = 7
CODE_COLUMN = 7
FIRST_DATA_ROW = 10


def read_ssds(raw_dir, codes):
    values = {code: {} for code in codes}
    for letter in SSDS_FILES:
        sheet = xlrd.open_workbook(str(raw_dir / "ssds" / f"{letter}.xls")).sheet_by_index(0)
        columns = {sheet.cell_value(HEADER_ROW, col): col for col in range(sheet.ncols)}
        for row in range(FIRST_DATA_ROW, sheet.nrows):
            code = str(sheet.cell_value(row, CODE_COLUMN)).strip()
            if code not in values:
                continue
            for item, name in SSDS_ITEMS.items():
                if item in columns:
                    cell = sheet.cell_value(row, columns[item])
                    # "..." = not applicable, "X" = confidential, "-" = none: treated as 0.
                    values[code][name] = cell if isinstance(cell, float) else 0.0
    for code, row in values.items():
        missing = [name for name in SSDS_ITEMS.values() if name not in row]
        if missing:
            raise SystemExit(f"{code}: missing e-Stat items {missing}")
    return values


def count_stations(raw_dir, codes):
    boundaries = json.loads((raw_dir / "N03.geojson").read_text(encoding="utf-8"))
    parts = collections.defaultdict(list)
    for feature in boundaries["features"]:
        code = feature["properties"]["N03_007"]
        if code in codes:
            parts[code].append(shape(feature["geometry"]))
    areas = {code: unary_union(polygons) for code, polygons in parts.items()}
    order = list(areas)
    tree = STRtree([areas[code] for code in order])

    stations = json.loads((raw_dir / "N02_Station.geojson").read_text(encoding="utf-8"))
    groups = collections.defaultdict(set)
    for feature in stations["features"]:
        point = shape(feature["geometry"]).interpolate(0.5, normalized=True)
        for index in tree.query(point):
            if areas[order[index]].contains(point):
                # N02_005g groups the same station across lines and operators.
                groups[order[index]].add(feature["properties"]["N02_005g"])
                break
    return {code: len(groups.get(code, ())) for code in codes}


def read_crimes(raw_dir, names_by_code):
    text = (raw_dir / "crime.csv").read_bytes().decode("cp932")
    counts = {}
    for row in list(csv.reader(io.StringIO(text)))[1:]:
        if row:
            counts[row[0]] = int(row[1])
    result = {}
    for code, name in names_by_code.items():
        # Each municipality has a "<name>計" total row, or only a bare "<name>" row when it has
        # no town-level entries. Labels may carry a county or island prefix (e.g. 西多摩郡瑞穂町計).
        matches = [value for label, value in counts.items() if label.endswith(name + "計")]
        if not matches:
            matches = [value for label, value in counts.items() if label.endswith(name)]
        if len(matches) != 1:
            raise SystemExit(f"{name}: expected one crime total row, found {len(matches)}")
        result[code] = matches[0]
    wards = sum(result[code] for code in result if code < "13200")
    if wards != counts.get("２３区計"):
        raise SystemExit(f"Ward crime total {wards} does not match ２３区計 {counts.get('２３区計')}")
    others = sum(result.values()) - wards
    if others != counts.get("多摩地区・島部計"):
        raise SystemExit(f"Tama/islands crime total {others} does not match {counts.get('多摩地区・島部計')}")
    return result


def main():
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    raw_dir = Path(sys.argv[1])
    with SOURCE_PATH.open(encoding="utf-8", newline="") as source:
        rows = list(csv.DictReader(source))
    names_by_code = {row["code"]: row["name"] for row in rows}

    ssds = read_ssds(raw_dir, names_by_code)
    stations = count_stations(raw_dir, set(names_by_code))
    crimes = read_crimes(raw_dir, names_by_code)

    columns = ["code", "name"] + list(SSDS_ITEMS.values()) + ["stations_2024", "crimes_2025"]
    with OUTPUT_PATH.open("w", encoding="utf-8", newline="") as output:
        writer = csv.writer(output, lineterminator="\n")
        writer.writerow(columns)
        for row in rows:
            code = row["code"]
            values = [ssds[code][name] for name in SSDS_ITEMS.values()]
            values = [int(v) if float(v).is_integer() else v for v in values]
            writer.writerow([code, row["name"]] + values + [stations[code], crimes[code]])
    print(f"Wrote {len(rows)} rows to {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
