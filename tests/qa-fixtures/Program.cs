using Eits.Core;
// Clean-profile QA fixtures. "write OUT" builds them with the Core it is compiled against (the baseline);
// "check DIR" opens every .eits.json in DIR and prints evidence, so baseline and target output can be diffed. Offline only.
if(args[0]=="write")Write(args[1]);else Check(args[1]);

static Device Add(LabState lab,DeviceKind k,string name,double x,double y){var d=lab.Add(k,x,y);d.Name=name;return d;}
static void Run(LabState lab,Device d,params string[] lines)
{
    // One console per block, as a user typing the lines in order.
    Func<string,(bool,string)> exec;
    if(d.Kind==DeviceKind.Router){var c=new RouterConsole(lab,d);exec=l=>{var r=c.Execute(l);return(r.Succeeded,r.Text);};}
    else{var c=new SwitchConsole(lab,d);exec=l=>{var r=c.Execute(l);return(r.Succeeded,r.Text);};}
    foreach(var l in lines){var (ok,text)=exec(l);if(!ok)throw new Exception($"{d.Name}: {l}: {text}");}
}
// RTR01 routes VLAN 10 (staff) and VLAN 20 (servers) on one trunk; SRV01 serves DNS and a relayed DHCP scope for VLAN 10.
static (LabState lab,Device rtr,Device sw,Device srv,Device pc1,Device pc2) Branch(string name)
{
    var lab=new LabState{Name=name};
    var rtr=Add(lab,DeviceKind.Router,"RTR01",420,80);var sw=Add(lab,DeviceKind.Switch,"SW01",420,260);
    var srv=Add(lab,DeviceKind.Server,"SRV01",200,440);var pc1=Add(lab,DeviceKind.Computer,"PC01",520,440);var pc2=Add(lab,DeviceKind.Computer,"PC02",680,440);
    lab.Connect(rtr,sw);lab.Connect(sw,srv);lab.Connect(sw,pc1);lab.Connect(sw,pc2);
    // Each Run builds a fresh console, so every line block starts from user mode.
    Run(lab,sw,"enable","configure terminal","interface Gi1/0/1","switchport trunk allowed vlan 10,20","interface Gi1/0/2","switchport access vlan 20",
        "interface Gi1/0/3","switchport access vlan 10","interface Gi1/0/4","switchport access vlan 10","end","copy running-config startup-config");
    Run(lab,rtr,"enable","configure terminal","interface Gi0/0.10","encapsulation dot1q 10","ip address 10.60.10.1 255.255.255.0","ip helper-address 10.60.20.10",
        "interface Gi0/0.20","encapsulation dot1q 20","ip address 10.60.20.1 255.255.255.0","end","copy running-config startup-config");
    srv.Network=new(){IPv4="10.60.20.10",Prefix4=24,Gateway4="10.60.20.1",Dns="10.60.20.10"};
    var svc=new WindowsServices(lab);
    svc.DnsEnable(srv);svc.DnsAdd(srv,"srv01.qa.test","10.60.20.10");
    svc.SetScope(srv,"10.60.10.100","10.60.10.150",24,"10.60.10.1","10.60.20.10");
    pc2.Network=new(){IPv4="10.60.10.22",Prefix4=24,Gateway4="10.60.10.1",Dns="10.60.20.10"};
    return(lab,rtr,sw,srv,pc1,pc2);
}
static void Save(LabState lab,string path){Persistence.Write(path,Persistence.Decode(Persistence.Encode(lab)));Console.WriteLine($"wrote {Path.GetFileName(path)}");}
static void Write(string outDir)
{
    Directory.CreateDirectory(outDir);
    // 1. A saved free-build lab: VLANs, router-on-a-stick, DHCP relay with a lease, DNS, saved startup-configs.
    var a=Branch("QA baseline free build");
    if(new WindowsServices(a.lab).Renew(a.pc1)!="10.60.10.100")throw new Exception("lease");
    Save(a.lab,Path.Combine(outDir,"qa-baseline-free-build.eits.json"));
    // 2. A faulted Lab Builder exercise, exported as a guided learner copy: PC02's gateway is mistyped.
    var b=Branch("QA baseline faulted goals");
    b.pc1.Network=new(){IPv4="10.60.10.21",Prefix4=24,Gateway4="10.60.10.1",Dns="10.60.20.10"};
    var c=new CustomLab("QA: PC02 cannot reach the server",
        "QA fixture. PC02 in VLAN 10 cannot reach SRV01 or PC01's services. Find and fix the fault on PC02.",
        [new(GoalKind.ReachIPv4,b.pc1.Id,b.srv.Id),new(GoalKind.ReachIPv4,b.pc2.Id,b.srv.Id),new(GoalKind.ReachIPv4,b.srv.Id,b.pc2.Id)],
        ["Compare PC02's settings with PC01's.","Ping PC02's default gateway."]);
    LabBuilder.Apply(b.lab,c);
    b.pc2.Network=new(){IPv4="10.60.10.22",Prefix4=24,Gateway4="10.60.10.254",Dns="10.60.20.10"};
    Save(LabBuilder.LearnerCopy(b.lab,c,true),Path.Combine(outDir,"qa-baseline-faulted-goals.eits.json"));
    // 3. The unsupported file a user keeps inside the install folder: a tiny two-PC lab.
    var u=new LabState{Name="QA user note inside the install folder"};
    var p1=Add(u,DeviceKind.Computer,"NOTE-PC01",200,200);var p2=Add(u,DeviceKind.Computer,"NOTE-PC02",420,200);
    u.Connect(p1,p2);
    p1.Network=new(){IPv4="192.168.50.1",Prefix4=24};p2.Network=new(){IPv4="192.168.50.2",Prefix4=24};
    Save(u,Path.Combine(outDir,"qa-user-note.eits.json"));
    // 4. settings.json with the tour completed, written by the same code the app uses.
    new AppSettings{TourVersionCompleted=1}.Save(Path.Combine(outDir,"settings.json"));
    Console.WriteLine("wrote settings.json");
}
static void Check(string dir)
{
    foreach(var path in Directory.GetFiles(dir,"*.eits.json").OrderBy(p=>p,StringComparer.Ordinal))
    {
        LabState lab;
        try{lab=Persistence.Read(path);}catch(Exception e){Console.WriteLine($"{Path.GetFileName(path)}: REFUSED {e.Message}");continue;}
        var grade=lab.CustomExercise is { } c?string.Join(" ",LabBuilder.Grade(lab,c).Select(g=>(g.Pass?"PASS ":"TODO ")+g.Label))
            :lab.Exercise!=""?string.Concat(Exercises.Grade(lab).Select(g=>g.Pass?'1':'0')):"(no exercise)";
        Console.WriteLine($"{Path.GetFileName(path)}: {lab.Devices.Count} devices; {grade}");
        var shell=new LabShell(lab);
        foreach(var pc in lab.Devices.Where(d=>d.Kind==DeviceKind.Computer).OrderBy(d=>d.Name))
        {
            var target=lab.Devices.FirstOrDefault(d=>d.Name=="SRV01")?.Network.IPv4 ?? "192.168.50.2";
            Console.WriteLine($"  {pc.Name} {pc.Network.IPv4} gw {pc.Network.Gateway4}: ping {target}: {shell.Run(pc,$"ping {target}").Split('\n')[0]}");
        }
        foreach(var r in lab.Devices.Where(d=>d.Kind==DeviceKind.Router))
        {
            var start=new RouterConsole(lab,r);start.Execute("enable");var text=start.Execute("show startup-config").Text;
            Console.WriteLine($"  {r.Name} startup-config has helper: {text.Contains("ip helper-address 10.60.20.10")}");
        }
    }
    var settings=Path.Combine(dir,"settings.json");
    if(File.Exists(settings))Console.WriteLine($"settings.json: tour shown = {AppSettings.Load(settings).ShouldShowTour}");
}
