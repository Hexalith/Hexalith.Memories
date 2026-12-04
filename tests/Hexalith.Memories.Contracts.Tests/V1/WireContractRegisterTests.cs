// <copyright file="WireContractRegisterTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

/// <summary>Executes the live V1 guard and independent compatibility controls in the required Contracts lane.</summary>
public sealed class WireContractRegisterTests
{
    private static readonly Lazy<WireContractRegister> _live = new(() => WireContractSnapshot.Capture(TestRepository.Root));

    /// <summary>Audits every live field and value against the reviewed register and its predecessors.</summary>
    [Fact]
    public void LiveV1WireContractMatchesRegisterAndPredecessor()
    {
        string root = TestRepository.Root;
        WireContractRegister register = WireContractRegisterGuard.Parse(File.ReadAllText(Path.Combine(root, WireContractRegisterGuard.RegisterPath)));
        WireContractRegister[] predecessors = WireContractPredecessor.Read(root).ToArray();
        IReadOnlyList<string> errors = predecessors.Length == 0
            ? WireContractRegisterGuard.Compare(register, _live.Value)
            : predecessors.SelectMany(predecessor => WireContractRegisterGuard.Compare(register, _live.Value, predecessor)).Distinct(StringComparer.Ordinal).ToArray();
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
        WireContractRegister observed = _live.Value;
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

    /// <summary>Checks additive field registration and reads payloads with old and new metadata.</summary>
    [Fact]
    public void RegisteredOptionalFieldIsCompatibleWithEarlierPayloads()
    {
        JsonSerializerOptions oldOptions = FixtureOptions(includeNote: false);
        JsonSerializerOptions newOptions = FixtureOptions(includeNote: true);
        WireContractRegister prior = new WireContractSnapshot(oldOptions).Observe(typeof(WireContractFixture));
        WireContractRegister live = new WireContractSnapshot(newOptions).Observe(typeof(WireContractFixture));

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
            .Message.ShouldBe("Wire contract WireContractFixture.summary has a getter-only field with an ambiguous serialization predicate.");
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

    /// <summary>Checks an actual first parent when a local merge base provides no separation from the candidate.</summary>
    [Theory]
    [InlineData("head", "parent", "parent")]
    [InlineData(null, "parent", "parent")]
    [InlineData("branch-base", "parent", "branch-base")]
    [InlineData("head", null, "head")]
    public void LocalPredecessorUsesTheFirstParentWhenMergeBaseIsHead(string? mergeBase, string? firstParent, string expected)
        => WireContractPredecessor.SelectLocalPredecessor("head", mergeBase, () => firstParent).ShouldBe(expected);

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
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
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
