#!/usr/bin/env python3
"""Build the game map shapes of Tokyo's 62 municipalities from official boundaries.

Input (large, not committed; download and unzip first):
  N03.geojson  国土数値情報 行政区域データ 東京都 2025-01-01 (国土交通省)
               https://nlftp.mlit.go.jp/ksj/gml/data/N03/N03-2025/N03-20250101_13_GML.zip
               file N03-20250101_13.geojson

Mainland (23 wards and Tama, 53 municipalities) shares one map in kilometres, in a local
equirectangular projection (latitude 35.7°). Shared borders are simplified together
(shapely.coverage_simplify), so neighbours keep meeting without gaps or overlaps.

Each of the 9 island municipalities gets its own frame centred on its main island group,
because the islands spread over about 1,000 km of sea and would be invisible at mainland
scale. The game shows them in an inset with a scale per island. Only the main group of
islands is drawn (groups farther than ISLAND_GROUP_GAP_KM from it are left out, e.g.
小笠原村 shows 父島列島, where the ferry from Takeshiba arrives, but not 母島, 硫黄島, 南鳥島 or 沖ノ鳥島).
Areas coded 13000 (所属未定地) belong to no municipality and are left out.

Every polygon is triangulated here (earcut), so the game only has to draw triangles.

Output: Unity/Assets/Resources/Data/map_shapes.json

Usage: python3 Unity/Tools/build_map_shapes.py <path to N03-20250101_13.geojson>
Requires: shapely (2.1 or later), mapbox_earcut, numpy
"""

import csv
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import mapbox_earcut
import numpy as np
import shapely
from shapely.geometry import MultiPolygon, Polygon, shape
from shapely.ops import polylabel, unary_union

TOOLS_DIR = Path(__file__).resolve().parent
SOURCE_PATH = TOOLS_DIR / "municipality_source.csv"
OUTPUT_PATH = TOOLS_DIR.parent / "Assets" / "Resources" / "Data" / "map_shapes.json"

SOURCE_NAME = "国土数値情報 行政区域データ（国土交通省）N03-20250101_13 を加工"
UNASSIGNED_CODE = "13000"
ISLANDS_REGION = "islands"
MAINLAND_REFERENCE_LATITUDE = 35.7
KM_PER_DEGREE_LATITUDE = 110.95
KM_PER_DEGREE_LONGITUDE_AT_EQUATOR = 111.32

# Coverage simplification tolerance (about the side of the triangles removed), km.
MAINLAND_TOLERANCE_KM = 0.04
ISLAND_TOLERANCE_KM = 0.02
# Parts smaller than this are dropped (rocks, breakwaters, tiny reclaimed land), km².
MAINLAND_MIN_PART_KM2 = 0.02
ISLAND_MIN_PART_KM2 = 0.02
# Islands closer than this to each other belong to the same group, km.
ISLAND_GROUP_GAP_KM = 25.0
COORDINATE_DECIMALS = 3


def km_per_degree(latitude):
    return np.array([KM_PER_DEGREE_LONGITUDE_AT_EQUATOR * math.cos(math.radians(latitude)),
                     KM_PER_DEGREE_LATITUDE])


def polygons_of(geometry):
    if isinstance(geometry, Polygon):
        return [geometry]
    if isinstance(geometry, MultiPolygon):
        return list(geometry.geoms)
    return [part for part in getattr(geometry, "geoms", []) if isinstance(part, Polygon)]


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
    return {code: unary_union(parts[code]) for code in codes}


def project(geometry, origin_lon, origin_lat, latitude):
    scale = km_per_degree(latitude)
    origin = np.array([origin_lon, origin_lat])
    return shapely.transform(geometry, lambda xy: (xy - origin) * scale)


def drop_small_parts(geometry, min_area):
    parts = polygons_of(geometry)
    kept = [part for part in parts if part.area >= min_area]
    if not kept:
        kept = [max(parts, key=lambda part: part.area)]
    return MultiPolygon(kept) if len(kept) > 1 else kept[0]


def main_island_group(geometry, min_area):
    """Largest-area group of islands that lie within ISLAND_GROUP_GAP_KM of each other."""
    parts = [part for part in polygons_of(geometry) if part.area >= min_area]
    group_of = list(range(len(parts)))

    def root(index):
        while group_of[index] != index:
            group_of[index] = group_of[group_of[index]]
            index = group_of[index]
        return index

    for first in range(len(parts)):
        for second in range(first + 1, len(parts)):
            if parts[first].distance(parts[second]) <= ISLAND_GROUP_GAP_KM:
                group_of[root(first)] = root(second)

    groups = defaultdict(list)
    for index, part in enumerate(parts):
        groups[root(index)].append(part)
    main = max(groups.values(), key=lambda group: sum(part.area for part in group))
    return MultiPolygon(main) if len(main) > 1 else main[0], len(parts) - len(main)


def rounded(values):
    return [round(float(value), COORDINATE_DECIMALS) for value in values]


def shape_record(code, row, geometry, area):
    vertices = []
    triangles = []
    outlines = []
    total_area = 0.0
    triangulated_area = 0.0
    for polygon in polygons_of(geometry):
        polygon = shapely.orient_polygons(polygon)
        rings = [np.asarray(polygon.exterior.coords)[:-1]]
        rings += [np.asarray(interior.coords)[:-1] for interior in polygon.interiors]
        rings = [np.round(ring, COORDINATE_DECIMALS) for ring in rings if len(ring) >= 3]
        points = np.concatenate(rings)
        ring_ends = np.cumsum([len(ring) for ring in rings]).astype(np.uint32)
        indices = mapbox_earcut.triangulate_float64(points, ring_ends).reshape(-1, 3)

        a, b, c = points[indices[:, 0]], points[indices[:, 1]], points[indices[:, 2]]
        ab, ac = b - a, c - a
        triangulated_area += float(np.abs(ab[:, 0] * ac[:, 1] - ab[:, 1] * ac[:, 0]).sum() / 2.0)
        total_area += polygon.area

        offset = len(vertices) // 2
        vertices += rounded(points.ravel())
        triangles += [int(index) + offset for index in indices.ravel()]
        outlines += [{"points": rounded(ring.ravel())} for ring in rings]

    if abs(triangulated_area - total_area) > max(0.01, total_area * 0.01):
        raise SystemExit(f"{row['name']}: triangulation covers {triangulated_area:.3f} km² of {total_area:.3f} km²")

    largest = max(polygons_of(geometry), key=lambda polygon: polygon.area)
    label = polylabel(largest, tolerance=0.05)
    xmin, ymin, xmax, ymax = geometry.bounds
    return {
        "id": row["id"],
        "code": code,
        "area": area,
        "labelX": round(label.x, COORDINATE_DECIMALS),
        "labelY": round(label.y, COORDINATE_DECIMALS),
        "bounds": {"xMin": round(xmin, COORDINATE_DECIMALS), "yMin": round(ymin, COORDINATE_DECIMALS),
                   "xMax": round(xmax, COORDINATE_DECIMALS), "yMax": round(ymax, COORDINATE_DECIMALS)},
        "areaKm2": round(total_area, 2),
        "vertices": vertices,
        "triangles": triangles,
        "outlines": outlines,
    }


def main():
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)

    with SOURCE_PATH.open(encoding="utf-8", newline="") as source:
        rows = {row["code"]: row for row in csv.DictReader(source)}
    codes = sorted(rows)
    areas = load_areas(sys.argv[1], codes)

    mainland_codes = [code for code in codes if rows[code]["region"] != ISLANDS_REGION]
    island_codes = [code for code in codes if rows[code]["region"] == ISLANDS_REGION]

    mainland_lonlat = unary_union([areas[code] for code in mainland_codes])
    origin_lon, origin_lat = mainland_lonlat.centroid.x, mainland_lonlat.centroid.y
    projected = [drop_small_parts(project(areas[code], origin_lon, origin_lat, MAINLAND_REFERENCE_LATITUDE),
                                  MAINLAND_MIN_PART_KM2) for code in mainland_codes]
    simplified = shapely.coverage_simplify(np.array(projected, dtype=object), MAINLAND_TOLERANCE_KM)
    shapes = [shape_record(code, rows[code], shapely.make_valid(geometry), "mainland")
              for code, geometry in zip(mainland_codes, simplified)]

    for code in island_codes:
        lonlat = areas[code]
        # Pick the main group in a rough projection first, then re-project around it.
        rough = project(lonlat, lonlat.centroid.x, lonlat.centroid.y, lonlat.centroid.y)
        group, omitted = main_island_group(rough, ISLAND_MIN_PART_KM2)
        rough_origin = np.array([lonlat.centroid.x, lonlat.centroid.y])
        rough_scale = km_per_degree(lonlat.centroid.y)
        group_lonlat = shapely.transform(group, lambda xy: xy / rough_scale + rough_origin)
        centre = group_lonlat.centroid
        local = project(group_lonlat, centre.x, centre.y, centre.y)
        local = shapely.make_valid(shapely.coverage_simplify(local, ISLAND_TOLERANCE_KM))
        shapes.append(shape_record(code, rows[code], local, "islands"))
        if omitted:
            print(f"{rows[code]['name']}: {omitted} distant island part(s) left out of the map")

    mainland_bounds = unary_union([shapely.box(s["bounds"]["xMin"], s["bounds"]["yMin"],
                                               s["bounds"]["xMax"], s["bounds"]["yMax"])
                                   for s in shapes if s["area"] == "mainland"]).bounds
    catalog = {
        "source": SOURCE_NAME,
        "unit": "km",
        "mainlandOriginLongitude": round(origin_lon, 6),
        "mainlandOriginLatitude": round(origin_lat, 6),
        "mainlandBounds": dict(zip(["xMin", "yMin", "xMax", "yMax"],
                                   [round(value, COORDINATE_DECIMALS) for value in mainland_bounds])),
        "shapes": shapes,
    }
    OUTPUT_PATH.write_text(json.dumps(catalog, ensure_ascii=False, separators=(",", ":")) + "\n",
                           encoding="utf-8")
    vertex_count = sum(len(s["vertices"]) // 2 for s in shapes)
    print(f"Wrote {len(shapes)} shapes ({vertex_count} vertices, "
          f"{OUTPUT_PATH.stat().st_size // 1024} KiB) to {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
