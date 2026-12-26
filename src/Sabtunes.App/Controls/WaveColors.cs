using System.Windows.Media;

namespace Sabtunes.App.Controls;

/// <summary>
/// The colours a wave is drawn in.
/// </summary>
/// <param name="Fill">Every style but the layers.</param>
/// <param name="Bass">The bass layer.</param>
/// <param name="Middle">The layer of voices and most instruments.</param>
/// <param name="Treble">The layer of high sounds.</param>
/// <param name="LayerOpacity">How strongly the layers show.</param>
internal readonly record struct WaveColors(Color Fill, Color Bass, Color Middle, Color Treble, double LayerOpacity);
