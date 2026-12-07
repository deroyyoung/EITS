namespace Eits.Core;

public sealed record LabFile(string Path, bool IsFolder, string Text)
{
    public string Name => Path[(Path.LastIndexOf('\\') + 1)..];
    public override string ToString() => IsFolder ? $"{Name}   [Folder]" : Name;
}

public enum LocalPcRole { None, Standard, Administrator }

public static class WorkstationAccounts
{
    public const string PracticePassword = "Practice123!";
    public static void SignInLocal(Device pc, string name, string password)
    {
        if (pc.Kind != DeviceKind.Computer || !pc.Online)
            throw new InvalidOperationException("Power on this simulated PC to sign in.");
        var role = name.Trim().ToLowerInvariant() switch
        {
            "student" => LocalPcRole.Standard,
            "administrator" => LocalPcRole.Administrator,
            _ => LocalPcRole.None
        };
        if (role == LocalPcRole.None || password != PracticePassword)
            throw new InvalidOperationException("The local lab username or password is incorrect.");
        SignOut(pc);
        pc.LocalRole = role;
        pc.DesktopSessionId = Guid.NewGuid();
    }

    public static void SignOut(Device pc)
    {
        pc.DesktopSessionId = Guid.Empty;
        pc.LocalRole = LocalPcRole.None;
        pc.SignedIn = "";
        pc.WorkingFolder = WorkstationFiles.Root;
    }

    public static bool IsSignedIn(Device pc) => pc.LocalRole != LocalPcRole.None || pc.SignedIn.Length > 0;
    public static string Identity(Device pc) => pc.SignedIn.Length > 0 ? $@"{DomainLabel(pc)}\{pc.SignedIn}" :
        pc.LocalRole switch { LocalPcRole.Standard => $@"{pc.Name}\student", LocalPcRole.Administrator => $@"{pc.Name}\administrator", _ => "Signed out" };
    static string DomainLabel(Device pc) => pc.Domain.Length > 0 ? pc.Domain : ServerLogonName.NetBios(pc.Server.Directory);

    public static void SetDns(LabState lab, Device pc, string address)
    {
        if (pc.Kind != DeviceKind.Computer || !pc.Online || !lab.Devices.Contains(pc))
            throw new InvalidOperationException("Power on this simulated PC to change its DNS settings.");
        WindowsRights.RequireClientDns(lab, pc);
        WriteDns(lab, pc, address, "Updated simulated DNS settings.");
    }

    /// <summary>
    /// Saves DNS after a simulated UAC prompt accepted the local administrator password.
    /// Only the DNS setting changes: the signed-in account and its session stay as they were.
    /// </summary>
    public static void SetDnsElevated(LabState lab, Device pc, string? typed, string? password, string address)
    {
        if (pc.Kind != DeviceKind.Computer || !pc.Online || !lab.Devices.Contains(pc))
            throw new InvalidOperationException("Power on this simulated PC to change its DNS settings.");
        if (!ConfirmsLocalAdministrator(pc, typed, password))
        {
            lab.Log(pc.Name,"Rejected simulated UAC credentials.");
            throw new InvalidOperationException(WindowsServices.IncorrectSignIn);
        }
        WriteDns(lab, pc, address, "Updated simulated DNS settings after UAC approval.");
    }

    static void WriteDns(LabState lab, Device pc, string address, string message)
    {
        if (address.Length != 0 && !IpMath.Parse(address,out _))
            throw new InvalidOperationException("Enter a valid IP address or leave it blank.");
        pc.Network.Dns = address;
        lab.Log(pc.Name,message);
    }

    /// <summary>Local administrator password for a simulated PC UAC prompt. It does not sign anyone in.</summary>
    public static bool ConfirmsLocalAdministrator(Device pc, string? typed, string? password)
    {
        if (pc.Kind != DeviceKind.Computer) return false;
        var name = (typed ?? "").Trim();
        // Only this PC's own administrator: "administrator", ".\administrator" or "PC01\administrator".
        // A domain realm such as CORP\administrator names a different account.
        var slash = name.IndexOf('\\');
        if (slash >= 0)
        {
            var realm = name[..slash].Trim();
            if (realm != "." && !realm.Equals(pc.Name, StringComparison.OrdinalIgnoreCase)) return false;
            name = name[(slash + 1)..].Trim();
        }
        return name.Equals("administrator", StringComparison.OrdinalIgnoreCase) && password == PracticePassword;
    }
}

/// <summary>A bounded in-memory disk. It never interprets a path on the host.</summary>
public sealed class WorkstationFiles(LabState lab, Device device)
{
    public const string Root = @"C:\";
    const int MaxEntries = 256, MaxText = 4096, MaxDepth = 12, MaxLabChars = 200_000;
    static readonly StringComparer Compare = StringComparer.OrdinalIgnoreCase;
    static readonly LabFile[] Defaults = [new(@"C:\Desktop",true,""),new(@"C:\Documents",true,"")];

    IReadOnlyList<LabFile> Disk => device.LocalFiles ?? (IReadOnlyList<LabFile>)Defaults;
    public static bool IsSupported(Device d) => d.Kind is DeviceKind.Computer or DeviceKind.Server;
    void Check()
    {
        if (!lab.Devices.Contains(device) || !device.Online || !IsSupported(device) ||
            device.Kind == DeviceKind.Computer && !WorkstationAccounts.IsSignedIn(device))
            throw new InvalidOperationException("Sign in to an online simulated workstation to use its local files.");
    }
    static string Parent(string path) => path.Length <= 3 ? Root : path[..Math.Max(3,path.LastIndexOf('\\'))];
    static bool ValidName(string value) => value.Length is > 0 and <= 64 && value is not "." and not ".." &&
        !value.EndsWith(' ') && !value.EndsWith('.') && !value.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)) &&
        !Reserved(value.Split('.')[0]);
    static bool Reserved(string name)
    {
        string s=name.ToUpperInvariant();
        return s is "CON" or "PRN" or "AUX" or "NUL" ||
            s.Length==4 && (s.StartsWith("COM",StringComparison.Ordinal)||s.StartsWith("LPT",StringComparison.Ordinal)) && s[3] is >= '1' and <= '9';
    }
    static string Resolve(string cwd, string input)
    {
        string q=input.Replace('/','\\');
        if (q.Length>256 || q.StartsWith(@"\\",StringComparison.Ordinal))
            throw new InvalidOperationException("Use a path on the simulated C: drive.");
        List<string> parts=[];
        if(q.StartsWith(Root,StringComparison.OrdinalIgnoreCase))q=q[3..];
        else if(q.StartsWith('\\'))q=q[1..];
        else if(cwd.Length>3)parts.AddRange(cwd[3..].Split('\\'));
        foreach (var name in q.Split('\\',StringSplitOptions.RemoveEmptyEntries))
        {
            if(name==".")continue;
            if(name==".."){if(parts.Count>0)parts.RemoveAt(parts.Count-1);continue;}
            if(!ValidName(name))throw new InvalidOperationException("Invalid name for a simulated file or folder.");
            parts.Add(name);
        }
        var result=Root+string.Join('\\',parts);
        if(parts.Count>MaxDepth||result.Length>256)throw new InvalidOperationException("Simulated path is too long.");
        return result;
    }
    LabFile? Find(string p) => Disk.FirstOrDefault(x=>Compare.Equals(x.Path,p));
    string Folder(string p) => Compare.Equals(p,Root) ? Root :
        Find(p) is {IsFolder:true} f ? f.Path : throw new InvalidOperationException("Simulated folder not found.");
    public string ChangeDirectory(string p){ Check(); return device.WorkingFolder=Folder(Resolve(device.WorkingFolder,p)); }
    public IReadOnlyList<LabFile> List(string p="")
    {
        Check();string dir=Folder(Resolve(device.WorkingFolder,p));
        return Disk.Where(f=>Compare.Equals(Parent(f.Path),dir)).OrderByDescending(f=>f.IsFolder).ThenBy(f=>f.Name,Compare).ToArray();
    }
    public IReadOnlyList<string> Folders()
    {
        Check();return new[] {Root}.Concat(Disk.Where(f=>f.IsFolder).Select(f=>f.Path).Order(Compare)).ToArray();
    }
    public string Read(string p)
    {
        Check();return Find(Resolve(device.WorkingFolder,p)) is {IsFolder:false} f ? f.Text :
            throw new InvalidOperationException("Simulated file not found.");
    }
    public void Write(string p,string text)
    {
        Check();
        var f=Find(Resolve(device.WorkingFolder,p));
        if(f is null || f.IsFolder)throw new InvalidOperationException("Select a simulated text file.");
        if(text.Length>MaxText || lab.Devices.Sum(d=>FileChars(d.LocalFiles)) + text.Length-f.Text.Length>MaxLabChars)
            throw new InvalidOperationException("Simulated text limit reached.");
        var entries=device.LocalFiles ??= [..Defaults];
        entries[entries.IndexOf(f)]=f with { Text=text };
        lab.Touch();
    }
    public void Mkdir(string p) => Add(p,true,"",false);
    public void Touch(string p) => Add(p,false,"",true);
    public void Copy(string from,string to)
    {
        var text=Read(from);
        var src=Find(Resolve(device.WorkingFolder,from))!;
        var dest=Resolve(device.WorkingFolder,to);
        if(Compare.Equals(dest,Root)||Find(dest) is {IsFolder:true}) to=dest.TrimEnd('\\')+"\\"+src.Name;
        Add(to,false,text,false);
    }
    void Add(string p,bool dir,string text,bool touch)
    {
        Check();var target=Resolve(device.WorkingFolder,p);
        if(Compare.Equals(target,Root))throw new InvalidOperationException("The root cannot be changed.");
        var parent=Folder(Parent(target));
        target=parent.TrimEnd('\\')+"\\"+target[(target.LastIndexOf('\\')+1)..];
        if(Find(target) is { } old)
        {
            if(touch&&!old.IsFolder)return;
            throw new InvalidOperationException("A file or folder already has that name.");
        }
        // The first write persists the default folders too. Count them before changing the disk.
        int defaultChars=device.LocalFiles is null?Defaults.Sum(f=>f.Path.Length+f.Text.Length):0;
        if(Disk.Count>=MaxEntries || text.Length>MaxText || lab.Devices.Sum(d=>FileChars(d.LocalFiles)) + defaultChars+target.Length+text.Length>MaxLabChars)
            throw new InvalidOperationException("Simulated disk limit reached.");
        (device.LocalFiles ??= [..Defaults]).Add(new(target,dir,text));
        lab.Touch();
    }
    static int FileChars(List<LabFile>? entries) => entries?.Sum(f=>f.Path.Length+f.Text.Length)??0;
    internal static bool ValidLab(LabState lab)
    {
        long total=0;
        foreach(var d in lab.Devices)
        {
            if(d.LocalFiles is not { } files)continue;
            if(!IsSupported(d)||files.Count>MaxEntries)return false;
            var paths=new Dictionary<string,bool>(Compare);
            foreach(var f in files)
            {
                if(f is null || f.Path is null || f.Text is null || f.Path.Length is <4 or >256 || f.Text.Length>MaxText ||
                    f.IsFolder && f.Text.Length!=0 || !f.Path.StartsWith(Root,StringComparison.Ordinal) ||
                    !f.Path[3..].Split('\\').All(ValidName) || f.Path.Count(c=>c=='\\')>MaxDepth || !paths.TryAdd(f.Path,f.IsFolder))return false;
                total+=f.Path.Length+f.Text.Length;
                if(total>MaxLabChars)return false;
            }
            if(files.Any(f=>Parent(f.Path)!=Root && !paths.GetValueOrDefault(Parent(f.Path))))return false;
        }
        return true;
    }
}
