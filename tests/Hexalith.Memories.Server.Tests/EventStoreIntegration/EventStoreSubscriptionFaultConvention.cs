// <copyright file="EventStoreSubscriptionFaultConvention.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

using Dapr;
using Dapr.AspNetCore;

using Hexalith.Memories.EventStore;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Routing;

/// <summary>Corrupts the metadata MVC will materialize on the real event endpoint.</summary>
/// <param name="fault">The drift to introduce after the controller is discovered.</param>
internal sealed class EventStoreSubscriptionFaultConvention(string fault) : IApplicationModelConvention
{
    /// <inheritdoc/>
    public void Apply(ApplicationModel application)
    {
        ControllerModel controller = application.Controllers.Single(candidate => candidate.ControllerType.AsType() == typeof(EventIngestionController));
        ActionModel action = controller.Actions.Single(candidate => candidate.ActionMethod.Name == nameof(EventIngestionController.OnEvent));
        if (fault == "missing-action")
        {
            controller.Actions.Remove(action);
            return;
        }

        SelectorModel selector = action.Selectors.Single();
        if (fault is "duplicate-discovery" or "competing-topic")
        {
            var alias = new SelectorModel(selector)
            {
                AttributeRouteModel = new AttributeRouteModel(new RouteAttribute(
                    fault == "duplicate-discovery" ? "/dapr/subscribe" : "/other/event-delivery")),
            };
            if (fault == "duplicate-discovery")
            {
                alias.ActionConstraints.Remove(alias.ActionConstraints.Single(constraint => constraint is HttpMethodActionConstraint));
                alias.ActionConstraints.Add(new HttpMethodActionConstraint([HttpMethods.Get]));
                alias.EndpointMetadata.Remove(alias.EndpointMetadata.Single(item => item is IHttpMethodMetadata));
                alias.EndpointMetadata.Add(new HttpMethodMetadata([HttpMethods.Get]));
            }

            action.Selectors.Add(alias);
            return;
        }

        IList<object> metadata = selector.EndpointMetadata;
        object original = metadata.Single(item => item is ITopicMetadata);
        metadata.Remove(original);
        switch (fault)
        {
            case "missing-topic":
                break;
            case "wrong-topic":
                metadata.Add(new TopicAttribute("pubsub", "other-events"));
                break;
            case "wrong-component":
                metadata.Add(new TopicAttribute("other-component", "test-events"));
                break;
            case "conditional-topic":
                metadata.Add(new TopicAttribute("pubsub", "test-events", "event.type == 'other'", 1));
                break;
            case "ambiguous-topic":
                metadata.Add(original);
                metadata.Add(new TopicAttribute("pubsub", "test-events"));
                break;
            case "bulk":
                metadata.Add(original);
                metadata.Add(new BulkSubscribeAttribute("test-events"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(fault), fault, "Unknown EventStore subscription fault.");
        }
    }
}
