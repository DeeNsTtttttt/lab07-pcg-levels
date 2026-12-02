"""Валидатор проходимости: BFS от старта; финиш — самая дальняя достижимая клетка."""

from collections import deque

import numpy as np

from . import EXIT, FLOOR, START, WALL


def walkable(grid: np.ndarray) -> np.ndarray:
    return grid != WALL


def reachable(grid: np.ndarray, start: tuple | None = None) -> tuple[np.ndarray, dict]:
    h, w = grid.shape
    if start is None:
        starts = np.argwhere(grid == START)
        if not len(starts):
            starts = np.argwhere(grid == FLOOR)
        if not len(starts):
            return np.full((h, w), -1, dtype=np.int32), {
                "floor_cells": 0, "reached": 0, "reach_ratio": 0.0,
                "finish": None, "path_len": 0, "playable": False,
            }
        start = tuple(int(v) for v in starts[0])
    sy, sx = start
    if not (0 <= sy < h and 0 <= sx < w) or grid[sy, sx] == WALL:
        raise ValueError("start must be inside the grid on a walkable cell")
    dist = np.full((h, w), -1, dtype=np.int32)
    passable = walkable(grid)
    q = deque([start])
    dist[start] = 0
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and passable[ny, nx] and dist[ny, nx] < 0:
                dist[ny, nx] = dist[y, x] + 1
                q.append((ny, nx))
    floor = int(walkable(grid).sum())
    reached = int((dist >= 0).sum())
    far = np.unravel_index(dist.argmax(), dist.shape) if reached else (0, 0)
    return dist, {"floor_cells": floor, "reached": reached, "reach_ratio": reached / max(1, floor),
                  "finish": tuple(int(v) for v in far), "path_len": int(dist.max()),
                  "playable": reached == floor and int(dist.max()) >= 20}


def pick_start(grid: np.ndarray) -> tuple:
    starts = np.argwhere(grid == START)
    if len(starts):
        return tuple(int(v) for v in starts[0])
    ys, xs = np.where(grid == FLOOR)
    if len(ys) == 0:
        raise ValueError("grid has no walkable cell")
    return (int(ys[0]), int(xs[0]))


def is_playable(grid: np.ndarray, min_reach=1.0, min_path=20) -> bool:
    _, m = reachable(grid)
    return m["reach_ratio"] >= min_reach and m["path_len"] >= min_path


def place_markers(grid: np.ndarray) -> np.ndarray:
    """Put S on a central walkable tile and F on the farthest reachable tile."""
    cells = np.argwhere(grid != WALL)
    if not len(cells):
        raise ValueError("cannot mark a level without walkable cells")
    center = np.array([(grid.shape[0] - 1) / 2, (grid.shape[1] - 1) / 2])
    y, x = cells[np.argmin(np.sum((cells - center) ** 2, axis=1))]
    dist, metrics = reachable(grid, (int(y), int(x)))
    fy, fx = metrics["finish"]
    grid[grid != WALL] = FLOOR
    grid[y, x], grid[fy, fx] = START, EXIT
    return grid
