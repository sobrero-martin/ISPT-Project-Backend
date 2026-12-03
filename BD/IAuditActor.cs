namespace BD;

public interface IAuditActor
{
    Guid GetActorId();
}

public static class AuditActorDefaults
{
    public static readonly Guid SystemActorId = new("00000000-0000-0000-0000-000000000001");
}
