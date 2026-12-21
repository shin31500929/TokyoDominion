#!/usr/bin/env python3
"""Find which of Tokyo's 62 municipalities share a land boundary, from official boundaries.

Input (large, not committed; download and unzip first):
  N03.geojson  国土数値情報 行政区域データ 東京都 2025-01-01 (国土交通省)
               https://nlftp.mlit.go.jp/ksj/gml/data/N03/N03-2025/N03-20250101_13_GML.zip
               file N03-20250101_13.geojson

Two municipalities are adjacent when their boundaries share a line, not just a point.
The shared length is measured on a 1 m wide strip around both areas in a local
equirectangular projection (latitude 35.7°), so it is approximate (±1%).
Areas coded 13000 (所属未定地, e.g. 鳥島 and the unassigned part of the 新海面処分場)
belong to no municipality and are ignored.

Output: municipality_land_borders.csv (code_a, name_a, code_b, name_b, boundary_m)

Usage: python3 Unity/Tools/build_adjacency.py <path to N03-20250101_13.geojson>
Requires: shapely
"""

import csv
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import numpy as np
import shapely
from shapely.geometry import shape
from shapely.ops import unary_union
from shapely.strtree import STRtree

TOOLS_DIR = Path(__file__).resolve().parent
SOURCE_PATH = TOOLS_DIR / "municipality_source.csv"
OUTPUT_PATH = TOOLS_DIR / "municipality_land_borders.csv"

UNASSIGNED_CODE = "13000"
REFERENCE_LATITUDE = 35.7
METERS_PER_DEGREE = np.array([111320.0 * math.cos(math.radians(REFERENCE_LATITUDE)), 110950.0])
STRIP_HALF_WIDTH_M = 0.5
# A shared line shorter than this is treated as a point contact (meeting at a corner).
MIN_SHARED_BOUNDARY_M = 10.0


def load_areas(geojson_path, codes):
    features = json.loads(Path(geojson_path).read_text(encoding="utf-8"))["features"]
    parts = defaultdict(list)
    for feature in features:
        code = feature["properties"]["N03_007"]
        if code != UNASSIGNED_CODE:
            parts[code].append(shape(feature["geometry"]))

    unknown = sorted(set(parts) - set(codes))
    missing = sorted(set(codes) - set(parts))
    if unknown or missing:
        raise SystemExit(f"N03 codes do not match municipality_source.csv: unknown {unknown}, missing {missing}")

    return {code: shapely.transform(unary_union(parts[code]), lambda xy: xy * METERS_PER_DEGREE) for code in codes}


def main():
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)

    with SOURCE_PATH.open(encoding="utf-8", newline="") as source:
        names = {row["code"]: row["name"] for row in csv.DictReader(source)}
    codes = sorted(names)
    areas = load_areas(sys.argv[1], codes)

    strips = [areas[code].buffer(STRIP_HALF_WIDTH_M) for code in codes]
    tree = STRtree(strips)
    borders = []
    for index, code in enumerate(codes):
        for other in tree.query(strips[index]):
            if other <= index:
                continue
            shared = strips[index].intersection(strips[other]).area / (2 * STRIP_HALF_WIDTH_M)
            if shared >= MIN_SHARED_BOUNDARY_M:
                borders.append((code, codes[other], round(shared)))

    with OUTPUT_PATH.open("w", encoding="utf-8", newline="") as output:
        writer = csv.writer(output, lineterminator="\n")
        writer.writerow(["code_a", "name_a", "code_b", "name_b", "boundary_m"])
        for code_a, code_b, length in sorted(borders):
            writer.writerow([code_a, names[code_a], code_b, names[code_b], length])
    print(f"Wrote {len(borders)} land borders to {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
