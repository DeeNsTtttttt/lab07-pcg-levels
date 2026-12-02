"""BSP rooms connected by L-shaped corridors."""

import random
from dataclasses import dataclass

import numpy as np

from . import FLOOR, WALL
from .validator import place_markers


@dataclass
class Leaf:
    x: int
    y: int
    w: int
    h: int
    left: "Leaf | None" = None
    right: "Leaf | None" = None
    room: tuple[int, int] | None = None

    def split(self, rng: random.Random, min_size: int) -> bool:
        can_h = self.h >= 2 * min_size
        can_v = self.w >= 2 * min_size
        if not can_h and not can_v:
            return False
        horizontal = (rng.random() < 0.5 if can_h and can_v else can_h)
        span = self.h if horizontal else self.w
        cut = rng.randint(min_size, span - min_size)
        if horizontal:
            self.left = Leaf(self.x, self.y, self.w, cut)
            self.right = Leaf(self.x, self.y + cut, self.w, self.h - cut)
        else:
            self.left = Leaf(self.x, self.y, cut, self.h)
            self.right = Leaf(self.x + cut, self.y, self.w - cut, self.h)
        return True


def generate(width: int = 64, height: int = 48, seed: int = 0,
             min_leaf: int = 10, depth: int = 5) -> np.ndarray:
    """Generate a seeded dungeon. ``min_leaf`` is the minimum split size."""
    if width < 2 * min_leaf or height < 2 * min_leaf or min_leaf < 6 or depth < 1:
        raise ValueError("need width/height >= 2*min_leaf, min_leaf >= 6 and depth >= 1")
    rng = random.Random(seed)
    grid = np.full((height, width), WALL, dtype=np.int8)
    root = Leaf(1, 1, width - 2, height - 2)
    leaves = [root]
    for _ in range(depth):
        next_leaves = []
        for leaf in leaves:
            if leaf.split(rng, min_leaf):
                next_leaves.extend((leaf.left, leaf.right))
            else:
                next_leaves.append(leaf)
        leaves = next_leaves

    def carve(leaf: Leaf) -> tuple[int, int]:
        rw = rng.randint(4, max(4, leaf.w - 2))
        rh = rng.randint(4, max(4, leaf.h - 2))
        rx = leaf.x + rng.randint(1, max(1, leaf.w - rw - 1))
        ry = leaf.y + rng.randint(1, max(1, leaf.h - rh - 1))
        grid[ry:ry + rh, rx:rx + rw] = FLOOR
        leaf.room = (rx + rw // 2, ry + rh // 2)
        return leaf.room

    def room_center(leaf: Leaf) -> tuple[int, int]:
        if leaf.room is not None:
            return leaf.room
        child = leaf.left if leaf.left else leaf.right
        return room_center(child)

    def connect(a: tuple[int, int], b: tuple[int, int]) -> None:
        x1, y1 = a
        x2, y2 = b
        if rng.random() < 0.5:
            grid[y1, min(x1, x2):max(x1, x2) + 1] = FLOOR
            grid[min(y1, y2):max(y1, y2) + 1, x2] = FLOOR
        else:
            grid[min(y1, y2):max(y1, y2) + 1, x1] = FLOOR
            grid[y2, min(x1, x2):max(x1, x2) + 1] = FLOOR

    def build(leaf: Leaf) -> None:
        if leaf.left is None or leaf.right is None:
            carve(leaf)
            return
        build(leaf.left)
        build(leaf.right)
        connect(room_center(leaf.left), room_center(leaf.right))

    build(root)
    return place_markers(grid)
