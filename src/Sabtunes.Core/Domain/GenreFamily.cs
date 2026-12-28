namespace Sabtunes.Core.Domain;

/// <summary>
/// Kinds of music that genre tags are sorted into, however they are spelled.
/// </summary>
public enum GenreFamily
{
    /// <summary>Rock.</summary>
    Rock,

    /// <summary>Metal.</summary>
    Metal,

    /// <summary>Punk and hardcore.</summary>
    Punk,

    /// <summary>Pop.</summary>
    Pop,

    /// <summary>Electronic music of any kind.</summary>
    Electronic,

    /// <summary>Electronic music to dance to.</summary>
    Dance,

    /// <summary>Ambient.</summary>
    Ambient,

    /// <summary>Shoegaze, dream pop and post-rock.</summary>
    Shoegaze,

    /// <summary>Hip-hop.</summary>
    HipHop,

    /// <summary>Lo-fi.</summary>
    LoFi,

    /// <summary>Jazz, fusion and bossa nova.</summary>
    Jazz,

    /// <summary>Folk and acoustic music.</summary>
    Folk,

    /// <summary>Classical.</summary>
    Classical,

    /// <summary>Music from games, films and anime.</summary>
    Soundtrack,

    /// <summary>Vocaloid.</summary>
    Vocaloid,

    /// <summary>Touhou arrangements.</summary>
    Touhou,
}
