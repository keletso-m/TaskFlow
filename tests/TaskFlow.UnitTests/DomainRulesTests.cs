using TaskFlow.Application.Common;
using TaskFlow.Core.Enums;

namespace TaskFlow.UnitTests;

public class DomainRulesTests
{
    // Permission checks compare roles with < and >=, so this order is load-bearing.
    [Fact]
    public void ProjectRole_IsOrderedByPrivilege()
    {
        Assert.True(ProjectRole.Viewer < ProjectRole.Member);
        Assert.True(ProjectRole.Member < ProjectRole.Admin);
        Assert.True(ProjectRole.Admin < ProjectRole.Owner);
    }

    [Fact]
    public void ServiceResult_Ok_CarriesValue()
    {
        var r = ServiceResult<int>.Ok(42);

        Assert.Equal(ServiceStatus.Ok, r.Status);
        Assert.Equal(42, r.Value);
        Assert.Null(r.Error);
    }

    [Fact]
    public void ServiceResult_Fail_CarriesStatusAndError()
    {
        var r = ServiceResult<int>.Fail(ServiceStatus.Forbidden, "nope");

        Assert.Equal(ServiceStatus.Forbidden, r.Status);
        Assert.Equal("nope", r.Error);
    }
}
