// SttCommand.cs - Base of every stt_ console command. The commands exist only while KydlTools is loaded ...

using KydlCore.Common;

namespace SteveTheTroll.Testing.Commands;

/// <summary>
///     Base of every stt_ console command. The commands exist only while KydlTools is loaded (Plugin.Awake), so there
///     is no unlock word.
/// </summary>
internal abstract class SttCommand : KyCommand
{
    public sealed override void Run(string[] args)
    {
        Execute(args);
    }

    protected abstract void Execute(string[] args);

    /// One line in the game's console.
    protected static void Say(string line)
    {
        Console.instance.Print(line);
        ModLog.Verbose($"SttCommand.Say: {line}");
    }
}
