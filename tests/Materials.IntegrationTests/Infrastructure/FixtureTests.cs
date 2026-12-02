namespace Materials.IntegrationTests.Infrastructure;

[Collection("app")]
public class FixtureTests(MaterialsAppFixture fixture)
{
    [Fact]
    public async Task ResetAsync_succeeds_when_models_have_no_entities()
        => await fixture.ResetAsync();
}
