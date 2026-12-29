using Sabtunes.Plugins.Converter;

namespace Sabtunes.Tests.Fakes;

/// <summary>Answers the converter's dialogs at once.</summary>
internal sealed class FakeConverterDialogs : IConverterDialogs
{
    public string? Folder { get; set; }

    public string? FfmpegPath { get; set; }

    public string CopiedText { get; private set; } = "";

    public string? PickFolder(string title) => Folder;

    public string? PickFfmpeg() => FfmpegPath;

    public void ShowFolder(string folder)
    {
    }

    public void CopyText(string text) => CopiedText = text;

    public void ShowDownloadPage()
    {
    }
}
