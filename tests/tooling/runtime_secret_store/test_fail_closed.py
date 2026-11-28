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

    def test_reallocates_ports_after_child_cannot_bind(self):
        with tempfile.TemporaryDirectory() as scratch:
            binary = Path(scratch) / "daprd"
            binary.write_text(
                "#!/usr/bin/env python3\n"
                "from pathlib import Path\n"
                "import sys\n"
                "args = sys.argv[1:]\n"
                "ports = [args[args.index(flag) + 1] for flag in ('--dapr-http-port', "
                "'--dapr-grpc-port', '--dapr-internal-grpc-port', '--dapr-public-port', '--metrics-port')]\n"
                "assert len(set(ports)) == 5\n"
                "attempt = Path('attempt')\n"
                "if not attempt.exists():\n"
                "    attempt.write_text(' '.join(ports))\n"
                "    print('listen tcp: bind: address already in use')\n"
                "    sys.exit(1)\n"
                "assert attempt.read_text() != ' '.join(ports)\n"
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
