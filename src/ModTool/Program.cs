using Aow.Formats;
using Aow.Rtl.Host;

namespace Aow.ModTool;

/// <summary>aowmod, the tool for the language files (texts.md section 11). Exit codes: 0 success, 2 error.</summary>
public static class Program
{
    public const int Success = 0;
    public const int Error = 2;

    /// <summary>The option without a value: the export has the texts of the maps that the player added to the game.</summary>
    internal const string AddedMaps = "--added-maps";

    public static int Main(string[] arguments)
    {
        ProcessSafety.Initialize();
        return Run(arguments, output: Console.Out, errors: Console.Error);
    }

    public static int Run(string[] arguments, TextWriter output, TextWriter errors)
    {
        try
        {
            if (arguments is not ["text", { } command, .. { } rest])
            {
                throw new UsageException("Expected the word text and a command.");
            }

            TextCommands commands = new(output);
            switch (command)
            {
                case "export":
                    commands.Export(Options.Parse(rest, "--game", "--out", "--language", AddedMaps));
                    break;
                case "merge":
                    commands.Merge(Options.Parse(rest, "--old", "--new", "--out"));
                    break;
                case "publish":
                    commands.Publish(Options.Parse(rest, "--in", "--out"));
                    break;
                case "open":
                    commands.Open(Options.Parse(rest, "--in", "--game", "--out"));
                    break;
                default:
                    throw new UsageException($"Unknown command \"{command}\".");
            }

            return Success;
        }
        catch (UsageException error)
        {
            errors.WriteLine(error.Message);
            errors.WriteLine("""
                Usage:
                  aowmod text export --game <game folder> --out <folder> [--language <tag>] [--added-maps]
                  aowmod text merge --old <language folder> --new <export> --out <folder>
                  aowmod text publish --in <language folder> --out <folder>
                  aowmod text open --in <published folder> --game <game folder> --out <folder>
                The output folder is new or empty. No command changes a file that exists.
                """);
            return Error;
        }
        catch (ConversionException error)
        {
            errors.WriteLine(error.Diagnostic.ToString());
            return Error;
        }
        catch (Exception error) when (error is ToolException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            errors.WriteLine(error.Message);
            return Error;
        }
    }
}

internal sealed class UsageException(string message) : Exception(message);

/// <summary>The options of one command.</summary>
internal sealed class Options
{
    private readonly Dictionary<string, string> _values = [];

    public static Options Parse(string[] arguments, params ReadOnlySpan<string> names)
    {
        Options options = new();
        for (int i = 0; i < arguments.Length; i++)
        {
            string name = arguments[i];
            if (!names.Contains(name))
            {
                throw new UsageException($"Unknown option {name}.");
            }

            if (name == Program.AddedMaps)
            {
                options._values[name] = "";
            }
            else if (++i == arguments.Length || !options._values.TryAdd(name, value: arguments[i]))
            {
                throw new UsageException($"{name} needs one value.");
            }
        }

        return options;
    }

    public string this[string name] => Find(name) ?? throw new UsageException($"{name} is missing.");

    public bool Has(string name) => _values.ContainsKey(name);

    public string? Find(string name) => _values.GetValueOrDefault(name);
}
