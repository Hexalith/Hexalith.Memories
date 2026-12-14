// <copyright file="TenantGrantAmendmentInputTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Text.Json;

using Hexalith.Memories.Contracts.V1;

using Shouldly;

/// <summary>Guards the closed operator-only request shape and the minimal response.</summary>
public sealed class TenantGrantAmendmentInputTests
{
    [Fact]
    public void GrantPayloadRequiresAnExplicitBaseAndDisallowsAuthorityFields()
    {
        const string valid = """{"amendmentId":"id","expectedRevision":0,"add":["worker"],"remove":[]}""";
        JsonSerializerOptions options = MemoriesJsonContext.Options;
        var parsed = JsonSerializer.Deserialize<TenantGrantAmendmentInput>(valid, options).ShouldNotBeNull();
        JsonSerializer.Serialize(parsed, options).ShouldBe(valid);
        JsonSerializer.Serialize(new TenantGrantAmendmentResult(1), options).ShouldBe("""{"revision":1}""");
        string[] invalid =
        [
            """{"amendmentId":"id","add":["worker"],"remove":[]}""",
            """{"amendmentId":"id","expectedRevision":0,"add":["worker"]}""",
            """{"amendmentId":"id","expectedRevision":0,"add":["worker"],"remove":[],"tenantId":"other"}""",
            """{"amendmentId":"id","expectedRevision":0,"add":["worker"],"remove":[],"operator":true}""",
        ];
        foreach (string payload in invalid)
        {
            Should.Throw<JsonException>(() => JsonSerializer.Deserialize<TenantGrantAmendmentInput>(payload, options));
        }
    }
}
