#!/usr/bin/env python3
"""Read and validate immutable OpenBao deployment profile pins."""

from __future__ import annotations

import json
import re
from pathlib import Path
from typing import Any


REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_PROFILE_PINS_PATH = REPO_ROOT / "deploy" / "openbao" / "profile-pins.json"
_DIGEST_TAG_RE = re.compile(r"\A[0-9]+\.[0-9]+\.[0-9]+@sha256:[a-f0-9]{64}\Z")
_KV_PREFIX_RE = re.compile(r"\Ahexalith/memories/[a-z-]+\Z")


def read_openbao_profile_pins(path: Path | str | None = None) -> dict[str, Any]:
    target = Path(path) if path is not None else DEFAULT_PROFILE_PINS_PATH
    pins = json.loads(target.read_text(encoding="utf-8"))
    if not isinstance(pins, dict):
        raise ValueError(
            "OpenBao profile pins require pinned image tags and distinct runtime and access-telemetry KV prefixes."
        )

    image_repository = pins.get("imageRepository")
    development_tag = pins.get("developmentTag")
    qualification_tag = pins.get("qualificationTag")
    runtime_prefix = pins.get("runtimeKvPrefix")
    access_prefix = pins.get("accessTelemetryKvPrefix")

    if (
        type(image_repository) is not str
        or image_repository != "quay.io/openbao/openbao"
        or type(development_tag) is not str
        or _DIGEST_TAG_RE.match(development_tag) is None
        or type(qualification_tag) is not str
        or _DIGEST_TAG_RE.match(qualification_tag) is None
        or type(runtime_prefix) is not str
        or _KV_PREFIX_RE.match(runtime_prefix) is None
        or type(access_prefix) is not str
        or _KV_PREFIX_RE.match(access_prefix) is None
        or runtime_prefix == access_prefix
    ):
        raise ValueError(
            "OpenBao profile pins require pinned image tags and distinct runtime and access-telemetry KV prefixes."
        )

    return pins
