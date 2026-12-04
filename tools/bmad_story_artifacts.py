"""Resolve the live Memories ticket returned to the existing story gates."""

from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
import re
import subprocess


LEGACY_ROOT = Path("_bmad-output/implementation-artifacts")
INITIATIVE = Path("_bmad-output/initiative-memories")
BACKLOG = INITIATIVE.parent / "backlog"


class TicketArtifactError(ValueError):
    """A ticket is ambiguous or its plan does not join its live entry."""


@dataclass(frozen=True)
class TicketArtifact:
    path: Path
    text: str
    legacy_key: str = ""


def _header(text: str) -> dict[str, str]:
    lines = text.splitlines()
    if not lines or lines[0].removeprefix("\ufeff") != "---":
        return {}
    values = {}
    for line in lines[1:]:
        if line == "---":
            return values
        if match := re.fullmatch(r"([a-z_]+):\s*(.*?)\s*", line):
            values[match[1]] = match[2].strip("'\042")
    return {}


def _id(value: object) -> str:
    if not isinstance(value, (int, str)) or isinstance(value, bool) or not re.fullmatch(r"[a-zA-Z0-9]+", str(value)):
        return ""
    name = str(value)
    return str(int(name)) if name.isdecimal() else name


def find_ticket(
    key: str, artifacts_root: Path, *, staged: bool = False
) -> TicketArtifact | None:
    """Read the entry and its joined plan from the same Git/worktree view."""
    root = Path.cwd()
    if artifacts_root.resolve() != (root / LEGACY_ROOT).resolve():
        return None  # An explicit legacy fixture or external artifact root.

    def git(*args: str) -> str:
        try:
            return subprocess.run(
                ["git", *args], cwd=root, check=True, capture_output=True, encoding="utf-8"
            ).stdout
        except (OSError, subprocess.CalledProcessError) as error:
            raise TicketArtifactError("C4: cannot read the Git index for the ticket tree.") from error

    if staged:
        indexed = {
            Path(name)
            for name in git("ls-files", "-z", "--", str(INITIATIVE), str(BACKLOG)).split("\0")
            if name
        }

        def read(path: Path) -> str:
            return git("show", ":" + path.as_posix())

        indexes = sorted(path for path in indexed if path.match("epic-*/tickets/tickets.toml"))
        exists = indexed.__contains__
    else:
        def read(path: Path) -> str:
            return (root / path).read_text(encoding="utf-8-sig")

        indexes = sorted((root / INITIATIVE).glob("tickets/epic-*/tickets/tickets.toml"))
        indexes = [path.relative_to(root) for path in indexes]

        def exists(path: Path) -> bool:
            return (root / path).is_file()

    if not exists(INITIATIVE / "tickets/tickets.toml"):
        return None

    try:
        import tomllib
    except ModuleNotFoundError as error:
        raise TicketArtifactError("C4: v7 ticket validation requires Python 3.11 or newer.") from error

    candidates = []
    stem = key.removeprefix("spec-")
    for index in indexes:
        try:
            entries = tomllib.loads(read(index)).get("entry", [])
        except tomllib.TOMLDecodeError as error:
            raise TicketArtifactError(f"C4: invalid ticket breakdown {index}: {error}") from error
        keyed = [entry for entry in entries if entry.get("v6_key") == stem]
        if len(keyed) > 1:
            raise TicketArtifactError(f"C4: {index} contains duplicate mappings for '{key}'.")
        entry = keyed[0] if keyed else None
        name = re.sub(r"^\d+-\d+[a-zA-Z]?-", "", stem) if entry else stem
        for kind in ("story", "bug", "spike"):
            path = index.parent / f"{kind}-{name}-plan.md"
            if not exists(path):
                continue
            text = read(path)
            ticket = _id(_header(text).get("ticket"))
            matches = [item for item in entries if ticket and _id(item.get("id")) == ticket]
            if len(matches) != 1 or (entry is not None and matches[0] != entry):
                raise TicketArtifactError(f"C4: {path} does not join exactly one matching live entry.")
            if entry is None and not key.startswith("spec-"):
                continue
            candidates.append(TicketArtifact(path, text, str(matches[0].get("v6_key", ""))))

    if key.startswith("spec-"):
        for kind in ("story", "bug", "spike"):
            leaf = BACKLOG / f"{kind}-{stem}.md"
            path = leaf.with_name(f"{leaf.stem}-plan.md")
            if not exists(path):
                continue
            text = read(path)
            if not exists(leaf) or _header(text).get("ticket") != leaf.stem:
                raise TicketArtifactError(f"C4: {path} does not join its live backlog leaf.")
            candidates.append(TicketArtifact(path, text))

    if len(candidates) > 1:
        names = ", ".join(candidate.path.as_posix() for candidate in candidates)
        raise TicketArtifactError(f"C4: multiple live ticket plans match '{key}': {names}")
    return candidates[0] if candidates else None
