try
{
    await FalkorDbCompatibilityExtensions.QueryAsync(null!, "candidate-graph", "RETURN 1");
    throw new InvalidOperationException("The Redis compatibility method accepted a null client.");
}
catch (ArgumentNullException error) when (error.ParamName == "falkorDb")
{
    // The compatibility guard is exercised without connecting to a graph.
}
