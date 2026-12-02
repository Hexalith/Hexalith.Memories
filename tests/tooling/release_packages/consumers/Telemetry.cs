using Hexalith.Memories.Telemetry;

if (MemoriesActivitySource.Instance.Name != "Hexalith.Memories")
{
    throw new InvalidOperationException("The Memories activity source name changed.");
}
