namespace Eits.Core;

public static class SalesDriveLab
{
    public const string Id = "sales-drive-01";
    public const string SharePath = @"\\SRV01\Sales";
    public const string SalesUser = "sales1";
    public const string AccountingUser = "accounting1";
    public const string LabPassword = "Demo-Drive-1"; // Public fictional exercise credential, never a real account.
    public const string Brief = """
        SALES DRIVE 01  //  Give a Sales employee their S: drive
        PC01 is already joined to corp.test. SRV01 is the domain controller and file server.
        1. Open SRV01 (double-click). In File Shares, create Sales.
        2. Allow SalesStaff Read on both Share and NTFS. Check both entries in the list.
        3. Open Drive Policy. Link SalesDrive to the Sales OU. Map S: to \\SRV01\Sales.
        4. Open PC01 (double-click), choose Domain account, and sign in as sales1 with Demo-Drive-1. Open File Explorer and expand Mapped network drives.
        5. Select S: and click Open selected drive. Look for “Read access granted.” Then click Grade in the main lab.
        Optional: sign out and try accounting1 with Demo-Drive-1. S: should not appear.
        This is an offline lab. “Open” tests SMB read access; it does not open a host folder.
        """;

    public static LabState Create(bool solved=false)
    {
        var lab=new LabState{Name="Sales mapped drive",Exercise=Id};
        var pc=lab.Add(DeviceKind.Computer,75,142);
        var sw=lab.Add(DeviceKind.Switch,300,220);
        var server=lab.Add(DeviceKind.Server,535,143);
        lab.Connect(pc,sw);lab.Connect(server,sw);
        server.Network.IPv4="10.77.51.10";
        pc.Network.IPv4="10.77.51.20";pc.Network.Dns=server.Network.IPv4;
        var win=new WindowsServices(lab);
        win.CreateDomain(server,"corp.test");
        win.AddOu(server,"Sales");win.AddOu(server,"Accounting");
        win.AddUser(server,SalesUser,"Sales",LabPassword);
        win.AddUser(server,AccountingUser,"Accounting",LabPassword);
        win.AddGroup(server,"SalesStaff");win.AddMember(server,"SalesStaff",SalesUser);
        win.Join(pc,"corp.test");
        if(solved)
        {
            win.Share(server,"Sales");
            win.SetAcl(server,"Sales",false,"SalesStaff",Access.Read,true);
            win.SetAcl(server,"Sales",true,"SalesStaff",Access.Read,true);
            win.SetDriveMapping(server,"SalesDrive","Sales","S",SharePath);
            win.SignIn(pc,SalesUser,LabPassword);
        }
        return lab;
    }

    public static IReadOnlyList<GradeItem> Grade(LabState lab)
    {
        var server=lab.Find("SRV01");var pc=lab.Find("PC01");var win=new WindowsServices(lab);
        var share=server?.Server.Shares.FirstOrDefault(x=>Same(x.Name,"Sales"));
        static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        static bool Allowed(List<Ace>? acl)=>acl?.Any(a=>Same(a.Principal,"SalesStaff")&&a.Right==Access.Read&&a.Allow)==true;
        static bool Check(Func<bool> test){try{return test();}catch(InvalidOperationException){return false;}}
        return [
            new("SRV01 hosts the Sales share",share is not null),
            new("SalesStaff has Read on both access lists",Allowed(share?.ShareAcl)&&Allowed(share?.NtfsAcl)),
            new("Sales OU gets the SalesDrive policy for S:",server?.Server.Directory?.Policies.Any(p=>
                Same(p.Name,"SalesDrive")&&Same(p.Ou,"Sales")&&Same(p.Key,"MappedDrive")&&Same(p.Value,$"S: {SharePath}"))==true),
            new("PC01 is signed in to corp.test as sales1",pc is {Kind:DeviceKind.Computer,Online:true}&&Same(pc.Domain,"corp.test")&&Same(pc.SignedIn,SalesUser)),
            new(@"PC01's S: maps to \\SRV01\Sales and passes the SMB read check",pc is not null&&
                Check(()=> win.MappedDrives(pc).Any(d=>d.Letter=='S'&&Same(d.Path,SharePath))&&win.OpenMappedDrive(pc,'S',record:false)))
        ];
    }
}
