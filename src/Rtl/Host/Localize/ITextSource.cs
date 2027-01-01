namespace Aow.Rtl.Localize;

/// <summary>Reads the text files of a language. The game installs it, because this project does not know the file format.</summary>
public interface ITextSource
{
    /// <summary>Reads every file of the language. A file that is broken is left out and never throws.</summary>
    /// <param name="tag">The language, such as <c>de</c> or <c>pt-BR</c>.</param>
    /// <param name="folder">The folder with one folder for each language.</param>
    TextFiles Read(string tag, string folder);
}
