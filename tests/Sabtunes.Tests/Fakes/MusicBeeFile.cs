namespace Sabtunes.Tests.Fakes;

/// <summary>Makes playlist files the way MusicBee does.</summary>
internal static class MusicBeeFile
{
    private const int Version = 4;

    public static byte[] Create(params string[] paths)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(Version);
            writer.Write("\0\0E:\\Music\\MusicBee\\\0" + "0\0False");
            writer.Write((short)4);
            writer.Write(-1);
            writer.Write(0);
            writer.Write(-1);
            writer.Write(paths.Length);
            foreach (var path in paths)
            {
                writer.Write(path);
                writer.Write(-1);
            }
        }

        return stream.ToArray();
    }
}
