"""Render seeded levels as PNGs and a contact sheet."""

import argparse
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.colors import ListedColormap

from . import bsp, cellular

GENERATORS = {"bsp": bsp.generate, "ca": cellular.generate}
OUT = Path(__file__).resolve().parents[2] / "results" / "levels"
COLORS = ListedColormap(("#e8e1ce", "#29313b", "#48a868", "#d65f59"))


def render(gen: str, count: int = 10, seed_start: int = 0) -> list[Path]:
    OUT.mkdir(parents=True, exist_ok=True)
    paths = []
    fig, axes = plt.subplots(2, 5, figsize=(15, 7), constrained_layout=True)
    for index, ax in enumerate(axes.flat):
        seed = seed_start + index
        grid = GENERATORS[gen](seed=seed)
        ax.imshow(grid, cmap=COLORS, vmin=0, vmax=3, interpolation="nearest")
        ax.set_title(f"seed {seed}", fontsize=10)
        ax.axis("off")
        path = OUT / f"{gen}_{seed}.png"
        fig_single, single_ax = plt.subplots(figsize=(8, 6))
        single_ax.imshow(grid, cmap=COLORS, vmin=0, vmax=3, interpolation="nearest")
        single_ax.set_title(f"{gen.upper()} level · seed={seed}")
        single_ax.axis("off")
        fig_single.savefig(path, dpi=140, bbox_inches="tight")
        plt.close(fig_single)
        paths.append(path)
    fig.suptitle(f"Procedural levels · {gen.upper()}", fontsize=15)
    sheet = OUT.parent / f"overview_{gen}.png"
    fig.savefig(sheet, dpi=160, bbox_inches="tight")
    plt.close(fig)
    print(f"Rendered {len(paths)} levels and {sheet}")
    return paths


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--gen", choices=GENERATORS, default="bsp")
    parser.add_argument("--seeds", type=int, default=10)
    parser.add_argument("--seed-start", type=int, default=0)
    args = parser.parse_args()
    if args.seeds != 10:
        # The assignment asks for ten visual examples; keep the contact sheet layout fixed.
        parser.error("--seeds must be 10 (use --seed-start to choose the seed range)")
    render(args.gen, args.seeds, args.seed_start)


if __name__ == "__main__":
    main()
