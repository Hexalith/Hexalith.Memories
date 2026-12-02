using Hexalith.Memories.EventStoreExtensions;

if (typeof(MemoriesCatalogAdapters).GetMethod(nameof(MemoriesCatalogAdapters.Create), Type.EmptyTypes) is null)
{
    throw new InvalidOperationException("The catalog adapter factory is missing.");
}
