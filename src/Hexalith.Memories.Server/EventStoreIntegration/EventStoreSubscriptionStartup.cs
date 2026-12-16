// <copyright file="EventStoreSubscriptionStartup.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Dapr;
using Dapr.AspNetCore;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Extensions.Options;

/// <summary>Fails startup when opted-in programmatic event intake cannot be discovered by Dapr.</summary>
internal static class EventStoreSubscriptionStartup
{
    /// <summary>Identifies the Dapr SDK handler rather than an unrelated endpoint at the same path.</summary>
    internal static object DiscoveryEndpointMarker { get; } = new();

    /// <summary>Validates the final route endpoints and MVC-expanded Dapr metadata before the host starts.</summary>
    /// <param name="app">The server with all routes mapped.</param>
    internal static void Validate(WebApplication app)
    {
        PubSubTransportBinding binding = app.Services.GetRequiredService<PubSubTransportBinding>();
        bool declarative = app.Configuration.GetValue<bool>("Dapr:DeclarativeSubscriptions");
        string? topic = EventStoreIntegrationServiceCollectionExtensions.ResolveConfiguredTopic(app.Configuration);
        string pubSub = app.Services.GetRequiredService<IOptions<TenantEventRoutingOptions>>().Value.PubSubName;
        if (binding.Channel is { } channel)
        {
            if (declarative)
            {
                throw new InvalidOperationException("PUBSUB_DECLARATIVE_SUBSCRIPTION_DENIED");
            }

            if (!DaprApplicationTokenMiddleware.IsConfigured(app.Configuration, app.Environment))
            {
                throw new InvalidOperationException("PUBSUB_RECEIVER_TOKEN_REQUIRED");
            }

            if (!string.Equals(channel.SubscribingComponent, pubSub, StringComparison.Ordinal)
                || !string.Equals(channel.Topic, topic, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("PUBSUB_BINDING_MISMATCH");
            }
        }

        if (declarative || topic is null)
        {
            return;
        }

        RouteEndpoint[] endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(static source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .ToArray();
        Validate(endpoints, pubSub, topic, app.Services.GetRequiredService<ParameterPolicyFactory>());
        if (binding.Channel is not null)
        {
            binding.Callback = FindRoutes(endpoints, "events/ingest", HttpMethods.Post)[0];
        }
    }

    /// <summary>Checks the materialized endpoint model for the exact discovery and delivery contract.</summary>
    internal static void Validate(RouteEndpoint[] endpoints, string pubSub, string topic, ParameterPolicyFactory policies)
    {
        const string discovery = "dapr/subscribe";
        const string delivery = "events/ingest";

        RouteEndpoint[] discoveryEndpoints = FindRoutes(endpoints, discovery, HttpMethods.Get);
        if (discoveryEndpoints.Length != 1
            || !HasUnconditionalRoute(discoveryEndpoints[0], discovery, HttpMethods.Get)
            || !discoveryEndpoints[0].Metadata.Contains(DiscoveryEndpointMarker))
        {
            throw SubscriptionError(pubSub, topic, $"expected exactly one GET /{discovery} endpoint mapped by Dapr, found {discoveryEndpoints.Length} candidate(s)");
        }

        RouteEndpoint[] deliveryEndpoints = FindRoutes(endpoints, delivery, HttpMethods.Post);
        if (deliveryEndpoints.Length != 1
            || !HasUnconditionalRoute(deliveryEndpoints[0], delivery, HttpMethods.Post)
            || deliveryEndpoints[0].Metadata.GetMetadata<ControllerActionDescriptor>() is not { } action
            || action.ControllerTypeInfo.AsType() != typeof(EventIngestionController)
            || action.MethodInfo != typeof(EventIngestionController).GetMethod(nameof(EventIngestionController.OnEvent), [typeof(CancellationToken)]))
        {
            throw SubscriptionError(pubSub, topic, $"expected exactly one POST /{delivery} endpoint for {nameof(EventIngestionController)}.{nameof(EventIngestionController.OnEvent)}, found {deliveryEndpoints.Length} candidate(s)");
        }

        RefuseShadow(endpoints, discoveryEndpoints[0], discovery, HttpMethods.Get, pubSub, topic, policies);
        RefuseShadow(endpoints, deliveryEndpoints[0], delivery, HttpMethods.Post, pubSub, topic, policies);

        IReadOnlyList<ITopicMetadata> bindings = deliveryEndpoints[0].Metadata.GetOrderedMetadata<ITopicMetadata>();
        if (bindings.Count != 1 || !MatchesBinding(bindings[0], pubSub, topic) || !string.IsNullOrEmpty(bindings[0].Match))
        {
            throw SubscriptionError(pubSub, topic, $"POST /{delivery} must carry exactly one matching, unconditional Dapr topic binding");
        }

        if (deliveryEndpoints[0].Metadata.GetOrderedMetadata<IBulkSubscribeMetadata>()
            .Any(binding => string.Equals(binding.TopicName, topic, StringComparison.Ordinal)))
        {
            throw SubscriptionError(pubSub, topic, $"POST /{delivery} requires single-event delivery, not Dapr bulk subscription metadata");
        }

        // Dapr groups metadata by (pub/sub component, topic) across all route endpoints. A second
        // binding can replace the default route or introduce a rule that diverts matching events.
        if (endpoints.Where(endpoint => endpoint != deliveryEndpoints[0])
            .SelectMany(static endpoint => endpoint.Metadata.GetOrderedMetadata<ITopicMetadata>())
            .Any(binding => MatchesBinding(binding, pubSub, topic)))
        {
            throw SubscriptionError(pubSub, topic, $"another endpoint also binds the topic intended for POST /{delivery}");
        }
    }

    private static RouteEndpoint[] FindRoutes(IEnumerable<RouteEndpoint> endpoints, string path, string method)
        => endpoints.Where(endpoint => string.Equals(GetLiteral(endpoint.RoutePattern), path, StringComparison.OrdinalIgnoreCase)
            && CanMatchMethod(endpoint, method)).ToArray();

    private static bool HasUnconditionalRoute(RouteEndpoint endpoint, string path, string method)
        => string.Equals(GetLiteral(endpoint.RoutePattern), path, StringComparison.Ordinal)
            && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
            && endpoint.Metadata.GetMetadata<IHostMetadata>() is not { Hosts.Count: > 0 }
            && endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is { HttpMethods.Count: 1 } metadata
            && string.Equals(metadata.HttpMethods[0], method, StringComparison.OrdinalIgnoreCase);

    private static bool CanMatchMethod(RouteEndpoint endpoint, string method)
        => endpoint.Metadata.GetMetadata<ISuppressMatchingMetadata>()?.SuppressMatching != true
            && (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is not { HttpMethods.Count: > 0 } methods
                || methods.HttpMethods.Contains(method, StringComparer.OrdinalIgnoreCase));

    private static string? GetLiteral(RoutePattern pattern)
        => pattern.PathSegments.All(static segment => segment.Parts is [RoutePatternLiteralPart])
            ? string.Join('/', pattern.PathSegments.Select(static segment => ((RoutePatternLiteralPart)segment.Parts[0]).Content))
            : null;

    private static void RefuseShadow(
        RouteEndpoint[] endpoints, RouteEndpoint intended, string path, string method, string pubSub, string topic, ParameterPolicyFactory policies)
    {
        // Normal routing compares Order before path precedence. Inspect only candidates that could
        // beat the exact route, then evaluate the template and its inbound parameter constraints.
        foreach (RouteEndpoint candidate in endpoints)
        {
            if (candidate == intended || !CanMatchMethod(candidate, method)
                || candidate.Order > intended.Order
                || (candidate.Order == intended.Order && candidate.RoutePattern.InboundPrecedence > intended.RoutePattern.InboundPrecedence)
                || candidate.RoutePattern.RawText is not { } template)
            {
                continue;
            }

            var matcher = new TemplateMatcher(TemplateParser.Parse(template), new RouteValueDictionary(candidate.RoutePattern.Defaults));
            var values = new RouteValueDictionary();
            if (!matcher.TryMatch("/" + path, values))
            {
                continue;
            }

            var context = new DefaultHttpContext();
            context.Request.Method = method;
            context.Request.Path = "/" + path;
            if (candidate.RoutePattern.Parameters.All(parameter =>
                (parameter.IsOptional && !values.ContainsKey(parameter.Name))
                || parameter.ParameterPolicies.All(policy => policies.Create(parameter, policy) is not IRouteConstraint constraint
                    || constraint.Match(context, null, parameter.Name, values, RouteDirection.IncomingRequest))))
            {
                throw SubscriptionError(pubSub, topic, $"route '{template}' can shadow {method} /{path}");
            }
        }
    }

    private static bool MatchesBinding(ITopicMetadata binding, string pubSub, string topic)
        => string.Equals(binding.PubsubName, pubSub, StringComparison.Ordinal)
            && string.Equals(binding.Name, topic, StringComparison.Ordinal);

    private static InvalidOperationException SubscriptionError(string pubSub, string topic, string reason)
        => new($"Invalid Memories programmatic Dapr subscription (component '{pubSub}', topic '{topic}'): {reason}.");
}
