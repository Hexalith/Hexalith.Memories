// <copyright file="ObservationMinuteBucketsTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests;

using Hexalith.Memories.EventStore;

using Shouldly;

public sealed class ObservationMinuteBucketsTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(20_000).AddSeconds(30);

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(24)]
    public void CountInWindow_IncludesCurrentPartialMinuteButNotOldestPartialMinute(int windowHours)
    {
        TimeSpan window = TimeSpan.FromHours(windowHours);
        DateTimeOffset start = Now - window;
        Dictionary<long, long> counts = ObservationMinuteBuckets.Record(null, start, Now);
        // The minute containing the exact cutoff timestamp is not counted, even near its end.
        counts = ObservationMinuteBuckets.Record(counts, start.AddSeconds(29), Now);
        // The next whole minute is the first open counting bucket.
        counts = ObservationMinuteBuckets.Record(counts, start.AddSeconds(30), Now);
        counts = ObservationMinuteBuckets.Record(counts, Now, Now);

        ObservationMinuteBuckets.CountInWindow(counts, window, Now).ShouldBe(2L);
        ObservationMinuteBuckets.CountInWindow(counts, window, Now.AddSeconds(30)).ShouldBe(1L);
    }

    [Fact]
    public void Record_OutOfOrderAndSubMinuteObservationsAddToSameBucket()
    {
        Dictionary<long, long> original = ObservationMinuteBuckets.Record(null, Now, Now);
        Dictionary<long, long> updated = ObservationMinuteBuckets.Record(original, Now.AddSeconds(-1), Now);
        updated = ObservationMinuteBuckets.Record(updated, Now.AddHours(-2), Now);

        original.Values.ShouldBe([1L]);
        updated.Count.ShouldBe(2);
        ObservationMinuteBuckets.CountInWindow(updated, TimeSpan.FromHours(1), Now).ShouldBe(2L);
        ObservationMinuteBuckets.CountInWindow(updated, TimeSpan.FromHours(24), Now).ShouldBe(3L);
    }

    [Fact]
    public void CountInWindow_FractionalMinuteCutoffCannotIncludeAnEarlierOccurrence()
    {
        DateTimeOffset now = Now.AddSeconds(15);
        Dictionary<long, long> buckets = ObservationMinuteBuckets.Record(null, now.AddSeconds(-105), now);
        buckets = ObservationMinuteBuckets.Record(buckets, now, now);

        ObservationMinuteBuckets.CountInWindow(buckets, TimeSpan.FromSeconds(90), now).ShouldBe(1L);
    }

    [Fact]
    public void Record_CleansExpiredAndFutureBucketsAndKeepsBoundedHistory()
    {
        long currentMinute = Now.ToUnixTimeSeconds() / 60;
        Dictionary<long, long> previous = Enumerable.Range(0, 3_000)
            .ToDictionary(offset => currentMinute + 20 - offset, _ => 1L);

        Dictionary<long, long> updated = ObservationMinuteBuckets.Record(previous, Now, Now);

        updated.Count.ShouldBe(1_440);
        updated.Keys.Max().ShouldBe(currentMinute);
        updated.Keys.Min().ShouldBe(currentMinute - 1_439);
        updated[currentMinute].ShouldBe(2L);
        previous.Count.ShouldBe(3_000);
    }

    [Fact]
    public void IsRecordable_RejectsBothSidesOfSupportedTimeRange()
    {
        ObservationMinuteBuckets.IsRecordable(Now.AddTicks(1), Now).ShouldBeFalse();
        ObservationMinuteBuckets.IsRecordable(Now.AddHours(-24).AddTicks(-1), Now).ShouldBeFalse();
        ObservationMinuteBuckets.IsRecordable(Now.AddHours(-24), Now).ShouldBeTrue();
        ObservationMinuteBuckets.IsRecordable(Now, Now).ShouldBeTrue();
    }

    [Fact]
    public void CountInWindow_DoesNotUseUnclockedHistoryOrOverflowOnSaturatedData()
    {
        long currentMinute = Now.ToUnixTimeSeconds() / 60;
        Dictionary<long, long> history = new()
        {
            [currentMinute] = long.MaxValue,
            [currentMinute - 1] = 5,
            [currentMinute + 1] = long.MaxValue,
            [currentMinute - 5] = -9,
        };

        ObservationMinuteBuckets.Record(history, Now, Now)[currentMinute].ShouldBe(long.MaxValue);
        ObservationMinuteBuckets.CountInWindow(history, TimeSpan.FromHours(1), Now).ShouldBe(long.MaxValue);
        ObservationMinuteBuckets.CountInWindow(null, TimeSpan.FromHours(1), Now).ShouldBe(0L);
    }
}
