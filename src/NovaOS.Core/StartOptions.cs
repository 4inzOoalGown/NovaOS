namespace NovaOS.Core;

public enum StartCommand { Run, Exit, Reset }

// Startparameter von NovaOS.exe
public sealed record StartOptions(StartCommand Command, bool SafeMode, bool NoGlass, string? Page, string? Unknown)
{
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
                "--safe" => options with { SafeMode = true },
                "--no-glass" => options with { NoGlass = true },
                "--settings" => options with { Page = value ?? "appearance" },
                _ => options with { Unknown = options.Unknown ?? argument },
            };
        }
        return options;
    }
}
