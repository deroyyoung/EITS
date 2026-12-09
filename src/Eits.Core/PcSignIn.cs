namespace Eits.Core;

/// <summary>A user tile on the PC sign-in screen.</summary>
public enum PcSignInTile { Student, Administrator, OtherUser }

/// <summary>Which tiles the PC sign-in screen offers and how each one signs in. It adds no accounts and no new rules.</summary>
public static class PcSignIn
{
    /// <summary>Student and Administrator are local accounts. Other user (a lab domain account) appears only on a joined PC.</summary>
    public static IReadOnlyList<PcSignInTile> Tiles(Device pc) =>
        pc.Domain.Length > 0
            ? [PcSignInTile.Student, PcSignInTile.Administrator, PcSignInTile.OtherUser]
            : [PcSignInTile.Student, PcSignInTile.Administrator];

    /// <summary>The local account a tile fills in, or null for Other user.</summary>
    public static string? LocalAccount(PcSignInTile tile) => tile switch
    {
        PcSignInTile.Student => "student",
        PcSignInTile.Administrator => "administrator",
        _ => null,
    };

    /// <summary>The line under the sign-in title.</summary>
    public static string Hint(Device pc, PcSignInTile? tile) =>
        !pc.Online ? "Power on this PC from the topology first." :
        tile == PcSignInTile.OtherUser ? $"Use a lab account in {pc.Domain}." :
        $"Choose Student or Administrator. Practice password: {WorkstationAccounts.PracticePassword}";

    /// <summary>Reads <c>user</c>, <c>user@domain</c> or <c>DOMAIN\user</c> for this PC's domain.</summary>
    public static string DomainAccount(Device pc, string typed)
    {
        var name = typed.Trim();
        int n = name.IndexOfAny(['\\', '@']);
        if (n < 0) return name;
        if (name[n] == '@' && name[(n + 1)..].Equals(pc.Domain, StringComparison.OrdinalIgnoreCase)) return name[..n];
        if (name[n] == '\\' && (name[..n].Equals(pc.Domain, StringComparison.OrdinalIgnoreCase) ||
            name[..n].Equals(pc.Domain.Split('.')[0], StringComparison.OrdinalIgnoreCase))) return name[(n + 1)..];
        throw new InvalidOperationException("Use an account from this lab domain.");
    }

    /// <summary>Signs in through a tile. A local tile ignores the typed name. A rejected sign-in leaves the current session unchanged.</summary>
    public static void SignIn(WindowsServices windows, Device pc, PcSignInTile tile, string typed, string password)
    {
        if (LocalAccount(tile) is { } local)
        {
            WorkstationAccounts.SignInLocal(pc, local, password);
            return;
        }
        if (pc.Domain.Length == 0) throw new InvalidOperationException("Join a domain first.");
        windows.SignIn(pc, DomainAccount(pc, typed), password);
    }
}
