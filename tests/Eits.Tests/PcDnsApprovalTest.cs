using Eits.Core;

static class PcDnsApprovalTest
{
    public static void Run()
    {
        var lab=new LabState();
        var pc=lab.Add(DeviceKind.Computer,0,0);
        WorkstationAccounts.SignInLocal(pc,"student",WorkstationAccounts.PracticePassword);
        var session=pc.DesktopSessionId;
        var events=lab.Events.Count;
        const string address="10.8.7.6";
        void Approve(string name,string password,string dns=address)
            =>WorkstationAccounts.SetDnsWithLocalApproval(lab,pc,session,name,password,dns);
        Reject(()=>Approve("administrator","wrong-password"));
        Reject(()=>Approve(@"CORP\administrator",WorkstationAccounts.PracticePassword));
        Reject(()=>Approve(@"PC99\administrator",WorkstationAccounts.PracticePassword));
        Reject(()=>Approve("student",WorkstationAccounts.PracticePassword));
        Reject(()=>Approve(@".\administrator",WorkstationAccounts.PracticePassword,"not-an-ip"));
        Reject(()=>WorkstationAccounts.SetDnsWithLocalApproval(new LabState(),pc,session,
            "administrator",WorkstationAccounts.PracticePassword,address));
        Reject(()=>WorkstationAccounts.SetDns(lab,pc,address));
        if(pc.Network.Dns.Length!=0||lab.Events.Count!=events)throw new Exception("A refused approval changed the lab.");
        Approve(pc.Name+@"\administrator",WorkstationAccounts.PracticePassword);
        if(pc.Network.Dns!=address||pc.DesktopSessionId!=session||pc.LocalRole!=LocalPcRole.Standard||
            pc.SignedIn.Length!=0||WindowsRights.CanChangeClientDns(lab,pc))
            throw new Exception("The approval changed session rights or did not write DNS.");
        Reject(()=>WorkstationAccounts.SetDns(lab,pc,"10.0.0.4"));
        WorkstationAccounts.SignOut(pc);
        Reject(()=>Approve("administrator",WorkstationAccounts.PracticePassword,"10.0.0.5"));
        WorkstationAccounts.SignInLocal(pc,"student",WorkstationAccounts.PracticePassword);
        Reject(()=>Approve("administrator",WorkstationAccounts.PracticePassword,"10.0.0.5"));
        if(pc.Network.Dns!=address||lab.Events.Count!=events+1||
            lab.Events.Any(e=>e.Message.Contains(WorkstationAccounts.PracticePassword,StringComparison.Ordinal)||
                              e.Message.Contains("wrong-password",StringComparison.Ordinal)))
            throw new Exception("Stale approval changed DNS, or an approval logged a credential.");
    }

    static void Reject(Action action)
    {
        try { action(); }
        catch(InvalidOperationException){return;}
        throw new Exception("Expected the DNS operation to be refused.");
    }
}
