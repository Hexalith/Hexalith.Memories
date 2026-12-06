#!/usr/bin/env python3
"""Python 3.12 stdlib implementation of the C1 access-telemetry SQL linkage query and validator."""

from __future__ import annotations

import hashlib
import json
import re
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path
from typing import Any, Callable


EXPECTED_CONTEXT = "jpiquot@local"
NAMESPACE = "hexalith-memories"
SERVER_VERSION_RE = re.compile(r"\A18\.6(?: \([A-Za-z0-9.+~: _/-]+\))?\Z")
SERVER_VERSION_NUM_RE = re.compile(r"\A180006\Z")
LINKAGE_TIME_RE = re.compile(r"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?Z\Z")

_SECRET_CANARY_RE = re.compile(
    r"(C1[_-]?SECRET[_-]?CANARY|SECRET[_-]?CANARY|"
    r"(?:authorization|dapr[-_]?api[-_]?token)\s*[:=]\s*[^\s\"']+|"
    r"\b(?:hvs|hvb|hvr)\.[A-Za-z0-9_-]{8,})",
    re.IGNORECASE,
)
_SECRET_JSON_HEADER_RE = re.compile(
    r'"(?:authorization|dapr[-_]?api[-_]?token)"\s*:\s*"(?:[^"\\]|\\.)+"',
    re.IGNORECASE,
)
_SECRET_ASSIGN_RE = re.compile(
    r"\b(?:password|passwd|token|secret|connection[-_]?string)\s*[:=]\s*[^\s\"']+",
    re.IGNORECASE,
)
_SECRET_PG_URI_RE = re.compile(r"postgres(?:ql)?://[^\s:/]+:[^\s@]+@", re.IGNORECASE)
_CREDENTIAL_KEY_RE = re.compile(
    r"\A(?:authorization|dapr[-_]?api[-_]?token|password|passwd|token|secret|"
    r"client[-_]?secret|access[-_]?token|connection[-_]?string)\Z",
    re.IGNORECASE,
)
_RAW_CREDENTIAL_PROP_RE = re.compile(
    r'"(?:authorization|dapr[-_]?api[-_]?token|password|passwd|token|secret|client[-_]?secret|access[-_]?token|connection[-_]?string)"'
    r'\s*:\s*(?:"(?:[^"\\]|\\.)+"|\[\s*[^\s\]]|\{\s*[^\s\}]|'
    r"(?:true|false)(?=\s|[,}\]]|$)|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?(?=\s|[,}\]]|$))",
    re.IGNORECASE,
)
_JSON_STRING_TOKEN_RE = re.compile(r'"(?:[^"\\]|\\.)*"')
_UNICODE_ESCAPE_RE = re.compile(r"\\u([0-9a-fA-F]{4})")
_JSON_START_RE = re.compile(r"\A\s*[\{\[]")


def get_text_sha256(text: str) -> str:
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def add_source_hash(ledger: list[dict[str, str]], source: str, content: str) -> None:
    ledger.append({"source": source, "sha256": get_text_sha256(content)})


def assert_secret_safe_output(text: str) -> None:
    if (
        _SECRET_CANARY_RE.search(text)
        or _SECRET_JSON_HEADER_RE.search(text)
        or _SECRET_ASSIGN_RE.search(text)
        or _SECRET_PG_URI_RE.search(text)
    ):
        raise ValueError("secret-shaped-output")


def assert_secret_safe_metadata(value: Any) -> None:
    if value is None:
        return
    if isinstance(value, str):
        assert_secret_safe_output(value)
        return
    if isinstance(value, list):
        for item in value:
            assert_secret_safe_metadata(item)
        return
    if isinstance(value, dict):
        for key, item in value.items():
            assert_secret_safe_output(str(key))
            if isinstance(item, str):
                assert_secret_safe_output(json.dumps({str(key): item}, separators=(",", ":")))
            assert_secret_safe_metadata(item)


def assert_c1_decoded_output_safety(text: str) -> None:
    decoded = _UNICODE_ESCAPE_RE.sub(lambda m: chr(int(m.group(1), 16)), text)
    assert_secret_safe_output(decoded)
    for token_match in _JSON_STRING_TOKEN_RE.finditer(text):
        try:
            parsed_str = json.loads(token_match.group(0))
        except ValueError:
            continue
        if isinstance(parsed_str, str):
            assert_c1_credential_fields(parsed_str)
    if _RAW_CREDENTIAL_PROP_RE.search(decoded):
        raise ValueError("secret-shaped-output")
    try:
        json_val = json.loads(text)
    except ValueError:
        json_val = None
    assert_c1_credential_fields(json_val)


def assert_c1_credential_fields(value: Any) -> None:
    if value is None:
        return
    if isinstance(value, str):
        assert_secret_safe_output(value)
        if _JSON_START_RE.match(value):
            assert_c1_decoded_output_safety(value)
        return
    if isinstance(value, list):
        for item in value:
            assert_c1_credential_fields(item)
        return
    if isinstance(value, dict):
        name_val = value.get("name")
        value_val = value.get("value")
        if (
            isinstance(name_val, str)
            and _CREDENTIAL_KEY_RE.match(name_val)
            and value_val is not None
            and (not isinstance(value_val, str) or len(value_val) > 0)
        ):
            raise ValueError("secret-shaped-output")
        for prop_name, credential in value.items():
            if credential is None:
                nonempty = False
            elif isinstance(credential, str):
                nonempty = len(credential) > 0
            elif isinstance(credential, (list, dict)):
                nonempty = len(credential) > 0
            else:
                nonempty = True
            if nonempty and _CREDENTIAL_KEY_RE.match(str(prop_name)):
                raise ValueError("secret-shaped-output")
            assert_c1_credential_fields(credential)


def _check_depth(value: Any, depth: int = 0) -> None:
    if depth > 30:
        raise ValueError("malformed-metadata-json")
    if isinstance(value, dict):
        for item in value.values():
            _check_depth(item, depth + 1)
    elif isinstance(value, list):
        for item in value:
            _check_depth(item, depth + 1)


def _unique_object_pairs(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
    result: dict[str, Any] = {}
    for key, val in pairs:
        if key in result:
            raise ValueError("malformed-metadata-json")
        result[key] = val
    return result


def assert_metadata_json_shape(raw_json: str) -> dict[str, Any]:
    try:
        parsed = json.loads(raw_json, object_pairs_hook=_unique_object_pairs)
    except ValueError as exc:
        raise ValueError("malformed-metadata-json") from exc
    if not isinstance(parsed, dict):
        raise ValueError("malformed-metadata-json")
    _check_depth(parsed)
    return parsed


def read_linkage_json(raw_json: str, failure_code: str) -> dict[str, Any]:
    try:
        value = assert_metadata_json_shape(raw_json)
        assert_secret_safe_metadata(value)
        assert_c1_credential_fields(value)
    except ValueError as exc:
        if str(exc) == "secret-shaped-output":
            raise ValueError("secret-shaped-output") from exc
        raise ValueError(failure_code) from exc
    return value


def get_required_property(obj: Any, names: list[str], failure_code: str) -> Any:
    if isinstance(obj, dict):
        for name in names:
            if name in obj:
                return obj[name]
    raise ValueError(failure_code)


def get_c1_required_string(obj: Any, name: str, pattern: re.Pattern[str], failure_code: str) -> str:
    value = get_required_property(obj, [name], failure_code)
    if type(value) is not str or len(value) > 512 or pattern.match(value) is None:
        raise ValueError(failure_code)
    return value


def get_collection_identity(values: list[str]) -> str:
    return "\x1f".join(values)


def assert_linkage_fields(value: Any, fields: list[str], failure_code: str) -> None:
    if not isinstance(value, dict) or get_collection_identity(sorted(value.keys())) != get_collection_identity(sorted(fields)):
        raise ValueError(failure_code)


def read_linkage_time(value: Any) -> datetime:
    if type(value) is not str or LINKAGE_TIME_RE.match(value) is None:
        raise ValueError("linkage-timestamp-invalid")
    # Truncate optional 7th fractional digit (ticks) to microseconds for Python fromisoformat.
    text = value[:-1]
    if "." in text:
        head, frac = text.split(".", 1)
        frac = frac[:6].ljust(6, "0")
        text = f"{head}.{frac}"
    try:
        return datetime.fromisoformat(text + "+00:00").astimezone(timezone.utc)
    except ValueError as exc:
        raise ValueError("linkage-timestamp-invalid") from exc


def build_linkage_sessions_sql(client_ip: str) -> str:
    return (
        "WITH sessions AS MATERIALIZED (\n"
        ' SELECT a.pid, a.usename, a.datname, host(a.client_addr) AS "clientAddr", a.client_port AS "clientPort",\n'
        ' to_char(a.backend_start AT TIME ZONE \'UTC\', \'YYYY-MM-DD"T"HH24:MI:SS.US"Z"\') AS "backendStartUtc",\n'
        ' to_char(a.query_start AT TIME ZONE \'UTC\', \'YYYY-MM-DD"T"HH24:MI:SS.US"Z"\') AS "queryStartUtc",\n'
        ' to_char(a.state_change AT TIME ZONE \'UTC\', \'YYYY-MM-DD"T"HH24:MI:SS.US"Z"\') AS "stateChangeUtc",\n'
        ' a.state, s.ssl, s.version AS "tlsVersion"\n'
        " FROM pg_stat_activity a LEFT JOIN pg_stat_ssl s ON s.pid = a.pid\n"
        f" WHERE a.client_addr = '{client_ip}'::inet AND a.backend_type = 'client backend'\n"
        " ORDER BY a.pid LIMIT 41\n"
        ")\n"
        "SELECT json_build_object('serverVersion', current_setting('server_version'),\n"
        " 'serverVersionNum', current_setting('server_version_num'), 'database', current_database(),\n"
        " 'user', current_user, 'systemUser', system_user, 'localSocket', inet_client_addr() IS NULL,\n"
        " 'observedAtUtc', to_char(clock_timestamp() AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"Z\"'),\n"
        " 'sessions', COALESCE((SELECT json_agg(sessions) FROM sessions), '[]'::json))::text;"
    )


def build_linkage_kubectl_arguments(
    *,
    context: str,
    namespace: str,
    backend_pod: str,
    client_ip: str,
) -> list[str]:
    sql = build_linkage_sessions_sql(client_ip)
    return [
        "--context",
        context,
        "-n",
        namespace,
        "exec",
        backend_pod,
        "-c",
        "postgresql",
        "--",
        "env",
        "-u",
        "PGPASSWORD",
        "-u",
        "PGSERVICE",
        "-u",
        "PGSERVICEFILE",
        "-u",
        "PGHOSTADDR",
        "PGPASSFILE=/dev/null",
        "PGCONNECT_TIMEOUT=5",
        "PGOPTIONS=-c default_transaction_read_only=on -c statement_timeout=5000",
        "psql",
        "-X",
        "--no-password",
        "--set=ON_ERROR_STOP=1",
        "--host=/var/run/postgresql",
        "--port=5432",
        "--username=memories_admin",
        "--dbname=memories_access_telemetry",
        "--tuples-only",
        "--no-align",
        "--command",
        sql,
    ]


def get_linkage_sessions(
    purpose: str,
    *,
    lifecycle: dict[str, Any],
    backend: dict[str, Any],
    invoke_observation: Callable[[str, list[str]], str],
    source_ledger: list[dict[str, str]],
    context: str = EXPECTED_CONTEXT,
    namespace: str = NAMESPACE,
) -> dict[str, Any]:
    arguments = build_linkage_kubectl_arguments(
        context=context,
        namespace=namespace,
        backend_pod=str(backend["pod"]),
        client_ip=str(lifecycle["podIp"]),
    )
    raw = invoke_observation(purpose, arguments)
    assert_secret_safe_output(raw)
    value = read_linkage_json(raw, "malformed-session-json")
    assert_linkage_fields(
        value,
        [
            "serverVersion",
            "serverVersionNum",
            "database",
            "user",
            "systemUser",
            "localSocket",
            "observedAtUtc",
            "sessions",
        ],
        "session-fields-invalid",
    )
    get_c1_required_string(value, "serverVersion", SERVER_VERSION_RE, "backend-version-invalid")
    get_c1_required_string(value, "serverVersionNum", SERVER_VERSION_NUM_RE, "backend-version-invalid")
    for field in ("database", "user", "systemUser"):
        if type(value[field]) is not str:
            raise ValueError("backend-peer-identity-invalid")
    if (
        value["database"] != "memories_access_telemetry"
        or value["user"] != "memories_admin"
        or value["systemUser"] != "peer:postgres"
        or type(value["localSocket"]) is not bool
        or not value["localSocket"]
    ):
        raise ValueError("backend-peer-identity-invalid")

    observed = read_linkage_time(value["observedAtUtc"])
    if abs((datetime.now(timezone.utc) - observed).total_seconds()) > 5:
        raise ValueError("session-observation-stale")
    sessions = value["sessions"]
    if not isinstance(sessions, list) or len(sessions) != 1:
        raise ValueError("session-attribution-ambiguous")

    session = sessions[0]
    assert_linkage_fields(
        session,
        [
            "pid",
            "usename",
            "datname",
            "clientAddr",
            "clientPort",
            "backendStartUtc",
            "queryStartUtc",
            "stateChangeUtc",
            "state",
            "ssl",
            "tlsVersion",
        ],
        "session-fields-invalid",
    )
    for field in ("pid", "clientPort"):
        num = session[field]
        limit = 65535 if field == "clientPort" else 2147483647
        if type(num) is not int or num <= 0 or num > limit:
            raise ValueError("session-identity-invalid")
    for field in ("usename", "datname", "clientAddr", "state", "tlsVersion"):
        if type(session[field]) is not str:
            raise ValueError("session-identity-or-tls-invalid")
    if (
        session["usename"] != "memories_access_telemetry_runtime"
        or session["datname"] != "memories_access_telemetry"
        or session["clientAddr"] != lifecycle["podIp"]
        or session["state"] != "idle"
        or type(session["ssl"]) is not bool
        or not session["ssl"]
        or session["tlsVersion"] not in ("TLSv1.2", "TLSv1.3")
    ):
        raise ValueError("session-identity-or-tls-invalid")

    start = read_linkage_time(session["backendStartUtc"])
    for container_start in (
        lifecycle["containers"]["daprd"]["startedAtUtc"],
        backend["containers"]["postgresql"]["startedAtUtc"],
    ):
        if start < read_linkage_time(container_start) - timedelta(seconds=5):
            raise ValueError("session-predates-container-incarnation")

    query = read_linkage_time(session["queryStartUtc"])
    changed = read_linkage_time(session["stateChangeUtc"])
    if start > query or query > changed or changed > observed:
        raise ValueError("session-timestamp-order-invalid")

    add_source_hash(source_ledger, f"kubectl:{purpose}:allowlisted", json.dumps(value, separators=(",", ":")))
    return value


def evaluate_contract_observation(
    *,
    client_ip: str,
    server: str,
    started_at_utc: str,
    arguments_path: Path,
    execute_emitted: Callable[[], str],
) -> dict[str, Any]:
    ledger: list[dict[str, str]] = []
    lifecycle = {
        "podIp": client_ip,
        "containers": {"daprd": {"startedAtUtc": started_at_utc}},
    }
    backend = {
        "pod": server,
        "containers": {"postgresql": {"startedAtUtc": started_at_utc}},
    }

    def invoke(_purpose: str, arguments: list[str]) -> str:
        arguments_path.write_text(json.dumps(arguments, separators=(",", ":")), encoding="utf-8")
        return execute_emitted()

    try:
        value = get_linkage_sessions(
            "isolated-sql-contract",
            lifecycle=lifecycle,
            backend=backend,
            invoke_observation=invoke,
            source_ledger=ledger,
        )
        return {"valid": True, "value": value, "sources": ledger}
    except Exception as exc:
        return {"valid": False, "denial": str(exc), "sources": ledger}


if __name__ == "__main__":
    raise SystemExit(0)
