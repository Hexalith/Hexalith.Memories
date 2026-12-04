#!/usr/bin/env python3
"""Validate a BMad story's review readiness before it advances to review or done.

Enforces the mechanically checkable subset of `_bmad/custom/story-phase-ledger.md`:

    C1  File List completeness, in both directions, against the story's diff.
    C2  Required phase-ledger rows present with non-placeholder cells.
    C3  A recognised story/spec status.
    C4  sprint-status.yaml agreement.
    C6  Published checkpoints stay visible. Each row reaches review or done
        with evidence or an accountable disposition. Story 27.3 also needs
        its binding C0 handoff and the independent reviewer's execution receipt.

There is deliberately no C5. A proposed `File List` / `File Scope` set-agreement
check was specified, implemented, and withdrawn after measurement: `File Scope`
is a forward-looking allow-list and `File List` is a backward-looking record, so
"allowed but unchanged" is the normal case (17 of 21 measured artifacts), and
"changed but unscoped" is legitimate whenever a `Scope-Override:` commit trailer
authorised it. Those trailers live in the commit message, which a story-file
check cannot see. `tools/check-story-file-scope.py` already enforces that
relation at commit time, with override support.

A green exit is a floor, never a ceiling: this tool does not verify count
arithmetic, discovery evidence, or whether a recorded command was truly run.
Those remain with the code-review ledger auditor.

Exit 0 on pass or a documented no-op, exit 1 on violation. All output to stdout.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from collections import Counter
from dataclasses import dataclass
from datetime import date
from pathlib import Path

from bmad_story_artifacts import TicketArtifactError, find_ticket
from story_git_paths import GitPathError, git_diff_paths, read_git_paths, read_hosted_git_paths


STORY_KEY_PATTERN = re.compile(
    r"(?<![\w-])(\d+-\d+-[a-z](?:[a-z0-9-]*[a-z0-9])?)(?![\w-])",
    re.IGNORECASE,
)
SPEC_KEY_PATTERN = re.compile(
    r"(?<![\w-])(spec-[a-z0-9](?:[a-z0-9-]*[a-z0-9])?)(?![\w-])",
    re.IGNORECASE | re.ASCII,
)
AND_JOINED_STORY_KEYS_PATTERN = re.compile(
    r"(?<![\w-])(\d+-\d+-[a-z](?:[a-z0-9-]*?[a-z0-9])?)-and-(\d+-\d+-[a-z](?:[a-z0-9-]*[a-z0-9])?)(?![\w-])",
    re.IGNORECASE,
)
BACKTICK_PATTERN = re.compile(r"`([^`]+)`")
LITERAL_GIT_PATH_PREFIX = "* Git path:"
LITERAL_GIT_PATH_PATTERN = re.compile(re.escape(LITERAL_GIT_PATH_PREFIX) + r' `("[^`]*")`([ \t].*)?')
CODE_FENCE_PATTERN = re.compile(r"^\s*(`{3,}|~{3,})(.*)$")
STATUS_LINE_PATTERN = re.compile(r"^\s*(?:\*\*)?status(?:\*\*)?\s*:\s*(.+?)\s*$", re.IGNORECASE)

# The canonical phase-ledger header from story-phase-ledger.md. All five cells
# must be present for the table to be the ledger rather than an unrelated table.
LEDGER_HEADER_CELLS = ("date", "phase", "change", "test count", "file list reconciliation")
# `correct-course` was admitted to the canonical set on 2026-07-28: an approved
# sprint change proposal landing between creation and development changes the
# story's File List, and before the amendment that had no row of its own.
CANONICAL_PHASES = (
    "create-story",
    "correct-course",
    "dev-story",
    "qa-gap-closure",
    "code-review",
)

# A cell that records nothing. `-` and the em dash read as "no value supplied",
# which is exactly the placeholder this gate exists to reject.
PLACEHOLDER_CELLS = {"", "-", "--", "—", "–", "...", "…", "tbd", "n/a", "na", "none", "todo"}

# Evidence/checkpoint tables are identified by their status column, not by
# their first column, because the first column varies across story generations
# (`Evidence item`, `Checkpoint`, `Gate`, `Item`).
EVIDENCE_STATUS_HEADERS = ("review status", "review state")
EVIDENCE_ID_HEADERS = ("checkpoint", "gate", "evidence item", "item")
COMPLETED_STATES = ("complete", "completed", "reviewed", "verified", "passed", "applied")
# A row that names an owner, consequence and reopen trigger is a recorded
# decision rather than an unanswered question, so `blocked` is accepted.
BLOCKED_MARKERS = ("blocked", "waived", "deferred", "accepted", "not applicable", "n/a")
UNRESOLVED_STATES = ("pending", "todo", "not started", "blocked", "unverified", "not verified")
EVIDENCE_ACCOUNTABILITY_FIELDS = ("owner", "consequence", "reopen trigger")
TRANSFER_FIELDS = (*EVIDENCE_ACCOUNTABILITY_FIELDS, "decision", "destination")
TRANSFER_WORDING = re.compile(r"\b(?:administrative (?:scope )?transfer|scope[- ]transfer(?:red)?)\b")
ISO_DATE_PATTERN = re.compile(r"(?<![\w-])(\d{4}-\d{2}-\d{2})(?=$|[^\w-]|T\d{2}:)")

SPRINT_STATUSES = ("backlog", "ready-for-dev", "in-progress", "review", "done")
SPEC_REVIEW_STATUS = "in-review"
VALID_STATUSES = (*SPRINT_STATUSES, SPEC_REVIEW_STATUS)
TICKET_STATUSES = ("draft", "ready-for-dev", "in-progress", "in-review", "built", "done", "blocked", "dropped")
REVIEW_STATUSES = ("review", SPEC_REVIEW_STATUS)
ACTIVE_SPEC_STATUSES = ("ready-for-dev", "in-progress", *REVIEW_STATUSES)
# C1 needs the story's cumulative diff, which is only meaningful while the
# story is being worked. See EP-5 in the sprint change proposal.
C1_STATUSES = ("in-progress", *REVIEW_STATUSES)
# C2 requires the development ledger and C6 requires completed evidence here.
REVIEW_OR_DONE_STATUSES = (*REVIEW_STATUSES, "done")
C0_STORY = "27-3-production-adapter-and-deployment-profile"
C0_CHECKPOINT_SECTION = "current binding checkpoints — c0/c2/c3/c4"
C0_CHECKPOINT_LABEL = "c0 - story 27.2 completion handoff"
C0_RECEIPT_SECTION = "c0 independent review receipt"
C0_RECEIPT_HEADERS = ("step", "reviewer command", "exit code", "observed result")
C0_TEST_PROJECT = "tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj"
C0_TEST_ASSEMBLY = r"tests/Hexalith\.Memories\.IntegrationTests/bin/Release/net(?:10|11)\.0/Hexalith\.Memories\.IntegrationTests\.dll"
C0_TEST_CLASS = "Hexalith.Memories.IntegrationTests.Telemetry.AccessTelemetryLifecycleIntegrationCheckpointTests"

DEFAULT_BRANCHES = ("main", "master")
BYPASS_TRAILER_KEY = "story-review-readiness-bypass"

MATCHED_PATTERN = re.compile(r"^(?:cumulative\s+)?matched\s+(\d+)\s*/\s*(\d+)\b", re.IGNORECASE)
BLOCKED_EVIDENCE_FIELDS = ("command", "blocker", "owner", "consequence", "reopen trigger")
BLOCKED_EVIDENCE_FIELD_PATTERN = re.compile(
    r"(?:^|;)\s*([a-z][a-z0-9 -]*?)\s*:",
    re.IGNORECASE,
)
INLINE_CODE_PATTERN = re.compile(r"(?<!`)(`+)(?!`)(.*?)(?<!`)\1(?!`)")


@dataclass(frozen=True)
class StorySource:
    name: str
    key: str


@dataclass(frozen=True)
class Exclusion:
    path: str
    owner: str
    reason: str


@dataclass(frozen=True)
class EvidenceTable:
    section: str
    headers: list[str]
    status_index: int
    rows: list[list[str]]


class ValidationError(Exception):
    """Raised for expected validation failures."""


def read_text_lf(path: Path) -> str:
    """Read a file and normalise it to LF with no BOM.

    `sprint-status.yaml` is `attr/text eol=lf` but materialises CRLF in the
    worktree, and `.md` artifacts materialise CRLF unconditionally. An
    unstripped `\\r` produces false status mismatches, so every parse in this
    module goes through here.
    """
    text = path.read_text(encoding="utf-8")
    if text.startswith("﻿"):
        text = text[1:]
    return text.replace("\r\n", "\n").replace("\r", "\n")


def normalize_path(value: str) -> str:
    cleaned = value.strip().strip("\"'`").replace("\\", "/")
    cleaned = re.sub(r"/+", "/", cleaned)
    if cleaned.startswith("./"):
        cleaned = cleaned[2:]

    parts: list[str] = []
    for part in cleaned.split("/"):
        if part in ("", "."):
            continue
        if part == "..":
            if parts:
                parts.pop()
            continue
        parts.append(part)

    return "/".join(parts)


def normalize_cell(value: str) -> str:
    """Strip markdown emphasis, backticks and YAML quoting so cells compare by content.

    Spec frontmatter writes `status: 'done'`; without the quote strip the value
    reads as `'done'` and fails the C3 vocabulary check on punctuation alone.
    """
    cleaned = value.strip()
    cleaned = re.sub(r"[`*_]", "", cleaned)
    return cleaned.strip().strip("'\"").strip().lower()


def extract_story_keys(value: str) -> list[str]:
    text = value or ""
    keys: list[str] = []
    joined_spans: list[tuple[int, int]] = []

    for match in AND_JOINED_STORY_KEYS_PATTERN.finditer(text):
        keys.extend([match.group(1).lower(), match.group(2).lower()])
        joined_spans.append(match.span())

    for match in STORY_KEY_PATTERN.finditer(text):
        if any(start <= match.start() < end for start, end in joined_spans):
            continue
        keys.append(match.group(1).lower())

    keys.extend(match.group(1).lower() for match in SPEC_KEY_PATTERN.finditer(text))

    return keys


def validate_exact_spec_value(value: str, source: str) -> None:
    """Reject partial standalone-spec matches from CLI and trailer sources."""
    if re.search(r"spec-", value, re.IGNORECASE | re.ASCII) and not SPEC_KEY_PATTERN.fullmatch(value.strip()):
        raise ValidationError(
            f"{source} must be exactly one valid standalone spec key: {value}",
        )


def validate_branch_spec_segments(branch_name: str) -> None:
    """Require each branch segment that names a spec to be an exact spec key."""
    for segment in re.split(r"[/\\]", branch_name):
        if re.search(r"spec-", segment, re.IGNORECASE | re.ASCII) and not SPEC_KEY_PATTERN.fullmatch(segment):
            raise ValidationError(
                "Branch name segment must be exactly one valid standalone spec key: "
                + segment,
            )


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Validate a story's File List, phase ledger, status, and evidence rows before review.",
    )
    parser.add_argument(
        "--story-key",
        help="Explicit story key. Highest precedence. In the worktree, a sprint story key "
        "selects its latest active numbered spec. Use the exact spec key to pin an artifact.",
    )
    parser.add_argument("--branch-name", help="Branch name to scan for a story key.")
    parser.add_argument("--commit-message-file", help="Commit message file to parse trailers from.")
    parser.add_argument("--commit-sha", help="Commit SHA whose message should be parsed.")
    parser.add_argument("--changed-file", action="append", default=[], help="Changed file path. May be repeated.")
    parser.add_argument("--changed-files-file", help="File containing changed paths, one per line.")
    parser.add_argument("--changed-files0-file", help="File containing NUL-terminated Git paths from the index.")
    parser.add_argument("--staged-story", action="store_true", help="Read the story from the Git index, as the commit hook does.")
    parser.add_argument("--staged", action="store_true", help="Add staged paths, including both rename endpoints, to the changed set.")
    parser.add_argument(
        "--derive-cumulative",
        action="store_true",
        help="Derive the story's cumulative diff from frontmatter baseline_commit..HEAD. "
        "Local hook callers pass this; CI passes the PR base..head set verbatim instead.",
    )
    parser.add_argument(
        "--artifacts-root",
        default="_bmad-output/implementation-artifacts",
        help="Directory containing story artifacts.",
    )
    parser.add_argument(
        "--sprint-status-file",
        default="_bmad-output/implementation-artifacts/sprint-status.yaml",
        help="Sprint status file used for the C4 agreement check.",
    )
    return parser.parse_args(argv)


def run_git(args: list[str], check: bool = True) -> str:
    try:
        completed = subprocess.run(
            ["git", "-c", "core.quotepath=false", *args],
            text=True,
            capture_output=True,
            check=False,
        )
    except FileNotFoundError as exc:
        raise ValidationError(
            "Required tool not found: 'git' is unavailable. Install Git or ensure 'git' is on PATH."
        ) from exc
    if completed.returncode != 0:
        if not check:
            return ""
        raise ValidationError(completed.stderr.strip() or f"git {' '.join(args)} failed")
    return completed.stdout


def read_commit_message(args: argparse.Namespace) -> str:
    if args.commit_message_file:
        return Path(args.commit_message_file).read_text(encoding="utf-8")
    if args.commit_sha:
        return run_git(["log", "-1", "--format=%B", args.commit_sha])
    return ""


def parse_trailers(message: str) -> tuple[list[str], str | None]:
    """Return story keys and the bypass reason, if any."""
    if not message.strip():
        return [], None

    try:
        completed = subprocess.run(
            ["git", "interpret-trailers", "--parse"],
            input=message,
            text=True,
            capture_output=True,
            check=False,
        )
    except FileNotFoundError as exc:
        raise ValidationError(
            "Required tool not found: 'git interpret-trailers' is unavailable. "
            "Install Git (with the interpret-trailers helper) or ensure 'git' is on PATH."
        ) from exc

    if completed.returncode != 0:
        detail = completed.stderr.strip() or "git interpret-trailers --parse failed"
        raise ValidationError(
            "Git with 'interpret-trailers' is required. "
            "Install Git (with the interpret-trailers helper) or ensure 'git' is on PATH. "
            f"Command output: {detail}"
        )

    story_keys: list[str] = []
    bypass: str | None = None
    for line in completed.stdout.splitlines():
        if ":" not in line:
            continue
        key, value = line.split(":", 1)
        normalized_key = key.strip().lower()
        normalized_value = value.strip()
        if normalized_key in {"story", "story-key"}:
            keys_in_value = extract_story_keys(normalized_value)
            if len(keys_in_value) > 1:
                raise ValidationError(f"Multiple story keys in single trailer: {line}")
            validate_exact_spec_value(normalized_value, "Story trailer value")
            if not keys_in_value:
                raise ValidationError(f"Malformed Story trailer: {line}")
            story_keys.append(keys_in_value[0])
        elif normalized_key == BYPASS_TRAILER_KEY:
            if not normalized_value:
                raise ValidationError(
                    "Story-Review-Readiness-Bypass trailer requires a non-empty reason."
                )
            bypass = normalized_value

    if len(set(story_keys)) > 1:
        raise ValidationError(
            "Conflicting Story/Story-Key trailers: " + ", ".join(sorted(set(story_keys))),
        )
    return story_keys, bypass


def resolve_story_key(args: argparse.Namespace, trailer_keys: list[str]) -> StorySource | None:
    """Resolve the governed story, or None when no key is available.

    Returning None is a documented no-op rather than an error: `correct-course`
    commits carry no Story: trailer by convention, and the gate must not fail
    them.
    """
    sources: list[StorySource] = []

    explicit_raw = (args.story_key or "").strip()
    if explicit_raw:
        explicit_keys = extract_story_keys(explicit_raw)
        if len(explicit_keys) > 1:
            raise ValidationError(
                "--story-key value contains multiple story keys: " + ", ".join(sorted(set(explicit_keys))),
            )
        validate_exact_spec_value(explicit_raw, "--story-key value")
        if not explicit_keys:
            raise ValidationError(f"--story-key value is not a valid story key: {explicit_raw}")
        unique_explicit = sorted(set(explicit_keys))
        sources.append(StorySource("cli", unique_explicit[0]))

    if trailer_keys:
        sources.append(StorySource("trailer", trailer_keys[0]))

    branch_name = args.branch_name or ""
    branch_keys = extract_story_keys(branch_name)
    if branch_keys:
        if len(branch_keys) > 1:
            raise ValidationError(
                "Branch name contains multiple story keys: " + ", ".join(sorted(set(branch_keys))),
            )
        validate_branch_spec_segments(branch_name)
        unique_branch = sorted(set(branch_keys))
        sources.append(StorySource("branch", unique_branch[0]))
    else:
        validate_branch_spec_segments(branch_name)

    if not sources:
        return None

    unique = {source.key for source in sources}
    if len(unique) > 1:
        details = ", ".join(f"{source.name}={source.key}" for source in sources)
        raise ValidationError(f"Conflicting story keys: {details}")

    for name in ("cli", "trailer", "branch"):
        for source in sources:
            if source.name == name:
                return source
    return sources[0]


def extract_backtick_path(line: str) -> str | None:
    match = BACKTICK_PATTERN.search(line)
    return match.group(1) if match else None


def parse_literal_git_path(line: str, section: str, *, allow_metadata: bool = False) -> tuple[str, str]:
    """Decode an opted-in path without applying conventional path normalization."""
    diagnostic = f"C1: invalid literal Git path in {section}: {line!r}."
    match = LITERAL_GIT_PATH_PATTERN.fullmatch(line)
    if not match:
        raise ValidationError(f"{diagnostic} Expected a backticked JSON string after {LITERAL_GIT_PATH_PREFIX!r}.")

    encoded, metadata = match.groups()
    if metadata and not allow_metadata:
        raise ValidationError(f"{diagnostic} Put only the encoded path in a File List bullet.")
    try:
        path = json.loads(encoded)
        path.encode("utf-8")
    except (json.JSONDecodeError, UnicodeEncodeError) as error:
        raise ValidationError(f"{diagnostic} Expected a valid UTF-8 JSON string value.") from error

    if "\0" in path or any(part in ("", ".", "..") for part in path.split("/")):
        raise ValidationError(f"{diagnostic} Expected a repository-relative Git path without dot or empty components.")

    # A raw backtick would close the Markdown code span.
    canonical = json.dumps(path, ensure_ascii=True).replace("`", r"\u0060")
    if encoded != canonical:
        raise ValidationError(f"{diagnostic} Use the canonical spelling {canonical!r}.")

    return path, metadata or ""


def iter_unfenced_lines(text: str):
    """Yield (index, raw_line) for lines outside fenced code blocks."""
    fence_marker: str | None = None
    for index, raw_line in enumerate(text.splitlines()):
        fence_match = CODE_FENCE_PATTERN.match(raw_line)
        if fence_match:
            marker = fence_match.group(1)
            trailing = fence_match.group(2)
            if fence_marker is None:
                fence_marker = marker
                continue
            if marker[0] == fence_marker[0] and len(marker) >= len(fence_marker) and not trailing.strip():
                fence_marker = None
                continue
        if fence_marker is not None:
            continue
        yield index, raw_line


def parse_frontmatter(text: str) -> dict[str, str]:
    lines = text.splitlines()
    if not lines or lines[0].strip() != "---":
        return {}
    values: dict[str, str] = {}
    for line in lines[1:]:
        if line.strip() == "---":
            break
        if ":" not in line or line.startswith((" ", "\t", "-")):
            continue
        key, value = line.split(":", 1)
        values[key.strip().lower()] = value.strip().strip("'\"")
    return values


def parse_status(text: str) -> str | None:
    """Return the artifact status: a `Status:` body line, else frontmatter `status:`."""
    for _, raw_line in iter_unfenced_lines(text):
        stripped = raw_line.strip()
        if not stripped or stripped.startswith("|"):
            continue
        match = STATUS_LINE_PATTERN.match(stripped)
        if match:
            value = normalize_cell(match.group(1))
            # `Status: done` in prose is the story's own declaration; a table
            # row or a longer sentence is not.
            if value and len(value.split()) <= 3:
                return value
    frontmatter = parse_frontmatter(text)
    if "status" in frontmatter:
        return normalize_cell(frontmatter["status"])
    return None


def split_table_row(line: str) -> list[str] | None:
    """Split a markdown table row on unescaped pipes only.

    Live ledger cells embed shell pipelines as `... 2>&1 \\| grep ...`. A naive
    split on every `|` shreds those rows into phantom rows whose columns are
    shifted, which silently misreads the phase and reconciliation cells.
    """
    stripped = line.strip()
    if not stripped.startswith("|"):
        return None

    cells: list[str] = []
    current: list[str] = []
    escaped = False
    for char in stripped:
        if escaped:
            current.append(char)
            escaped = False
            continue
        if char == "\\":
            current.append(char)
            escaped = True
            continue
        if char == "|":
            cells.append("".join(current))
            current = []
            continue
        current.append(char)
    cells.append("".join(current))

    # A row starts and ends with a delimiter, so the first and last fragments
    # are empty padding rather than cells.
    if cells and not cells[0].strip():
        cells = cells[1:]
    if cells and not cells[-1].strip():
        cells = cells[:-1]
    return [cell.strip() for cell in cells]


def is_separator_row(cells: list[str]) -> bool:
    return bool(cells) and all(re.fullmatch(r":?-{1,}:?", cell.strip()) for cell in cells if cell.strip())


def parse_tables(text: str) -> list[tuple[str, list[str], list[list[str]]]]:
    """Return (section, header cells, data rows) for each table outside fences."""
    tables: list[tuple[str, list[str], list[list[str]]]] = []
    section = ""
    pending_header: list[str] | None = None
    current: tuple[str, list[str], list[list[str]]] | None = None

    for _, raw_line in iter_unfenced_lines(text):
        cells = split_table_row(raw_line)
        if cells is None:
            if current:
                tables.append(current)
                current = None
            heading = re.match(r"^#{1,6}\s+(.+)$", raw_line.strip())
            if heading:
                section = normalize_cell(heading[1])
            pending_header = None
            continue
        if current is None:
            if pending_header is not None and is_separator_row(cells):
                current = (section, pending_header, [])
                pending_header = None
                continue
            pending_header = cells
            continue
        current[2].append(cells)

    if current:
        tables.append(current)
    return tables


def find_ledger(text: str) -> list[list[str]] | None:
    for _, header, rows in parse_tables(text):
        normalized = [normalize_cell(cell) for cell in header]
        if all(any(wanted == cell for cell in normalized) for wanted in LEDGER_HEADER_CELLS):
            return rows
    return None


def find_evidence_tables(text: str) -> list[EvidenceTable]:
    """Retain column context for status, completion dates and accountable owners."""
    found: list[EvidenceTable] = []
    for section, header, rows in parse_tables(text):
        normalized = [normalize_cell(cell) for cell in header]
        for index, cell in enumerate(normalized):
            if cell in EVIDENCE_STATUS_HEADERS:
                found.append(EvidenceTable(section, normalized, index, rows))
                break
    return found


def parse_section_paths(text: str, heading: str) -> set[str] | None:
    """Collect conventional or literal paths from top-level bullets under a heading."""
    target = heading.strip().lower()
    in_section = False
    paths: set[str] = set()
    found = False

    for _, raw_line in iter_unfenced_lines(text):
        stripped = raw_line.strip()
        if stripped.startswith("#"):
            heading_text = stripped.lstrip("#").strip().lower()
            if heading_text == target:
                in_section = True
                found = True
                continue
            if in_section:
                break
        if not in_section:
            continue
        if raw_line.startswith(LITERAL_GIT_PATH_PREFIX):
            path, _ = parse_literal_git_path(stripped, heading)
            paths.add(path)
            continue
        if not raw_line.startswith("- "):
            continue
        candidate = extract_backtick_path(stripped)
        if candidate is None:
            # `26-5` lists bare paths with no backticks.
            body = stripped[2:].strip()
            token = body.split(" ")[0].split("—")[0].strip()
            candidate = token if "/" in token or token.endswith(".md") else None
        if candidate:
            normalized = normalize_path(candidate)
            if normalized:
                paths.add(normalized)

    return paths if found else None


def parse_exclusions(text: str) -> list[Exclusion]:
    """Parse the machine-readable `### File List Exclusions` block.

    Free prose elsewhere records intent for a human reader; it does not exempt
    a path from this gate.
    """
    exclusions: list[Exclusion] = []
    in_section = False

    for _, raw_line in iter_unfenced_lines(text):
        stripped = raw_line.strip()
        if stripped.startswith("#"):
            heading_text = stripped.lstrip("#").strip().lower()
            if heading_text == "file list exclusions":
                in_section = True
                continue
            if in_section:
                break
        if not in_section:
            continue

        if raw_line.startswith(LITERAL_GIT_PATH_PREFIX):
            path, metadata = parse_literal_git_path(stripped, "File List Exclusions", allow_metadata=True)
        elif raw_line.startswith("- "):
            candidate = extract_backtick_path(stripped)
            if not candidate:
                raise ValidationError(f"File List Exclusions entry has no backticked path: {stripped}")
            path = normalize_path(candidate)
            metadata = stripped
        else:
            continue
        owner_match = re.search(r"owner\s*:\s*([^;]+)", metadata, re.IGNORECASE)
        if not owner_match or not owner_match.group(1).strip():
            raise ValidationError(f"File List Exclusions entry names no owner: {stripped}")
        remainder = metadata[owner_match.end():].strip(" ;—-")
        if not remainder:
            raise ValidationError(f"File List Exclusions entry gives no reason: {stripped}")
        exclusions.append(Exclusion(path, owner_match.group(1).strip(), remainder))
    return exclusions


def parse_sprint_status(text: str) -> dict[str, str]:
    """Map artifact key -> status from the development_status block."""
    statuses: dict[str, str] = {}
    for line in text.splitlines():
        if not line.startswith("  ") or line.startswith("    "):
            continue
        stripped = line.strip()
        if not stripped or stripped.startswith("#") or ":" not in stripped:
            continue
        key, value = stripped.split(":", 1)
        key = key.strip()
        if not re.fullmatch(r"[a-z0-9][a-z0-9-]*", key):
            continue
        value = value.split("#", 1)[0].strip()
        if value in SPRINT_STATUSES:
            statuses[key] = value
    return statuses


def to_posix(path: Path) -> str:
    return str(path).replace("\\", "/")


def collect_supplied_changed(args: argparse.Namespace, hosted_paths: list[str] | None) -> list[str]:
    values: list[str] = list(args.changed_file)
    if args.changed_files_file and hosted_paths is None:
        changed_file = Path(args.changed_files_file)
        if not changed_file.exists():
            raise ValidationError(f"Changed-files input does not exist: {changed_file}")
        values.extend(changed_file.read_text(encoding="utf-8").splitlines())
    paths = [normalized for value in values if (normalized := normalize_path(value))]
    if hosted_paths is not None:
        paths.extend(hosted_paths)
    if args.changed_files0_file:
        paths.extend(read_git_paths(Path(args.changed_files0_file)))
    if args.staged:
        paths.extend(git_diff_paths("--cached"))
    return paths


def current_branch() -> str:
    return run_git(["rev-parse", "--abbrev-ref", "HEAD"], check=False).strip()


def derive_cumulative_changed(
    baseline: str, supplied: list[str], *, include_staged: bool,
) -> tuple[list[str], str | None]:
    """Union of baseline..HEAD, the staged set, and any supplied paths.

    Returns (paths, skip_reason). `baseline..HEAD` is only the story's diff on a
    story branch; on the default branch it returns everything everyone has
    committed since, so C1 is skipped there with an explicit note rather than
    fabricating violations.
    """
    branch = current_branch()
    if branch in DEFAULT_BRANCHES:
        return supplied, (
            f"C1 SKIPPED: HEAD is on default branch '{branch}', where baseline..HEAD "
            "returns unrelated work. C1 is enforced in CI against the PR diff."
        )

    resolved = run_git(["rev-parse", "--verify", f"{baseline}^{{commit}}"], check=False).strip()
    if not resolved:
        raise ValidationError(
            f"frontmatter baseline_commit could not be resolved: {baseline}. "
            "C1 cannot run without a resolvable baseline; unverifiable must not render as passed."
        )

    paths = supplied + git_diff_paths(f"{resolved}..HEAD")
    if include_staged:
        paths.extend(git_diff_paths("--cached"))
    return paths, None


def is_ledger_placeholder(value: str) -> bool:
    """Recognise empty values and explicit unfinished template markers."""
    normalized = normalize_cell(value)
    return normalized in PLACEHOLDER_CELLS or re.fullmatch(r"<[^<>]+>", normalized) is not None


def blocked_evidence_fields(value: str) -> dict[str, list[str]]:
    """Read labelled values within a single cell, without crossing column boundaries.

    Labels start the cell or follow semicolons outside Markdown code spans.
    Unknown labels also delimit values, so a note cannot disguise a placeholder.
    Code-span and emphasis masking preserves offsets into the original values.
    """
    masked = INLINE_CODE_PATTERN.sub(lambda match: " " * len(match.group()), value)
    masked = re.sub(r"[*_]", " ", masked)
    matches = list(BLOCKED_EVIDENCE_FIELD_PATTERN.finditer(masked))
    fields: dict[str, list[str]] = {}
    for index, match in enumerate(matches):
        end = matches[index + 1].start() if index + 1 < len(matches) else len(value)
        label = match.group(1).strip().lower().replace("re-open", "reopen")
        fields.setdefault(label, []).append(value[match.end():end].strip().rstrip(";"))
    return fields


def invalid_blocked_evidence_fields(
    value: str | list[str],
    required: tuple[str, ...] = BLOCKED_EVIDENCE_FIELDS,
    defaults: dict[str, str] | None = None,
) -> list[str]:
    """Return missing, duplicate or placeholder fields in labelled blocker cells."""
    fields: dict[str, list[str]] = {}
    for cell in [value] if isinstance(value, str) else value:
        for label, values in blocked_evidence_fields(cell).items():
            fields.setdefault(label, []).extend(values)
    for label, default in (defaults or {}).items():
        if label not in fields:
            fields[label] = [default]
        elif not is_ledger_placeholder(default) and any(
            normalize_cell(value) != normalize_cell(default) for value in fields[label]
        ):
            fields[label].append(default)
    return [
        label for label in required
        if len(fields.get(label, [])) != 1
        or is_ledger_placeholder(fields[label][0])
    ]


def check_ledger(rows: list[list[str]], status: str) -> list[str]:
    """C2 - required rows present, cells non-placeholder, newest row reconciled."""
    failures: list[str] = []
    phases: list[str] = []
    for cells in rows:
        if len(cells) < 5:
            failures.append(f"C2: ledger row has {len(cells)} cells, expected 5: {' | '.join(cells)}")
            continue
        phase = normalize_cell(cells[1])
        if phase in CANONICAL_PHASES:
            phases.append(phase)

    if not phases:
        failures.append(
            "C2: no ledger row carries a canonical phase "
            f"({', '.join(CANONICAL_PHASES)})."
        )
        return failures

    if status in REVIEW_OR_DONE_STATUSES:
        for required in ("create-story", "dev-story"):
            if required not in phases:
                failures.append(f"C2: status is '{status}' but no {required} ledger row exists.")
    if status == "done" and "code-review" not in phases:
        failures.append("C2: status is 'done' but no code-review ledger row exists.")
    if status == "done" and phases[-1] != "code-review":
        failures.append("C2: status is 'done' but the final canonical ledger row is not code-review.")

    if phases[0] != "create-story":
        failures.append("C2: phase order requires create-story as the first canonical ledger row.")
    seen: set[str] = set()
    for phase in phases:
        if phase in ("qa-gap-closure", "code-review") and "dev-story" not in seen:
            failures.append(f"C2: phase order requires {phase} to follow dev-story.")
        seen.add(phase)

    for cells in rows:
        if len(cells) < 5:
            continue
        phase = normalize_cell(cells[1])
        if phase not in CANONICAL_PHASES:
            continue
        for label, index in (("Date", 0), ("Change", 2), ("Test count", 3), ("File List reconciliation", 4)):
            if is_ledger_placeholder(cells[index]):
                failures.append(
                    f"C2: {phase} row leaves '{label}' as a placeholder: "
                    f"'{cells[index].strip()}'."
                )

    newest = None
    for cells in rows:
        if len(cells) >= 5 and normalize_cell(cells[1]) in CANONICAL_PHASES:
            newest = cells
    if newest is not None:
        # Strip emphasis first: live cells write `Matched **27/27**`, and a
        # pattern anchored straight after "matched" breaks on the bold markers.
        reconciliation = re.sub(r"[`*_]", "", newest[4]).strip()
        if not MATCHED_PATTERN.match(reconciliation):
            invalid_fields = invalid_blocked_evidence_fields(newest[4])
            if invalid_fields:
                failures.append(
                    "C2: newest ledger row records neither 'matched N/N' nor a complete "
                    "blocked-evidence record in its File List reconciliation cell; "
                    "required non-placeholder fields (once each): "
                    f"{', '.join(invalid_fields)}. Use 'command: ...; blocker: ...; "
                    "owner: ...; consequence: ...; reopen trigger: ...'."
                )
    return failures


def starts_with_state(value: str, states: tuple[str, ...]) -> bool:
    """Recognize an initial state token, allowing dated explanatory suffixes."""
    return any(re.match(rf"^{re.escape(state)}(?=$|\s|[;:—–(])", value) for state in states)


def has_calendar_date(value: str) -> bool:
    """Require a real completion date, excluding templates, plans and metadata."""
    value = re.sub(r"<[^<>]*>", "", value)
    fields = blocked_evidence_fields(value)
    candidates = [
        values[0] for label, values in fields.items()
        if label in ("completion date", "completed") and len(values) == 1
    ]
    masked = INLINE_CODE_PATTERN.sub(lambda match: " " * len(match.group()), value)
    for metadata in BLOCKED_EVIDENCE_FIELD_PATTERN.finditer(masked):
        # A leading status followed by an ISO timestamp is not a metadata
        # label merely because the timestamp contains a colon.
        label = metadata.group(1).strip().lower().replace("re-open", "reopen")
        if metadata.start() > 0 or label in BLOCKED_EVIDENCE_FIELDS:
            value = value[:metadata.start()]
            break
    candidates.append(value)
    for candidate in candidates:
        for match in ISO_DATE_PATTERN.finditer(candidate):
            if re.search(r"\b(?:tbd|todo|pending|scheduled|planned)\b", candidate[:match.start()], re.IGNORECASE):
                continue
            try:
                date.fromisoformat(match.group(1))
                return True
            except ValueError:
                continue
    return False


def story_snapshot(paths: tuple[Path, ...], revision: str) -> tuple[Path, str] | None:
    """Locate the story blob by the same filename precedence as the worktree."""
    root = run_git(["rev-parse", "--show-toplevel"], check=False).strip()
    if not root:
        return None
    for path in paths:
        try:
            relative = path.resolve().relative_to(Path(root).resolve()).as_posix()
        except ValueError:
            continue
        source = run_git(["show", f"{revision}:{relative}"], check=False)
        if source:
            return path, source.removeprefix("\ufeff")
    return None


def previous_story_revision(args: argparse.Namespace) -> str:
    if args.commit_sha:
        return f"{args.commit_sha}^"
    event_name = os.environ.get("GITHUB_EVENT_NAME")
    if os.environ.get("GITHUB_ACTIONS") != "true" or event_name not in ("pull_request", "push"):
        return "HEAD"

    event_path = os.environ.get("GITHUB_EVENT_PATH")
    try:
        event = json.loads(Path(event_path or "").read_text(encoding="utf-8"))
        revision = event["pull_request"]["base"]["sha"] if event_name == "pull_request" else event["before"]
    except (OSError, ValueError, KeyError, TypeError) as error:
        raise ValidationError("C6: cannot read the prior story revision from the GitHub event.") from error
    if not isinstance(revision, str) or not re.fullmatch(r"[a-fA-F0-9]{40}", revision):
        raise ValidationError("C6: the GitHub event does not identify a valid prior revision.")
    if run_git(["rev-parse", "--verify", "--quiet", f"{revision}^{{commit}}"], check=False):
        if event_name == "pull_request":
            return run_git(["merge-base", "HEAD", revision]).strip()
        return revision
    if event_name == "push":
        return run_git(["merge-base", "HEAD", "origin/main"]).strip()
    raise ValidationError("C6: the GitHub pull request base commit is unavailable in this checkout.")


def previous_story_snapshots(paths: tuple[Path, ...], args: argparse.Namespace) -> list[str]:
    base = previous_story_revision(args)
    revisions = [base]
    if base != "HEAD" and not args.commit_sha and not args.staged_story:
        head = run_git(["rev-parse", "HEAD"]).strip()
        history = run_git(["log", "--full-history", "--format=%H", f"{base}..{head}", "--", *(str(path) for path in paths)]).splitlines()
        revisions.extend(revision for revision in history if revision != head)
    return [snapshot[1] if (snapshot := story_snapshot(paths, revision)) else "" for revision in revisions]


def describes_transfer(table: EvidenceTable, cells: list[str]) -> bool:
    if any(
        TRANSFER_WORDING.search(normalize_cell(cells[index]))
        for index, header in enumerate(table.headers)
        if header in (*EVIDENCE_STATUS_HEADERS, "completion state", "disposition")
    ):
        return True

    fields = {label for cell in cells for label in blocked_evidence_fields(cell)}
    return {"decision", "destination"} <= fields


def evidence_label(table: EvidenceTable, row: list[str]) -> str:
    index = next((i for i, name in enumerate(table.headers) if name in EVIDENCE_ID_HEADERS), 0)
    return row[index].strip() if index < len(row) else "?"


def evidence_keys(tables: list[EvidenceTable]) -> Counter[tuple[str, str]]:
    return Counter((table.section, normalize_cell(evidence_label(table, row)))
                   for table in tables for row in table.rows)


def check_evidence_rows(text: str, status: str, previous_texts: list[str]) -> tuple[list[str], int]:
    """C6 - retain checkpoints and require evidence or a dated disposition."""
    tables = find_evidence_tables(text)
    previous_tables = [find_evidence_tables(text) for text in previous_texts]
    prior_labels: Counter[tuple[str, str]] = Counter()
    for snapshot in previous_tables:
        prior_labels |= evidence_keys(snapshot)
    failures = [
        f"C6: evidence row '{label}' was removed from '{section or 'the story'}'. "
        "Keep its checkpoint label and record the disposition."
        for section, label in sorted(prior_labels - evidence_keys(tables))
    ]
    if not tables:
        return failures, 0

    requires_disposition = status in REVIEW_OR_DONE_STATUSES
    previous_rows = {(table.section, tuple(row)) for table in previous_tables[0] for row in table.rows}
    for table in tables:
        if sum(header in EVIDENCE_STATUS_HEADERS for header in table.headers) != 1:
            if requires_disposition:
                failures.append("C6: evidence table has ambiguous duplicate review-status columns.")
            continue
        status_index = table.status_index
        header_width = len(table.headers)
        for cells in table.rows:
            if len(cells) < header_width:
                if requires_disposition:
                    label = evidence_label(table, cells)
                    failures.append(
                        f"C6: evidence row '{label}' is truncated "
                        f"({len(cells)} cells, expected {header_width}); "
                        "its review-status cell cannot be verified "
                        f"while the story status is '{status}'."
                    )
                continue
            value = normalize_cell(cells[status_index])
            label = evidence_label(table, cells)
            prefix = f"C6: evidence row '{label}'"
            completed = starts_with_state(value, COMPLETED_STATES)
            blocked = starts_with_state(value, BLOCKED_MARKERS)
            transferred = starts_with_state(value, ("transferred",))
            if (completed or blocked) and (table.section, tuple(cells)) not in previous_rows and describes_transfer(table, cells):
                failures.append(f"{prefix} describes a scope transfer. Use the 'transferred' review state.")
                continue
            if not requires_disposition and not transferred:
                continue
            if transferred and re.search(r"\b(?:pending|proposed|denied|unapproved|rejected)\b", value):
                failures.append(f"{prefix} still awaits approval. Keep it pending until the transfer is approved.")
                continue
            if completed:
                state = next(state for state in COMPLETED_STATES if starts_with_state(value, (state,)))
                clauses = re.split(r"[;:—–()]|\s+-\s+", value[len(state):])
                if any(starts_with_state(clause.strip(), UNRESOLVED_STATES) for clause in clauses):
                    completed = False
            if not completed and not blocked and not transferred:
                failures.append(
                    f"{prefix} has an unresolved or unrecognized review state "
                    f"'{cells[status_index].strip() or '(empty)'}' "
                    f"while the story status is '{status}'."
                )
                continue
            if blocked or transferred:
                # Owner columns are equivalent to an explicit owner label. Other
                # accountability fields may be labelled in any cell in the row.
                owners = [cells[index] for index, header in enumerate(table.headers)
                          if header in ("owner", "accountable owner")]
                if len(owners) > 1:
                    failures.append(f"{prefix} has ambiguous duplicate owner columns.")
                defaults = {"owner": owners[0]} if len(owners) == 1 else {}
                required_fields = TRANSFER_FIELDS if transferred else EVIDENCE_ACCOUNTABILITY_FIELDS
                invalid_fields = invalid_blocked_evidence_fields(cells, required_fields, defaults)
                if transferred and "decision" not in invalid_fields:
                    decision = next(value for cell in cells for value in blocked_evidence_fields(cell).get("decision", []))
                    if not re.match(r"^approved\s+\S", normalize_cell(decision)):
                        failures.append(f"{prefix} must name its approving decision using 'Decision: approved <reference>'.")
                if invalid_fields:
                    disposition = "transferred" if transferred else "blocked"
                    failures.append(
                        f"{prefix} has an incomplete {disposition} disposition; required "
                        f"non-placeholder fields (once each): {', '.join(invalid_fields)}."
                    )
            date_values = [cells[status_index]] + [
                cells[index] for index, header in enumerate(table.headers)
                if header == "completion date"
            ]
            if (completed or transferred or status == "done") and not any(has_calendar_date(v) for v in date_values):
                failures.append(
                    f"{prefix} needs a valid completion date (YYYY-MM-DD) in its "
                    "Completion date column or review-status text."
                )
    return failures, len(tables)


def check_c0_receipt(text: str) -> list[str]:
    """Validate the recorded reviewer execution attached to Story 27.3."""
    # Exclude Markdown code and comments before accepting an operator-visible receipt.
    visible_lines = [""] * len(text.splitlines())
    for index, line in iter_unfenced_lines(text):
        if not line.startswith(("    ", "\t")):
            visible_lines[index] = line
    text = re.sub(r"<!--[\s\S]*?(?:-->|$)", "", "\n".join(visible_lines))
    checkpoints = [
        (table, row)
        for table in find_evidence_tables(text)
        if table.section == C0_CHECKPOINT_SECTION
        for row in table.rows
        if normalize_cell(evidence_label(table, row)) == C0_CHECKPOINT_LABEL
    ]
    if len(checkpoints) != 1:
        return ["C6/C0: the binding checkpoint table must contain exactly one C0 handoff."]
    table, row = checkpoints[0]
    if (
        len(row) != len(table.headers)
        or table.headers.count("completion state") != 1
        or not re.fullmatch(
            r"reviewed \d{4}-\d{2}-\d{2} \(independent reviewer accepted after fresh execution\)",
            normalize_cell(row[table.status_index]),
        )
        or normalize_cell(row[table.headers.index("completion state")]) != "complete"
    ):
        return ["C6/C0: the binding handoff must be independently reviewed and complete."]

    receipts = [
        (headers, rows) for section, headers, rows in parse_tables(text)
        if section == C0_RECEIPT_SECTION
    ]
    if len(receipts) != 1 or tuple(map(normalize_cell, receipts[0][0])) != C0_RECEIPT_HEADERS:
        return ["C6/C0: record one independent review receipt with reviewer commands, exit codes and observed results."]

    project = re.escape(C0_TEST_PROJECT)
    test_class = re.escape(C0_TEST_CLASS)
    execution = rf"DiffEngine_Disabled=true dotnet exec ({C0_TEST_ASSEMBLY})"
    options = (
        r" --configuration Release --disable-build-servers -m:1 /nr:false"
        r"(?: -p:NuGetAudit=false)? -p:MinVerVersionOverride=1\.0\.0 --verbosity minimal"
    )
    pass_counts = "Total: 8, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0"
    expected = (
        ("clean", rf"DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet clean {project}{options}", "Clean succeeded"),
        ("build", rf"DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build {project}{options}", "Build succeeded, 0 warnings, 0 errors"),
        ("discovery", rf"{execution} -list methods -class {test_class} -noLogo", "8 unique methods"),
        ("canonical run", rf"{execution} -class {test_class} -parallel none -noLogo", pass_counts),
    )
    rows = receipts[0][1]
    if len(rows) != len(expected) or any(len(row) != len(C0_RECEIPT_HEADERS) for row in rows):
        return ["C6/C0: the receipt must contain clean, build, discovery and canonical run in order."]

    assemblies = []
    for (step, command, exit_code, result), (name, pattern, observed) in zip(rows, expected):
        match = re.fullmatch(pattern, command.strip().strip("`"))
        if normalize_cell(step) != name or not match or normalize_cell(exit_code) != "0" or result != observed:
            return [f"C6/C0: the receipt needs the successful reviewer {name} command and its observed result."]
        if match.groups():
            assemblies.append(match[1])
    if assemblies[0] != assemblies[1]:
        return ["C6/C0: discovery and canonical execution must use the same Release assembly."]
    return []


def find_active_numbered_spec(root: Path, key: str) -> tuple[Path, str] | None:
    """Resolve follow-ups by revision number for an explicit worktree story key."""
    filename = re.compile(rf"spec-{re.escape(key)}-([0-9]+)\.md")
    candidates: dict[int, list[tuple[Path, str]]] = {}
    for path in root.glob(f"spec-{key}-*.md"):
        match = filename.fullmatch(path.name)
        if match is None or (revision := int(match[1])) < 2 or not path.is_file():
            continue
        text = read_text_lf(path)
        # Legacy specs can identify their story by filename alone.
        if parse_frontmatter(text).get("story_key", key) != key:
            continue
        if parse_status(text) in ACTIVE_SPEC_STATUSES:
            candidates.setdefault(revision, []).append((path, text))

    if not candidates:
        return None
    revision = max(candidates)
    latest = candidates[revision]
    if len(latest) > 1:
        names = ", ".join(sorted(path.name for path, _ in latest))
        raise ValidationError(
            f"Ambiguous active numbered specs for '{key}' at revision {revision}: {names}. "
            "Use --story-key with the exact spec key to select an artifact."
        )
    return latest[0]


def validate(args: argparse.Namespace) -> int:
    # Validate the Actions transport even when there is no governed story.
    # Legacy path lists are still read only when C1 needs them.
    hosted_paths = read_hosted_git_paths(Path(args.changed_files_file)) if args.changed_files_file else None
    message = read_commit_message(args)
    trailer_keys, bypass = parse_trailers(message)

    source = resolve_story_key(args, trailer_keys)

    if bypass:
        print(f"Story review readiness bypassed by trailer: {bypass}")
        return 0

    if source is None:
        print("No story key resolved; story review-readiness check is a no-op.")
        return 0

    artifacts_root = Path(args.artifacts_root)
    plain_path = artifacts_root / f"{source.key}.md"
    spec_path = artifacts_root / f"spec-{source.key}.md"
    paths: tuple[Path, ...] = (plain_path, spec_path)
    ticket = find_ticket(source.key, artifacts_root, staged=args.staged_story)
    if ticket is not None:
        story_path, text = ticket.path, ticket.text
        paths = (story_path, *paths)
        if ticket.legacy_key and ticket.legacy_key != source.key:
            paths += (
                artifacts_root / f"{ticket.legacy_key}.md",
                artifacts_root / f"spec-{ticket.legacy_key}.md",
            )
    elif args.staged_story:
        current = story_snapshot(paths, "")
        if current is None:
            raise ValidationError(f"Story artifact not found in the index: {to_posix(plain_path)} (also checked {to_posix(spec_path)})")
        story_path, text = current
    elif (
        source.name == "cli"
        and not source.key.startswith("spec-")
        and (current := find_active_numbered_spec(artifacts_root, source.key)) is not None
    ):
        story_path, text = current
        # Checkpoint retention follows the selected artifact's Git history.
        paths = (story_path,)
    else:
        story_path = next((path for path in paths if path.exists()), None)
        if story_path is None:
            raise ValidationError(f"Story artifact not found: {to_posix(plain_path)} (also checked {to_posix(spec_path)})")
        text = read_text_lf(story_path)
    frontmatter = parse_frontmatter(text)

    print(f"Selected story key: {source.key}")
    print(f"Story source: {source.name}")
    print(f"Story artifact: {to_posix(story_path)}")

    ledger = find_ledger(text)
    file_list = parse_section_paths(text, "File List")
    declared_status = frontmatter.get("status") if ticket else parse_status(text)
    status = "in-review" if ticket and declared_status == "built" else declared_status
    valid_statuses = TICKET_STATUSES if ticket else VALID_STATUSES
    evidence_failures, table_count = check_evidence_rows(text, status or "", previous_story_snapshots(paths, args))
    canonical_key = ticket.legacy_key or source.key if ticket else source.key
    if canonical_key == C0_STORY and status in REVIEW_OR_DONE_STATUSES:
        evidence_failures.extend(check_c0_receipt(text))

    # BMad explicitly enters the review gate by declaring `in-review`.
    if (
        ticket is None
        and status != SPEC_REVIEW_STATUS
        and ledger is None
        and file_list is None
        and not table_count
        and not evidence_failures
    ):
        print("Artifact carries no ledger, File List, or evidence table; check is a no-op.")
        return 0

    failures: list[str] = []
    notes: list[str] = []

    # C3 - a recognised status.
    if status is None:
        failures.append("C3: artifact declares no Status: line and no frontmatter status: key.")
    elif declared_status not in valid_statuses:
        failures.append(
            f"C3: status '{declared_status}' is not one of {', '.join(valid_statuses)}."
        )
    else:
        print(f"Declared status: {declared_status}")

    # C4 - the v7 plan-to-ticket join or the legacy sprint-status agreement.
    if ticket:
        notes.append("C4: plan joins its live v7 ticket. The plan owns status.")
    elif status in VALID_STATUSES:
        sprint_path = Path(args.sprint_status_file)
        if args.staged_story:
            sprint_snapshot = story_snapshot((sprint_path,), "")
            if sprint_snapshot is None:
                raise ValidationError(f"Sprint status file not found in the index: {to_posix(sprint_path)}")
            sprint_text = sprint_snapshot[1]
        else:
            if not sprint_path.exists():
                raise ValidationError(f"Sprint status file not found: {to_posix(sprint_path)}")
            sprint_text = read_text_lf(sprint_path)
        recorded = parse_sprint_status(sprint_text).get(source.key)
        # BMad build uses `in-review` in spec frontmatter and `review` in sprint status.
        expected = "review" if status == SPEC_REVIEW_STATUS else status
        if recorded is None:
            if source.key.startswith("spec-"):
                notes.append("C4: spec artifact carries no development_status row, as expected.")
            else:
                failures.append(
                    f"C4: no development_status row for '{source.key}' in "
                    f"{to_posix(Path(args.sprint_status_file))}."
                )
        elif recorded != expected:
            failures.append(
                f"C4: story declares status '{status}' but sprint-status records '{recorded}'."
            )

    # C2 - phase ledger.
    if ledger is None:
        if status in REVIEW_OR_DONE_STATUSES:
            failures.append(f"C2: a phase ledger is required for this governed '{status}' artifact.")
        else:
            notes.append("C2: artifact carries no phase ledger; ledger checks skipped.")
    elif status in valid_statuses:
        failures.extend(check_ledger(ledger, status))

    # C1 - File List completeness against the story's diff.
    # Exclusion syntax remains enforceable even when cumulative comparison skips.
    exclusion_paths = {exclusion.path for exclusion in parse_exclusions(text)}
    if not file_list and status in C1_STATUSES:
        failures.append("C1: a non-empty File List is required for this governed artifact.")
    elif file_list is None:
        notes.append("C1: artifact carries no File List; completeness check skipped.")
    elif status not in C1_STATUSES:
        notes.append(
            f"C1: status '{status}' is outside {{{', '.join(C1_STATUSES)}}}; "
            "cumulative-diff comparison skipped."
        )
    else:
        supplied = collect_supplied_changed(args, hosted_paths)
        skip_reason: str | None = None
        if args.derive_cumulative:
            baseline = frontmatter.get("baseline_revision") if ticket else frontmatter.get("baseline_commit")
            if not baseline:
                failures.append(
                    "C1: --derive-cumulative requested but frontmatter carries no "
                    + ("baseline_revision." if ticket else "baseline_commit.")
                )
                changed = supplied
            else:
                changed, skip_reason = derive_cumulative_changed(
                    baseline, supplied, include_staged=not (args.changed_files0_file or args.staged),
                )
        else:
            changed = supplied

        if skip_reason:
            notes.append(skip_reason)
        elif not changed:
            failures.append(
                "C1: the changed set is empty for a governed story. An empty set must fail "
                "closed rather than pass vacuously."
            )
        else:
            changed_paths = set(changed) - exclusion_paths
            unlisted = sorted(changed_paths - file_list)
            stale = sorted(file_list - changed_paths)
            for path in unlisted:
                failures.append(f"C1: {path!r} changed but is not in the File List.")
            for path in stale:
                failures.append(f"C1: {path!r} is in the File List but not in the in-scope changed set.")
            if not unlisted and not stale:
                print(f"C1: File List exactly matches all {len(changed_paths)} in-scope changed paths.")

    # C6 - evidence-row status.
    failures.extend(evidence_failures)
    if not table_count and not evidence_failures:
        notes.append("C6: artifact declares no evidence or checkpoint table; check skipped.")
    elif status in REVIEW_OR_DONE_STATUSES and not evidence_failures:
        print(f"C6: {table_count} evidence table(s) have valid evidence states, dates and dispositions.")

    for note in notes:
        print(note)

    if failures:
        print("")
        print("Story review-readiness violations:")
        for failure in failures:
            print(f"  - {failure}")
        print("")
        print(
            "A green gate covers File List completeness, ledger row presence, evidence-row "
            "status, status validity, and sprint-status agreement. It is not evidence of "
            "count arithmetic or executed tests."
        )
        print(
            "Bypass format: Story-Review-Readiness-Bypass: <non-empty reason>"
        )
        return 1

    print("Story review readiness validation passed.")
    return 0


def main(argv: list[str]) -> int:
    try:
        return validate(parse_args(argv))
    except (ValidationError, GitPathError, TicketArtifactError) as error:
        print(error)
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
