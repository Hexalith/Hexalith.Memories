// <copyright file="WireContractSnapshot.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Hexalith.Memories.Contracts.V1;

/// <summary>Observes the reachable V1 wire contract using the options used by the product.</summary>
internal sealed class WireContractSnapshot(JsonSerializerOptions options)
{
    /// <summary>The first V1 register revision.</summary>
    internal const string InitialVersion = "1.0";
    /// <summary>The target presence rule, separate from the observed serializer behavior.</summary>
    internal const string ExplicitNullPolicy = "AD-12 requires explicit nulls for nullable Evidence Packet fields in V1 REST. Other field presence rules are recorded as observed.";

    private readonly Dictionary<string, Dictionary<string, WireContractField>> _fields = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, WireContractValue>> _closedSets = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, object> _examples = [];
    private readonly HashSet<Type> _visiting = [];
    private readonly NullabilityInfoContext _nullability = new();

    /// <summary>Captures the live DTO closure and the named vocabularies not represented by enum DTOs.</summary>
    internal static WireContractRegister Capture(string root, IReadOnlyList<WireContractRegister> predecessors)
    {
        WireContractSnapshot snapshot = new(MemoriesJsonContext.RestOptions);
        WireContractRegister contract = snapshot.Observe(
            typeof(EvidencePacket),
            typeof(SearchResult),
            typeof(HybridSearchResult),
            typeof(TraversalResult),
            typeof(ErrorResponse),
            typeof(MemoryUnitStatus),
            typeof(TenantDeletionInput),
            typeof(TenantGrantAmendmentInput),
            typeof(TenantGrantAmendmentResult),
            typeof(TenantProvisioningInput),
            typeof(TenantProvisioningWorkflowStatus),
            typeof(IngestionAcceptedResponse),
            typeof(IngestionInput),
            typeof(ProjectionRevision),
            typeof(UrlIngestionRequest),
            typeof(UrlIngestionResponse));

        foreach (WireContractRegister predecessor in predecessors)
        {
            snapshot.VerifyAdditiveReadCompatibility(predecessor);
        }

        contract.ClosedSets.Add("AD-22 axis states (reserved only)", ReservedAxisStates());
        contract.ClosedSets.Add(nameof(EvidencePacketPermissionsContext), snapshot.ObserveTextConstants(typeof(EvidencePacketPermissionsContext)));
        foreach ((string group, IReadOnlyDictionary<string, string> values) in PublicV1ErrorCodes.Discover(root))
        {
            contract.ClosedSets.Add(group, TextValues(values));
        }

        return contract;
    }

    /// <summary>Reserves the AD-22 vocabulary without claiming a packet emits it yet.</summary>
    internal static Dictionary<string, WireContractValue> ReservedAxisStates() => TextValues(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["available"] = "available",
        ["unavailable"] = "unavailable",
        ["truncated"] = "truncated",
        ["excluded"] = "excluded",
    });

    /// <summary>Observes one set of roots, reachable objects, collection elements and enums.</summary>
    internal WireContractRegister Observe(params Type[] roots)
    {
        options.MakeReadOnly();
        foreach (Type type in roots)
        {
            _ = Example(type);
        }

        return new(1, ExplicitNullPolicy, _fields, _closedSets);
    }

    /// <summary>Checks that a changed reader accepts historical payloads after field additions or explicit-null migrations.</summary>
    internal void VerifyAdditiveReadCompatibility(WireContractRegister predecessor)
    {
        Dictionary<Type, string[]> additionsByType = [];
        foreach (Type type in _examples.Keys)
        {
            if (!_fields.TryGetValue(type.Name, out Dictionary<string, WireContractField>? fields)
                || !predecessor.Fields.TryGetValue(type.Name, out Dictionary<string, WireContractField>? prior))
            {
                continue;
            }

            string[] additions = fields.Keys.Except(prior.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            if (additions.Length == 0 || !prior.Keys.All(fields.ContainsKey))
            {
                // A missing historical name is already incompatible. Do not mask the precise rename/removal diagnostics.
                continue;
            }

            additionsByType.Add(type, additions);
        }

        foreach ((Type type, object example) in _examples.Where(entry => predecessor.Fields.ContainsKey(entry.Key.Name)))
        {
            JsonTypeInfo info = options.GetTypeInfo(type);
            JsonNode? payload = JsonSerializer.SerializeToNode(example, info);
            SortedSet<string> affectedFields = new(StringComparer.Ordinal);
            List<(JsonObject Owner, string Type, string Name, bool Omit)> priorAbsences = [];
            ProjectToPriorNames(type, payload, affectedFields, priorAbsences);
            if (affectedFields.Count == 0)
            {
                continue;
            }

            string affected = string.Join(", ", affectedFields);
            if (info.OnDeserializing is not null || info.OnDeserialized is not null)
            {
                throw new InvalidOperationException($"Wire contract {affected} cannot establish backward reads: {type.Name} has unsupported custom deserialization validation for changed fields.");
            }

            VerifyPayload("the populated prior payload");
            // Probe each historical absence independently, not every combination. Only reproduce
            // nulls and omissions allowed by that field's prior wire shape and presence rule.
            foreach ((JsonObject owner, string ownerType, string name, bool omit) in priorAbsences)
            {
                JsonNode? original = owner[name];
                int position = -1;
                if (omit)
                {
                    position = owner.TakeWhile(property => property.Key != name).Count();
                    _ = owner.Remove(name);
                }
                else
                {
                    owner[name] = null;
                }

                VerifyPayload($"the prior payload with {ownerType}.{name} {(omit ? "omitted" : "set to null")}");
                if (omit)
                {
                    owner.Insert(position, name, original);
                }
                else
                {
                    owner[name] = original;
                }
            }

            void VerifyPayload(string variation)
            {
                try
                {
                    _ = payload.Deserialize(info);
                }
                catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
                {
                    throw new InvalidOperationException($"Wire contract {affected} expected {type.Name} to accept {variation}, observed rejection: {ex.Message}", ex);
                }
            }
        }

        void ProjectToPriorNames(Type type, JsonNode? node, SortedSet<string> affectedFields, List<(JsonObject Owner, string Type, string Name, bool Omit)> priorAbsences)
        {
            if (node is null)
            {
                return;
            }

            type = Nullable.GetUnderlyingType(type) ?? type;
            JsonTypeInfo metadata = options.GetTypeInfo(type);
            switch (metadata.Kind)
            {
                case JsonTypeInfoKind.Object when node is JsonObject payload:
                    // Project nested objects too: an unchanged enclosing reader can inspect a new child field.
                    if (additionsByType.TryGetValue(type, out string[]? additions))
                    {
                        foreach (string name in additions)
                        {
                            if (payload.Remove(name))
                            {
                                _ = affectedFields.Add($"{type.Name}.{name}");
                            }
                        }
                    }

                    foreach (JsonPropertyInfo property in metadata.Properties)
                    {
                        if (payload.TryGetPropertyValue(property.Name, out JsonNode? child))
                        {
                            if (child is not null && predecessor.Fields.TryGetValue(type.Name, out Dictionary<string, WireContractField>? fields)
                                && fields.TryGetValue(property.Name, out WireContractField? priorField))
                            {
                                if (!priorField.RequiredOnRead && priorField.Presence is "omitNull" or "omitDefault")
                                {
                                    priorAbsences.Add((payload, type.Name, property.Name, true));
                                    if (WireContractRegisterGuard.IsExplicitNullMigration(type.Name, priorField, _fields[type.Name][property.Name]))
                                    {
                                        _ = affectedFields.Add($"{type.Name}.{property.Name}");
                                    }
                                }
                                else if (priorField.Nullable && priorField.Presence == "always")
                                {
                                    priorAbsences.Add((payload, type.Name, property.Name, false));
                                }
                            }

                            ProjectToPriorNames(property.PropertyType, child, affectedFields, priorAbsences);
                        }
                    }

                    break;
                case JsonTypeInfoKind.Dictionary when node is JsonObject dictionary:
                    foreach ((_, JsonNode? value) in dictionary)
                    {
                        ProjectToPriorNames(DictionaryArguments(type)[1], value, affectedFields, priorAbsences);
                    }

                    break;
                case JsonTypeInfoKind.Enumerable when node is JsonArray array:
                    foreach (JsonNode? item in array)
                    {
                        ProjectToPriorNames(SequenceElement(type), item, affectedFields, priorAbsences);
                    }

                    break;
            }
        }
    }

    private static Dictionary<string, WireContractValue> TextValues(IReadOnlyDictionary<string, string> values)
    {
        Dictionary<string, WireContractValue> result = new(StringComparer.Ordinal);
        foreach ((string token, string identity) in values)
        {
            result.Add(token, new(identity, "string", InitialVersion));
        }

        return result;
    }

    private Dictionary<string, WireContractValue> ObserveTextConstants(Type type)
    {
        Dictionary<string, WireContractValue> result = new(StringComparer.Ordinal);
        foreach (FieldInfo member in type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(member => member.IsLiteral && member.FieldType == typeof(string)))
        {
            JsonElement value = JsonSerializer.SerializeToElement(member.GetRawConstantValue(), typeof(string), options);
            if (value.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException($"Wire contract {type.Name}.{member.Name} expected a string token, observed {value.ValueKind}.");
            }

            string token = ReadToken(value);
            if (!result.TryAdd(token, new(member.Name, JsonKind(value), InitialVersion)))
            {
                throw new InvalidOperationException($"Wire contract {type.Name}.{token} expected one constant owner, observed {result[token].Identity} and {member.Name}.");
            }
        }

        return result;
    }

    private object Example(Type type)
    {
        // The traversal alias only emits a non-null value for a broken (false) path.
        if (type == typeof(bool?))
        {
            return false;
        }

        type = Nullable.GetUnderlyingType(type) ?? type;
        if (_examples.TryGetValue(type, out object? observed))
        {
            return observed;
        }

        if (!_visiting.Add(type))
        {
            throw new InvalidOperationException($"Wire contract {type.Name} is recursive; it needs a finite representative value.");
        }

        object example = type.IsEnum ? ObserveEnum(type) : options.GetTypeInfo(type).Kind switch
        {
            JsonTypeInfoKind.Object => ObserveObject(type),
            JsonTypeInfoKind.Dictionary => DictionaryExample(type),
            JsonTypeInfoKind.Enumerable => ArrayExample(type),
            _ => ScalarExample(type),
        };
        _ = _visiting.Remove(type);
        _examples.Add(type, example);
        return example;
    }

    private object ObserveObject(Type type)
    {
        JsonTypeInfo info = options.GetTypeInfo(type);
        if (info.PolymorphismOptions is not null || info.Properties.Any(property => property.IsExtensionData))
        {
            throw new InvalidOperationException($"Wire contract {type.Name} has a dynamic shape that cannot be described as registered fields.");
        }

        // Set metadata-backed values, then let the actual serializer (including converters and
        // predicates) decide which names it emits, in what order, and with what JSON kinds.
        object example = info.CreateObject?.Invoke() ?? RuntimeHelpers.GetUninitializedObject(type);
        JsonPropertyInfo[] properties = info.Properties.Where(property => property.Get is not null).ToArray();
        Dictionary<string, object?> readOnlyDefaults = new(StringComparer.Ordinal);
        foreach (JsonPropertyInfo property in properties)
        {
            if (property.ShouldSerialize is { } predicate && (property.Set is null || !IsFrameworkOmission(property, predicate)))
            {
                throw new InvalidOperationException($"Wire contract {type.Name}.{property.Name} has an unsupported serialization predicate; only framework null/default omission is accounted for.");
            }

            if (property.Set is null)
            {
                readOnlyDefaults.Add(property.Name, property.Get!(example));
            }
        }

        foreach (JsonPropertyInfo property in properties)
        {
            // Visit the CLR shape even for getters with values already supplied by a constructor.
            object sample = Example(property.PropertyType);
            property.Set?.Invoke(example, sample);
        }

        JsonElement baseline = JsonSerializer.SerializeToElement(example, type, options);
        Dictionary<string, (JsonElement Value, int Order)> emitted = baseline.EnumerateObject()
            .Select((property, order) => (property.Name, property.Value, Order: order))
            .ToDictionary(property => property.Name, property => (property.Value, property.Order), StringComparer.Ordinal);
        Dictionary<string, WireContractField> fields = new(StringComparer.Ordinal);
        foreach (JsonPropertyInfo property in properties)
        {
            string label = $"{type.Name}.{property.Name}";
            if (property.CustomConverter is not null)
            {
                throw new InvalidOperationException($"Wire contract {label} has a member-specific converter; its full value and shape rules need an explicit probe.");
            }

            if (!emitted.TryGetValue(property.Name, out (JsonElement Value, int Order) field))
            {
                throw new InvalidOperationException($"Wire contract {label} expected its populated example to be emitted, but it was omitted.");
            }

            MemberInfo member = property.AttributeProvider as MemberInfo
                ?? throw new InvalidOperationException($"Wire contract {label} has no CLR member identity.");
            Type propertyType = property.PropertyType;
            NullabilityInfo? nullability = member switch
            {
                PropertyInfo propertyInfo => _nullability.Create(propertyInfo),
                FieldInfo fieldInfo => _nullability.Create(fieldInfo),
                _ => null,
            };
            bool nullable = Nullable.GetUnderlyingType(propertyType) is not null || (!propertyType.IsValueType && property.IsGetNullable);
            string presence = property.Set is null
                ? ObserveReadOnlyPresence(example, label, property, readOnlyDefaults[property.Name])
                : ObservePresence(example, type, property);
            IReadOnlyList<JsonElement> namedNumbers = ObserveNonFinite(example, type, property);
            bool requiredOnRead = property.IsRequired
                || (options.RespectRequiredConstructorParameters && property.AssociatedParameter is { HasDefaultValue: false, IsMemberInitializer: false });
            fields.Add(property.Name, new(member.Name, Shape(propertyType, field.Value, nullability, namedNumbers), nullable, presence, requiredOnRead, field.Order, InitialVersion));
        }

        if (fields.Count != emitted.Count)
        {
            string extra = string.Join(", ", emitted.Keys.Except(fields.Keys, StringComparer.Ordinal));
            throw new InvalidOperationException($"Wire contract {type.Name} emitted names absent from serializer metadata: {extra}.");
        }

        _fields.Add(type.Name, fields);
        return example;
    }

    private static bool IsFrameworkOmission(JsonPropertyInfo property, Delegate predicate)
        => predicate.Method.DeclaringType?.Assembly == typeof(JsonSerializer).Assembly
            && property.AttributeProvider is MemberInfo member
            && member.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition is JsonIgnoreCondition.WhenWritingDefault or JsonIgnoreCondition.WhenWritingNull;

    private static string ObserveReadOnlyPresence(object example, string label, JsonPropertyInfo property, object? before)
    {
        object? after = property.Get!(example);
        Type type = property.PropertyType;
        object? defaultValue = type.IsValueType ? Activator.CreateInstance(type) : null;
        if (Equals(after, defaultValue) || !Equals(before, after))
        {
            throw new InvalidOperationException($"Wire contract {label} needs a stable non-default getter-only sample; observed a default or input-dependent value.");
        }

        return "always";
    }

    private IReadOnlyList<JsonElement> ObserveNonFinite(object example, Type type, JsonPropertyInfo property)
    {
        if (property.Set is not { } set || !HasFloatingElement(property.PropertyType))
        {
            return [];
        }

        object? previous = property.Get!(example);
        List<JsonElement> accepted = [];
        try
        {
            foreach (double value in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                set(example, FloatingExample(property.PropertyType, value));
                JsonElement emitted;
                try
                {
                    emitted = JsonSerializer.SerializeToElement(example, type, options);
                }
                catch (ArgumentException ex) when (ex.ParamName is null && ex.TargetSite?.DeclaringType?.Assembly == typeof(JsonSerializer).Assembly)
                {
                    // The built-in JSON writer rejects this nonfinite input without named-literal handling.
                    continue;
                }

                if (!emitted.TryGetProperty(property.Name, out JsonElement field))
                {
                    throw new InvalidOperationException($"Wire contract {type.Name}.{property.Name} has an ambiguous serialization predicate for nonfinite values.");
                }

                accepted.Add(field);
            }
        }
        finally
        {
            set(example, previous);
        }

        return accepted;
    }

    private bool HasFloatingElement(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(float) || type == typeof(double) || options.GetTypeInfo(type).Kind switch
        {
            JsonTypeInfoKind.Dictionary => HasFloatingElement(DictionaryArguments(type)[1]),
            JsonTypeInfoKind.Enumerable => HasFloatingElement(SequenceElement(type)),
            _ => false,
        };
    }

    private object FloatingExample(Type type, double value)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(float))
        {
            return (float)value;
        }

        if (type == typeof(double))
        {
            return value;
        }

        return options.GetTypeInfo(type).Kind switch
        {
            JsonTypeInfoKind.Dictionary => DictionaryExample(type, FloatingExample(DictionaryArguments(type)[1], value)),
            JsonTypeInfoKind.Enumerable => ArrayExample(type, FloatingExample(SequenceElement(type), value)),
            _ => throw new InvalidOperationException($"Wire contract {type.Name} has no floating-point leaf to probe."),
        };
    }

    private string ObservePresence(object example, Type type, JsonPropertyInfo property)
    {
        Action<object, object?> set = property.Set!;
        object? previous = property.Get!(example);
        Type propertyType = property.PropertyType;
        object? defaultValue = propertyType.IsValueType ? Activator.CreateInstance(propertyType) : null;

        // A non-nullable reference is allowed to be null in legacy options. When the writer enforces
        // nullability, a rejected invalid probe is not an omission of a permitted input.
        set(example, defaultValue);
        bool emits;
        try
        {
            emits = JsonSerializer.SerializeToElement(example, type, options).TryGetProperty(property.Name, out _);
        }
        catch (JsonException) when (defaultValue is null && options.RespectNullableAnnotations && !property.IsGetNullable)
        {
            emits = true;
        }
        finally
        {
            set(example, previous);
        }

        return emits ? "always" : defaultValue is null ? "omitNull" : "omitDefault";
    }

    private object ObserveEnum(Type type)
    {
        Dictionary<string, WireContractValue> values = new(StringComparer.Ordinal);
        object? example = null;
        foreach (FieldInfo member in type.GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            object value = member.GetValue(null)!;
            JsonElement serialized = JsonSerializer.SerializeToElement(value, type, options);
            string token = ReadToken(serialized);
            string identity = $"{member.Name}={((Enum)value).ToString("D")}";
            if (serialized.ValueKind == JsonValueKind.String)
            {
                VerifyEnumRoundTrip(type, value, serialized, token, identity);
            }

            if (!values.TryAdd(token, new(identity, JsonKind(serialized), InitialVersion)))
            {
                throw new InvalidOperationException($"Wire contract {type.Name}.{token} expected an unambiguous closed value; observed {values[token].Identity} and {identity}.");
            }

            if (example is null || Equals(example, Activator.CreateInstance(type)))
            {
                example = value;
            }
        }

        if (example is null)
        {
            throw new InvalidOperationException($"Wire contract {type.Name} has no declared values.");
        }

        if (values.Values.All(static value => value.Shape == "string"))
        {
            VerifyClosedStringEnum(type, values.Count, (Enum)example);
        }

        _closedSets.Add(type.Name, values);
        return example;
    }

    private void VerifyEnumRoundTrip(Type type, object value, JsonElement serialized, string token, string identity)
    {
        object? deserialized;
        try
        {
            deserialized = serialized.Deserialize(type, options);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            throw new InvalidOperationException($"Wire contract {type.Name}.{token} expected the reader to preserve '{identity}', observed rejection: {ex.Message}", ex);
        }

        if (!Equals(value, deserialized))
        {
            throw new InvalidOperationException($"Wire contract {type.Name}.{token} expected the reader to preserve '{identity}', observed '{deserialized}'.");
        }
    }

    private void VerifyClosedStringEnum(Type type, int memberCount, Enum example)
    {
        string? probe = null;
        object? undefined = null;
        for (int i = 0; i <= memberCount; i++)
        {
            string number = i.ToString(CultureInfo.InvariantCulture);
            if (Enum.TryParse(type, number, out object? candidate) && !Enum.IsDefined(type, candidate))
            {
                probe = number;
                undefined = candidate;
                break;
            }
        }

        List<string> observed = [];
        if (undefined is not null)
        {
            try
            {
                JsonElement token = JsonSerializer.SerializeToElement(undefined, type, options);
                observed.Add($"emitted {token.GetRawText()} for undefined value {probe}");
            }
            catch (JsonException)
            {
                // Only declared string tokens are supported.
            }
        }

        foreach (string number in new[] { probe, example.ToString("D") }.OfType<string>().Distinct(StringComparer.Ordinal))
        {
            try
            {
                _ = JsonSerializer.Deserialize(number, type, options);
                observed.Add($"accepted integer token {number}");
            }
            catch (JsonException)
            {
                // A closed string set does not read integer tokens, even for defined values.
            }
        }

        if (observed.Count != 0)
        {
            throw new InvalidOperationException($"Wire contract {type.Name} expected only declared string tokens, observed {string.Join("; ", observed)}.");
        }
    }

    private object ArrayExample(Type type, object? item = null)
    {
        Type elementType = SequenceElement(type);
        Array array = Array.CreateInstance(elementType, 1);
        array.SetValue(item ?? Example(elementType), 0);
        if (type.IsInstanceOfType(array))
        {
            return array;
        }

        Type listType = typeof(List<>).MakeGenericType(elementType);
        if (type.IsAssignableFrom(listType))
        {
            return Activator.CreateInstance(listType, array)!;
        }

        throw new InvalidOperationException($"Wire contract collection {type} needs a representative instance.");
    }

    private object DictionaryExample(Type type, object? item = null)
    {
        Type[] arguments = DictionaryArguments(type);
        Type exampleType = typeof(Dictionary<,>).MakeGenericType(arguments);
        if (arguments[0] != typeof(string) || !type.IsAssignableFrom(exampleType))
        {
            throw new InvalidOperationException($"Wire contract dictionary {type} needs a representative string-keyed instance.");
        }

        System.Collections.IDictionary result = (System.Collections.IDictionary)Activator.CreateInstance(exampleType)!;
        result.Add("WireProbe", item ?? Example(arguments[1]));
        return result;
    }

    private static object ScalarExample(Type type)
    {
        if (type == typeof(byte[]))
        {
            return new byte[] { 0, 255 };
        }

        if (type == typeof(string))
        {
            // The same probe must be a valid tenant identifier in constructor-validated inputs.
            return "wire-probe";
        }

        if (type == typeof(DateTimeOffset))
        {
            return DateTimeOffset.UnixEpoch;
        }

        if (type == typeof(DateTime))
        {
            return DateTime.UnixEpoch;
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Boolean => true,
            TypeCode.Int16 => (short)1,
            TypeCode.Int32 => 1,
            TypeCode.Int64 => 1L,
            TypeCode.UInt16 => (ushort)1,
            TypeCode.UInt32 => 1U,
            TypeCode.UInt64 => 1UL,
            TypeCode.Byte => (byte)1,
            TypeCode.SByte => (sbyte)1,
            TypeCode.Single => 1.25F,
            TypeCode.Double => 1.25,
            TypeCode.Decimal => 1.25M,
            _ => throw new InvalidOperationException($"Wire contract scalar {type} needs a representative non-default value."),
        };
    }

    private string Shape(Type type, JsonElement value, NullabilityInfo? nullability, IReadOnlyList<JsonElement> namedNumbers)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        string kind = JsonKind(value);
        if (type.IsEnum)
        {
            string token = ReadToken(value);
            if (!_closedSets[type.Name].TryGetValue(token, out WireContractValue? declared) || declared.Shape != kind)
            {
                throw new InvalidOperationException($"Wire contract {type.Name}.{token} expected the registered enum converter's kind and token, observed {kind}.");
            }

            return $"{kind}:enum:{type.Name}";
        }

        return options.GetTypeInfo(type).Kind switch
        {
            JsonTypeInfoKind.Object when kind == "object" => $"object:{type.Name}",
            JsonTypeInfoKind.Dictionary when kind == "object" => $"map<string,{ElementShape(DictionaryArguments(type)[1], value.EnumerateObject().Single().Value, nullability?.GenericTypeArguments.LastOrDefault(), namedNumbers.Select(item => item.EnumerateObject().Single().Value).ToArray())}>",
            JsonTypeInfoKind.Enumerable when kind == "array" => $"array<{ElementShape(SequenceElement(type), value.EnumerateArray().Single(), nullability?.ElementType ?? nullability?.GenericTypeArguments.SingleOrDefault(), namedNumbers.Select(item => item.EnumerateArray().Single()).ToArray())}>",
            _ when kind == "string" && type == typeof(byte[]) => "string:base64",
            _ when kind == "string" && (type == typeof(DateTimeOffset) || type == typeof(DateTime)) => "string:date-time",
            _ when kind == "number" || (kind == "string" && IsNumber(type)) => NumericShape(type, kind, namedNumbers),
            _ => kind,
        };
    }

    private static string NumericShape(Type type, string kind, IReadOnlyList<JsonElement> namedNumbers)
    {
        string shape = $"{kind}:{NumericFormat(type)}";
        return namedNumbers.Count == 0 ? shape
            : $"{shape}|nonfinite({string.Join(',', namedNumbers.Select(item => $"{JsonKind(item)}:{ReadToken(item)}"))})";
    }

    private static bool IsNumber(Type type) => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;

    private static string NumericFormat(Type type) => Type.GetTypeCode(type) switch
    {
        TypeCode.SByte => "int8",
        TypeCode.Int16 => "int16",
        TypeCode.Int32 => "int32",
        TypeCode.Int64 => "int64",
        TypeCode.Byte => "uint8",
        TypeCode.UInt16 => "uint16",
        TypeCode.UInt32 => "uint32",
        TypeCode.UInt64 => "uint64",
        TypeCode.Single => "float32",
        TypeCode.Double => "float64",
        TypeCode.Decimal => "decimal",
        _ => throw new InvalidOperationException($"Wire contract number {type} needs an explicit range and precision."),
    };

    private string ElementShape(Type type, JsonElement value, NullabilityInfo? nullability, IReadOnlyList<JsonElement> namedNumbers)
    {
        bool nullable = Nullable.GetUnderlyingType(type) is not null || nullability?.ReadState is NullabilityState.Nullable;
        return Shape(type, value, nullability, namedNumbers) + (nullable ? "?" : string.Empty);
    }

    private static string JsonKind(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True or JsonValueKind.False => "boolean",
        JsonValueKind.String => "string",
        JsonValueKind.Number => "number",
        JsonValueKind.Object => "object",
        JsonValueKind.Array => "array",
        JsonValueKind.Null => "null",
        _ => throw new InvalidOperationException($"Unsupported JSON kind {value.ValueKind}."),
    };

    private static string ReadToken(JsonElement value) => value.ValueKind == JsonValueKind.String
        ? value.GetString()!
        : value.GetRawText();

    private static Type SequenceElement(Type type) => type.IsArray
        ? type.GetElementType()!
        : CollectionInterface(type, typeof(IEnumerable<>)).GetGenericArguments()[0];

    private static Type[] DictionaryArguments(Type type) => CollectionInterface(type, typeof(IReadOnlyDictionary<,>), typeof(IDictionary<,>)).GetGenericArguments();

    private static Type CollectionInterface(Type type, params Type[] definitions) => type.GetInterfaces()
        .Prepend(type)
        .First(candidate => candidate.IsConstructedGenericType && definitions.Contains(candidate.GetGenericTypeDefinition()));
}
