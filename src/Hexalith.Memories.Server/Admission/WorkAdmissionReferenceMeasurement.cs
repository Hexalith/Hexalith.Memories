// <copyright file="WorkAdmissionReferenceMeasurement.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>Content-free evidence from one quota class during the disposable reference profile.</summary>
/// <param name="Kind">The product work class.</param>
/// <param name="Accepted">The number of committed reservations observed.</param>
/// <param name="Granted">The number of deployment grants observed.</param>
/// <param name="Started">The number of corresponding starts confirmed by the tenant owner.</param>
/// <param name="Released">The number of removed reservations observed.</param>
/// <param name="PeakPending">Peak deployment pending occupancy.</param>
/// <param name="PeakRunning">Peak deployment running occupancy.</param>
/// <param name="PendingAtEnd">Pending reservations at cutoff.</param>
/// <param name="GrantedNotStartedAtEnd">Deployment grants with no observed tenant start at cutoff.</param>
/// <param name="RunningAtEnd">Running reservations at cutoff.</param>
/// <param name="EligibilityIntervals">Number of observed continuous capacity-eligible intervals.</param>
/// <param name="MaxEligiblePendingMs">Longest interval of uninterrupted capacity eligibility, including open intervals.</param>
/// <param name="MaxEligibleToTenantStartMs">Longest eligible-to-start interval, including time after a deployment grant and unconfirmed starts at cutoff.</param>
/// <param name="MaxQueueToTenantStartMs">Longest time from reservation to confirmed start, even when some of it was ineligible.</param>
/// <param name="ReleasedWithoutStart">Released grants that did not have a tenant start observed.</param>
[DataContract]
public sealed record WorkAdmissionReferenceMeasurement(
    [property: DataMember] WorkKind Kind,
    [property: DataMember] int Accepted,
    [property: DataMember] int Granted,
    [property: DataMember] int Started,
    [property: DataMember] int Released,
    [property: DataMember] int PeakPending,
    [property: DataMember] int PeakRunning,
    [property: DataMember] int PendingAtEnd,
    [property: DataMember] int GrantedNotStartedAtEnd,
    [property: DataMember] int RunningAtEnd,
    [property: DataMember] int EligibilityIntervals,
    [property: DataMember] double MaxEligiblePendingMs,
    [property: DataMember] double MaxEligibleToTenantStartMs,
    [property: DataMember] double MaxQueueToTenantStartMs,
    [property: DataMember] int ReleasedWithoutStart);
