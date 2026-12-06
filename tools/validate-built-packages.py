#!/usr/bin/env python3
"""CLI entrypoint delegating to tools/validate_built_packages.py."""

from __future__ import annotations

import sys

from validate_built_packages import main


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Built package validation failed: {exc}", file=sys.stderr)
        raise SystemExit(1)
