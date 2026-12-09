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
ALLOWED_ROOT = Path(__file__).resolve().parent.parent.parent  # ml/data


def safe_path(arg: str) -> Path:
    path = Path(arg).resolve()
    if not path.is_relative_to(ALLOWED_ROOT):
        raise ValueError(f"{arg!r} is outside the allowed directory {ALLOWED_ROOT}")
    if not path.is_file():
        raise ValueError(f"{arg!r} is not a regular file")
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
    path = safe_path(str(path))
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
        rc |= validate_file(Path(arg))
    return rc


if __name__ == "__main__":
    sys.exit(main())
