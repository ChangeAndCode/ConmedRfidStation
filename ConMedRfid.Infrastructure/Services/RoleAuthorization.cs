using ConMedRfid.Infrastructure.Documents;

namespace ConMedRfid.Infrastructure.Services;

public static class RoleAuthorization
{
    public static void EnsureSupervisor(AuthActor? actor)
    {
        if (actor?.Role is null)
        {
            return;
        }

        if (!string.Equals(actor.Role, UserRoles.Supervisor, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Solo el supervisor puede gestionar ordenes de servicio");
        }
    }
}
