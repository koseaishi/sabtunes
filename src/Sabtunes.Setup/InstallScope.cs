namespace Sabtunes.Setup;

/// <summary>
/// Who can use the installed app.
/// </summary>
public enum InstallScope
{
    /// <summary>The user who installs it. Needs no administrator rights.</summary>
    CurrentUser,

    /// <summary>Everyone on the computer. Needs administrator rights.</summary>
    Everyone,
}
