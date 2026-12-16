#!/usr/bin/env python3
"""Check an effective Kubernetes JSON inventory before a Memories channel enrollment."""

from __future__ import annotations

import argparse
import json
import re
import sys
from datetime import datetime, timezone
from pathlib import Path


class Refused(ValueError):
    """Carries a stable preflight reason code."""


def require(condition, reason):
    if not condition:
        raise Refused(reason)


def unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "DUPLICATE_FIELD")
        result[key] = value
    return result


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8"), object_pairs_hook=unique_pairs)


def one(items, reason):
    matches = list(items)
    require(len(matches) == 1, reason)
    return matches[0]


def names(value):
    if not value:
        return set()
    parts = value.split(",")
    require(all(identifier(part) for part in parts) and len(parts) == len(set(parts)), "SCOPE_INVALID")
    return set(parts)


def identifier(value):
    return isinstance(value, str) and re.fullmatch(r"[a-zA-Z0-9._-]{1,253}", value) is not None


def scope_map(value):
    pairs = [part.split("=") for part in value.split(";")]
    require(all(len(pair) == 2 and identifier(pair[0]) for pair in pairs), "SCOPE_INVALID")
    result = {app: names(topics) for app, topics in pairs}
    require(len(result) == len(pairs), "SCOPE_INVALID")
    return result


def valid_invocation_allow(operation):
    # Allow exact literal paths and the repository's terminal segment wildcard.
    # Refuse ambiguous path syntax and any rule matching the callback or discovery.
    path = operation["name"]
    match = re.fullmatch(r"(/[a-zA-Z0-9_-]+)+(/\*\*)?", path)
    if not match:
        return False
    path = path.lower()
    protected_paths = ("/events/ingest", "/dapr/subscribe")
    if path.endswith("/**"):
        prefix = path[:-3]
        return not any(item == prefix or item.startswith(prefix + "/") for item in protected_paths)
    return path not in protected_paths


def check_invocation(config):
    spec = config["spec"]
    acl = spec["accessControl"]
    require(spec.get("mtls", {}).get("enabled") is True
            and acl.get("defaultAction") == "deny", "INVOCATION_NOT_DENY_BY_DEFAULT")
    require(all(policy.get("defaultAction") == "deny"
                and all(operation.get("action") == "deny"
                        or (operation.get("action") == "allow" and valid_invocation_allow(operation))
                        for operation in policy.get("operations", []))
                for policy in acl.get("policies", [])), "ALTERNATE_CALLBACK_PATH")
    require(any(feature.get("name") == "HotReload" and feature.get("enabled") is False
                for feature in spec.get("features", [])), "HOT_RELOAD_NOT_DISABLED")



def check_input_bindings(manifests, subscriber):
    """Refuse any input binding able to reach the authenticated HTTP callback."""
    for resource in manifests:
        if (resource.get("kind") != "Component"
                or not resource.get("spec", {}).get("type", "").startswith("bindings.")
                or (resource.get("scopes") and subscriber not in resource["scopes"])):
            continue
        options = {}
        for item in resource["spec"].get("metadata", []):
            key = item["name"]
            if key.lower() == "direction":
                key = "direction"
            if key in {"direction", "route"}:
                require(key not in options, "ALTERNATE_CALLBACK_PATH")
                options[key] = item.get("value") if "secretKeyRef" not in item else None
        if options.get("direction") == "output":
            continue
        route = options.get("route", resource.get("metadata", {}).get("name"))
        require(isinstance(route, str)
                and re.fullmatch(r"/?[a-zA-Z0-9._-]+(?:/[a-zA-Z0-9._-]+)*", route) is not None
                and not {".", ".."}.intersection(route.split("/"))
                and route.lstrip("/").lower() != "events/ingest", "ALTERNATE_CALLBACK_PATH")


def artifact_fields(value, fields):
    require(isinstance(value, dict) and value.keys() == set(fields.split()), "ARTIFACT_SCHEMA_INVALID")


def artifact_text_fields(row, fields):
    require(all(isinstance(row[field], str) and row[field].strip() for field in fields.split()),
            "ARTIFACT_SCHEMA_INVALID")


def artifact_timestamp(value):
    require(isinstance(value, str)
            and re.fullmatch(r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})", value),
            "ARTIFACT_SCHEMA_INVALID")
    try:
        return datetime.fromisoformat(value[:-1] + "+00:00" if value.endswith("Z") else value)
    except ValueError:
        raise Refused("ARTIFACT_SCHEMA_INVALID") from None


def check_artifact_shape(artifact):
    """Check the schema-v1 document shape before selecting a channel."""
    artifact_fields(artifact, "schemaVersion revision revocationMaxAgeSeconds publishedAtUtc expiresAtUtc "
                    "publishedBy review workloads humanOperators channelRoutes")
    artifact_fields(artifact["publishedBy"], "issuer subject")
    artifact_text_fields(artifact["publishedBy"], "issuer subject")
    artifact_fields(artifact["review"], "changeId approvedBy approvedAtUtc summary")
    artifact_text_fields(artifact["review"], "changeId approvedBy summary")
    artifact_timestamp(artifact["review"]["approvedAtUtc"])

    for collection, identity_fields in (("workloads", "appId"), ("humanOperators", "issuer subject")):
        require(isinstance(artifact[collection], list), "ARTIFACT_SCHEMA_INVALID")
        for entry in artifact[collection]:
            artifact_fields(entry, identity_fields + " canonicalPrincipal operatorScoped allowedLifecycleOperations")
            artifact_text_fields(entry, identity_fields + " canonicalPrincipal")
            principal = entry["canonicalPrincipal"]
            require(principal.startswith("system:") and principal[len("system:"):].strip(), "ARTIFACT_SCHEMA_INVALID")
            operations = entry["allowedLifecycleOperations"]
            require(type(entry["operatorScoped"]) is bool and isinstance(operations, list)
                    and all(isinstance(operation, str) and operation in {
                        "TenantProvisioning", "TenantVerification", "LifecycleRepair", "GrantAmendment",
                        "CredentialRotation", "TenantMigration", "AccessTelemetryPartitionLifecycle",
                        "TenantDeactivation", "TenantDeletion", "TenantErasure", "RetentionAccounting",
                    } for operation in operations), "ARTIFACT_SCHEMA_INVALID")

    require(isinstance(artifact["channelRoutes"], list), "ARTIFACT_SCHEMA_INVALID")
    for route in artifact["channelRoutes"]:
        fields = "subscribingComponent topic authenticatedPublisher candidateTenantId"
        artifact_fields(route, fields)
        artifact_text_fields(route, fields)


def check_receiver_token(receiver, templates):
    template, annotations = receiver
    secret = annotations.get("dapr.io/app-token-secret")
    require(identifier(secret) and identifier(annotations.get("dapr.io/api-token-secret"))
            and secret != annotations["dapr.io/api-token-secret"], "RECEIVER_TOKEN_NOT_DEDICATED")
    containers = template["spec"]["containers"]
    token = one((env for container in containers for env in container.get("env", [])
                 if env["name"] == "APP_API_TOKEN"), "RECEIVER_TOKEN_REFERENCE_INVALID")
    require(token == {"name": "APP_API_TOKEN", "valueFrom": {"secretKeyRef": {"name": secret, "key": "token"}}},
            "RECEIVER_TOKEN_REFERENCE_INVALID")
    for other_template, other_annotations in templates:
        if other_template is template:
            continue
        require(secret not in (other_annotations.get("dapr.io/app-token-secret"),
                               other_annotations.get("dapr.io/api-token-secret")),
                "RECEIVER_TOKEN_NOT_DEDICATED")
        pod = other_template["spec"]
        for container in pod.get("containers", []) + pod.get("initContainers", []):
            require(all(env.get("valueFrom", {}).get("secretKeyRef", {}).get("name") != secret
                        for env in container.get("env", []))
                    and all(env.get("secretRef", {}).get("name") != secret
                            for env in container.get("envFrom", [])), "RECEIVER_TOKEN_NOT_DEDICATED")
        require(all(volume.get("secret", {}).get("secretName") != secret
                    and all(item.get("secret", {}).get("name") != secret
                            for item in volume.get("projected", {}).get("sources", []))
                    for volume in pod.get("volumes", [])), "RECEIVER_TOKEN_NOT_DEDICATED")


def validate(inventory, artifact, namespace, component, topic, publisher, subscriber):
    require(all(identifier(item) for item in (namespace, component, topic, publisher, subscriber))
            and publisher != subscriber, "CHANNEL_ARGUMENT_INVALID")
    require(inventory.get("kind") == "List" and isinstance(inventory.get("items"), list), "INVENTORY_INVALID")
    manifests = [item for item in inventory["items"]
                 if item.get("metadata", {}).get("namespace", "default") == namespace]
    components = [item for item in manifests if item.get("kind") == "Component"
                  and item.get("spec", {}).get("type", "").startswith("pubsub.")]
    broker = one(components, "BROKER_COMPONENT_AMBIGUOUS")
    require(broker["metadata"]["name"] == component and broker["apiVersion"] == "dapr.io/v1alpha1",
            "BROKER_COMPONENT_MISMATCH")
    require(sorted(broker.get("scopes", [])) == sorted([publisher, subscriber]), "COMPONENT_SCOPE_MISMATCH")
    metadata = {}
    for item in broker["spec"]["metadata"]:
        require(item["name"] not in metadata, "COMPONENT_METADATA_DUPLICATE")
        metadata[item["name"]] = item.get("value")
    require(names(metadata["allowedTopics"]) == names(metadata["protectedTopics"]) == {topic}, "TOPIC_NOT_PROTECTED")
    require(scope_map(metadata["publishingScopes"]) == {publisher: {topic}, subscriber: set()}, "PUBLISHER_SCOPE_MISMATCH")
    require(scope_map(metadata["subscriptionScopes"]) == {publisher: set(), subscriber: {topic}}, "SUBSCRIBER_SCOPE_MISMATCH")

    require(all(item.get("kind") not in {"Subscription", "HTTPEndpoint"} for item in manifests),
            "ALTERNATE_CALLBACK_PATH")
    templates = []
    for item in manifests:
        if item.get("kind") == "Pod":
            template = item
        elif item.get("kind") == "CronJob":
            template = item["spec"]["jobTemplate"]["spec"]["template"]
        else:
            template = item.get("spec", {}).get("template")
        if template is not None:
            templates.append((template, template.get("metadata", {}).get("annotations", {})))

    receiver = one((entry for entry in templates if entry[1].get("dapr.io/app-id") == subscriber),
                   "RECEIVER_AMBIGUOUS")
    publisher_template = one((entry for entry in templates if entry[1].get("dapr.io/app-id") == publisher),
                             "PUBLISHER_AMBIGUOUS")
    require(publisher_template[1].get("dapr.io/enabled") == "true", "PUBLISHER_SIDECAR_INVALID")
    annotations = receiver[1]
    require(annotations.get("dapr.io/enabled") == "true"
            and annotations.get("dapr.io/app-protocol") in {"http", "https"}, "RECEIVER_SIDECAR_INVALID")
    configuration = one((item for item in manifests if item.get("kind") == "Configuration"
                         and item["metadata"]["name"] == annotations.get("dapr.io/config")), "RECEIVER_CONFIG_AMBIGUOUS")
    check_invocation(configuration)
    check_input_bindings(manifests, subscriber)
    check_receiver_token(receiver, templates)

    policies = [item["spec"] for item in manifests if item.get("kind") == "Resiliency"
                and (not item.get("scopes") or subscriber in item["scopes"])]
    policy = one((item for item in policies if component in item.get("targets", {}).get("components", {})),
                 "RETRY_POLICY_AMBIGUOUS")
    retry_name = policy["targets"]["components"][component]["inbound"]["retry"]
    retries = policy["policies"]["retries"][retry_name]["maxRetries"]
    require(type(retries) is int and retries > 0, "RETRY_POLICY_UNBOUNDED")

    check_artifact_shape(artifact)
    require(type(artifact.get("schemaVersion")) is int and artifact["schemaVersion"] == 1
            and type(artifact.get("revision")) is int and artifact["revision"] > 0
            and type(artifact["revocationMaxAgeSeconds"]) is int and artifact["revocationMaxAgeSeconds"] == 60, "ARTIFACT_VERSION_INVALID")
    published = artifact_timestamp(artifact["publishedAtUtc"])
    expires = artifact_timestamp(artifact["expiresAtUtc"])
    require(published.utcoffset() == expires.utcoffset() == timezone.utc.utcoffset(None)
            and published <= datetime.now(timezone.utc) < expires, "ARTIFACT_TIME_INVALID")
    matching = one((row for row in artifact["channelRoutes"]
                    if row["subscribingComponent"] == component and row["topic"] == topic),
                   "ARTIFACT_ROUTE_AMBIGUOUS")
    require(matching["authenticatedPublisher"] == publisher
            and isinstance(matching["candidateTenantId"], str)
            and re.fullmatch(r"[a-zA-Z0-9-]{1,128}", matching["candidateTenantId"]) is not None,
            "ARTIFACT_ROUTE_MISMATCH")
    one((row for row in artifact["workloads"] if row["appId"] == publisher), "ARTIFACT_PUBLISHER_NOT_ALLOWLISTED")
    return {"component": component, "topic": topic, "publisher": publisher}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("inventory", "artifact", "namespace", "component", "topic", "publisher", "subscriber"):
        parser.add_argument("--" + name, required=True)
    args = parser.parse_args()
    try:
        binding = validate(read_json(args.inventory), read_json(args.artifact), args.namespace,
                           args.component, args.topic, args.publisher, args.subscriber)
    except Refused as failure:
        print(str(failure), file=sys.stderr)
        return 1
    except (OSError, ValueError, AttributeError, KeyError, TypeError):
        print("INPUT_INVALID", file=sys.stderr)
        return 1
    print(json.dumps(binding, separators=(",", ":")))
    return 0


if __name__ == "__main__":
    sys.exit(main())
