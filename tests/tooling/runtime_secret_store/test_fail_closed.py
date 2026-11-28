"""Regression tests for the disposable bootstrap probe process."""

import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

from fail_closed import missing_bootstrap


COMPONENT = Path(__file__).resolve().parents[3] / "deploy/kubernetes/base/dapr/secretstore.yaml"


@unittest.skipUnless(os.name == "posix", "requires an executable fixture script")
class BootstrapProbeTests(unittest.TestCase):
    def test_collects_startup_failure_after_noisy_diagnostics(self):
        with tempfile.TemporaryDirectory() as scratch:
            binary = Path(scratch) / "daprd"
            binary.write_text(
                "#!/usr/bin/env python3\n"
                "import sys\n"
                "sys.stdout.buffer.write(b'synthetic startup diagnostic\\n' * 65536)\n"
                "print('openbao-runtime-bootstrap not found')\n"
                "print('failed to load components')\n"
                "print('initialization error occurred for secretstore (secretstores.hashicorp.vault/v1)')\n"
                "sys.exit(1)\n",
                encoding="utf-8",
            )
            binary.chmod(0o700)

            with patch.dict(os.environ, {"DAPRD": str(binary)}), patch("fail_closed.request") as request:
                self.assertTrue(missing_bootstrap(COMPONENT))
                request.assert_not_called()

    def test_reallocates_ports_after_timed_out_child_reports_a_bind_conflict(self):
        with tempfile.TemporaryDirectory() as scratch:
            binary = Path(scratch) / "daprd"
            binary.write_text(
                "#!/usr/bin/env python3\n"
                "from pathlib import Path\n"
                "import sys\n"
                "import time\n"
                "args = sys.argv[1:]\n"
                "ports = [args[args.index(flag) + 1] for flag in ('--dapr-http-port', "
                "'--dapr-grpc-port', '--dapr-internal-grpc-port', '--dapr-public-port', '--metrics-port')]\n"
                "assert len(set(ports)) == 5\n"
                "attempt = Path('attempt')\n"
                "if not attempt.exists():\n"
                "    attempt.write_text(' '.join(ports))\n"
                "    address = f'127.0.0.1:{ports[0]}'\n"
                "    print(f'Failed to listen for HTTP server on TCP address {address} with error: "
                "listen tcp {address}: bind: address already in use', flush=True)\n"
                "    time.sleep(60)\n"
                "assert attempt.read_text() != ' '.join(ports)\n"
                "print('openbao-runtime-bootstrap not found')\n"
                "print('failed to load components')\n"
                "print('initialization error occurred for secretstore (secretstores.hashicorp.vault/v1)')\n"
                "sys.exit(1)\n",
                encoding="utf-8",
            )
            binary.chmod(0o700)

            with patch.dict(os.environ, {"DAPRD": str(binary)}), patch("fail_closed.request") as request, \
                    patch("fail_closed.STARTUP_TIMEOUT_SECONDS", 0.3):
                self.assertTrue(missing_bootstrap(COMPONENT))
                request.assert_not_called()

    def test_http_startup_error_without_an_allocated_port_conflict_is_not_retried(self):
        with tempfile.TemporaryDirectory() as scratch:
            binary = Path(scratch) / "daprd"
            binary.write_text(
                "#!/usr/bin/env python3\n"
                "from pathlib import Path\n"
                "import time\n"
                "with Path(__file__).with_suffix('.starts').open('a') as starts:\n"
                "    starts.write('attempt\\n')\n"
                "print('failed to start HTTP server: could not listen on any endpoint', flush=True)\n"
                "print('listen tcp 127.0.0.1:1: bind: address already in use', flush=True)\n"
                "time.sleep(60)\n",
                encoding="utf-8",
            )
            binary.chmod(0o700)

            with patch.dict(os.environ, {"DAPRD": str(binary)}), patch("fail_closed.request") as request, \
                    patch("fail_closed.STARTUP_TIMEOUT_SECONDS", 0.3):
                with self.assertRaises(TimeoutError):
                    missing_bootstrap(COMPONENT)
                request.assert_not_called()
            self.assertEqual(binary.with_suffix(".starts").read_text(), "attempt\n")
