namespace AlcanceOne.Api.IntegrationTests;

[CollectionDefinition(Name)]
public sealed class Phase0Collection : ICollectionFixture<Phase0Fixture>
{
    public const string Name = "Phase 0 integration tests";
}
