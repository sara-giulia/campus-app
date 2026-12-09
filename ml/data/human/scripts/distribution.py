"""Print the distribution of a listings CSV so contributors can see gaps.

Checks:
    - rows per Category
    - rows per Condition
    - spam ratio overall and per Category
    - price min / median / max per Category
    - distinct TemplateId count
    - rows per TemplateId top 10 (so no one anchor template dominates)
    - share of rows with empty Description

Flags warnings when:
    - any Category has < 10% of total rows
    - spam ratio is outside 7..13% (target 10%)
    - any single TemplateId holds > 5% of rows

Usage: python distribution.py <file.csv> [<file2.csv> ...]
"""
import csv
import statistics
import sys
from collections import Counter
from pathlib import Path

CATEGORIES = ["Textbook", "Notes", "Electronics", "LabEquipment", "Other"]
CONDITIONS = ["New", "Good", "Worn"]
DATA_ROOT = Path(__file__).resolve().parent.parent


def safe_csv_path(arg: str) -> Path:
    """Resolve a user-supplied CSV path and reject traversal outside DATA_ROOT."""
    candidate = Path(arg)
    path = (candidate if candidate.is_absolute() else DATA_ROOT / candidate).resolve()
    if path.suffix.lower() != ".csv":
        raise SystemExit(f"{arg}: only .csv files are accepted")
    try:
        path.relative_to(DATA_ROOT)
    except ValueError as exc:
        raise SystemExit(f"{arg}: path must be inside {DATA_ROOT}") from exc
    if not path.is_file():
        raise SystemExit(f"{arg}: not a regular file")
    return path


def main() -> int:
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    rows = []
    for arg in sys.argv[1:]:
        path = safe_csv_path(arg)
        with path.open(encoding="utf-8", newline="") as f:
            rows.extend(csv.DictReader(f))

    total = len(rows)
    if total == 0:
        print("No rows.")
        return 1

    cat_counts = Counter(r["Category"] for r in rows)
    cond_counts = Counter(r["Condition"] for r in rows)
    spam_total = sum(1 for r in rows if r["IsSpam"].strip().lower() == "true")
    tpl_counts = Counter(r["TemplateId"] for r in rows)
    empty_desc = sum(1 for r in rows if not (r.get("Description") or "").strip())

    prices_by_cat: dict[str, list[int]] = {c: [] for c in CATEGORIES}
    spam_by_cat: Counter = Counter()
    for r in rows:
        try:
            prices_by_cat.setdefault(r["Category"], []).append(int(r["Price"]))
        except (KeyError, ValueError):
            pass
        if r["IsSpam"].strip().lower() == "true":
            spam_by_cat[r["Category"]] += 1

    warnings: list[str] = []
    print(f"Total rows: {total}")
    print()
    print("Category:")
    for c in CATEGORIES:
        n = cat_counts.get(c, 0)
        share = n / total * 100
        flag = "  <-- below 10%" if share < 10 else ""
        if share < 10:
            warnings.append(f"Category {c} underrepresented ({share:.1f}%)")
        print(f"  {c:15s} {n:6d}  {share:5.1f}%{flag}")
    other = sum(n for c, n in cat_counts.items() if c not in CATEGORIES)
    if other:
        print(f"  (unknown)       {other:6d}")
        warnings.append(f"{other} rows with unknown Category")

    print()
    print("Condition:")
    for c in CONDITIONS:
        n = cond_counts.get(c, 0)
        print(f"  {c:6s} {n:6d}  {n / total * 100:5.1f}%")

    print()
    spam_pct = spam_total / total * 100
    print(f"Spam: {spam_total} / {total}  ({spam_pct:.1f}%)")
    if spam_pct < 7 or spam_pct > 13:
        warnings.append(f"Spam ratio {spam_pct:.1f}% outside target band 7..13%")
    for c in CATEGORIES:
        n_cat = cat_counts.get(c, 0)
        if n_cat:
            sp = spam_by_cat.get(c, 0)
            print(f"  spam in {c:15s} {sp:4d} / {n_cat:5d}  ({sp / n_cat * 100:4.1f}%)")

    print()
    print("Price (lei) per Category:")
    for c in CATEGORIES:
        p = prices_by_cat.get(c) or []
        if p:
            print(
                f"  {c:15s} min {min(p):5d}  median {int(statistics.median(p)):5d}  max {max(p):6d}"
            )

    print()
    print(f"Distinct TemplateId: {len(tpl_counts)}")
    print("Top 10 TemplateId:")
    for tpl, n in tpl_counts.most_common(10):
        share = n / total * 100
        flag = "  <-- over 5%" if share > 5 else ""
        if share > 5 and tpl != "spam-generic":
            warnings.append(f"TemplateId {tpl} dominates ({share:.1f}%)")
        print(f"  {tpl:40s} {n:5d}  {share:5.1f}%{flag}")

    print()
    print(f"Empty Description: {empty_desc} ({empty_desc / total * 100:.1f}%)  (target ~12%)")

    if warnings:
        print()
        print("Warnings:")
        for w in warnings:
            print(f"  - {w}")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
