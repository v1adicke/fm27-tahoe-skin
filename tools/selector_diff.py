#!/usr/bin/env python3
# compares two uss_dryrun --json reports of the same skin (before / after a game update):
# selectors that matched stock templates before and match nothing now were most likely renamed.
# usage: tools/selector_diff.py reports/baseline-27.0.1/dryrun-tahoe-light.json reports/after/dryrun-tahoe-light.json
import json
import sys


def load(p):
    return {r["selector"]: r["matches"] for r in json.load(open(p))}


def main():
    old, new = load(sys.argv[1]), load(sys.argv[2])
    lost = sorted(s for s, n in old.items() if n > 0 and new.get(s, 0) == 0)
    fewer = sorted((s, old[s], new[s]) for s in old if new.get(s, 0) > 0 and new[s] < old[s] * 0.5)
    gained = sorted(s for s, n in new.items() if n > 0 and old.get(s, 0) == 0)
    print(f"{len(lost)} selectors matched before and match nothing now:")
    for s in lost:
        print(f"  {old[s]:5}  {s}")
    print(f"\n{len(fewer)} selectors lost more than half their matches:")
    for s, a, b in fewer:
        print(f"  {a:5} -> {b:<5} {s}")
    print(f"\n{len(gained)} selectors that matched nothing before and match now (new elements, check them):")
    for s in gained:
        print(f"         {s}")


if __name__ == "__main__":
    main()
