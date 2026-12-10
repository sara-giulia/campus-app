"""Validate a human-written messages CSV against the project schema.

Schema (same as ml/data/messages-external.csv):
    Text,IsSpam,Note

Rules:
    - Text: 1..500 chars (short chat turns)
    - IsSpam: true/false (case-insensitive)
    - Note: free-form tag, non-empty

Exit code 0 = clean, 1 = errors found.
Usage: python validate_messages.py <file.csv> [<file2.csv> ...]
"""
import csv
import sys
from pathlib import Path

BOOLS = {"true", "false"}
HEADER = ["Text", "IsSpam", "Note"]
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


def validate_row(row: dict, line_no: int) -> list[str]:
    errs = []
    text = row.get("Text") or ""
    is_spam = (row.get("IsSpam") or "").strip().lower()
    note = (row.get("Note") or "").strip()

    if not (1 <= len(text) <= 500):
        errs.append(f"Text length {len(text)} not in [1,500]")
    if is_spam not in BOOLS:
        errs.append(f"IsSpam {is_spam!r} not in {{true,false}}")
    if not note:
        errs.append("Note is empty")
    return [f"L{line_no}: {e}" for e in errs]


def validate_file(path: Path) -> int:
    with path.open(encoding="utf-8", newline="") as f:
        reader = csv.DictReader(f)
        if reader.fieldnames != HEADER:
            print(f"{path}: BAD HEADER")
            print(f"  expected: {HEADER}")
            print(f"  got:      {reader.fieldnames}")
            return 1
        errs: list[str] = []
        count = 0
        for i, row in enumerate(reader, start=2):
            count += 1
            errs.extend(validate_row(row, i))
        if errs:
            print(f"{path}: {len(errs)} error(s) over {count} rows")
            for e in errs[:50]:
                print(f"  {e}")
            if len(errs) > 50:
                print(f"  ... and {len(errs) - 50} more")
            return 1
        print(f"{path}: OK ({count} rows)")
        return 0


def main() -> int:
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    rc = 0
    for arg in sys.argv[1:]:
        rc |= validate_file(safe_csv_path(arg))
    return rc


if __name__ == "__main__":
    sys.exit(main())
