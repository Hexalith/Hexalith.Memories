"""Read exact Git paths for story and evidence checks."""

from __future__ import annotations

import os
import subprocess
from pathlib import Path


class GitPathError(Exception):
    """Git paths could not be collected or parsed."""


_HOSTED_CHANGED_FILES = Path(".story-scope/changed-files.txt")
_GIT_ESCAPES = dict(zip(b'abfnrtv"\\', b'\a\b\f\n\r\t\v"\\'))
_GIT_QUOTED_BYTES = frozenset(range(32)) | {34, 92, 127}


def _decode_git_paths(paths: list[bytes]) -> list[str]:
    try:
        return [path.decode("utf-8") for path in paths]
    except UnicodeDecodeError as error:
        raise GitPathError("Git changed paths must be UTF-8 encoded.") from error


def parse_git_paths(data: bytes) -> list[str]:
    """Parse git diff --name-only -z output, including both rename endpoints."""
    if not data:
        return []

    paths = data.split(b"\0")
    if paths[-1] or b"" in paths[:-1]:
        raise GitPathError("Changed paths must be nonempty NUL-terminated Git records.")
    return _decode_git_paths(paths[:-1])


def _unquote_git_path(record: bytes, line: int) -> bytes:
    # Never include the untrusted record in a workflow diagnostic.
    invalid = GitPathError(f"Malformed Git changed path on line {line}.")
    if not record.startswith(b'"'):
        if any(byte in _GIT_QUOTED_BYTES for byte in record):
            raise invalid
        return record
    if len(record) < 2 or not record.endswith(b'"'):
        raise invalid

    inner = record[1:-1]
    path = bytearray()
    offset = 0
    while offset < len(inner):
        byte = inner[offset]
        if byte == ord("\\"):
            offset += 1
            if offset == len(inner):
                raise invalid
            escape = inner[offset]
            if escape in _GIT_ESCAPES:
                path.append(_GIT_ESCAPES[escape])
            else:
                digits = inner[offset:offset + 3]
                if (
                    len(digits) != 3
                    or digits[0] not in b"0123"
                    or any(digit not in b"01234567" for digit in digits)
                ):
                    raise invalid
                path.append(int(digits, 8))
                offset += 2
        elif byte in _GIT_QUOTED_BYTES:
            raise invalid
        else:
            path.append(byte)
        offset += 1
    return bytes(path)


def parse_quoted_git_paths(data: bytes) -> list[str]:
    """Parse LF-terminated Git diff --name-only output without normalizing paths."""
    if not data:
        return []
    records = data.split(b"\n")
    if records[-1]:
        raise GitPathError("Changed paths must be LF-terminated Git records.")

    paths = []
    for line, record in enumerate(records[:-1], 1):
        path = _unquote_git_path(record, line)
        if b"\0" in path or any(part in (b"", b".", b"..") for part in path.split(b"/")):
            raise GitPathError(f"Invalid repository-relative Git changed path on line {line}.")
        paths.append(path)
    return _decode_git_paths(paths)


def read_git_paths(path: Path) -> list[str]:
    """Read a saved Git diff path list."""
    return parse_git_paths(_read_path_bytes(path))


def read_hosted_git_paths(path: Path) -> list[str] | None:
    """Read the Actions story-scope Git diff, or leave other callers in legacy mode."""
    if os.environ.get("GITHUB_ACTIONS") != "true" or path.absolute() != Path.cwd() / _HOSTED_CHANGED_FILES:
        return None
    paths = parse_quoted_git_paths(_read_path_bytes(path))
    if not paths:
        raise GitPathError("Hosted Git changed path list must not be empty.")
    return paths


def _read_path_bytes(path: Path) -> bytes:
    try:
        return path.read_bytes()
    except OSError as error:
        location = display_git_path(display_path(path))
        raise GitPathError(f"Cannot read Git changed paths from {location} ({error.strerror}).") from error


def git_diff_paths(*revisions: str) -> list[str]:
    """Read exact changed paths from the supplied Git index or revision range."""
    try:
        result = subprocess.run(
            ["git", "diff", "--no-renames", "--name-only", "-z", *revisions, "--"],
            capture_output=True,
            check=False,
        )
    except OSError as error:
        raise GitPathError(f"Cannot run git diff ({error.strerror}). Check that Git is on PATH.") from error
    if result.returncode:
        detail = result.stderr.decode("utf-8", errors="replace").strip()
        raise GitPathError(detail or f"git diff exited with status {result.returncode}.")
    return parse_git_paths(result.stdout)


def display_git_path(path: str) -> str:
    """Keep paths containing control characters on one diagnostic line."""
    return path if path.isprintable() else repr(path)


def display_path(path: Path) -> str:
    """Render local paths relative to the working directory without drive prefixes."""
    try:
        return os.path.relpath(path, Path.cwd()).replace("\\", "/")
    except ValueError:
        # Windows cannot relativize paths on different drives. Keep the location below the anchor.
        return "<external>/" + "/".join(path.parts[1:])
