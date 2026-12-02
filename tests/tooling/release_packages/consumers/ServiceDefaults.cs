using Hexalith.Memories.ServiceDefaults.Health;

if (!Equals(typeof(HealthEndpointPaths).GetField(nameof(HealthEndpointPaths.Ready))?.GetValue(null), "/ready"))
{
    throw new InvalidOperationException("The readiness endpoint path changed.");
}
