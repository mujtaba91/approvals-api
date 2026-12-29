namespace Approvals.IntegrationTests;

// One SQL Server container shared by all test classes; tests share its data.
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
