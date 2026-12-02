using Hexalith.Memories.Aspire;

if (typeof(HexalithMemoriesSearchIndexServerResources)
    .GetProperty(nameof(HexalithMemoriesSearchIndexServerResources.FalkorDb)) is null)
{
    throw new InvalidOperationException("The Aspire FalkorDB resource builder is missing.");
}
