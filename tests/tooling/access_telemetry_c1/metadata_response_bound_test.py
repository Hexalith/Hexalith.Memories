from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import os
import shutil
import subprocess
import threading
import unittest

import gate_c1_16_test as component
import runtime_control_plane_identity_test as runtime


LIMIT = 1024 * 1024
METADATA_PATH = "/v1.0/metadata"
LOOPBACK_TARGET = "127.0.0.1 3500"
TOKEN = "offline-c1-metadata-token"


class MetadataResponseBoundTests(unittest.TestCase):
    def test_both_collector_commands_bound_the_authenticated_http_response(self):
        commands = self.capture_collector_commands()
        self.assertEqual(commands[0], commands[1])
        self.assert_header_reader_stops_at_budget(commands[0][-1])

        requests = []
        sink_requests = []
        response = None
        oversized_stream_closed = threading.Event()
        stalled_body_started = threading.Event()
        release_stalled_body = threading.Event()

        def set_response(value, *, stall=False):
            nonlocal response
            response = (*value, stall)

        class SinkHandler(BaseHTTPRequestHandler):
            def log_message(self, *_):
                pass

            def do_GET(self):
                sink_requests.append(self.path)
                self.send_response(404)
                self.end_headers()

        class MetadataHandler(BaseHTTPRequestHandler):
            def log_message(self, *_):
                pass

            def do_GET(self):
                requests.append((self.path, self.headers.get("dapr-api-token"), self.request_version))
                status, headers, body, stall = response
                self.send_response(status)
                for name, value in headers:
                    self.send_header(name, value)
                self.end_headers()
                try:
                    self.wfile.write(body)
                    if stall:
                        self.wfile.flush()
                        stalled_body_started.set()
                        release_stalled_body.wait(15)
                except (BrokenPipeError, ConnectionResetError):
                    if len(body) > 2 * LIMIT:
                        oversized_stream_closed.set()

        with (
            ThreadingHTTPServer(("127.0.0.1", 0), MetadataHandler) as server,
            ThreadingHTTPServer(("127.0.0.1", 0), SinkHandler) as sink,
        ):
            servers = (server, sink)
            threads = [threading.Thread(target=item.serve_forever, daemon=True) for item in servers]
            for thread in threads:
                thread.start()
            try:
                self.exercise_probe(commands[0], server.server_port, sink.server_port, requests, set_response)
                self.assertTrue(oversized_stream_closed.wait(2), "the oversized response was read in full")
                self.assertTrue(stalled_body_started.is_set(), "the timeout fixture did not send any body bytes")
                self.assertEqual([], sink_requests)
            finally:
                release_stalled_body.set()
                for item, thread in zip(servers, threads):
                    item.shutdown()
                    thread.join()

    def capture_collector_commands(self):
        c115 = runtime.RuntimeControlPlaneIdentityTests()
        c116 = component.ComponentBackendCaptureTests()
        commands = []
        for case, scenario_attribute in ((c115, "base_scenario"), (c116, "base")):
            self.addCleanup(case.doCleanups)
            case.setUp()
            result, _, calls, _ = case.run_gate(getattr(case, scenario_attribute))
            self.assertEqual(0, result.returncode, result.stderr)
            matches = [call[9:] for call in calls if METADATA_PATH in call[-1]]
            self.assertEqual(1, len(matches))
            self.assertEqual(["/bin/sh", "-ec"], matches[0][:2])
            self.assertIn(LOOPBACK_TARGET, matches[0][-1])
            commands.append(matches[0])
        return commands

    def assert_header_reader_stops_at_budget(self, probe):
        socket_script = probe.split(" -e busybox sh -ec '", 1)[1].split("' 2>&1", 1)[0]
        prefix = b"HTTP/1.0 200 OK\r\nX-Fill: "
        response = prefix + b"x" * (8192 - len(prefix) - 2) + b"\r\n"
        # Keep stdin open after the last permitted byte. The reader must refuse
        # before attempting to read another line or waiting for a terminator.
        with subprocess.Popen(["busybox", "sh", "-ec", socket_script],
                              stdin=subprocess.PIPE, stdout=subprocess.DEVNULL) as process:
            try:
                process.stdin.write(response)
                process.stdin.flush()
                self.assertEqual(76, process.wait(timeout=15))
            finally:
                if process.poll() is None:
                    process.kill()

    def exercise_probe(self, command, port, sink_port, requests, set_response):
        env = os.environ.copy()
        sink_url = f"http://127.0.0.1:{sink_port}"
        for name in ("http_proxy", "HTTP_PROXY", "all_proxy", "ALL_PROXY", "https_proxy", "HTTPS_PROXY"):
            env[name] = sink_url
        env["no_proxy"] = env["NO_PROXY"] = ""
        env["DAPR_API_TOKEN"] = TOKEN
        probe = command[-1].replace(LOOPBACK_TARGET, f"127.0.0.1 {port}")
        self.assertIsNotNone(shutil.which("busybox"), "The loopback fixture requires BusyBox with nc -e")
        argv = ["busybox", "sh", "-ec", probe]

        payload = b'{"id":"memories-access-telemetry"}'
        oversize = b"metadata response too large\n"
        cases = (
            ("complete", 200, (), payload, 0, payload, b""),
            ("exact byte limit", 200, (), payload.ljust(LIMIT), 0, payload.ljust(LIMIT), b""),
            ("close-delimited", 200, None, payload, 0, payload, b""),
            ("trailing newlines", 200, (), payload + b"\n" * LIMIT, 74, b"", oversize),
            ("binary padding", 200, (), payload + b"\0" * LIMIT, 74, b"", oversize),
            ("streamed overflow", 200, None, payload.ljust(16 * LIMIT), 74, b"", oversize),
            ("credential in body", 200, (), TOKEN.encode(), 73, b"", b"secret-shaped-output\n"),
            ("HTTP error", 401, (), TOKEN.encode(), 76, b"", b""),
            ("redirect", 302, (("Location", sink_url + "/unexpected-redirect"),), b"", 76, b"", b""),
            ("truncated body", 200, (("Content-Length", "100"),), b"", 76, b"", b""),
            ("duplicate content length", 200, (("Content-Length", "0"), ("Content-Length", "0")), b"", 76, b"", b""),
            ("encoded body", 200, (("Content-Encoding", "gzip"),), payload, 76, b"", b""),
            ("header budget", 200, (("X-Large", "x" * 8192),), payload, 76, b"", b""),
            ("invalid header byte", 200, (("X-Header", "x\0y"),), payload, 76, b"", b""),
        )
        for name, status, extra_headers, body, code, stdout, stderr in cases:
            with self.subTest(name=name):
                headers = extra_headers or ()
                if extra_headers is not None and all(key != "Content-Length" for key, _ in headers):
                    headers = (("Content-Length", str(len(body))), *headers)
                set_response((status, headers, body))
                result = subprocess.run(argv, env=env, capture_output=True, timeout=14, check=False)
                self.assertEqual(code, result.returncode, result.stderr)
                self.assertEqual(stdout, result.stdout)
                self.assertEqual(stderr, result.stderr)

        set_response((200, (("Content-Length", str(len(payload) + 100)),), payload), stall=True)
        stalled = subprocess.run(argv, env=env, capture_output=True, timeout=12, check=False)
        self.assertEqual(76, stalled.returncode)
        self.assertEqual((b"", b""), (stalled.stdout, stalled.stderr))

        # Both presented routes point to a distinct disposable listener.
        self.assertEqual([(METADATA_PATH, TOKEN, "HTTP/1.0")] * (len(cases) + 1), requests)

        for invalid in ("\r", "\n", "\x7f"):
            with self.subTest(invalid=repr(invalid)):
                env["DAPR_API_TOKEN"] = TOKEN + invalid
                rejected = subprocess.run(argv, env=env, capture_output=True, timeout=14, check=False)
                self.assertEqual(72, rejected.returncode)
                self.assertEqual((b"", b"required runtime credential invalid\n"), (rejected.stdout, rejected.stderr))

        env.pop("DAPR_API_TOKEN")
        unavailable = subprocess.run(argv, env=env, capture_output=True, timeout=14, check=False)
        self.assertEqual(72, unavailable.returncode)
        self.assertEqual((b"", b"required runtime credential unavailable\n"), (unavailable.stdout, unavailable.stderr))
        self.assertEqual(len(cases) + 1, len(requests))
