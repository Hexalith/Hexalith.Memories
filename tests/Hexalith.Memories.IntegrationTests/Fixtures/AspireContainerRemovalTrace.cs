// <copyright file="AspireContainerRemovalTrace.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

/// <summary>Records bounded, fixture-owned Docker event evidence for an AppHost recovery attempt.</summary>
internal sealed class AspireContainerRemovalTrace : IAsyncDisposable
{
    /// <summary>Docker label containing the Aspire controller process ID.</summary>
    internal const string CreatorPidLabel = "com.microsoft.developer.usvc-dev.creatorProcessId";

    /// <summary>Docker label containing the Aspire controller start identity.</summary>
    internal const string CreatorStartLabel = "com.microsoft.developer.usvc-dev.creatorProcessStartTime";

    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(5);
    private const int EventLimit = 32;
    private readonly SortedSet<string> _events = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _stop = new();
    private Task<string?>? _reader;
    private string _lookupFailure = "the fixture volume did not identify one DCP creator";
    private int _creatorPid;
    private string? _creatorStart;
    private DateTime? _processStart;
    private DateTimeOffset _startedAt;
    private CancellationTokenRegistration _stoppingRegistration;
    private long _stoppingAtUnixMilliseconds;

    /// <summary>Anchors the trace to the DCP identity of the topology's unique FalkorDB volume.</summary>
    /// <param name="volume">The fixture-owned volume name.</param>
    /// <param name="applicationStopping">The observed AppHost stopping signal.</param>
    /// <returns>An active or unavailable trace. The caller owns its lifetime.</returns>
    internal static async Task<AspireContainerRemovalTrace> StartAsync(string volume, CancellationToken applicationStopping)
    {
        var trace = new AspireContainerRemovalTrace { _startedAt = DateTimeOffset.UtcNow };
        trace._stoppingRegistration = applicationStopping.Register(static state =>
        {
            var owner = (AspireContainerRemovalTrace)state!;
            Interlocked.Exchange(ref owner._stoppingAtUnixMilliseconds, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        }, trace);
        using var lookupDeadline = new CancellationTokenSource(CommandTimeout);
        List<string> creators = new(2);
        string? lookupFailure = await ReadDockerLinesAsync(
            ["ps", "--all", "--filter", $"volume={volume}", "--format",
                "{{.Label \"" + CreatorPidLabel + "\"}}\t{{.Label \"" + CreatorStartLabel + "\"}}"],
            line =>
            {
                if (creators.Count < 2)
                {
                    creators.Add(line);
                }
            },
            lookupDeadline.Token).ConfigureAwait(false);

        if (lookupFailure is null && creators.Count == 1 &&
            creators[0].Split('\t') is [var pid, var start] &&
            int.TryParse(pid, NumberStyles.None, CultureInfo.InvariantCulture, out int creatorPid) &&
            creatorPid > 0 &&
            start.Length <= 40 &&
            start.All(character => char.IsAsciiDigit(character) || character is 'T' or 'Z' or '-' or '+' or ':' or '.') &&
            DateTimeOffset.TryParse(start, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            trace._creatorPid = creatorPid;
            trace._creatorStart = start;
            trace._processStart = GetControllerStart(creatorPid);
            trace._reader = trace.ReadEventsAsync(until: null, trace._stop.Token);
        }
        else if (lookupFailure is not null)
        {
            trace._lookupFailure = lookupFailure;
        }

        return trace;
    }

    /// <summary>Formats an allowlisted timeline and the status of the originally observed controller.</summary>
    /// <returns>Diagnostic text suitable for ordinary test output.</returns>
    internal async Task<string> DescribeAsync()
    {
        if (_reader is null)
        {
            return $"AppHost Docker removal trace unavailable ({_lookupFailure}).";
        }

        // The daemon may already have recorded an event that the streaming reader has not consumed.
        using var snapshotDeadline = new CancellationTokenSource(CommandTimeout);
        string? snapshotFailure = await ReadEventsAsync(DateTimeOffset.UtcNow, snapshotDeadline.Token).ConfigureAwait(false);
        string controller = !_processStart.HasValue ? "unverified" :
            GetControllerStart(_creatorPid) == _processStart ? "running" : "exited or replaced";
        long stoppingAt = Interlocked.Read(ref _stoppingAtUnixMilliseconds);
        string phase = stoppingAt == 0 ? "active" :
            FormattableString.Invariant($"stopping since {DateTimeOffset.FromUnixTimeMilliseconds(stoppingAt):O}");
        string capture = _reader.IsCompleted ? await _reader.ConfigureAwait(false) ?? "ended" : "collecting";
        string snapshot = snapshotFailure ?? "read";
        lock (_events)
        {
            string events = _events.Count == 0 ? "No removal events captured." : string.Join(Environment.NewLine, _events);
            return FormattableString.Invariant(
                $"AppHost Docker removal trace since {_startedAt:O}; DCP creator {_creatorPid}/{_creatorStart} ({controller} at report time); fixture {phase} at report time; stream {capture}; recent history {snapshot}. Docker event times are Unix nanoseconds.{Environment.NewLine}{events}");
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stoppingRegistration.DisposeAsync().ConfigureAwait(false);
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_reader is not null)
        {
            _ = await _reader.ConfigureAwait(false);
        }

        _stop.Dispose();
    }

    private Task<string?> ReadEventsAsync(DateTimeOffset? until, CancellationToken cancellationToken)
    {
        List<string> arguments =
        [
            "events", "--since", _startedAt.ToString("O", CultureInfo.InvariantCulture), "--filter", "type=container",
            "--filter", $"label={CreatorPidLabel}={_creatorPid.ToString(CultureInfo.InvariantCulture)}",
            "--filter", $"label={CreatorStartLabel}={_creatorStart}",
            "--filter", "event=kill", "--filter", "event=die", "--filter", "event=stop", "--filter", "event=destroy",
            "--format", "{{.TimeNano}}\t{{.Action}}\t{{.Actor.Attributes.name}}\t{{.Actor.ID}}\t" +
                "{{index .Actor.Attributes \"" + CreatorPidLabel + "\"}}\t" +
                "{{index .Actor.Attributes \"" + CreatorStartLabel + "\"}}",
        ];
        if (until is { } cutoff)
        {
            arguments.Add("--until");
            arguments.Add(cutoff.ToString("O", CultureInfo.InvariantCulture));
        }

        return ReadDockerLinesAsync(arguments, Record, cancellationToken);
    }

    private void Record(string line)
    {
        if (line.Split('\t') is not [var timestamp, var action, var name, var id, var pid, var start] ||
            pid != _creatorPid.ToString(CultureInfo.InvariantCulture) || start != _creatorStart ||
            !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out long timeNano) ||
            timeNano <= 0 ||
            action is not ("kill" or "die" or "stop" or "destroy") ||
            name.Length is < 1 or > 128 ||
            !name.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.') ||
            id.Length != 64 || !id.All(char.IsAsciiHexDigit))
        {
            return;
        }

        lock (_events)
        {
            if (_events.Add(FormattableString.Invariant($"{timeNano:D19} {action} {name} {id}")) && _events.Count > EventLimit)
            {
                _ = _events.Remove(_events.Min!);
            }
        }
    }

    private static DateTime? GetControllerStart(int pid)
    {
        try
        {
            using Process controller = Process.GetProcessById(pid);
            return string.Equals(controller.ProcessName, "dcp", StringComparison.OrdinalIgnoreCase) && !controller.HasExited
                ? controller.StartTime.ToUniversalTime()
                : null;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    private static async Task<string?> ReadDockerLinesAsync(
        IReadOnlyList<string> arguments,
        Action<string> observe,
        CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("docker")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            },
        };
        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        try
        {
            if (!process.Start())
            {
                return "Docker CLI did not start";
            }

            Task stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null, cancellationToken);
            try
            {
                while (await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
                {
                    observe(line);
                }

                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                return process.ExitCode == 0 ? null : FormattableString.Invariant($"Docker CLI exited with code {process.ExitCode}");
            }
            finally
            {
                if (!process.HasExited)
                {
                    try
                    {
                        process.Kill();
                    }
                    catch (InvalidOperationException) when (process.HasExited)
                    {
                        // The client exited between the state check and Kill.
                    }
                }

                await process.WaitForExitAsync().WaitAsync(CommandTimeout).ConfigureAwait(false);
                await stderr.WaitAsync(CommandTimeout).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or TimeoutException)
        {
            return "Docker command timed out or was stopped";
        }
        catch (Win32Exception)
        {
            return "Docker CLI unavailable";
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            return "Docker output unavailable";
        }
    }
}
