// <copyright file="DeploymentYaml.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using YamlDotNet.RepresentationModel;

internal static class DeploymentYaml
{
    /// <summary>Reads every mapping in a manifest stream.</summary>
    internal static IEnumerable<YamlMappingNode> ParseDocuments(string source)
        => ParseNodes(source).Cast<YamlMappingNode>();

    /// <summary>Reads YAML roots, including fragments that do not declare a resource.</summary>
    internal static IEnumerable<YamlNode> ParseNodes(string source)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(source));
        return stream.Documents.Select(static document => document.RootNode);
    }

    /// <summary>Reads the ordered scalar values from a sequence.</summary>
    internal static IReadOnlyList<string> ReadSequence(YamlNode node)
        => [.. ((YamlSequenceNode)node).Select(static item => item.ToString())];

    /// <summary>Matches exactly one mapping by its name in a sequence.</summary>
    internal static YamlNode ReadNamedItem(YamlNode sequence, string name)
        => ((YamlSequenceNode)sequence).Single(item => item["name"].ToString() == name);
}
