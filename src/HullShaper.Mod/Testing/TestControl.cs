using System;
using System.Collections.Generic;
using System.Linq;
using BrilliantSkies.Core.Logger;

namespace HullShaper.Mod.Testing;

/// <summary>Step of a command, which runs once a frame until it replies.</summary>
internal delegate Reply? CommandStep(IReadOnlyList<MainConstruct> constructs);

internal interface ICommandSet
{
    /// <summary>The first step of the command that the words name. Null if this set doesn't have the command.</summary>
    CommandStep? Find(string[] words);
}

/// <summary>
/// Runs the commands that test scenarios drive the game with, one at a time on the main thread. It only listens for them
/// if the launcher sets <see cref="PortVariable"/>.
/// </summary>
internal sealed class TestControl : IDisposable
{
    private const string PortVariable = "HULLSHAPER_TEST_PORT";

    private readonly TestChannel _channel;
    private readonly IReadOnlyList<ICommandSet> _commandSets;
    private (TestChannel.Command Command, CommandStep Step)? _running;

    private TestControl(TestChannel channel, IReadOnlyList<ICommandSet> commandSets)
    {
        _channel = channel;
        _commandSets = commandSets;
    }

    public int Port => _channel.Port;

    public static TestControl? StartIfRequested(BodyEditor editor, FrameSpreadWork blockWork) =>
        int.TryParse(Environment.GetEnvironmentVariable(PortVariable), out int port)
            ? new TestControl(TestChannel.Listen(port), [new VehicleCommands(), new BodyCommands(), new BuildModeCommands(editor, blockWork), new EditorCommands(editor)])
            : null;

    /// <summary>Do a step of the command in progress, or of the next one.</summary>
    public void Update(IReadOnlyList<MainConstruct> constructs)
    {
        if (_running is null && _channel.NextCommand() is { } next) _running = (next, FirstStep(next.Words));
        if (_running is not var (command, step) || ReplyFrom(step, constructs) is not { } reply) return;
        _running = null;
        command.Answer(reply);
    }

    public void Dispose() => _channel.Dispose();

    /// <summary>Step that finds its command when it first runs, so that malformed words get an error reply like any other failure.</summary>
    private CommandStep FirstStep(string[] words)
    {
        CommandStep? step = null;
        return constructs => (step ??= Find(words))(constructs);
    }

    private CommandStep Find(string[] words) =>
        _commandSets.Select(set => set.Find(words)).FirstOrDefault(step => step is not null)
        ?? (_ => Reply.Error("unknown command: " + string.Join(" ", words)));

    private static Reply? ReplyFrom(CommandStep step, IReadOnlyList<MainConstruct> constructs)
    {
        try { return step(constructs); }
        catch (Exception ex) when (ex is FormatException or ArgumentException) { return Reply.Error("malformed command: " + ex.Message); }
        // A command that throws would otherwise run again on every frame, and the scenario would wait forever.
        catch (Exception ex)
        {
            AdvLogger.LogException("[HullShaper] test command failed", ex, LogOptions.None);
            return Reply.Error($"{ex.GetType().Name}: {ex.Message} (stack trace in the game log)");
        }
    }
}
