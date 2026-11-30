from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import os
import subprocess
import threading
import unittest

import gate_c1_16_test as component
import runtime_control_plane_identity_test as runtime


LIMIT = 1024 * 1024
METADATA_URL = "http://127.0.0.1:3500/v1.0/metadata"
TOKEN = "offline-c1-metadata-token"


class MetadataResponseBoundTests(unittest.TestCase):
    def test_both_collector_commands_bound_the_authenticated_http_response(self):
        commands = self.capture_collector_commands()
        self.assertEqual(commands[0], commands[1])

        requests = []
        response = None
        oversized_stream_closed = threading.Event()

        def set_response(value):
            nonlocal response
            response = value

        class MetadataHandler(BaseHTTPRequestHandler):
            def log_message(self, *_):
                pass

            def do_GET(self):
                requests.append((self.path, self.headers.get("dapr-api-token")))
                status, body = response
                self.send_response(status)
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                try:
                    self.wfile.write(body)
                except (BrokenPipeError, ConnectionResetError):
                    if len(body) > 2 * LIMIT:
                        oversized_stream_closed.set()

        with ThreadingHTTPServer(("127.0.0.1", 0), MetadataHandler) as server:
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            try:
                self.exercise_probe(commands[0], server.server_port, requests, set_response)
                self.assertTrue(oversized_stream_closed.wait(2), "the oversized response was read in full")
            finally:
                server.shutdown()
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
            matches = [call[9:] for call in calls if METADATA_URL in call[-1]]
            self.assertEqual(1, len(matches))
            self.assertEqual(["/bin/sh", "-ec"], matches[0][:2])
            commands.append(matches[0])
        return commands

    def exercise_probe(self, command, port, requests, set_response):
        env = os.environ.copy()
        for name in ("http_proxy", "HTTP_PROXY", "all_proxy", "ALL_PROXY", "https_proxy", "HTTPS_PROXY"):
            env.pop(name, None)
        env["DAPR_API_TOKEN"] = TOKEN
        url = f"http://127.0.0.1:{port}/v1.0/metadata"
        # The target uses Alpine ash. Use Bash to exercise the same pipeline on the host.
        argv = ["bash", command[1], command[-1].replace(METADATA_URL, url)]
        payload = b'{"id":"memories-access-telemetry"}'

        for name, status, body, code, stdout, stderr in (
            ("complete", 200, payload, 0, payload, b""),
            ("exact byte limit", 200, payload.ljust(LIMIT), 0, payload.ljust(LIMIT), b""),
            ("trailing newlines", 200, payload + b"\n" * LIMIT, 74, b"", b"metadata response too large\n"),
            ("binary padding", 200, payload + b"\0" * LIMIT, 74, b"", b"metadata response too large\n"),
            ("streamed overflow", 200, payload.ljust(16 * LIMIT), 74, b"", b"metadata response too large\n"),
            ("credential in body", 200, TOKEN.encode(), 73, b"", b"secret-shaped-output\n"),
        ):
            with self.subTest(name=name):
                set_response((status, body))
                result = subprocess.run(argv, env=env, capture_output=True, timeout=10, check=False)
                self.assertEqual(code, result.returncode, result.stderr)
                self.assertEqual(stdout, result.stdout)
                self.assertEqual(stderr, result.stderr)

        set_response((401, TOKEN.encode()))
        native = subprocess.run(
            ["wget", "-qO-", "--timeout=5", f"--header=dapr-api-token: {TOKEN}", url],
            env=env, capture_output=True, timeout=10, check=False,
        )
        refused = subprocess.run(argv, env=env, capture_output=True, timeout=10, check=False)
        self.assertNotEqual(0, native.returncode)
        self.assertEqual(native.returncode, refused.returncode)
        self.assertEqual((b"", b""), (refused.stdout, refused.stderr))
        self.assertEqual([("/v1.0/metadata", TOKEN)] * 8, requests)

        env.pop("DAPR_API_TOKEN")
        unavailable = subprocess.run(argv, env=env, capture_output=True, timeout=10, check=False)
        self.assertEqual(72, unavailable.returncode)
        self.assertEqual(b"", unavailable.stdout)
        self.assertEqual(b"required runtime credential unavailable\n", unavailable.stderr)
        self.assertEqual(8, len(requests))
