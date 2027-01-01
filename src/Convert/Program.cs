using System.Text.Json;
using Aow.Formats;
using Aow.Rtl.Host;

namespace Aow.Convert;

/// <summary>
/// aowconv (own-formats.md 3.2). Exit codes: 0 complete success, 1 comparison difference,
/// 2 error, 3 successful explicit lossy conversion. Errors outrank differences, which outrank
/// losses.
/// </summary>
public static class Program
{
    public const int Success = 0;
    public const int Difference = 1;
    public const int Error = 2;
    public const int Lossy = 3;

    public static int Main(string[] arguments)
    {
        ProcessSafety.Initialize();
        return Run(arguments, output: Console.Out, errors: Console.Error);
    }

    // The built-in unit mappings register in Aow.Game's module initializer (own-formats.md 3.1).
    // Every conversion runs it first, so a mapped class never converts without its mapping.
    static Program() => System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(typeof(Game.Saves.FormatMapping).Module.ModuleHandle);

    public static int Run(string[] arguments, TextWriter output, TextWriter errors)
    {
        try
        {
            Options options = Options.Parse(arguments);
            return options.Command switch
            {
                "to-own" => Commands.ToOwn(options, output, errors),
                "to-original" => Commands.ToOriginal(options, output, errors),
                "normalize" => Commands.Normalize(options, output, errors),
                "compress" => Commands.Compress(options, output, errors),
                "decompress" => Commands.Decompress(options, output, errors),
                "check" => new Checker(output, errors).Run(options),
                "info" => Commands.Info(options, output, errors),
                _ => Usage(errors, message: $"Unknown command \"{options.Command}\"."),
            };
        }
        catch (UsageException error)
        {
            return Usage(errors, error.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            errors.WriteLine($"{Codes.Output}: {error.Message}");
            return Error;
        }
    }

    private static int Usage(TextWriter errors, string message)
    {
        errors.WriteLine(message);
        errors.WriteLine("""
            Usage:
              aowconv to-own <in> <out> [--kind <kind>] [--profile <profile>] [--overwrite]
              aowconv to-original <in> <out> [--allow-lossy] [--overwrite]
              aowconv to-own --dir <in> --out <dir> [--profiles <manifest>] [--overwrite]
              aowconv to-original --dir <in> --out <dir> [--allow-lossy] [--overwrite]
              aowconv normalize <in> <out> [--overwrite]
              aowconv compress <in> <out> [--overwrite]
              aowconv decompress <in> <out> [--overwrite]
              aowconv check <file or directory>... [--expect <census.json>]
              aowconv info <file> [--kind <kind>] [--profile <profile>]
            """);
        return Error;
    }
}

public sealed class UsageException(string message) : Exception(message);

/// <summary>The parsed command line.</summary>
public sealed class Options
{
    public string Command { get; private init; } = "";
    public List<string> Positional { get; } = [];
    public string? Kind { get; private set; }
    public string? Profile { get; private set; }
    public bool Overwrite { get; private set; }
    public bool AllowLossy { get; private set; }
    public string? Directory { get; private set; }
    public string? Out { get; private set; }
    public string? Profiles { get; private set; }
    public string? Expect { get; private set; }

    public static Options Parse(string[] arguments)
    {
        if (arguments.Length == 0)
        {
            throw new UsageException("No command.");
        }

        Options options = new() { Command = arguments[0] };
        for (int argumentIndex = 1; argumentIndex < arguments.Length; argumentIndex++)
        {
            string argument = arguments[argumentIndex];
            string Value() => argumentIndex + 1 < arguments.Length ? arguments[++argumentIndex] : throw new UsageException($"{argument} needs a value.");
            switch (argument)
            {
                case "--kind": options.Kind = Value(); break;
                case "--profile": options.Profile = Value(); break;
                case "--overwrite": options.Overwrite = true; break;
                case "--allow-lossy": options.AllowLossy = true; break;
                case "--dir": options.Directory = Value(); break;
                case "--out": options.Out = Value(); break;
                case "--profiles": options.Profiles = Value(); break;
                case "--expect": options.Expect = Value(); break;
                default:
                    if (argument.StartsWith("--", comparisonType: StringComparison.Ordinal))
                    {
                        throw new UsageException($"Unknown option {argument}.");
                    }

                    options.Positional.Add(argument);
                    break;
            }
        }
        return options;
    }
}
