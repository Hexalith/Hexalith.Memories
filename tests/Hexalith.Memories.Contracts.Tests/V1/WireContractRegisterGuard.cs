// <copyright file="WireContractRegisterGuard.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.Memories.Contracts.V1;

/// <summary>Compares one declared register with the observed wire data and with prior reservations.</summary>
internal static class WireContractRegisterGuard
{
    /// <summary>Repository-relative path to the single owning register.</summary>
    internal const string RegisterPath = "src/Hexalith.Memories.Contracts/V1/WireContractRegister.json";

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        PropertyNameCaseInsensitive = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>Parses a register without tolerating duplicate, unknown or omitted keys.</summary>
    internal static WireContractRegister Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        RejectDuplicateProperties(document.RootElement, "$");
        return document.RootElement.Deserialize<WireContractRegister>(_json)
            ?? throw new JsonException("The V1 wire contract register is null.");
    }

    /// <summary>Reports all observable and historical differences deterministically.</summary>
    internal static IReadOnlyList<string> Compare(WireContractRegister declared, WireContractRegister observed, WireContractRegister? predecessor = null)
    {
        List<string> errors = [];
        Difference(errors, "Register", "formatVersion", observed.FormatVersion, declared.FormatVersion);
        Difference(errors, "Register", "fieldPresencePolicy", observed.FieldPresencePolicy, declared.FieldPresencePolicy);
        ValidateEntries(declared, errors);
        foreach ((string owner, Dictionary<string, WireContractField> fields) in declared.Fields)
        {
            if (!IsEvidencePacket(owner))
            {
                continue;
            }

            foreach ((string name, WireContractField field) in fields.Where(entry => entry.Value.Nullable))
            {
                Difference(errors, $"{owner}.{name}", "REST Evidence Packet presence (AD-12)", "always", field.Presence);
            }
        }

        CompareEntries(declared.Fields, observed.Fields, errors, CompareField);
        CompareEntries(declared.ClosedSets, observed.ClosedSets, errors, CompareValue);
        if (predecessor is not null)
        {
            ValidateHistory(predecessor, declared, errors);
        }

        return errors;
    }

    /// <summary>Identifies the permitted one-way write-presence change for an optional packet field.</summary>
    internal static bool IsExplicitNullMigration(string owner, WireContractField prior, WireContractField current)
        => IsEvidencePacket(owner)
        && prior is { Nullable: true, RequiredOnRead: false, Presence: "omitNull" }
        && current is { Nullable: true, RequiredOnRead: false, Presence: "always" };

    private static bool IsEvidencePacket(string owner) => owner.StartsWith(nameof(EvidencePacket), StringComparison.Ordinal);

    private static void RejectDuplicateProperties(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            string key = $"{path}.{property.Name}";
            if (!names.Add(property.Name))
            {
                throw new JsonException($"{key}: expected one ordinal name reservation, observed a duplicate.");
            }

            RejectDuplicateProperties(property.Value, key);
        }
    }

    private static void CompareEntries<T>(
        Dictionary<string, Dictionary<string, T>> expected,
        Dictionary<string, Dictionary<string, T>> observed,
        List<string> errors,
        Action<List<string>, string, T, T> compare)
    {
        foreach (string owner in expected.Keys.Union(observed.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            Dictionary<string, T> expectedEntries = expected.GetValueOrDefault(owner) ?? new(StringComparer.Ordinal);
            Dictionary<string, T> observedEntries = observed.GetValueOrDefault(owner) ?? new(StringComparer.Ordinal);
            foreach (string name in expectedEntries.Keys.Union(observedEntries.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                string key = $"{owner}.{name}";
                if (!expectedEntries.TryGetValue(name, out T? expectedEntry))
                {
                    errors.Add($"{key}: expected a registered name, observed an unregistered entry ({observedEntries[name]}).");
                }
                else if (!observedEntries.TryGetValue(name, out T? observedEntry))
                {
                    errors.Add($"{key}: expected the registered entry ({expectedEntry}), observed no such name.");
                }
                else
                {
                    compare(errors, key, expectedEntry, observedEntry);
                }
            }

            if (expectedEntries.Count == 0 && observedEntries.Count == 0 && expected.ContainsKey(owner) != observed.ContainsKey(owner))
            {
                errors.Add($"{owner}: expected matching owner reservation, observed an unmatched empty owner.");
            }
        }
    }

    private static void CompareField(List<string> errors, string key, WireContractField expected, WireContractField observed)
    {
        Difference(errors, key, "member identity", expected.Member, observed.Member);
        Difference(errors, key, "shape", expected.Shape, observed.Shape);
        Difference(errors, key, "nullable", expected.Nullable, observed.Nullable);
        Difference(errors, key, "presence", expected.Presence, observed.Presence);
        Difference(errors, key, "required on read", expected.RequiredOnRead, observed.RequiredOnRead);
        Difference(errors, key, "order", expected.Order, observed.Order);
    }

    private static void CompareValue(List<string> errors, string key, WireContractValue expected, WireContractValue observed)
    {
        Difference(errors, key, "value identity", expected.Identity, observed.Identity);
        Difference(errors, key, "shape", expected.Shape, observed.Shape);
    }

    private static void ValidateEntries(WireContractRegister declared, List<string> errors)
    {
        foreach ((string owner, Dictionary<string, WireContractField> fields) in declared.Fields)
        {
            HashSet<string> members = new(StringComparer.Ordinal);
            foreach ((string name, WireContractField field) in fields)
            {
                string key = $"{owner}.{name}";
                CheckVersion(errors, key, field.IntroducedIn);
                if (!members.Add(field.Member))
                {
                    errors.Add($"{key}: expected one name per CLR member, observed duplicate identity {field.Member}.");
                }
            }
        }

        foreach ((string owner, Dictionary<string, WireContractValue> values) in declared.ClosedSets)
        {
            HashSet<string> identities = new(StringComparer.Ordinal);
            foreach ((string name, WireContractValue value) in values)
            {
                string key = $"{owner}.{name}";
                CheckVersion(errors, key, value.IntroducedIn);
                if (!identities.Add(value.Identity))
                {
                    errors.Add($"{key}: expected one token per value, observed duplicate identity {value.Identity}.");
                }
            }
        }
    }

    private static void ValidateHistory(WireContractRegister prior, WireContractRegister current, List<string> errors)
    {
        List<string> invalidPredecessor = [];
        ValidateEntries(prior, invalidPredecessor);
        if (invalidPredecessor.Count != 0)
        {
            throw new InvalidOperationException($"Invalid predecessor register:{Environment.NewLine}{string.Join(Environment.NewLine, invalidPredecessor)}");
        }

        Difference(errors, "Predecessor register", "formatVersion", prior.FormatVersion, current.FormatVersion);
        if (prior.FieldPresencePolicy != "AD-12 requires explicit nulls. Existing omitNull and omitDefault entries record live exceptions pending Story 34.34."
            || current.FieldPresencePolicy != WireContractSnapshot.ExplicitNullPolicy)
        {
            Difference(errors, "Predecessor register", "fieldPresencePolicy", prior.FieldPresencePolicy, current.FieldPresencePolicy);
        }

        Version priorVersion = prior.Fields.Values.SelectMany(fields => fields.Values).Select(field => Version.Parse(field.IntroducedIn))
            .Concat(prior.ClosedSets.Values.SelectMany(set => set.Values).Select(value => Version.Parse(value.IntroducedIn)))
            .DefaultIfEmpty(Version.Parse(WireContractSnapshot.InitialVersion)).Max()!;

        foreach ((string owner, Dictionary<string, WireContractField> fields) in prior.Fields)
        {
            foreach ((string name, WireContractField field) in fields)
            {
                string key = $"Historical {owner}.{name}";
                if (current.Fields.TryGetValue(owner, out Dictionary<string, WireContractField>? currentFields)
                    && currentFields.TryGetValue(name, out WireContractField? currentField))
                {
                    WireContractField expected = IsExplicitNullMigration(owner, field, currentField)
                        ? field with { Presence = "always" }
                        : field;
                    CompareField(errors, key, expected, currentField);
                    Difference(errors, key, "introducedIn", field.IntroducedIn, currentField.IntroducedIn);
                }
                else
                {
                    errors.Add($"{key}: expected the prior field reservation ({field}), observed removal.");
                }
            }
        }

        foreach ((string owner, Dictionary<string, WireContractValue> values) in prior.ClosedSets)
        {
            foreach ((string name, WireContractValue value) in values)
            {
                string key = $"Historical {owner}.{name}";
                if (current.ClosedSets.TryGetValue(owner, out Dictionary<string, WireContractValue>? currentValues)
                    && currentValues.TryGetValue(name, out WireContractValue? currentValue))
                {
                    CompareValue(errors, key, value, currentValue);
                    Difference(errors, key, "introducedIn", value.IntroducedIn, currentValue.IntroducedIn);
                }
                else
                {
                    errors.Add($"{key}: expected the prior closed value ({value}), observed removal.");
                }
            }
        }

        foreach ((string owner, Dictionary<string, WireContractField> fields) in current.Fields)
        {
            Dictionary<string, WireContractField>? priorFields = prior.Fields.GetValueOrDefault(owner);
            foreach ((string name, WireContractField field) in fields.Where(entry => priorFields?.ContainsKey(entry.Key) != true))
            {
                string key = $"{owner}.{name}";
                RequireNewVersion(errors, key, field.IntroducedIn, priorVersion);
                if (priorFields is not null)
                {
                    Difference(errors, key, "required on read for an additive field", false, field.RequiredOnRead);
                }

                // First registration of the persisted workflow input preserves historical replay bytes.
                // All future additions to this owner still require explicit nulls.
                string expectedPresence = priorFields is null && key == "IngestionInput.revision"
                    && field is { Shape: "object:ProjectionRevision", Nullable: true, RequiredOnRead: false, IntroducedIn: "1.7" }
                    ? "omitNull" : "always";
                Difference(errors, key, "presence for an additive field (AD-12)", expectedPresence, field.Presence);
            }
        }

        foreach ((string owner, Dictionary<string, WireContractValue> values) in current.ClosedSets)
        {
            Dictionary<string, WireContractValue>? priorValues = prior.ClosedSets.GetValueOrDefault(owner);
            foreach ((string name, WireContractValue value) in values.Where(entry => priorValues?.ContainsKey(entry.Key) != true))
            {
                RequireNewVersion(errors, $"{owner}.{name}", value.IntroducedIn, priorVersion);
            }
        }
    }

    private static void CheckVersion(List<string> errors, string key, string version)
    {
        if (!TryVersion(version, out _))
        {
            errors.Add($"{key}: expected an explicit 1.x introduction version, observed '{version}'.");
        }
    }

    private static void RequireNewVersion(List<string> errors, string key, string version, Version prior)
    {
        if (!TryVersion(version, out Version? parsed))
        {
            return;
        }

        if (prior.Minor == 0 && parsed <= prior)
        {
            errors.Add($"{key}: expected an introduction version after {prior}, observed '{version}'.");
        }
        else if (parsed < prior)
        {
            errors.Add($"{key}: expected an introduction version of {prior} or later, observed '{version}'.");
        }
    }

    private static bool TryVersion(string text, out Version? version) => Version.TryParse(text, out version)
        && version.Major == 1
        && version.Build == -1
        && text == version.ToString();

    private static void Difference<T>(List<string> errors, string key, string part, T expected, T observed)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, observed))
        {
            errors.Add($"{key}: expected {part} '{expected}', observed '{observed}'.");
        }
    }
}
