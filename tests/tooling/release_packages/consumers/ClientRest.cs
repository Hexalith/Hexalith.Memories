using Hexalith.Memories.Client.Rest;

if (new MemoriesClientOptions().ImportTimeout != TimeSpan.FromMinutes(30))
{
    throw new InvalidOperationException("The REST client's default import timeout changed.");
}
