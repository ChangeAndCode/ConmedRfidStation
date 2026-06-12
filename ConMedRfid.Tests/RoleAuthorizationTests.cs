using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class RoleAuthorizationTests
{
    [Fact]
    public void EnsureSupervisor_AllowsSupervisor()
    {
        var actor = new AuthActor("id", "super", UserRoles.Supervisor);
        RoleAuthorization.EnsureSupervisor(actor);
    }

    [Fact]
    public void EnsureSupervisor_RejectsAdmin()
    {
        var actor = new AuthActor("id", "admin", UserRoles.Admin);
        Assert.Throws<InvalidOperationException>(() => RoleAuthorization.EnsureSupervisor(actor));
    }
}
