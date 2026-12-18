using System.Text;
using System.Net.Sockets;

namespace Eits.Core;

public sealed class LabShell(LabState lab)
{
    readonly WindowsServices svc = new(lab);
    readonly NetworkEngine net = new(lab);
    /// <summary>Console help: one command per line, grouped under headings, with a short description in a second column.</summary>
    public const string Help = """
        EITS COMMAND CONSOLE
        Nothing here runs on your real PC or network. Select a device first.
        Quote names that contain spaces. Command words work in any case;
        passwords must be typed exactly as shown.

        NETWORK (CMD)
          ipconfig                          Show this device's addresses
          ipconfig /all                     Show addresses, DNS and DHCP details
          ipconfig /renew                   Ask DHCP for a new address
          ping <IP|device>                  Test whether a device replies
          ping <IP|device> -timed <seed>    Run a repeatable timed lab probe
          linkprofile <peer> <ms> <jitter-ms> <loss-bps>  Set a directly connected cable's timing
          linkprofile <peer> clear          Remove the connected cable's timing
          tracert [-d] [-h n] <IP|device>   Show each hop on the way
          getmac                            Show the MAC address
          arp -a                            Show the ARP cache
          nslookup <DNS name> [server]      Look up a DNS name
          whoami                            Show who is signed in
          gpresult /r                       Show applied Group Policy
          net use \\SERVER\SHARE [read|write]  Map a network drive

        SIGN IN
          signin-local <user> <password>    Local student or administrator on a PC;
                                            administrator on a server
          signin <user> <password>          Domain account. On a server, .\ or the
                                            server name is local

        POWERSHELL-STYLE ALIASES
          Get-NetIPConfiguration    Test-Connection           Resolve-DnsName
          Add-Computer -DomainName <name>
          Get-ADUser                Get-ADGroup               Get-ADComputer
          Get-ADOrganizationalUnit  Get-GPO                   Get-SmbShare
          Get-DnsServerResourceRecord  Get-DhcpServerv4Scope  Get-WinEvent

        SERVER ADMIN (selected server)
          domain new <domain>               Create a domain
          ou add <ou>                       Add an organizational unit
          user add <user> <ou> <lab-password>  Add a user
          group add <group>                 Add a group
          group member <group> <user>       Add a user to a group
          dns enable                        Turn on DNS
          dns add <name> <ip>               Add a DNS record
          dhcp scope <first IPv4> <last IPv4> <prefix|mask> <gateway|-> <dns|->
                                            Create a DHCP scope
          dhcp reserve <IPv4> <client>      Reserve an address
          dhcp remove <first IPv4>          Remove a scope
          get-dhcpserverv4scope             List DHCP scopes
          gpo link <name> <ou> <key> <value>  Link a Group Policy
          share add <name>                  Add a file share
          acl <share> <share|ntfs> <user|group|Everyone> <read|write> <allow|deny>
                                            Set share or NTFS permissions
          syslog                            Messages this server collected

        CLIENT ADMIN
          join <domain> [ou]                Join a domain
          signin <user> <lab-password>      Sign in with a domain account
          signout                           Sign out
          gpresult                          Show applied Group Policy

        FILES
          pwd                               Show the current folder
          ls [path]                         List a folder
          cd <path>                         Change folder
          mkdir <path>                      Make a folder
          touch <file>                      Make an empty file
          cp <from> <to>                    Copy a file
          cat <file>                        Show a file

        SNMP (PC or server)
          snmpget -v2c -c <community> <router> <oid>
          snmpwalk -v2c -c <community> <router> [oid]

        TRANSPORT & OSI
          netstat [-ano]                    List active TCP/UDP listeners
          tnc <IP|device> -port <1-65535> [-udp]
                                            Test a TCP or UDP port (alias Test-NetConnection)
          osi <IP|device> [tcp|udp <port>]  Inspect L1-L7 OSI layers

        OTHER
          roles                             List server roles
          subnet <ip/prefix>                Work out a subnet
          subnet <IPv4> <mask>              Work out a subnet from a mask
          help                              Show this list

        Use invented credentials only. Passwords are never echoed in the console.
        """;
    public static bool IsSecret(string command)
    {
        try
        {
            var p = Tokens(command);
            return p.Count > 0 && (p[0].Equals("signin",StringComparison.OrdinalIgnoreCase) ||
                p[0].Equals("signin-local",StringComparison.OrdinalIgnoreCase) ||
                p.Count > 1 && p[0].Equals("user",StringComparison.OrdinalIgnoreCase) && p[1].Equals("add",StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidOperationException) { return true; }
    }
    static List<string> Tokens(string line)
    {
        if (line.Length > 1024) throw new InvalidOperationException("Command exceeds 1,024 characters.");
        var result = new List<string>();
        var word = new StringBuilder(); bool quote = false, started = false;
        foreach (char c in line)
        {
            if (c == '"') { quote = !quote; started = true; continue; }
            if (!quote && char.IsWhiteSpace(c))
            {
                if (started) { result.Add(word.ToString()); word.Clear(); started = false; }
            }
            else { word.Append(c); started = true; }
        }
        if (quote) throw new InvalidOperationException("Close the quotation marks.");
        if (started) result.Add(word.ToString());
        return result;
    }
    static string FullIpConfig(LabState lab,NetworkEngine net,Device device)
    {
        static string Field(string label,string value) => $"   {label.PadRight(24,'.')} : {(value.Length==0?"(not set)":value)}";
        var adapters=net.Adapters(device).Select(adapter=>
        {
            var a=adapter.Address;
            return string.Join(Environment.NewLine,new[]{
                $"{net.AdapterName(adapter)}:",
                Field("Physical Address",AdapterMac.Of(adapter)),
                Field("IPv4 Address",a.IPv4),
                Field("Subnet Mask",a.IPv4.Length==0?"":IpMath.IPv4Mask(a.Prefix4)),
                Field("IPv4 Default Gateway",a.Gateway4),
                Field("IPv6 Address",a.IPv6.Length==0?"":$"{a.IPv6}/{a.Prefix6}"),
                Field("IPv6 Default Gateway",a.Gateway6),
                Field("DNS Server",a.Dns)
            }.Concat(LeaseLines(lab,device,Field)));
        }).ToArray();
        var blank=Environment.NewLine+Environment.NewLine;
        return "IP Configuration (simulated)"+blank+
            (adapters.Length==0?"No simulated IP adapters.":string.Join(blank,adapters));
    }

    // Only a timed DHCP lease adds lines, so other adapters print exactly as before.
    static IEnumerable<string> LeaseLines(LabState lab,Device device,Func<string,string,string> field)
    {
        if(DhcpLeases.Status(lab,device) is not { } lease)yield break;
        yield return field("DHCP Server",lease.Server);
        yield return field("Lease Obtained",NetworkTime.Format(lease.Obtained));
        yield return field("Lease Expires",NetworkTime.Format(lease.Expires));
        yield return field("Lease State",lease.State==DhcpLeaseState.Expired
            ? $"Expired: {lease.Address} is no longer usable. Run ipconfig /renew."
            : lease.State.ToString());
    }

    static string Subnet(IReadOnlyList<string> args)
    {
        var parts=args.Count==2?args[1].Split('/'):args.Count==3?new[]{args[1],args[2]}:[];
        if(parts.Length!=2||!IpMath.Parse(parts[0],out var ip))
            throw new InvalidOperationException("Use subnet <IP/prefix> or subnet <IPv4> <dotted mask>.");
        bool v4=ip.AddressFamily==AddressFamily.InterNetwork;
        int bits;
        if(!(v4?IpMath.TryIPv4Prefix(parts[1],out bits):
            int.TryParse(parts[1],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out bits)&&bits is >=0 and <=128))
            throw new InvalidOperationException("Enter a valid prefix length or contiguous IPv4 subnet mask.");
        return $"{IpMath.FirstAddress(ip,bits)}/{bits}  •  {ip.GetAddressBytes().Length*8-bits} host bits"+
            (v4?$"  •  Subnet mask {IpMath.IPv4Mask(bits)}":"");
    }
    public string Run(Device? device,string line)
    {
        try
        {
            var p = Tokens(line);
            if (p.Count == 0) return "";
            string Token(int i) => p[i].ToLowerInvariant();
            if (Token(0) is "help" or "?") return Help;
            if (Token(0) == "subnet") return Subnet(p);
            if (device is null) return "Select a topology device.";
            var d = device;
            string List<T>(IEnumerable<T> entries) { var a=entries.ToArray(); return a.Length==0 ? "(none)" : string.Join(Environment.NewLine,a); }
            static string Optional(string value) => value == "-" ? "" : value;
            // A name the server does not hold is an authoritative "does not exist", worded like Windows nslookup, not an error.
            string Lookup(WindowsServices.DnsAnswer answer,string name)=>answer.Records.Length>0?List(answer.Records.Select(r=>$"{r.Name} → {r.Address}")):
                $"*** {answer.Server.Name} ({answer.ServerAddress}) can't find {name}: Non-existent domain";
            static Access Right(string value) => value.ToLowerInvariant() switch { "read"=>Access.Read,"write"=>Access.Write,_=>throw new InvalidOperationException("Use read or write.") };
            switch (Token(0))
            {
                case "dnsclient" when p.Count==2: WorkstationAccounts.SetDns(lab,d,Optional(p[1])); return "Simulated DNS settings updated.";
                case "pwd" when p.Count==1: return new WorkstationFiles(lab,d).ChangeDirectory(".");
                case "ls" when p.Count is 1 or 2: return List(new WorkstationFiles(lab,d).List(p.Count==1?"":p[1]));
                case "cd" when p.Count==2: return new WorkstationFiles(lab,d).ChangeDirectory(p[1]);
                case "mkdir" when p.Count==2: new WorkstationFiles(lab,d).Mkdir(p[1]); return "Folder created.";
                case "touch" when p.Count==2: new WorkstationFiles(lab,d).Touch(p[1]); return "File ready.";
                case "cp" when p.Count==3: new WorkstationFiles(lab,d).Copy(p[1],p[2]); return "File copied.";
                case "cat" when p.Count==2: return new WorkstationFiles(lab,d).Read(p[1]);
                case "tracert" when p.Count >= 2:
                    int hops = Traceroute.DefaultMaxHops;
                    for (int i = 1; i < p.Count - 1; i++)
                        if (p[i].Equals("-d", StringComparison.OrdinalIgnoreCase)) continue;
                        else if (p[i].Equals("-h", StringComparison.OrdinalIgnoreCase) && i + 1 < p.Count - 1 && int.TryParse(p[i + 1], out hops) && hops is >= 1 and <= 255) i++;
                        else return "Usage: tracert [-d] [-h maximum_hops] <IP|device>  (maximum_hops 1-255)";
                    var route = new Traceroute(lab).Run(d, p[^1], hops); lab.Log(d.Name, $"tracert {p[^1]}: {route.FirstOrDefault()}");
                    return List(route);
                case "linkprofile" when p.Count == 5 || p.Count == 3 && Token(2) == "clear":
                    var peer = lab.Find(p[1]);
                    var cables = peer is null || peer == d ? [] : lab.Links.Where(l => l.Has(d.Id) && l.Has(peer.Id)).Take(2).ToArray();
                    if (cables.Length != 1) return "Link profile requires exactly one cable to the named peer.";
                    LinkTimingProfile? profile = null;
                    if (p.Count == 5)
                    {
                        if (!int.TryParse(p[2],out var delay) || !int.TryParse(p[3],out var jitter) || !int.TryParse(p[4],out var loss) ||
                            !(profile = new(delay,jitter,loss)).IsValid)
                            return "Use delay 0–60000 ms, jitter 0–delay ms, and loss 0–10000 basis points (10000 = 100%).";
                    }
                    if (cables[0].Timing != profile) { cables[0].Timing = profile; lab.Touch(); }
                    return profile is null ? "Link timing profile cleared." : $"Link timing profile set: {profile.DelayMs} ms ± {profile.JitterMs} ms; loss {profile.LossBasisPoints}/10000.";
                case "ping" or "test-connection" when p.Count == 4 && Token(2) == "-timed":
                    if (!uint.TryParse(p[3],out uint timingSeed)) return "Use an integer seed from 0 to 4294967295.";
                    var timed = net.Send(d,p[1],linkTimingSeed:timingSeed);
                    return timed + Environment.NewLine + $"Simulated elapsed: {timed.SimulatedElapsedMs} ms (seed {timingSeed})" + Environment.NewLine + List(timed.Trace);
                case "ping" or "test-connection" when p.Count == 2:
                    var packet = net.Send(d,p[1],learnArp:true); lab.Log(d.Name,packet.ToString());
                    return packet + Environment.NewLine + List(packet.Trace);
                case "ipconfig" when p.Count == 2 && Token(1)=="/renew":
                    var lease=svc.AcquireLease(d);
                    return $"DHCP lease: {lease.Address}"+(lease.Relayed?Environment.NewLine+List(lease.Trace):"");
                case "getmac" when p.Count==1:
                    return List(net.Adapters(d).Select(i=>$"{net.AdapterName(i)}  {AdapterMac.Of(i)}"));
                case "arp" when p.Count==2 && Token(1)=="-a":
                    var arp=net.ArpEntries(d);
                    return arp.Count==0?"No dynamic IPv4 ARP entries.":List(
                        arp.GroupBy(r=>(r.Adapter,r.AdapterIPv4)).Select(g=>
                            $"Interface: {g.Key.AdapterIPv4} ({g.Key.Adapter})"+Environment.NewLine+
                            "  Internet Address   Physical Address    Type"+Environment.NewLine+
                            List(g.Select(e=>$"  {e.Address,-18} {e.PhysicalAddress,-19} dynamic"))));
                case "ipconfig" when p.Count==2 && Token(1)=="/all":
                    return FullIpConfig(lab,net,d);
                case "ipconfig" or "get-netipconfiguration" when p.Count==1 || p.Count==2 && Token(1)=="/all":
                    return List(net.Interfaces(d).Select((i,n)=>$"Interface {n+1}  IPv4 {i.Address.IPv4}/{i.Address.Prefix4}  GW {i.Address.Gateway4} | IPv6 {i.Address.IPv6}/{i.Address.Prefix6}  GW {i.Address.Gateway6} | DNS {i.Address.Dns}"));
                case "domain" when p.Count == 3 && Token(1)=="new": return $"Domain {svc.CreateDomain(d,p[2]).Name} ready.";
                case "ou" when p.Count == 3 && Token(1)=="add": svc.AddOu(d,p[2]); return "OU created.";
                case "user" when p.Count == 5 && Token(1)=="add": svc.AddUser(d,p[2],p[3],p[4]); return "User created.";
                case "group" when p.Count == 3 && Token(1)=="add": svc.AddGroup(d,p[2]); return "Group created.";
                case "group" when p.Count == 4 && Token(1)=="member": svc.AddMember(d,p[2],p[3]); return "Membership set.";
                case "dns" when p.Count == 2 && Token(1)=="enable": svc.DnsEnable(d); return "DNS enabled.";
                case "dns" when p.Count == 4 && Token(1)=="add": svc.DnsAdd(d,p[2],p[3]); return "Record added.";
                case "nslookup" when p.Count is 2 or 3: return Lookup(svc.Lookup(d,p[1],p.Count==3?p[2]:null),p[1]);
                case "resolve-dnsname" when p.Count==2 || p.Count==4 && Token(2)=="-server": return Lookup(svc.Lookup(d,p[1],p.Count==4?p[3]:null),p[1]);
                case "dhcp" when p.Count==7 && Token(1)=="scope" && IpMath.TryIPv4Prefix(p[4],out var prefix):
                    svc.SetScope(d,p[2],p[3],prefix,Optional(p[5]),Optional(p[6])); return "DHCP scope enabled.";
                case "dhcp" when p.Count==3 && Token(1)=="remove":
                    svc.RemoveScope(d,p[2]); return "DHCP scope removed.";
                case "dhcp" when p.Count==4 && Token(1)=="reserve":
                    svc.ReserveAddress(d,lab.Find(p[3])??throw new InvalidOperationException("Unknown lab client."),p[2]); return "DHCP reservation set.";
                case "join" when p.Count is 2 or 3: svc.Join(d,p[1],p.Count==3?p[2]:"Computers"); return $"Joined {d.Domain}.";
                case "add-computer" when p.Count==3 && Token(1)=="-domainname": svc.Join(d,p[2]); return $"Joined {d.Domain}.";
                case "signin-local" when p.Count==3 && d.Kind==DeviceKind.Server:
                    svc.SignInConsole(d,@".\"+p[1],p[2]); return $"Signed in as {WorkstationAccounts.Identity(d)}.";
                case "signin-local" when p.Count==3:
                    WorkstationAccounts.SignInLocal(d,p[1],p[2]); return $"Signed in as {WorkstationAccounts.Identity(d)}.";
                case "signin" when p.Count==3 && d.Kind==DeviceKind.Server:
                    svc.SignInConsole(d,p[1],p[2]); return $"Signed in as {WorkstationAccounts.Identity(d)}.";
                case "signin" when p.Count==3: svc.SignIn(d,p[1],p[2]); return $"Signed in as {d.SignedIn}.";
                case "signout" when p.Count==1: WorkstationAccounts.SignOut(d); return "Signed out.";
                case "whoami" when p.Count==1: return WorkstationAccounts.Identity(d);
                case "gpo" when p.Count==6 && Token(1)=="link": svc.SetPolicy(d,p[2],p[3],p[4],p[5]); return "Policy linked.";
                case "gpresult" when p.Count==1 || p.Count==2 && Token(1)=="/r":
                    return List(svc.AppliedPolicies(d).Select(x=>$"{x.Name}  {x.Ou}  {x.Key}={x.Value}"));
                case "share" when p.Count==3 && Token(1)=="add": svc.Share(d,p[2]); return "Share created.";
                case "acl" when p.Count==6 && Token(2) is "share" or "ntfs" && Token(5) is "allow" or "deny":
                    svc.SetAcl(d,p[1],Token(2)=="ntfs",p[3],Right(p[4]),Token(5)=="allow"); return "ACL updated.";
                case "net" when p.Count is 3 or 4 && Token(1)=="use":
                    if (!p[2].StartsWith(@"\\",StringComparison.Ordinal)) return @"Use \\SERVER\SHARE.";
                    var unc = p[2][2..].Split('\\');
                    if (unc.Length!=2 || lab.Find(unc[0]) is not { } server) return @"Unknown \\SERVER\SHARE.";
                    return svc.AccessShare(d,server,unc[1],p.Count==4?Right(p[3]):Access.Read) ? "Access granted." : "Access denied.";
                case "get-aduser" when p.Count==1: return List(svc.DomainOn(d).Users.Select(u=>$"{u.Name}  OU={u.Ou}  Enabled={u.Enabled}"));
                case "get-adgroup" when p.Count==1: return List(svc.DomainOn(d).Groups.Select(g=>$"{g.Name}: {string.Join(", ",g.Users)}"));
                case "get-adcomputer" when p.Count==1: return List(svc.DomainOn(d).Computers.Select(c=>$"{c.Name}  OU={c.Ou}"));
                case "get-adorganizationalunit" when p.Count==1: return List(svc.DomainOn(d).Ous);
                case "get-gpo" when p.Count==1: return List(svc.DomainOn(d).Policies);
                case "get-dnsserverresourcerecord" when p.Count==1: return List(d.Server.Records);
                case "get-dhcpserverv4scope" when p.Count==1:
                    return List(d.Server.DhcpScopes.Select(s=>$"{s.Start}–{s.End}/{s.Prefix}; {s.Leases.Count} lease(s); {s.Reservations?.Count??0} reservation(s)"+(s.LeaseMinutes is int m?$"; lease {m} min":"")));
                case "get-smbshare" when p.Count==1:
                    return List(d.Server.Shares.Select(s=>$"{s.Name}  Share={s.ShareAcl.Count} ACE(s)  NTFS={s.NtfsAcl.Count} ACE(s)"));
                case "get-winevent" when p.Count==1: return List(lab.Events.Where(e=>e.Source==d.Name).TakeLast(30).Reverse());
                case "snmpget" or "snmpwalk": return new Snmp(lab).Command(d,p);
                case "syslog" when p.Count==1:
                    if (d.Kind!=DeviceKind.Server) return "Select a lab server: servers collect router Syslog messages.";
                    return List(new Syslog(lab).Collected(d).TakeLast(30).Reverse());
                case "netstat" when p.Count == 1 || p.Count == 2 && Token(1) is "-ano" or "-an" or "-a":
                    var listeners = new TransportEngine(lab).Listeners(d);
                    return listeners.Count == 0
                        ? "No active TCP/UDP listeners on this device."
                        : "Proto Local Address            State       Service" + Environment.NewLine + List(listeners);
                case "tnc" or "test-netconnection" when p.Count is 4 or 5 && Token(2) == "-port" && int.TryParse(p[3], out var tncPort):
                    bool udp = p.Count == 5 && Token(4) == "-udp";
                    if (p.Count == 5 && !udp) return "Usage: tnc <IP|device> -port <1-65535> [-udp]";
                    var tr = udp
                        ? new TransportEngine(lab).SendUdp(d, p[1], tncPort, learnArp: true)
                        : new TransportEngine(lab).ConnectTcp(d, p[1], tncPort, learnArp: true);
                    lab.Log(d.Name, tr.ToString());
                    return tr
                        + (tr.Segments.Count > 0 ? Environment.NewLine + "Transport:" + Environment.NewLine + List(tr.Segments) : "")
                        + Environment.NewLine + "OSI Model (L1-L7):" + Environment.NewLine + tr.Osi.Format();
                case "osi" when p.Count is 2 or 4:
                    TransportProtocol? osiProto = null;
                    int? osiPort = null;
                    if (p.Count == 4)
                    {
                        osiProto = Token(2) switch
                        {
                            "tcp" => TransportProtocol.Tcp,
                            "udp" => TransportProtocol.Udp,
                            _ => throw new InvalidOperationException("Use osi <IP|device> or osi <IP|device> <tcp|udp> <1-65535>.")
                        };
                        if (!int.TryParse(p[3], out var parsedPort) || parsedPort is < 1 or > 65535)
                            throw new InvalidOperationException("Port must be between 1 and 65535.");
                        osiPort = parsedPort;
                    }
                    return "OSI Model (L1-L7):" + Environment.NewLine + new TransportEngine(lab).InspectOsi(d, p[1], osiProto, osiPort, learnArp: false).Format();
                case "roles" when p.Count==1:
                    return $"Domain controller: {d.Server.Directory?.Name??"(none)"} | DNS: {d.Server.DnsEnabled} | DHCP: {d.Server.DhcpScopes.Any()} | Shares: {d.Server.Shares.Count} | Joined: {(d.Domain==""?"(none)":d.Domain)}";
                default: return "Command or arguments not supported. Enter help for the simulated command list.";
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { return $"ERROR: {ex.Message}"; }
    }
}
