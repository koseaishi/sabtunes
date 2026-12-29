using Sabtunes.Plugins.Converter;

namespace Sabtunes.Tests.Plugins;

/// <summary>A test with the real FFmpeg, passed over where it is not installed.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class FfmpegFactAttribute : FactAttribute
{
    public FfmpegFactAttribute()
    {
        if (new FfmpegLocator().Find(chosenPath: null) is null)
        {
            Skip = "FFmpeg is not installed.";
        }
    }
}
