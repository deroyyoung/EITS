using System.Security.Cryptography;
using System.Text.Json;

namespace Eits.Core;

/// <summary>Authenticates supplied update bytes offline. Does not fetch, stage, or run an installer.</summary>
public static class UpdateVerification
{
    public const int ManifestLimit=16_384;
    public const long InstallerLimit=512L*1024*1024;
    static readonly HashSet<string> Fields=new(StringComparer.Ordinal)
        {"schema","version","architecture","installer","length","sha256"};

    public static VerifiedInstaller VerifyManifest(ReadOnlySpan<byte> manifest,ReadOnlySpan<byte> signature,
        ReadOnlySpan<byte> pinnedSubjectPublicKeyInfo,string installedVersion)
    {
        if(manifest.IsEmpty||manifest.Length>ManifestLimit)
            throw new InvalidDataException("Invalid update manifest size.");
        if(pinnedSubjectPublicKeyInfo.IsEmpty||pinnedSubjectPublicKeyInfo.Length>1024||signature.Length is <256 or >512)
            throw new InvalidDataException("Invalid update key or signature size.");
        if(!ParseVersion(installedVersion,out var current))
            throw new ArgumentException("Use a three-part installed version.",nameof(installedVersion));
        using(var rsa=RSA.Create())
        {
            try
            {
                rsa.ImportSubjectPublicKeyInfo(pinnedSubjectPublicKeyInfo,out int read);
                if(read!=pinnedSubjectPublicKeyInfo.Length||rsa.KeySize is <2048 or >4096||
                    signature.Length!=rsa.KeySize/8||
                    !rsa.VerifyData(manifest,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pss))
                    throw new InvalidDataException("Update manifest signature is not trusted.");
            }
            catch(CryptographicException ex)
            {
                throw new InvalidDataException("Update manifest signature or trusted key is invalid.",ex);
            }
        }
        try
        {
            using var doc=JsonDocument.Parse(manifest.ToArray(),new JsonDocumentOptions{MaxDepth=3});
            var obj=doc.RootElement;
            if(obj.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Update manifest must be an object.");
            var keys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var f in obj.EnumerateObject())
                if(!(Fields.Contains(f.Name)||f.Name=="notes")||!keys.Add(f.Name))
                    throw new InvalidDataException("Unexpected or duplicate update manifest field.");
            if(!Fields.IsSubsetOf(keys)||obj.GetProperty("schema").GetInt32()!=1)
                throw new InvalidDataException("Unsupported update manifest schema.");
            var versionText=obj.GetProperty("version").GetString();
            if(!ParseVersion(versionText,out var version)||version<=current)
                throw new InvalidDataException("Update version must be newer than the installed version.");
            if(obj.GetProperty("architecture").GetString()!="win-x64"||
                obj.GetProperty("installer").GetString()!=$"EITS-Setup-{versionText}-x64.exe")
                throw new InvalidDataException("Wrong update platform or installer name.");
            var length=obj.GetProperty("length").GetInt64();
            var hex=obj.GetProperty("sha256").GetString();
            if(length is <=0 or >InstallerLimit||hex is null||hex.Length!=64||!hex.All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid update size or SHA-256 digest.");
            var notes=new List<string>();
            if(obj.TryGetProperty("notes",out var notesJson))
            {
                if(notesJson.ValueKind!=JsonValueKind.Array||notesJson.GetArrayLength()>12)
                    throw new InvalidDataException("Invalid version-specific release notes.");
                foreach(var noteJson in notesJson.EnumerateArray())
                {
                    var note=noteJson.GetString();
                    if(string.IsNullOrWhiteSpace(note)||note.Length>384||note.Any(char.IsControl))
                        throw new InvalidDataException("Invalid release note text.");
                    notes.Add(note);
                }
            }
            return new VerifiedInstaller(version,$"EITS-Setup-{versionText}-x64.exe",length,Convert.FromHexString(hex),
                Array.AsReadOnly(notes.ToArray()));
        }
        catch(Exception ex) when(ex is JsonException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("Malformed update manifest.",ex);
        }
    }

    internal static bool ParseVersion(string? value,out Version version)
    {
        version=new Version(0,0,0);
        if(value is null||value.Length>32||value.Count(c=>c=='.')!=2||
           value.Any(c=>!char.IsAsciiDigit(c)&&c!='.')||!Version.TryParse(value,out var parsed)||
           !string.Equals(parsed.ToString(3),value,StringComparison.Ordinal))return false;
        version=parsed;return true;
    }
}

/// <summary>Signed installer expectations. Verification is for the exact supplied bytes at the time of inspection.</summary>
public sealed class VerifiedInstaller
{
    readonly byte[] digest;
    public Version Version {get;}
    public string FileName {get;}
    public long Length {get;}
    /// <summary>Plain text; render as text, not HTML or executable markup.</summary>
    public IReadOnlyList<string> ReleaseNotes {get;}
    internal VerifiedInstaller(Version version,string fileName,long length,byte[] digest,IReadOnlyList<string> notes)
    {Version=version;FileName=fileName;Length=length;this.digest=digest;ReleaseNotes=notes;}

    public void VerifyBytes(Stream installer)
    {
        ArgumentNullException.ThrowIfNull(installer);
        if(!installer.CanRead)throw new ArgumentException("Installer stream must be readable.",nameof(installer));
        if(installer.CanSeek&&(installer.Position!=0||installer.Length!=Length))
            throw new InvalidDataException("Installer byte length does not match the signed manifest.");
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[65536];
        long remaining=Length;
        while(remaining>0)
        {
            int count=installer.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));
            if(count==0)throw new InvalidDataException("Installer ended before the signed byte length.");
            hash.AppendData(buffer,0,count);remaining-=count;
        }
        if(installer.ReadByte()!=-1||!CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(),digest))
            throw new InvalidDataException("Installer SHA-256 or byte length does not match the signed manifest.");
    }
}


public static class UpgradeNotice
{
    /// <summary>Only show a notice when a confirmed update has actually launched its verified target version.
    /// The caller persists the prior installed version and the displayed version; first installs and failed installs return false.</summary>
    public static bool ShouldShow(VerifiedInstaller update,string? previousVersion,string launchedVersion,
        bool confirmedUpgrade,string? lastShownVersion)
    {
        ArgumentNullException.ThrowIfNull(update);
        return confirmedUpgrade && update.ReleaseNotes.Count>0 &&
            UpdateVerification.ParseVersion(previousVersion,out var previous) &&
            UpdateVerification.ParseVersion(launchedVersion,out var launched) &&
            launched==update.Version && previous<launched &&
            (lastShownVersion is null || UpdateVerification.ParseVersion(lastShownVersion,out var last) && last<launched);
    }
}
