using ConMedRfid.Infrastructure.Documents;

namespace conmedRfidDesktop;

public static class AppRoleAccess
{
    public static bool IsAdmin =>
        string.Equals(AppSession.Current?.Role, UserRoles.Admin, StringComparison.Ordinal);

    public static bool IsSupervisor =>
        string.Equals(AppSession.Current?.Role, UserRoles.Supervisor, StringComparison.Ordinal);

    public static bool CanManageServiceOrders => IsSupervisor;
}
