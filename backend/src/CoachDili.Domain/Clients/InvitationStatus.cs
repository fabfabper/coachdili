namespace CoachDili.Domain.Clients;

public enum InvitationStatus
{
    NotInvited,

    /// <summary>Invitation email sent; the login exists but has no password yet.</summary>
    Pending,

    /// <summary>The client set a password and can log in (unless archived).</summary>
    Accepted,
}
