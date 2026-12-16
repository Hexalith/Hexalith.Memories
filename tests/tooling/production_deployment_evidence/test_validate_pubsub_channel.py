"""Contract coverage for Memories pub/sub channel preflight."""

import json
import subprocess
import sys
import tempfile
import unittest
from datetime import datetime, timedelta, timezone
from pathlib import Path


TOOLS = Path(__file__).resolve().parents[3] / "tools"
sys.path.insert(0, str(TOOLS))

from validate_pubsub_channel import Refused, validate


class PubSubChannelTests(unittest.TestCase):
    def setUp(self):
        def manifest(kind, name, **fields):
            return {"apiVersion": "dapr.io/v1alpha1", "kind": kind, "metadata": {"name": name}, **fields}

        self.metadata = [
            {"name": "allowedTopics", "value": "memories-events"},
            {"name": "protectedTopics", "value": "memories-events"},
            {"name": "publishingScopes", "value": "eventstore=memories-events;memories="},
            {"name": "subscriptionScopes", "value": "eventstore=;memories=memories-events"},
        ]
        self.component = manifest("Component", "pubsub", scopes=["eventstore", "memories"],
                                  spec={"type": "pubsub.redis", "metadata": self.metadata})
        self.acl = {"defaultAction": "deny", "policies": [{
            "appId": "operator", "defaultAction": "deny",
            "operations": [{"name": "/api/v1/**", "action": "allow"}],
        }]}
        self.cfg = manifest("Configuration", "receiver", spec={
            "mtls": {"enabled": True}, "accessControl": self.acl,
            "features": [{"name": "HotReload", "enabled": False}],
        })
        self.receiver = {
            "dapr.io/enabled": "true", "dapr.io/app-id": "memories", "dapr.io/app-protocol": "http",
            "dapr.io/config": "receiver", "dapr.io/app-token-secret": "receiver-token",
            "dapr.io/api-token-secret": "receiver-api-token",
        }
        self.publisher = {"dapr.io/enabled": "true", "dapr.io/app-id": "eventstore"}
        self.receiver_env = [{"name": "APP_API_TOKEN", "valueFrom": {
            "secretKeyRef": {"name": "receiver-token", "key": "token"},
        }}]
        self.retry = {"maxRetries": 5}

        def workload(name, annotations, env):
            return manifest("Deployment", name, spec={"template": {
                "metadata": {"annotations": annotations}, "spec": {"containers": [{"env": env}]},
            }})

        self.items = [
            self.component, self.cfg, workload("receiver", self.receiver, self.receiver_env),
            workload("publisher", self.publisher, []),
            manifest("Resiliency", "receiver-retry", scopes=["memories"], spec={
                "policies": {"retries": {"inbound": self.retry}},
                "targets": {"components": {"pubsub": {"inbound": {"retry": "inbound"}}}},
            }),
        ]
        self.inventory = {"kind": "List", "items": self.items}
        self.row = {"subscribingComponent": "pubsub", "topic": "memories-events",
                    "authenticatedPublisher": "eventstore", "candidateTenantId": "tenant-private"}
        now = datetime.now(timezone.utc)
        issuer = "https://fixture.example.test"
        published = (now - timedelta(minutes=5)).isoformat()
        self.artifact = {
            "schemaVersion": 1, "revision": 7, "revocationMaxAgeSeconds": 60,
            "publishedAtUtc": published,
            "expiresAtUtc": (now + timedelta(minutes=5)).isoformat(),
            "publishedBy": {"issuer": issuer, "subject": "operator-writer"},
            "review": {"changeId": "ticket-34-10", "approvedBy": "reviewer",
                       "approvedAtUtc": published, "summary": "Enroll the scoped channel."},
            "humanOperators": [{"issuer": issuer, "subject": "fixture-operator",
                                "canonicalPrincipal": "system:fixture-operator", "operatorScoped": True,
                                "allowedLifecycleOperations": ["TenantProvisioning"]}],
            "channelRoutes": [self.row],
            "workloads": [{"appId": "eventstore", "canonicalPrincipal": "system:eventstore",
                           "operatorScoped": False, "allowedLifecycleOperations": []}],
        }
        self.channel = ("default", "pubsub", "memories-events", "eventstore", "memories")

    def check(self):
        return validate(self.inventory, self.artifact, *self.channel)

    def test_exports_only_transport_tuple(self):
        self.assertEqual(self.check(), {"component": "pubsub", "topic": "memories-events", "publisher": "eventstore"})

    def test_ordinal_publisher_and_subscription_scopes(self):
        for index, value, reason in [
            (1, "MEMORIES-EVENTS", "TOPIC_NOT_PROTECTED"),
            (2, "Eventstore=memories-events;memories=", "PUBLISHER_SCOPE_MISMATCH"),
            (2, "eventstore=memories-events;memories=memories-events", "PUBLISHER_SCOPE_MISMATCH"),
            (3, "eventstore=memories-events;memories=memories-events", "SUBSCRIBER_SCOPE_MISMATCH"),
            (3, "eventstore=;memories=memories-events;memories=", "SCOPE_INVALID"),
        ]:
            with self.subTest(value=value):
                original = self.metadata[index]["value"]
                self.metadata[index]["value"] = value
                with self.assertRaisesRegex(Refused, reason):
                    self.check()
                self.metadata[index]["value"] = original

    def test_alternate_component_and_declarative_subscription_are_denied(self):
        self.items.append({"kind": "Component", "spec": {"type": "pubsub.redis"}})
        with self.assertRaisesRegex(Refused, "BROKER_COMPONENT_AMBIGUOUS"):
            self.check()
        self.items[-1] = {"kind": "Subscription"}
        with self.assertRaisesRegex(Refused, "ALTERNATE_CALLBACK_PATH"):
            self.check()

    def test_wide_or_normalized_invocation_rules_are_denied(self):
        rule = self.acl["policies"][0]["operations"][0]
        for path in ("/**", "/events/**", "/events/ingest", "/EVENTS/INGEST",
                     "/events/%69ngest", "/dapr/**", "/events/ingest/"):
            with self.subTest(path=path):
                rule["name"] = path
                with self.assertRaisesRegex(Refused, "ALTERNATE_CALLBACK_PATH"):
                    self.check()

    def test_refuses_receiver_visible_bindings_that_can_target_callback(self):
        for scopes in ([], ["memories"]):
            for route in (
                {"value": "/events/ingest"}, {"value": "EVENTS/INGEST"},
                {"value": "/events/ingest/"}, {"value": "/events/%69ngest"},
                {"value": "{namespace}"}, {"secretKeyRef": {"name": "binding-route", "key": "value"}},
            ):
                with self.subTest(scopes=scopes, route=route):
                    self.items.append({"kind": "Component", "metadata": {"name": "fixture-binding"}, "scopes": scopes,
                                       "spec": {"type": "bindings.kafka", "metadata": [dict(route, name="route")]}})
                    with self.assertRaisesRegex(Refused, "ALTERNATE_CALLBACK_PATH"):
                        self.check()
                    self.items.pop()

    def test_refuses_unknown_default_binding_route(self):
        self.items.append({"kind": "Component", "spec": {"type": "bindings.kafka"}})
        with self.assertRaisesRegex(Refused, "ALTERNATE_CALLBACK_PATH"):
            self.check()

    def test_retains_unrelated_scoped_or_output_bindings(self):
        for scopes, route, direction in (
            (["eventstore"], "/events/ingest", "input"),
            (["memories"], "/events/ingest", "output"),
            (["memories"], "/different/callback", "input, output"),
            ([], "/heartbeat", None),
        ):
            with self.subTest(scopes=scopes, route=route, direction=direction):
                metadata = [{"name": "route", "value": route}]
                if direction:
                    metadata.append({"name": "direction", "value": direction})
                self.items.append({"kind": "Component", "metadata": {"name": "fixture-binding"}, "scopes": scopes,
                                   "spec": {"type": "bindings.kafka", "metadata": metadata}})
                self.assertEqual(self.check()["publisher"], "eventstore")
                self.items.pop()

    def test_refuses_incomplete_schema_v1_document(self):
        for row, field in (
            (self.artifact, "publishedBy"), (self.artifact["publishedBy"], "subject"),
            (self.artifact, "review"), (self.artifact["review"], "approvedAtUtc"),
            (self.artifact, "humanOperators"), (self.artifact["humanOperators"][0], "issuer"),
            (self.artifact["workloads"][0], "canonicalPrincipal"),
            (self.artifact["workloads"][0], "allowedLifecycleOperations"),
            (self.artifact["workloads"][0], "operatorScoped"),
        ):
            with self.subTest(field=field):
                value = row.pop(field)
                with self.assertRaisesRegex(Refused, "ARTIFACT_SCHEMA_INVALID"):
                    self.check()
                row[field] = value

    def test_refuses_malformed_schema_v1_fields(self):
        for row, field, invalid in (
            (self.artifact["publishedBy"], "issuer", []),
            (self.artifact["review"], "approvedAtUtc", "a timestamp"),
            (self.artifact["humanOperators"][0], "operatorScoped", "true"),
            (self.artifact["workloads"][0], "canonicalPrincipal", "unqualified-principal"),
            (self.artifact["workloads"][0], "allowedLifecycleOperations", [1]),
            (self.artifact["workloads"][0], "allowedLifecycleOperations", ["UnknownOperation"]),
        ):
            with self.subTest(field=field, invalid=invalid):
                value = row[field]
                row[field] = invalid
                with self.assertRaisesRegex(Refused, "ARTIFACT_SCHEMA_INVALID"):
                    self.check()
                row[field] = value

    def test_denies_plaintext_acls_and_shared_tokens(self):
        self.cfg["spec"]["mtls"]["enabled"] = False
        with self.assertRaisesRegex(Refused, "INVOCATION_NOT_DENY_BY_DEFAULT"):
            self.check()
        self.cfg["spec"]["mtls"]["enabled"] = True
        self.publisher["dapr.io/app-token-secret"] = "receiver-token"
        with self.assertRaisesRegex(Refused, "RECEIVER_TOKEN_NOT_DEDICATED"):
            self.check()
        del self.publisher["dapr.io/app-token-secret"]
        self.receiver_env[0] = {"name": "APP_API_TOKEN", "value": "private-token"}
        with self.assertRaisesRegex(Refused, "RECEIVER_TOKEN_REFERENCE_INVALID"):
            self.check()

    def test_denies_unbounded_retry(self):
        self.retry["maxRetries"] = -1
        with self.assertRaisesRegex(Refused, "RETRY_POLICY_UNBOUNDED"):
            self.check()

    def test_denies_missing_conflicting_and_case_drifted_artifact_rows(self):
        self.artifact["channelRoutes"].append(dict(self.row, authenticatedPublisher="another"))
        with self.assertRaisesRegex(Refused, "ARTIFACT_ROUTE_AMBIGUOUS"):
            self.check()
        self.artifact["channelRoutes"].pop()
        self.row["authenticatedPublisher"] = "Eventstore"
        with self.assertRaisesRegex(Refused, "ARTIFACT_ROUTE_MISMATCH"):
            self.check()
        self.artifact["channelRoutes"].clear()
        with self.assertRaisesRegex(Refused, "ARTIFACT_ROUTE_AMBIGUOUS"):
            self.check()

    def test_cli_prints_only_sanitized_output_on_failure(self):
        with tempfile.TemporaryDirectory() as directory:
            inventory, artifact = (Path(directory) / name for name in ("inventory.json", "artifact.json"))
            inventory.write_text(json.dumps(self.inventory), encoding="utf-8")
            artifact.write_text('{"schemaVersion":1,"schemaVersion":"private-value"}', encoding="utf-8")
            result = subprocess.run(
                [sys.executable, TOOLS / "validate_pubsub_channel.py", "--inventory", inventory,
                 "--artifact", artifact, "--namespace", "default", "--component", "pubsub",
                 "--topic", "memories-events", "--publisher", "eventstore", "--subscriber", "memories"],
                check=False, capture_output=True, text=True,
            )
        self.assertEqual((result.returncode, result.stdout, result.stderr), (1, "", "DUPLICATE_FIELD\n"))
