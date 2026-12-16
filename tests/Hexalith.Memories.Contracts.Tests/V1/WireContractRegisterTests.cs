// <copyright file="WireContractRegisterTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

/// <summary>Executes the live V1 guard and independent compatibility controls in the required Contracts lane.</summary>
public sealed class WireContractRegisterTests
{
    /// <summary>Audits every live field and value against the reviewed register and its predecessors.</summary>
    [Fact]
    public void LiveV1WireContractMatchesRegisterAndPredecessor()
    {
        string root = TestRepository.Root;
        WireContractRegister register = WireContractRegisterGuard.Parse(File.ReadAllText(Path.Combine(root, WireContractRegisterGuard.RegisterPath)));
        WireContractRegister[] predecessors = WireContractPredecessor.Read(root).ToArray();
        WireContractRegister live = WireContractSnapshot.Capture(root, predecessors);
        IReadOnlyList<string> errors = predecessors.Length == 0
            ? WireContractRegisterGuard.Compare(register, live)
            : predecessors.SelectMany(predecessor => WireContractRegisterGuard.Compare(register, live, predecessor)).Distinct(StringComparer.Ordinal).ToArray();
        errors.ShouldBeEmpty(string.Join(Environment.NewLine, errors));
    }

    /// <summary>Identifies which dimension of a reservation differs from an observed field.</summary>
    [Theory]
    [InlineData("member identity")]
    [InlineData("shape")]
    [InlineData("nullable")]
    [InlineData("presence")]
    [InlineData("required on read")]
    [InlineData("order")]
    public void ReportsIndependentFieldDrift(string expectedDifference)
    {
        WireContractRegister original = Fixture();
        WireContractRegister changed = Fixture();
        Dictionary<string, WireContractField> fields = changed.Fields[nameof(WireContractFixture)];
        WireContractField field = fields["label"];
        fields["label"] = expectedDifference switch
        {
            "member identity" => field with { Member = "ReplacementMember" },
            "shape" => field with { Shape = "number" },
            "nullable" => field with { Nullable = !field.Nullable },
            "presence" => field with { Presence = "omitNull" },
            "required on read" => field with { RequiredOnRead = !field.RequiredOnRead },
            "order" => field with { Order = field.Order + 1 },
            _ => throw new ArgumentOutOfRangeException(nameof(expectedDifference)),
        };

        WireContractRegisterGuard.Compare(original, changed).ShouldBe(
            [$"WireContractFixture.label: expected {expectedDifference} '{ReadFieldPart(field, expectedDifference)}', observed '{ReadFieldPart(fields["label"], expectedDifference)}'."]);
    }

    /// <summary>Observes independent CLR and serializer option changes through their effective wire metadata.</summary>
    [Theory]
    [InlineData("shape", "expected shape 'number:float32', observed 'number:int32'")]
    [InlineData("nullable", "expected nullable 'True', observed 'False'")]
    [InlineData("presence", "expected presence 'always', observed 'omitNull'")]
    [InlineData("order", "expected order '0', observed '1'")]
    [InlineData("nonfinite", "expected shape 'number:float32', observed 'number:float32|nonfinite(string:NaN,string:Infinity,string:-Infinity)'")]
    public void ReportsRealWireChanges(string change, string diagnostic)
    {
        JsonSerializerOptions priorOptions = FixtureOptions(includeNote: true);
        JsonSerializerOptions nextOptions = FixtureOptions(includeNote: true);
        if (change == "presence")
        {
            nextOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        }
        else if (change == "order")
        {
            nextOptions.TypeInfoResolver = nextOptions.TypeInfoResolver!.WithAddedModifier(info =>
            {
                if (info.Type == typeof(WireContractSerializationFixture<float?>))
                {
                    info.Properties.Single(property => property.Name == "note").Order = -1;
                }
            });
        }
        else if (change == "nonfinite")
        {
            nextOptions.NumberHandling |= JsonNumberHandling.AllowNamedFloatingPointLiterals;
        }

        WireContractRegister prior = new WireContractSnapshot(priorOptions).Observe(typeof(WireContractSerializationFixture<float?>));
        WireContractRegister next = new WireContractSnapshot(nextOptions).Observe(change switch
        {
            "shape" => typeof(WireContractSerializationFixture<int?>),
            "nullable" => typeof(WireContractSerializationFixture<float>),
            _ => typeof(WireContractSerializationFixture<float?>),
        });

        WireContractRegisterGuard.Compare(prior, next).ShouldContain(
            $"WireContractSerializationFixture`1.score: {diagnostic}.");
        if (change == "nonfinite")
        {
            WireContractSerializationFixture<float?> sample = new() { Score = float.NaN };
            Should.Throw<ArgumentException>(() => JsonSerializer.Serialize(sample, priorOptions));
            JsonSerializer.Serialize(sample, nextOptions).ShouldBe("""{"score":"NaN","note":null}""");
        }
    }

    /// <summary>Preserves the CLR identity of a converter token even when the emitted set does not change.</summary>
    [Fact]
    public void ReportsRealEnumReassignmentWithoutTokenChanges()
    {
        JsonSerializerOptions options = FixtureOptions(includeNote: false);
        WireContractRegister original = new WireContractSnapshot(options).Observe(typeof(WireContractFixtureState));
        WireContractRegister variant = new WireContractSnapshot(options).Observe(typeof(WireContractReassignedState));
        variant.ClosedSets.Add(nameof(WireContractFixtureState), variant.ClosedSets[nameof(WireContractReassignedState)]);
        _ = variant.ClosedSets.Remove(nameof(WireContractReassignedState));

        JsonSerializer.Serialize(WireContractFixtureState.Ready, options).ShouldBe(JsonSerializer.Serialize(WireContractReassignedState.Ready, options));
        WireContractRegisterGuard.Compare(original, variant).ShouldBe(
            ["WireContractFixtureState.ready: expected value identity 'Ready=1', observed 'Ready=9'."]);
    }

    /// <summary>Identifies unregistered, removed, and reassigned closed values.</summary>
    [Theory]
    [InlineData("unregistered")]
    [InlineData("removed")]
    [InlineData("reassigned")]
    public void ReportsIndependentClosedValueDrift(string change)
    {
        WireContractRegister original = Fixture();
        WireContractRegister changed = Fixture();
        Dictionary<string, WireContractValue> values = changed.ClosedSets[nameof(WireContractFixtureState)];
        switch (change)
        {
            case "unregistered":
                values.Add("unknown", new("Unknown=3", "string", "1.1"));
                break;
            case "removed":
                _ = values.Remove("ready");
                break;
            case "reassigned":
                values["ready"] = values["ready"] with { Identity = "Ready=9" };
                break;
        }

        string message = WireContractRegisterGuard.Compare(original, changed).ShouldHaveSingleItem();
        message.ShouldStartWith($"WireContractFixtureState.{(change == "unregistered" ? "unknown" : "ready")}: expected");
        message.ShouldContain("observed");
    }

    /// <summary>Checks the independent AD-22 reservation even while its producer is unshipped.</summary>
    [Fact]
    public void RequiresReservedAxisStateEvenWithoutASerializedProducer()
    {
        WireContractRegister observed = Fixture();
        observed.ClosedSets.Add("AD-22 axis states (reserved only)", WireContractSnapshot.ReservedAxisStates());
        Dictionary<string, Dictionary<string, WireContractValue>> sets = new(observed.ClosedSets, StringComparer.Ordinal);
        sets["AD-22 axis states (reserved only)"] = new(sets["AD-22 axis states (reserved only)"], StringComparer.Ordinal);
        _ = sets["AD-22 axis states (reserved only)"].Remove("truncated");

        WireContractRegisterGuard.Compare(observed with { ClosedSets = sets }, observed)
            .ShouldHaveSingleItem().ShouldStartWith("AD-22 axis states (reserved only).truncated: expected a registered name, observed an unregistered entry");
    }

    /// <summary>Rejects multiple CLR fields resolving to the same effective JSON name.</summary>
    [Fact]
    public void RejectsSameNameCollisionInSerializerMetadata()
    {
        JsonSerializerOptions options = FixtureOptions(includeNote: true);
        options.TypeInfoResolver = options.TypeInfoResolver!.WithAddedModifier(info =>
        {
            if (info.Type == typeof(WireContractFixture))
            {
                info.Properties.Single(property => property.Name == "note").Name = "label";
            }
        });

        InvalidOperationException error = Should.Throw<InvalidOperationException>(() => new WireContractSnapshot(options).Observe(typeof(WireContractFixture)));
        error.Message.ShouldContain("WireContractFixture");
        error.Message.ShouldContain("label");
        error.Message.ShouldContain("collides");
    }

    /// <summary>Reports an ordinal name collision within the authored register.</summary>
    [Fact]
    public void RejectsDuplicateWireNamesInRegister()
    {
        const string duplicated = """
            {
              "formatVersion": 1,
              "fieldPresencePolicy": "test",
              "fields": {
                "Example": {
                  "label": { "member": "First", "shape": "string", "nullable": false, "presence": "always", "requiredOnRead": false, "order": 0, "introducedIn": "1.0" },
                  "label": { "member": "Second", "shape": "string", "nullable": false, "presence": "always", "requiredOnRead": false, "order": 1, "introducedIn": "1.0" }
                }
              },
              "closedSets": {}
            }
            """;
        Should.Throw<JsonException>(() => WireContractRegisterGuard.Parse(duplicated)).Message.ShouldContain("$.fields.Example.label");
    }

    /// <summary>Checks immutable historical fields and values even when the live contract matches the new register.</summary>
    [Fact]
    public void RejectsCoordinatedDtoAndRegisterRedefinition()
    {
        WireContractRegister prior = Fixture();
        WireContractRegister changed = Fixture();
        Dictionary<string, WireContractField> fields = changed.Fields[nameof(WireContractFixture)];
        fields["label"] = fields["label"] with { Shape = "number", IntroducedIn = "1.1" };
        Dictionary<string, WireContractValue> values = changed.ClosedSets[nameof(WireContractFixtureState)];
        values["ready"] = values["ready"] with { Identity = "Replacement=9" };

        WireContractRegisterGuard.Compare(changed, changed).ShouldBeEmpty();
        WireContractRegisterGuard.Compare(changed, changed, prior).ShouldBe(
            [
                "Historical WireContractFixture.label: expected shape 'string', observed 'number'.",
                "Historical WireContractFixture.label: expected introducedIn '1.0', observed '1.1'.",
                "Historical WireContractFixtureState.ready: expected value identity 'Ready=1', observed 'Replacement=9'.",
            ]);
    }

    /// <summary>Exercises the one-way REST presence migration and rejects a coordinated omission.</summary>
    /// <param name="scenario">The historical or live change being evaluated.</param>
    [Theory]
    [InlineData("migration")]
    [InlineData("rollback")]
    [InlineData("coordinated")]
    [InlineData("omitDefault")]
    [InlineData("required")]
    [InlineData("outsidePacket")]
    public void RequiresExplicitRestNullsAndOnlyMigratesHistoricalPacketOmissions(string scenario)
    {
        const string packetOwner = nameof(EvidencePacketFreshness);
        const string fieldName = "ageSeconds";
        WireContractRegister prior = new WireContractSnapshot(MemoriesJsonContext.Options).Observe(typeof(EvidencePacketFreshness));
        WireContractSnapshot snapshot = new(MemoriesJsonContext.RestOptions);
        WireContractRegister current = snapshot.Observe(typeof(EvidencePacketFreshness));
        WireContractField historicalField = prior.Fields[packetOwner][fieldName];
        WireContractField explicitNullField = current.Fields[packetOwner][fieldName];

        historicalField.Presence.ShouldBe("omitNull");
        explicitNullField.Presence.ShouldBe("always");

        switch (scenario)
        {
            case "migration":
                snapshot.VerifyAdditiveReadCompatibility(prior);
                WireContractRegisterGuard.Compare(current, current, prior).ShouldBeEmpty();
                break;
            case "rollback":
                WireContractRegisterGuard.Compare(prior, prior, current).ShouldBe(
                    [
                        "EvidencePacketFreshness.ageSeconds: expected REST Evidence Packet presence (AD-12) 'always', observed 'omitNull'.",
                        "EvidencePacketFreshness.expiresAt: expected REST Evidence Packet presence (AD-12) 'always', observed 'omitNull'.",
                        "EvidencePacketFreshness.lastCheckedAt: expected REST Evidence Packet presence (AD-12) 'always', observed 'omitNull'.",
                        "EvidencePacketFreshness.producedAt: expected REST Evidence Packet presence (AD-12) 'always', observed 'omitNull'.",
                        "Historical EvidencePacketFreshness.ageSeconds: expected presence 'always', observed 'omitNull'.",
                        "Historical EvidencePacketFreshness.expiresAt: expected presence 'always', observed 'omitNull'.",
                        "Historical EvidencePacketFreshness.lastCheckedAt: expected presence 'always', observed 'omitNull'.",
                        "Historical EvidencePacketFreshness.producedAt: expected presence 'always', observed 'omitNull'.",
                    ], ignoreOrder: true);
                break;
            case "coordinated":
                current.Fields[packetOwner][fieldName] = explicitNullField with { Presence = "omitNull" };
                WireContractRegisterGuard.Compare(current, current, prior).ShouldBe(
                    ["EvidencePacketFreshness.ageSeconds: expected REST Evidence Packet presence (AD-12) 'always', observed 'omitNull'."]);
                break;
            case "omitDefault":
                prior.Fields[packetOwner][fieldName] = historicalField with { Presence = "omitDefault" };
                WireContractRegisterGuard.Compare(current, current, prior).ShouldBe(
                    ["Historical EvidencePacketFreshness.ageSeconds: expected presence 'omitDefault', observed 'always'."]);
                break;
            case "required":
                prior.Fields[packetOwner][fieldName] = historicalField with { RequiredOnRead = true };
                WireContractRegisterGuard.Compare(current, current, prior).ShouldBe(
                    [
                        "Historical EvidencePacketFreshness.ageSeconds: expected presence 'omitNull', observed 'always'.",
                        "Historical EvidencePacketFreshness.ageSeconds: expected required on read 'True', observed 'False'.",
                    ]);
                break;
            case "outsidePacket":
                const string otherOwner = nameof(WireContractFixture);
                prior.Fields.Add(otherOwner, prior.Fields[packetOwner]);
                current.Fields.Add(otherOwner, current.Fields[packetOwner]);
                _ = prior.Fields.Remove(packetOwner);
                _ = current.Fields.Remove(packetOwner);
                WireContractRegisterGuard.Compare(current, current, prior).ShouldContain(
                    "Historical WireContractFixture.ageSeconds: expected presence 'omitNull', observed 'always'.");
                break;
        }
    }

    /// <summary>Checks additive field registration and reads payloads with old and new metadata.</summary>
    [Fact]
    public void RegisteredOptionalFieldIsCompatibleWithEarlierPayloads()
    {
        JsonSerializerOptions oldOptions = FixtureOptions(includeNote: false);
        JsonSerializerOptions newOptions = FixtureOptions(includeNote: true);
        WireContractRegister prior = new WireContractSnapshot(oldOptions).Observe(typeof(WireContractFixture));
        WireContractSnapshot snapshot = new(newOptions);
        WireContractRegister live = snapshot.Observe(typeof(WireContractFixture));
        snapshot.VerifyAdditiveReadCompatibility(prior);

        WireContractRegisterGuard.Compare(prior, live, prior).ShouldHaveSingleItem()
            .ShouldStartWith("WireContractFixture.note: expected a registered name, observed an unregistered entry");
        WireContractRegisterGuard.Compare(live, live, prior).ShouldHaveSingleItem()
            .ShouldBe("WireContractFixture.note: expected an introduction version after 1.0, observed '1.0'.");

        Dictionary<string, WireContractField> fields = live.Fields[nameof(WireContractFixture)];
        WireContractRegister registered = live with
        {
            Fields = new(StringComparer.Ordinal)
            {
                [nameof(WireContractFixture)] = new(fields, StringComparer.Ordinal)
                {
                    ["note"] = fields["note"] with { IntroducedIn = "1.1" },
                },
            },
        };

        WireContractRegisterGuard.Compare(registered, live, prior).ShouldBeEmpty();
        string olderPayload = JsonSerializer.Serialize(new WireContractFixture { Label = "existing" }, oldOptions);
        olderPayload.ShouldBe("""{"label":"existing"}""");
        JsonSerializer.Deserialize<WireContractFixture>(olderPayload, newOptions).ShouldBe(new WireContractFixture { Label = "existing" });
        JsonSerializer.Serialize(new WireContractFixture { Label = "existing" }, newOptions).ShouldBe("""{"label":"existing","note":null}""");
        string newerPayload = JsonSerializer.Serialize(new WireContractFixture { Label = "existing", Note = "fresh" }, newOptions);
        JsonSerializer.Deserialize<WireContractFixture>(newerPayload, oldOptions).ShouldBe(new WireContractFixture { Label = "existing" });
    }

    /// <summary>Checks additive token registration and preserves existing serialization.</summary>
    [Fact]
    public void RegisteredClosedValuePreservesEarlierValues()
    {
        WireContractRegister prior = Fixture();
        JsonSerializerOptions options = FixtureOptions(includeNote: false);
        WireContractRegister live = new WireContractSnapshot(options).Observe(typeof(WireContractFixture), typeof(WireContractFixtureState));

        WireContractRegisterGuard.Compare(prior, live, prior).ShouldHaveSingleItem()
            .ShouldStartWith("WireContractFixtureState.future: expected a registered name, observed an unregistered entry");
        WireContractRegisterGuard.Compare(live, live, prior).ShouldHaveSingleItem()
            .ShouldBe("WireContractFixtureState.future: expected an introduction version after 1.0, observed '1.0'.");

        Dictionary<string, WireContractValue> values = live.ClosedSets[nameof(WireContractFixtureState)];
        WireContractRegister registered = live with
        {
            ClosedSets = new(StringComparer.Ordinal)
            {
                [nameof(WireContractFixtureState)] = new(values, StringComparer.Ordinal)
                {
                    ["future"] = values["future"] with { IntroducedIn = "1.1" },
                },
            },
        };

        WireContractRegisterGuard.Compare(registered, live, prior).ShouldBeEmpty();
        JsonSerializer.Deserialize<WireContractFixtureState>(""" "ready" """, options).ShouldBe(WireContractFixtureState.Ready);
        JsonSerializer.Serialize(WireContractFixtureState.Ready, options).ShouldBe("\"ready\"");
        JsonSerializer.Serialize(WireContractFixtureState.Future, options).ShouldBe("\"future\"");
    }

    /// <summary>Accepts a constant getter with fixed presence and rejects an opaque predicate over it.</summary>
    [Fact]
    public void ObservesAGetterOnlyExtensionButRejectsAnAmbiguousPredicate()
    {
        WireContractRegister prior = new WireContractSnapshot(FixtureOptions(includeNote: true)).Observe(typeof(WireContractFixture));
        JsonSerializerOptions extensionOptions = FixtureOptions(includeNote: true, includeSummary: true);
        WireContractRegister live = new WireContractSnapshot(extensionOptions).Observe(typeof(WireContractFixture));
        Dictionary<string, WireContractField> fields = live.Fields[nameof(WireContractFixture)];
        fields["summary"].ShouldBe(new WireContractField("Summary", "string", false, "always", false, 2, "1.0"));
        WireContractRegister declared = new WireContractSnapshot(FixtureOptions(includeNote: true, includeSummary: true)).Observe(typeof(WireContractFixture));
        declared.Fields[nameof(WireContractFixture)]["summary"] = fields["summary"] with { IntroducedIn = "1.1" };
        WireContractRegisterGuard.Compare(declared, live, prior).ShouldBeEmpty();
        JsonSerializer.Serialize(new WireContractFixture { Label = "existing" }, extensionOptions)
            .ShouldBe("""{"label":"existing","note":null,"summary":"fixed"}""");

        JsonSerializerOptions ambiguousOptions = FixtureOptions(includeNote: true, includeSummary: true);
        ambiguousOptions.TypeInfoResolver = ambiguousOptions.TypeInfoResolver!.WithAddedModifier(info =>
        {
            if (info.Type == typeof(WireContractFixture))
            {
                info.Properties.Single(property => property.Name == "summary").ShouldSerialize = (owner, _) => ((WireContractFixture)owner).Note is not null;
            }
        });
        Should.Throw<InvalidOperationException>(() => new WireContractSnapshot(ambiguousOptions).Observe(typeof(WireContractFixture)))
            .Message.ShouldStartWith("Wire contract WireContractFixture.summary has an unsupported serialization predicate");
    }

    /// <summary>Exposes an integer-enabled converter that leaves every declared string token unchanged.</summary>
    [Fact]
    public void RejectsIntegerAcceptanceAndEmissionForClosedStringEnum()
    {
        JsonSerializerOptions original = FixtureOptions(includeNote: false);
        JsonSerializerOptions changed = FixtureOptions(includeNote: false);
        changed.Converters.Insert(0, new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: true));

        foreach (WireContractFixtureState state in Enum.GetValues<WireContractFixtureState>())
        {
            JsonSerializer.Serialize(state, changed).ShouldBe(JsonSerializer.Serialize(state, original));
        }

        JsonSerializer.Serialize((WireContractFixtureState)0, changed).ShouldBe("0");
        JsonSerializer.Deserialize<WireContractFixtureState>("0", changed).ShouldBe((WireContractFixtureState)0);
        InvalidOperationException error = Should.Throw<InvalidOperationException>(
            () => new WireContractSnapshot(changed).Observe(typeof(WireContractFixtureState)));
        error.Message.ShouldStartWith("Wire contract WireContractFixtureState expected only declared string tokens");
        error.Message.ShouldContain("emitted 0 for undefined value 0");
        error.Message.ShouldContain("accepted integer token 0");
    }

    /// <summary>Rejects changed reader behavior despite unchanged enum strings on write.</summary>
    [Theory]
    [InlineData(true, "observed rejection")]
    [InlineData(false, "observed 'Future'")]
    public void RejectsDeclaredEnumTokenReadDrift(bool reject, string diagnostic)
    {
        JsonSerializerOptions original = FixtureOptions(includeNote: false);
        JsonSerializerOptions changed = FixtureOptions(includeNote: false);
        changed.Converters.Insert(0, new WireContractReadDriftEnumConverter(reject));
        foreach (WireContractFixtureState state in Enum.GetValues<WireContractFixtureState>())
        {
            JsonSerializer.Serialize(state, changed).ShouldBe(JsonSerializer.Serialize(state, original));
        }

        Should.Throw<InvalidOperationException>(() => new WireContractSnapshot(changed).Observe(typeof(WireContractFixtureState)))
            .Message.ShouldStartWith($"Wire contract WireContractFixtureState.ready expected the reader to preserve 'Ready=1', {diagnostic}");
    }

    /// <summary>A writable predicate can omit values or inspect the owner outside the ordinary probes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsAWritablePredicateWithUnprobedOmission(bool inspectOwner)
    {
        JsonSerializerOptions options = FixtureOptions(includeNote: true);
        options.TypeInfoResolver = options.TypeInfoResolver!.WithAddedModifier(info =>
        {
            if (info.Type == typeof(WireContractSerializationFixture<float?>))
            {
                info.Properties.Single(property => property.Name == "score").ShouldSerialize = (owner, value) => inspectOwner
                    ? ((WireContractSerializationFixture<float?>)owner).Note != "hidden"
                    : value is not 42F;
            }
        });

        JsonSerializer.Serialize(new WireContractSerializationFixture<float?> { Score = 1.25F }, options)
            .ShouldBe("""{"score":1.25,"note":null}""");
        JsonSerializer.Serialize(new WireContractSerializationFixture<float?> { Score = null }, options)
            .ShouldBe("""{"score":null,"note":null}""");
        JsonSerializer.Serialize(new WireContractSerializationFixture<float?> { Score = 42F, Note = "hidden" }, options)
            .ShouldBe("""{"note":"hidden"}""");
        Should.Throw<InvalidOperationException>(() => new WireContractSnapshot(options).Observe(typeof(WireContractSerializationFixture<float?>)))
            .Message.ShouldStartWith("Wire contract WireContractSerializationFixture`1.score has an unsupported serialization predicate");
    }

    /// <summary>A metadata-optional field can still be required by a custom reader callback.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsNominallyOptionalFieldThatCustomValidationRequires(bool validatedByEnclosingReader)
    {
        Type reader = validatedByEnclosingReader ? typeof(WireContractSerializationFixture<WireContractFixture>) : typeof(WireContractFixture);
        string olderPayload = validatedByEnclosingReader ? """{"score":{"label":"existing"},"note":null}""" : """{"label":"existing"}""";
        string newerPayload = validatedByEnclosingReader ? """{"score":{"label":"existing","note":"new"},"note":null}""" : """{"label":"existing","note":"new"}""";
        WireContractFixture Inner(object obj) => obj is WireContractSerializationFixture<WireContractFixture> wrapper ? wrapper.Score : (WireContractFixture)obj;
        JsonSerializerOptions options = FixtureOptions(includeNote: true);
        options.TypeInfoResolver = options.TypeInfoResolver!.WithAddedModifier(info =>
        {
            if (info.Type == reader)
            {
                info.OnDeserialized = value =>
                {
                    if (Inner(value).Note is null)
                    {
                        throw new JsonException("A note is required by the reader.");
                    }
                };
            }
        });

        WireContractRegister prior = new WireContractSnapshot(FixtureOptions(includeNote: false)).Observe(reader);
        WireContractSnapshot snapshot = new(options);
        WireContractRegister live = snapshot.Observe(reader);
        live.Fields[nameof(WireContractFixture)]["note"].RequiredOnRead.ShouldBeFalse();
        Inner(JsonSerializer.Deserialize(newerPayload, reader, options)!).Note.ShouldBe("new");
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize(olderPayload, reader, options))
            .Message.ShouldBe("A note is required by the reader.");
        Should.Throw<InvalidOperationException>(() => snapshot.VerifyAdditiveReadCompatibility(prior))
            .Message.ShouldBe($"Wire contract WireContractFixture.note cannot establish backward reads: {reader.Name} has unsupported custom deserialization validation for changed fields.");
    }

    /// <summary>Rejects an additive reader that accepts the populated old payload but loses compatibility with an older omission.</summary>
    [Fact]
    public void RejectsConstructorRequiringAnAdditiveFieldWhenAPriorFieldWasOmitted()
    {
        const string owner = nameof(WireContractReadValidationFixture);
        JsonSerializerOptions options = FixtureOptions(includeNote: false);
        WireContractSnapshot snapshot = new(options);
        WireContractRegister live = snapshot.Observe(typeof(WireContractReadValidationFixture));
        Dictionary<string, WireContractField> priorFields = new(live.Fields[owner], StringComparer.Ordinal);
        _ = priorFields.Remove("note");
        WireContractRegister prior = live with { Fields = new(StringComparer.Ordinal) { [owner] = priorFields } };
        live.Fields[owner]["note"].RequiredOnRead.ShouldBeFalse();
        priorFields["score"].Presence.ShouldBe("omitNull");
        priorFields["score"].RequiredOnRead.ShouldBeFalse();
        JsonSerializer.Deserialize<WireContractReadValidationFixture>("""{"score":1.25}""", options)!.Score.ShouldBe(1.25);
        JsonSerializer.Deserialize<WireContractReadValidationFixture>("""{"note":"new"}""", options)!.Note.ShouldBe("new");
        Should.Throw<ArgumentException>(() => JsonSerializer.Deserialize<WireContractReadValidationFixture>("{}", options))
            .Message.ShouldStartWith("A note is required without a score.");

        Should.Throw<InvalidOperationException>(() => snapshot.VerifyAdditiveReadCompatibility(prior)).Message
            .ShouldStartWith($"Wire contract {owner}.note expected {owner} to accept the prior payload with {owner}.score omitted, observed rejection: A note is required without a score.");
    }

    /// <summary>Allows a field and closed value in a shared additive revision without permitting stale or invalid versions.</summary>
    [Theory]
    [InlineData("1.2", true)]
    [InlineData("1.1", false)]
    [InlineData("1.0", false)]
    [InlineData("not-a-version", false)]
    public void AdditionsMayShareTheCurrentNonInitialVersion(string introduction, bool accepted)
    {
        WireContractRegister prior = Fixture();
        prior.Fields[nameof(WireContractFixture)]["label"] = prior.Fields[nameof(WireContractFixture)]["label"] with { IntroducedIn = "1.2" };
        WireContractRegister live = new WireContractSnapshot(FixtureOptions(includeNote: true))
            .Observe(typeof(WireContractFixture), typeof(WireContractFixtureState));
        WireContractRegister declared = new WireContractSnapshot(FixtureOptions(includeNote: true))
            .Observe(typeof(WireContractFixture), typeof(WireContractFixtureState));
        Dictionary<string, WireContractField> fields = declared.Fields[nameof(WireContractFixture)];
        fields["label"] = fields["label"] with { IntroducedIn = "1.2" };
        fields["note"] = fields["note"] with { IntroducedIn = introduction };
        Dictionary<string, WireContractValue> values = declared.ClosedSets[nameof(WireContractFixtureState)];
        values["future"] = values["future"] with { IntroducedIn = introduction };

        IReadOnlyList<string> errors = WireContractRegisterGuard.Compare(declared, live, prior);
        if (accepted)
        {
            errors.ShouldBeEmpty();
        }
        else
        {
            errors.Count.ShouldBe(2);
            errors.ShouldContain(error => error.StartsWith("WireContractFixture.note:", StringComparison.Ordinal));
            errors.ShouldContain(error => error.StartsWith("WireContractFixtureState.future:", StringComparison.Ordinal));
        }
    }

    /// <summary>Prevents a pre-register branch base from hiding committed drift against an actual first parent.</summary>
    [Fact]
    public void LocalPredecessorsIncludeFirstParentWhenBranchBasePredatesRegister()
    {
        DirectoryInfo temp = Directory.CreateTempSubdirectory("wire-contract-history-");
        try
        {
            string root = temp.FullName;
            _ = Git(root, "init", "--quiet");
            string branchBase = CommitFixtureTree(root, "test: Create the pre-register branch base");
            _ = Git(root, "update-ref", "refs/remotes/origin/main", branchBase);
            string path = Path.Combine(root, WireContractRegisterGuard.RegisterPath);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            WireContractRegister prior = Fixture();
            JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
            File.WriteAllText(path, JsonSerializer.Serialize(prior, json));
            _ = Git(root, "add", WireContractRegisterGuard.RegisterPath);
            string registered = CommitFixtureTree(root, "test: Reserve the live fixture wire names", branchBase);

            WireContractRegister redefined = Fixture();
            redefined.Fields[nameof(WireContractFixture)]["label"] = prior.Fields[nameof(WireContractFixture)]["label"] with { Shape = "number" };
            File.WriteAllText(path, JsonSerializer.Serialize(redefined, json));
            _ = Git(root, "add", WireContractRegisterGuard.RegisterPath);
            string candidate = CommitFixtureTree(root, "test: Simulate coordinated register and serializer drift", registered);
            _ = Git(root, "update-ref", "HEAD", candidate);

            Git(root, "merge-base", "HEAD", "refs/remotes/origin/main").ShouldBe(branchBase);
            WireContractRegister[] reservations = WireContractPredecessor.ReadLocal(root).ToArray();
            reservations.Length.ShouldBe(2);
            WireContractRegisterGuard.Compare(redefined, redefined, reservations[0]).ShouldBeEmpty();
            WireContractRegisterGuard.Compare(redefined, redefined, reservations[1]).ShouldBe(
                ["Historical WireContractFixture.label: expected shape 'string', observed 'number'."]);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    /// <summary>Uses the trusted base SHA from each supported hosted event.</summary>
    [Theory]
    [InlineData("pull_request", """{"pull_request":{"base":{"sha":"0123456789abcdef0123456789abcdef01234567"},"head":{"sha":"ffffffffffffffffffffffffffffffffffffffff"}}}""")]
    [InlineData("push", """{"before":"0123456789abcdef0123456789abcdef01234567","after":"ffffffffffffffffffffffffffffffffffffffff"}""")]
    public void HostedChecksUseTheEventBaseNotCandidate(string eventName, string payload)
        => WireContractPredecessor.ReadHostedRevision(eventName, payload).ShouldBe("0123456789abcdef0123456789abcdef01234567");

    /// <summary>Fails closed for unsupported hosted events and invalid base revisions.</summary>
    [Theory]
    [InlineData("push", """{"before":"0000000000000000000000000000000000000000"}""")]
    [InlineData("pull_request", """{"pull_request":{"base":{"sha":"HEAD^"}}}""")]
    [InlineData("workflow_dispatch", "{}")]
    public void HostedChecksRejectUnusablePredecessor(string eventName, string payload)
        => Should.Throw<InvalidOperationException>(() => WireContractPredecessor.ReadHostedRevision(eventName, payload));

    /// <summary>Verifies V1 ingestion acceptance wire types preserve explicit nulls, optional retry token compatibility, and 4-tuple deconstruction.</summary>
    [Fact]
    public void V1IngestionAcceptanceContractsPreserveAdditiveCompatibility()
    {
        UrlIngestionRequest withoutToken = JsonSerializer.Deserialize<UrlIngestionRequest>(
            """{"tenantId":"tenant-a","caseId":"case-1","url":"https://example.com/doc","ingestedBy":"user-1"}""",
            MemoriesJsonContext.Options)!;
        withoutToken.IdempotencyToken.ShouldBeNull();

        string serializedWithoutToken = JsonSerializer.Serialize(withoutToken, MemoriesJsonContext.Options);
        using (JsonDocument doc = JsonDocument.Parse(serializedWithoutToken))
        {
            doc.RootElement.TryGetProperty("idempotencyToken", out JsonElement tokenProp).ShouldBeTrue();
            tokenProp.ValueKind.ShouldBe(JsonValueKind.Null);
        }

        UrlIngestionResponse response = new("wf-1", "https://example.com/doc", "mu-1") { OperationId = "ing-0123456789abcdef0123456789abcdef" };
        (string instanceId, string sourceUri, string? memoryUnitId, string sourceType) = response;
        instanceId.ShouldBe("wf-1");
        sourceUri.ShouldBe("https://example.com/doc");
        memoryUnitId.ShouldBe("mu-1");
        sourceType.ShouldBe("url");

        UrlIngestionResponse legacyResponse = new("wf-2", "https://example.com/legacy");
        using (JsonDocument legacyDoc = JsonDocument.Parse(JsonSerializer.Serialize(legacyResponse, MemoriesJsonContext.Options)))
        {
            legacyDoc.RootElement.TryGetProperty("memoryUnitId", out JsonElement unitProp).ShouldBeTrue();
            unitProp.ValueKind.ShouldBe(JsonValueKind.Null);
            legacyDoc.RootElement.TryGetProperty("operationId", out JsonElement opProp).ShouldBeTrue();
            opProp.ValueKind.ShouldBe(JsonValueKind.Null);
        }

        UrlIngestionResponse? deserializedLegacy = JsonSerializer.Deserialize<UrlIngestionResponse>(
            """{"instanceId":"wf-legacy","sourceUri":"https://example.com/legacy","sourceType":"url"}""",
            MemoriesJsonContext.Options);
        deserializedLegacy.ShouldNotBeNull();
        deserializedLegacy.InstanceId.ShouldBe("wf-legacy");
        deserializedLegacy.SourceUri.ShouldBe("https://example.com/legacy");
        deserializedLegacy.MemoryUnitId.ShouldBeNull();
        deserializedLegacy.SourceType.ShouldBe("url");
        deserializedLegacy.OperationId.ShouldBeNull();

        IngestionAcceptedResponse accepted = new("mu-1", "mu-1", "ing-0123456789abcdef0123456789abcdef");
        IngestionAcceptedResponse? roundTripped = JsonSerializer.Deserialize<IngestionAcceptedResponse>(
            JsonSerializer.Serialize(accepted, MemoriesJsonContext.Options),
            MemoriesJsonContext.Options);
        roundTripped.ShouldBe(accepted);
    }

    private static WireContractRegister Fixture()
    {
        WireContractRegister register = new WireContractSnapshot(FixtureOptions(includeNote: false))
            .Observe(typeof(WireContractFixture), typeof(WireContractFixtureState));
        _ = register.ClosedSets[nameof(WireContractFixtureState)].Remove("future");
        return register;
    }

    private static JsonSerializerOptions FixtureOptions(bool includeNote, bool includeSummary = false)
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(info =>
            {
                if (info.Type != typeof(WireContractFixture))
                {
                    return;
                }

                if (!includeNote)
                {
                    _ = info.Properties.Remove(info.Properties.Single(property => property.Name == "note"));
                }

                if (!includeSummary)
                {
                    _ = info.Properties.Remove(info.Properties.Single(property => property.Name == "summary"));
                }
            }),
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    private static string CommitFixtureTree(string root, string message, string? parent = null)
    {
        string tree = Git(root, "write-tree");
        return Git(root, ["commit-tree", tree, "-m", message, .. parent is null ? [] : new[] { "-p", parent }]);
    }

    private static string Git(string root, params string[] arguments)
    {
        ProcessStartInfo start = new("git")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (string argument in new[] { "-c", "user.name=Wire Contract Fixture", "-c", "user.email=wire-fixture@example.invalid" }.Concat(arguments))
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        process.ExitCode.ShouldBe(0, error.GetAwaiter().GetResult());
        return output.GetAwaiter().GetResult().Trim();
    }

    private static object ReadFieldPart(WireContractField field, string part) => part switch
    {
        "member identity" => field.Member,
        "shape" => field.Shape,
        "nullable" => field.Nullable,
        "presence" => field.Presence,
        "required on read" => field.RequiredOnRead,
        "order" => field.Order,
        _ => throw new ArgumentOutOfRangeException(nameof(part)),
    };
}
