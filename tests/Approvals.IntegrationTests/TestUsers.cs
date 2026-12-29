namespace Approvals.IntegrationTests;

public static class TestUsers
{
    public const string Employee = "employee@approvals.local";
    public const string Manager = "manager@approvals.local";
    public const string Admin = "admin@approvals.local";

    // Manager of a different department from Employee.
    public const string OtherManager = "other.manager@approvals.local";

    public const string NoDepartment = "no.department@approvals.local";
}
