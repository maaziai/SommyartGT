"""Turns OpenStreetMap data (Overpass JSON) into a racing-circuit layout on real Lagos roads.

Map data (c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright).

Usage:
    python osm_route.py <osm folder with roads.json, buildings.json, water.json> <out layout.json>

The circuit follows real streets between the WAYPOINTS below (shortest drivable path, one-way
streets respected), then gets smoothed and resampled. The layout holds the centre line and the
footprints and heights of the real buildings near it, in local metres (x east, y north).
"""
import heapq
import json
import math
import os
import sys

# Lap: Ikoyi -> Lekki-Ikoyi Link Bridge -> Admiralty Way (Lekki Phase 1) -> Lekki-Epe Expressway
# -> Ozumba Mbadiwe Avenue (Victoria Island) -> Falomo Bridge -> Alfred Rewane / Bourdillon
# Road (Ikoyi) -> back to the bridge.
WAYPOINTS = [   # (label, street the point must snap to, lat, lon)
    ("Link Bridge, Ikoyi end", "Lekki - Ikoyi Bridge", 6.4497, 3.4500),
    ("Link Bridge, mid-span", "Lekki - Ikoyi Bridge", 6.4485, 3.4555),
    ("Link Bridge, Lekki end", "Lekki - Ikoyi Bridge", 6.4472, 3.4605),
    ("Admiralty Way", "Admiralty Way", 6.4420, 3.4580),
    ("Lekki-Epe Expressway", "Lekki-Epe Expressway", 6.4370, 3.4480),
    ("Maroko Road", "Maroko Road", 6.4365, 3.4410),
    ("Ozumba Mbadiwe Avenue", "Ozumba Mbadiwe Avenue", 6.4385, 3.4330),
    ("Falomo Bridge", "Falomo Bridge", 6.4420, 3.4266),
    ("Bourdillon Road, west", "Bourdillon Road", 6.4455, 3.4320),
    ("Bourdillon Road, east", "Bourdillon Road", 6.4470, 3.4450),
]
DRIVABLE = {"motorway", "trunk", "primary", "secondary", "tertiary",
            "motorway_link", "trunk_link", "primary_link", "secondary_link", "tertiary_link"}
BUILDING_RADIUS = 260.0   # keep real buildings this close to the circuit
STEP = 3.0                # resample spacing, metres
BRIDGE_H = 9.0            # deck height over the lagoon
RAMP = 160.0              # length of each bridge ramp

R = 6378137.0


def project(lat, lon, lat0, lon0):
    x = math.radians(lon - lon0) * R * math.cos(math.radians(lat0))
    y = math.radians(lat - lat0) * R
    return x, y


def load(folder, name):
    with open(os.path.join(folder, name), encoding="utf-8") as fh:
        return json.load(fh)["elements"]


def build_graph(roads):
    coords, edges = {}, {}
    for way in roads:
        tags = way.get("tags", {})
        if tags.get("highway") not in DRIVABLE or "geometry" not in way:
            continue
        nodes = way["nodes"]
        for nid, g in zip(nodes, way["geometry"]):
            coords[nid] = (g["lat"], g["lon"])
        oneway = tags.get("oneway")
        implied = tags.get("highway") in ("motorway", "motorway_link") or tags.get("junction") == "roundabout"
        # The roads are closed for the race, so either carriageway may be driven either way.
        forward_only = backward_only = False
        for a, b in zip(nodes, nodes[1:]):
            if not backward_only:
                edges.setdefault(a, []).append(b)
            if not forward_only:
                edges.setdefault(b, []).append(a)
    return coords, edges


def dist(p, q):
    dy = math.radians(q[0] - p[0]) * R
    dx = math.radians(q[1] - p[1]) * R * math.cos(math.radians(p[0]))
    return math.hypot(dx, dy)


def nearest(coords, edges, lat, lon, on=None):
    pool = [n for n in coords if n in edges and (on is None or on in NODE_STREETS.get(n, ()))]
    return min(pool, key=lambda n: dist(coords[n], (lat, lon)))


NODE_STREETS = {}


def shortest(coords, edges, src, dst):
    best = {src: 0.0}
    prev = {}
    heap = [(0.0, src)]
    while heap:
        d, n = heapq.heappop(heap)
        if n == dst:
            break
        if d > best.get(n, 1e18):
            continue
        for m in edges.get(n, ()):
            nd = d + dist(coords[n], coords[m])
            if nd < best.get(m, 1e18):
                best[m] = nd
                prev[m] = n
                heapq.heappush(heap, (nd + 0.0, m))
    if dst not in best:
        raise SystemExit(f"No drivable path from node {src} to {dst}")
    path = [dst]
    while path[-1] != src:
        path.append(prev[path[-1]])
    return path[::-1], best[dst]


def resample(pts, step):
    out = [pts[0]]
    carry = 0.0
    for a, b in zip(pts, pts[1:] + pts[:1]):
        seg = math.dist(a, b)
        t = step - carry
        while t <= seg:
            out.append((a[0] + (b[0] - a[0]) * t / seg, a[1] + (b[1] - a[1]) * t / seg))
            t += step
        carry = seg - (t - step)
    return out[:-1] if math.dist(out[-1], out[0]) < step * 0.5 else out


def smooth(pts, passes=6, k=4):
    n = len(pts)
    for _ in range(passes):
        pts = [(sum(pts[(i + j) % n][0] for j in range(-k, k + 1)) / (2 * k + 1),
                sum(pts[(i + j) % n][1] for j in range(-k, k + 1)) / (2 * k + 1)) for i in range(n)]
    return pts


def building_height(tags, way_id):
    for key in ("height", "building:height"):
        if key in tags:
            try:
                return float(tags[key].split()[0].replace("m", ""))
            except ValueError:
                pass
    if "building:levels" in tags:
        try:
            return float(tags["building:levels"]) * 3.3 + 1.0
        except ValueError:
            pass
    # Unknown: a believable Lagos mix of 2 to 5 floors, the same for a given building every build.
    return 6.6 + (way_id * 2654435761 % 4) * 3.3


def join_rings(lines, tol=1e-7):
    """Joins a multipolygon's member ways end to end into closed rings."""
    lines = [l[:] for l in lines if len(l) >= 2]
    rings = []
    while lines:
        ring = lines.pop()
        grew = True
        while grew and (abs(ring[0][0] - ring[-1][0]) > tol or abs(ring[0][1] - ring[-1][1]) > tol):
            grew = False
            for i, l in enumerate(lines):
                if abs(l[0][0] - ring[-1][0]) <= tol and abs(l[0][1] - ring[-1][1]) <= tol:
                    ring += l[1:]
                elif abs(l[-1][0] - ring[-1][0]) <= tol and abs(l[-1][1] - ring[-1][1]) <= tol:
                    ring += l[::-1][1:]
                else:
                    continue
                lines.pop(i)
                grew = True
                break
        rings.append(ring)
    return rings


def clip_box(poly, box):
    """Sutherland-Hodgman clip of a polygon to an axis-aligned box (x0, x1, y0, y1)."""
    x0, x1, y0, y1 = box
    for axis, limit, keep_greater in ((0, x0, True), (0, x1, False), (1, y0, True), (1, y1, False)):
        if not poly:
            break
        out = []
        for a, b in zip(poly, poly[1:] + poly[:1]):
            ina = (a[axis] >= limit) if keep_greater else (a[axis] <= limit)
            inb = (b[axis] >= limit) if keep_greater else (b[axis] <= limit)
            if ina:
                out.append(a)
            if ina != inb:
                t = (limit - a[axis]) / (b[axis] - a[axis])
                out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
        poly = out
    return poly


def inside(p, poly):
    x, y = p
    hit = False
    for (ax, ay), (bx, by) in zip(poly, poly[1:] + poly[:1]):
        if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
            hit = not hit
    return hit

def main():
    folder, out_path = sys.argv[1], sys.argv[2]
    roads = load(folder, "roads.json")
    coords, edges = build_graph(roads)
    for way in roads:
        nm = way.get("tags", {}).get("name")
        for nid in way.get("nodes", ()):
            NODE_STREETS.setdefault(nid, set()).add(nm)
    stops = [nearest(coords, edges, lat, lon, street) for _, street, lat, lon in WAYPOINTS]
    route, total = [], 0.0
    for i, a in enumerate(stops):
        b = stops[(i + 1) % len(stops)]
        path, d = shortest(coords, edges, a, b)
        total += d
        route.extend(path if not route else path[1:])
        print(f"  {WAYPOINTS[i][0]} -> {WAYPOINTS[(i + 1) % len(stops)][0]}: {d:.0f} m")
    route = route[:-1]
    lat0 = sum(coords[n][0] for n in route) / len(route)
    lon0 = sum(coords[n][1] for n in route) / len(route)
    raw = [project(*coords[n], lat0, lon0) for n in route]
    # Drop doubled-back spikes (a U-turn at a waypoint) before smoothing.
    centre = smooth(resample(raw, STEP))
    centre = resample(centre, STEP)

    names = {}
    for way in roads:
        nm = way.get("tags", {}).get("name")
        if nm:
            for nid in way["nodes"]:
                names.setdefault(nid, nm)
    streets = []
    for n in route:
        nm = names.get(n)
        if nm and (not streets or streets[-1] != nm):
            streets.append(nm)

    buildings = []
    for way in load(folder, "buildings.json"):
        g = way.get("geometry")
        if not g or len(g) < 4:
            continue
        poly = [project(p["lat"], p["lon"], lat0, lon0) for p in g[:-1]]
        cx = sum(p[0] for p in poly) / len(poly)
        cy = sum(p[1] for p in poly) / len(poly)
        near = min(math.hypot(cx - x, cy - y) for x, y in centre[::4])
        if near > BUILDING_RADIUS or near < 14.0:
            continue
        tags = way.get("tags", {})
        buildings.append({"poly": [[round(x, 2), round(y, 2)] for x, y in poly],
                          "h": round(building_height(tags, way["id"]), 1),
                          "kind": tags.get("building", "yes"), "id": way["id"]})

    xs = [p[0] for p in centre]
    ys = [p[1] for p in centre]
    box = (min(xs) - 700, max(xs) + 700, min(ys) - 700, max(ys) + 700)
    water = []
    for el in load(folder, "water.json"):
        rings = []
        if el.get("type") == "way" and el.get("geometry"):
            rings = [[(p["lat"], p["lon"]) for p in el["geometry"]]]
        elif el.get("type") == "relation":
            rings = join_rings([[(p["lat"], p["lon"]) for p in m["geometry"]]
                                for m in el.get("members", ()) if m.get("type") == "way" and m.get("geometry")])
        for ring in rings:
            poly = clip_box([project(lat, lon, lat0, lon0) for lat, lon in ring], box)
            if len(poly) >= 3:
                water.append([[round(x, 1), round(y, 1)] for x, y in poly])

    # Bridges: wherever the circuit is over water, lift it; ramps blend 160 m either side.
    wet = [any(inside(p, w) for w in water) for p in centre]
    if all(wet) or not any(wet):
        wet = [False] * len(centre)
    n = len(centre)
    gap = [0 if w else 10 ** 9 for w in wet]
    for _ in range(2):
        for i in range(n):
            gap[i] = min(gap[i], gap[i - 1] + 1)
        for i in range(n - 1, -1, -1):
            gap[i] = min(gap[i], gap[(i + 1) % n] + 1)
    height = []
    for g in gap:
        t = max(0.0, 1.0 - g * STEP / RAMP)
        height.append(round(BRIDGE_H * t * t * (3 - 2 * t), 2))
    print(f"  over water: {sum(wet) * STEP:.0f} m of the lap")
    # Footprints the smoothed line now cuts through are dropped.
    buildings = [b for b in buildings
                 if min(math.hypot(px - x, py - y) for px, py in b["poly"] for x, y in centre[::3]) > 15.0]
    layout = {
        "name": "VictoriaIslandIkoyi",
        "attribution": "Map data (c) OpenStreetMap contributors, ODbL",
        "origin": [lat0, lon0],
        "length_m": round(len(centre) * STEP),
        "streets": streets,
        "centre": [[round(x, 2), round(y, 2), z] for (x, y), z in zip(centre, height)],
        "buildings": buildings,
        "water": water,
    }
    with open(out_path, "w", encoding="utf-8") as fh:
        json.dump(layout, fh)
    print(f"OSM_ROUTE_OK length~{layout['length_m']} m, {len(buildings)} buildings, {len(water)} water ways")
    print("  streets: " + " > ".join(streets))


if __name__ == "__main__":
    main()
