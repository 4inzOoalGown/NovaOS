namespace NovaOS.Core;

public enum StartCommand { Run, Exit, Reset, Undo, Policies, RestorePoint, Check }

// Startparameter von NovaOS.exe
public sealed record StartOptions(StartCommand Command, bool SafeMode, bool NoGlass, string? Page, string? Unknown, string? Values = null, int? After = null, bool Quiet = false)
{
    public const string PoliciesName = "--policies", RestorePointName = "--restore-point", AfterName = "--after", CheckName = "--check", SafeName = "--safe";

    public static StartOptions Parse(IEnumerable<string> arguments)
    {
        var options = new StartOptions(StartCommand.Run, false, false, null, null);
        foreach (var argument in arguments)
        {
            var (name, value) = argument.Split('=', 2) is [var left, var right] ? (left, right) : (argument, null);
            options = name.ToLowerInvariant() switch
            {
                "--exit" => options with { Command = StartCommand.Exit },
                "--reset" => options with { Command = StartCommand.Reset },
                "--undo" => options with { Command = StartCommand.Undo },
                PoliciesName => options with { Command = StartCommand.Policies, Values = value },
                RestorePointName => options with { Command = StartCommand.RestorePoint },
                CheckName => options with { Command = StartCommand.Check, Quiet = value == "quiet" },
                AfterName => options with { After = int.TryParse(value, out var process) ? process : 0 },
                SafeName => options with { SafeMode = true },
                "--no-glass" => options with { NoGlass = true },
                "--settings" => options with { Page = value ?? "appearance" },
                _ => options with { Unknown = options.Unknown ?? argument },
            };
        }
        return options;
    }
}
