namespace Sabtunes.Tests.App;

/// <summary>
/// Groups the tests that share <see cref="WpfApplicationFixture"/>. They run alone: binding errors are reported for
/// the whole process, so those of other tests would be counted too.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WpfApplicationTests : ICollectionFixture<WpfApplicationFixture>
{
    public const string Name = "WPF application";
}
