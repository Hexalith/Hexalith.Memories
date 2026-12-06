"""Shared external-process runner for disposable production rollout verification."""

from __future__ import annotations

from collections.abc import Sequence
import subprocess
from typing import IO


def run_command(
    argv: Sequence[str],
    *,
    input_text: str | None = None,
    merge_stderr: bool = False,
    discard_stderr: bool = False,
    capture_output: bool = True,
    encoding: str | None = None,
) -> subprocess.CompletedProcess[str]:
    """Run one external rollout command without invoking a shell."""
    command = [str(part) for part in argv]
    stdout: int | None = subprocess.PIPE if capture_output else None
    if not capture_output:
        stderr: int | None = None
    elif merge_stderr:
        stderr = subprocess.STDOUT
    elif discard_stderr:
        stderr = subprocess.DEVNULL
    else:
        stderr = subprocess.PIPE
    return subprocess.run(
        command,
        input=input_text,
        text=True,
        encoding=encoding,
        stdout=stdout,
        stderr=stderr,
        check=False,
    )


def start_background_command(
    argv: Sequence[str],
    *,
    stdout: IO[bytes] | int | None = None,
    stderr: IO[bytes] | int | None = None,
) -> subprocess.Popen[bytes]:
    """Start one background rollout helper process (e.g., kubectl port-forward)."""
    command = [str(part) for part in argv]
    return subprocess.Popen(command, stdout=stdout, stderr=stderr)
