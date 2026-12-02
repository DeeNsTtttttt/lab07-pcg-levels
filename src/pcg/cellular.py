"""Cellular-automata caves (B5/S4), with separated regions joined by corridors."""

from collections import deque

import numpy as np

from . import FLOOR, WALL
from .validator import place_markers


def _components(grid: np.ndarray) -> list[list[tuple[int, int]]]:
    seen = np.zeros(grid.shape, dtype=bool)
    groups = []
    for y, x in np.argwhere(grid == FLOOR):
        y, x = int(y), int(x)
        if seen[y, x]:
            continue
        seen[y, x] = True
        queue = deque([(y, x)])
        group = []
        while queue:
            cy, cx = queue.popleft()
            group.append((cy, cx))
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < grid.shape[0] and 0 <= nx < grid.shape[1] and not seen[ny, nx] and grid[ny, nx] == FLOOR:
                    seen[ny, nx] = True
                    queue.append((ny, nx))
        groups.append(group)
    return groups


def _connect_regions(grid: np.ndarray) -> np.ndarray:
    groups = _components(grid)
    if not groups:
        grid[grid.shape[0] // 2, grid.shape[1] // 2] = FLOOR
        return grid
    main = max(groups, key=len)
    main_xy = np.asarray(main, dtype=np.int32)
    for group in groups:
        if group is main:
            continue
        # A deterministic representative keeps every original floor region reachable.
        y, x = group[0]
        j = int(np.abs(main_xy - (y, x)).sum(axis=1).argmin())
        ty, tx = (int(v) for v in main_xy[j])
        if (y + x + ty + tx) % 2:
            grid[y, min(x, tx):max(x, tx) + 1] = FLOOR
            grid[min(y, ty):max(y, ty) + 1, tx] = FLOOR
        else:
            grid[min(y, ty):max(y, ty) + 1, x] = FLOOR
            grid[ty, min(x, tx):max(x, tx) + 1] = FLOOR
    return grid


def generate(width: int = 64, height: int = 48, seed: int = 0, fill: float = 0.45,
             iterations: int = 5, birth: int = 5, survive: int = 4) -> np.ndarray:
    """Generate a cave using a seeded random fill and B5/S4 cellular automaton."""
    if width < 8 or height < 8 or not 0.0 <= fill <= 1.0 or iterations < 0:
        raise ValueError("width/height must be >= 8, fill in [0, 1], iterations >= 0")
    if not 0 <= birth <= 8 or not 0 <= survive <= 8:
        raise ValueError("birth and survive thresholds must be in [0, 8]")
    rng = np.random.default_rng(seed)
    grid = (rng.random((height, width)) < fill).astype(np.int8)
    grid[0, :] = grid[-1, :] = grid[:, 0] = grid[:, -1] = WALL
    for _ in range(iterations):
        padded = np.pad(grid, 1, constant_values=WALL)
        neighbors = sum(
            padded[1 + dy:1 + dy + height, 1 + dx:1 + dx + width]
            for dy in (-1, 0, 1) for dx in (-1, 0, 1) if (dy, dx) != (0, 0)
        )
        grid = np.where(grid == WALL, neighbors >= survive, neighbors >= birth).astype(np.int8)
        grid[0, :] = grid[-1, :] = grid[:, 0] = grid[:, -1] = WALL
    grid = np.where(grid == WALL, WALL, FLOOR).astype(np.int8)
    return place_markers(_connect_regions(grid))
