#!/usr/bin/env python3
"""Shared health-response parsing for the production deployment verification lane."""

from __future__ import annotations

import json
import re


_VALID_HEALTH_STATUSES = frozenset({"Healthy", "Degraded", "Unhealthy"})
_HTTP_STATUS_RE = re.compile(r"HTTP/\d(?:\.\d)?\s+(?P<status>\d{3})")


def get_health_json_body(text: str) -> str:
    """Extract the last balanced JSON object carrying a valid aggregate-health status."""
    depth = 0
    start = -1
    inside_string = False
    escaped = False
    last_valid_body: str | None = None

    for index, ch in enumerate(text):
        if inside_string:
            if escaped:
                escaped = False
            elif ch == "\\":
                escaped = True
            elif ch == '"':
                inside_string = False
            continue

        if ch == '"':
            inside_string = True
        elif ch == "{":
            if depth == 0:
                start = index
            depth += 1
        elif ch == "}" and depth > 0:
            depth -= 1
            if depth == 0 and start >= 0:
                candidate = text[start : index + 1]
                try:
                    parsed = json.loads(candidate)
                    if isinstance(parsed, dict) and "status" in parsed:
                        candidate_status = str(parsed["status"])
                        if candidate_status in _VALID_HEALTH_STATUSES:
                            last_valid_body = candidate
                except ValueError:
                    pass
                start = -1

    if last_valid_body is not None:
        return last_valid_body
    return text


def get_health_status_code(text: str) -> int | None:
    """Return the HTTP status code from the last HTTP status line in text."""
    matches = list(_HTTP_STATUS_RE.finditer(text))
    if not matches:
        return None
    return int(matches[-1].group("status"))
