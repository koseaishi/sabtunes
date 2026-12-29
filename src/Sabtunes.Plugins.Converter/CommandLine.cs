namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Writes a command as it is typed into a command prompt.
/// </summary>
internal static class CommandLine
{
    // Besides spaces, what the Command Prompt or PowerShell would take for something of their own.
    private const string SpecialCharacters = "&()[]{}^=;!'+,~|<>@#%\u2018\u2019\u201A\u201B" + SpecialInDoubleQuotes;

    // PowerShell looks for these between double quotes too, and takes curly quotes for straight ones.
    private const string SpecialInDoubleQuotes = "$`\u201C\u201D\u201E";

    private const string SingleQuotes = "'\u2018\u2019\u201A\u201B";

    /// <summary>Puts a program and its arguments in one line.</summary>
    /// <param name="program">The program's name.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns>The line, with quotes where they are needed.</returns>
    public static string Format(string program, IEnumerable<string> arguments) =>
        string.Join(' ', arguments.Select(Quote).Prepend(program));

    // Double quotes suit both shells. Where they would not keep a name whole in PowerShell, it is quoted for that one alone.
    private static string Quote(string argument)
    {
        if (argument.Any(SpecialInDoubleQuotes.Contains))
        {
            return $"'{string.Concat(argument.Select(DoubleSingleQuote))}'";
        }

        // File names cannot hold a straight double quote themselves.
        return argument.Any(character => char.IsWhiteSpace(character) || SpecialCharacters.Contains(character)) ? $"\"{argument}\"" : argument;
    }

    private static string DoubleSingleQuote(char character) => new(character, SingleQuotes.Contains(character) ? 2 : 1);
}
