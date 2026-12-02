"""Run reproducible quality/performance measurements over seeded levels."""

import argparse
import time
from pathlib import Path

import pandas as pd

from . import WALL, bsp, cellular
from .validator import is_playable, reachable

GENERATORS = {"bsp": bsp.generate, "ca": cellular.generate}
RESULTS = Path(__file__).resolve().parents[2] / "results"


def run(gen: str, n: int, seed_start: int = 0) -> pd.DataFrame:
    if gen not in GENERATORS:
        raise ValueError(f"unknown generator: {gen}")
    if n < 1:
        raise ValueError("n must be positive")
    rows = []
    for seed in range(seed_start, seed_start + n):
        started = time.perf_counter()
        grid = GENERATORS[gen](seed=seed)
        elapsed = (time.perf_counter() - started) * 1000
        _, metrics = reachable(grid)
        rows.append({
            "seed": seed,
            "generation_ms": elapsed,
            "floor_ratio": float((grid != WALL).mean()),
            "reachable_ratio": metrics["reach_ratio"],
            "path_length": metrics["path_len"],
            "playable": is_playable(grid),
        })
    return pd.DataFrame(rows)


def summarize(frame: pd.DataFrame) -> dict[str, float]:
    return {
        "playable_pct": float(frame["playable"].mean() * 100),
        "floor_mean": float(frame["floor_ratio"].mean()),
        "floor_std": float(frame["floor_ratio"].std(ddof=0)),
        "reachable_mean": float(frame["reachable_ratio"].mean()),
        "generation_ms_mean": float(frame["generation_ms"].mean()),
        "generation_ms_std": float(frame["generation_ms"].std(ddof=0)),
        "path_length_mean": float(frame["path_length"].mean()),
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--gen", choices=GENERATORS, default="bsp")
    parser.add_argument("--n", type=int, default=100)
    parser.add_argument("--seed-start", type=int, default=0)
    args = parser.parse_args()
    frame = run(args.gen, args.n, args.seed_start)
    RESULTS.mkdir(parents=True, exist_ok=True)
    csv_path = RESULTS / f"stats_{args.gen}.csv"
    frame.to_csv(csv_path, index=False, float_format="%.6f")
    summary = summarize(frame)
    pd.DataFrame([{"generator": args.gen, "n": args.n, **summary}]).to_csv(
        RESULTS / f"summary_{args.gen}.csv", index=False, float_format="%.6f"
    )
    print(f"{args.gen.upper()}: {args.n} levels, seeds {args.seed_start}–{args.seed_start + args.n - 1}")
    print(f"Playable: {summary['playable_pct']:.0f}%")
    print(f"Floor: {summary['floor_mean']:.3f} ± {summary['floor_std']:.3f}")
    print(f"Reachable: {summary['reachable_mean']:.3f}")
    print(f"Generation: {summary['generation_ms_mean']:.3f} ± {summary['generation_ms_std']:.3f} ms")
    print(f"Mean path: {summary['path_length_mean']:.1f} cells")
    print(f"Saved: {csv_path}")


if __name__ == "__main__":
    main()
