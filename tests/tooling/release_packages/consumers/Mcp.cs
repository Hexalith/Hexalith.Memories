using Hexalith.Memories.Mcp.Authentication;

if (!new MemoriesMcpAuthenticationOptions().RequireHttpsMetadata)
{
    throw new InvalidOperationException("The MCP authentication defaults did not require HTTPS metadata.");
}
