using Xunit;

namespace RestaurantOrdering.Tests.TestInfrastructure;

[CollectionDefinition("Integration tests")]
public class IntegrationTestCollection
    : ICollectionFixture<CustomWebApplicationFactory>
{
}
