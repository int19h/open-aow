using System.Text;
using Aow.Formats;
using Aow.Rtl.Host;

namespace Aow.ModTool;

/// <summary>aowmod, the tool for the language files (texts.md section 11). Exit codes: 0 success, 1 mistakes in the checked files, 2 error.</summary>
public static class Program
{
    public const int Success = 0;
    public const int Mistakes = 1;
    public const int Error = 2;

    /// <summary>The option without a value: a check writes every line.</summary>
    internal const string All = "--all";

    /// <summary>The option without a value: the export has the texts of the maps that the player added to the game.</summary>
    internal const string AddedMaps = "--added-maps";

    private const string Help = """
        aowmod works on the files of a language of the game. No command changes a file that exists.

        aowmod text export --game <game folder> --out <new folder> [--language <tag>] [--added-maps]
            Writes files with every text of your game, ready for your translations.
        aowmod text merge --old <language folder> --new <export> --out <new folder>
            Moves your translations into a new export, for example after an update of the game.
        aowmod text check <language folder> [--game <game folder>] [--all]
            Lists the mistakes in your files, and with the game also what is missing or too long.
        aowmod text publish --in <language folder> --out <new folder>
            Writes the files that you can pass on. They hold your translations and no text of the original game.
        aowmod text open --in <published folder> --game <game folder> --out <new folder>
            Makes files with the English texts again from files that somebody passed on.
        aowmod text pseudo --game <game folder> --out <new folder> [--added-maps]
            Writes a test language that shows which texts of the game can be translated.

        --language is the short name of the language, such as nl or pt-BR.
        --added-maps takes the texts of maps that you added to the game too.
        --all writes every line of a long list.
        """;

    public static int Main(string[] arguments)
    {
        ProcessSafety.Initialize();

        // The code page of a console on Windows does not have the letters of many languages.
        Encoding encoding = Console.OutputEncoding;
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            return Run(arguments, output: Console.Out, errors: Console.Error);
        }
        finally
        {
            Console.OutputEncoding = encoding;
        }
    }

    public static int Run(string[] arguments, TextWriter output, TextWriter errors)
    {
        try
        {
            if (arguments is ["help", ..] || arguments.Any(static argument => argument is "--help" or "-h"))
            {
                output.WriteLine(Help);
                return Success;
            }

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
                case "check":
                    // The folder stands alone, because the command reads only one.
                    return rest is [{ } folder, .. { } options] && !folder.StartsWith('-')
                        ? commands.Check(folder, options: Options.Parse(options, "--game", All)) ? Success : Mistakes
                        : throw new UsageException("The folder of the language is missing.");
                case "pseudo":
                    commands.Pseudo(Options.Parse(rest, "--game", "--out", AddedMaps));
                    break;
                default:
                    throw new UsageException($"Unknown command \"{command}\".");
            }

            return Success;
        }
        catch (UsageException error)
        {
            errors.WriteLine(error.Message);
            errors.WriteLine("\"aowmod --help\" lists the commands.");
            return Error;
        }
        catch (ConversionException error)
        {
            FormatDiagnostic diagnostic = error.Diagnostic;
            errors.WriteLine(diagnostic.Span.IsKnown ? $"The file {diagnostic.File} has an error in line {diagnostic.Span.Line}. {diagnostic.Message}" : diagnostic.ToString());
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

            if (name is Program.AddedMaps or Program.All)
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
