using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Proposals.Api.Domain;
using Proposals.Api.Infrastructure.Bureau;

namespace Proposals.UnitTests.Infrastructure.Bureau;

public class BureauServiceCollectionExtensionsTests
{
    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    private static ServiceProvider Build(IConfiguration config)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddBureau(config);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("Fake")]
    [InlineData("fake")]
    [InlineData("FAKE")]
    public void AddBureau_FakeProvider_ResolvesFakeBureauScoreProvider(string provider)
    {
        // Arrange
        var config = Config(("Bureau:Provider", provider));

        // Act
        using var sp = Build(config);
        var resolved = sp.GetRequiredService<IScoreProvider>();

        // Assert
        Assert.IsType<FakeBureauScoreProvider>(resolved);
        Assert.Same(resolved, sp.GetRequiredService<IScoreProvider>());
    }

    [Theory]
    [InlineData("Serasa")]
    [InlineData("")]
    public void AddBureau_UnknownProvider_ThrowsInvalidOperationException(string provider)
    {
        // Arrange
        var config = Config(("Bureau:Provider", provider));

        // Act
        var act = () => new ServiceCollection().AddBureau(config);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void AddBureau_MissingSection_ThrowsInvalidOperationException()
    {
        // Arrange
        var config = Config();

        // Act
        var act = () => new ServiceCollection().AddBureau(config);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void AddBureau_DemoScoresInConfig_BindsOptions()
    {
        // Arrange
        var config = Config(
            ("Bureau:Provider", "Fake"),
            ("Bureau:DemoScores:00000008095", "80"),
            ("Bureau:DemoScores:00000082066", "820"));

        // Act
        using var sp = Build(config);
        var options = sp.GetRequiredService<IOptions<BureauOptions>>().Value;

        // Assert
        Assert.Equal("Fake", options.Provider);
        Assert.Equal(80, options.DemoScores["00000008095"]);
        Assert.Equal(820, options.DemoScores["00000082066"]);
    }
}
