using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop;

public static class AppSession
{
    public static AuthUser? Current { get; private set; }

    public static AuthActor? CurrentActor =>
        Current is null ? null : new AuthActor(Current.Id, Current.Username, Current.Role);

    public static void Set(AuthUser user) => Current = user;

    public static void Clear() => Current = null;
}
