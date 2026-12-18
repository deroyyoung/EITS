using Eits.Core;

static class LinkTimingTests
{
    static void Check(bool pass, string message)
    {
        if (!pass) throw new Exception(message);
    }

    public static void SeededProbe()
    {
        var lab = new LabState();
        var source = lab.Add(DeviceKind.Computer, 10, 10);
        var bridge = lab.Add(DeviceKind.Switch, 100, 10);
        var destination = lab.Add(DeviceKind.Computer, 200, 10);
        source.Network.IPv4 = "10.60.0.1";
        destination.Network.IPv4 = "10.60.0.2";
        source.Network.Prefix4 = destination.Network.Prefix4 = 24;
        var left = lab.Connect(source, bridge);
        var right = lab.Connect(bridge, destination);

        var shell = new LabShell(lab);
        Check(shell.Run(source,$"linkprofile {bridge.Name} 10 0 0").StartsWith("Link timing profile set"),"Setting the console profile failed.");
        Check(shell.Run(destination,$"linkprofile {bridge.Name} 30 0 0").StartsWith("Link timing profile set"),"Setting the second profile failed.");
        var before = Persistence.Encode(lab);
        int revision = lab.Revision;
        string command = $"ping {destination.Network.IPv4} -timed 13";
        string result = shell.Run(source,command);
        Check(result.StartsWith("PASS") && result.Contains("Simulated elapsed: 80 ms"),result);
        Check(shell.Run(source,command) == result && lab.Revision == revision && Persistence.Encode(lab) == before,"Timed probe must be repeatable and read-only.");
        var restored = Persistence.Decode(before);
        Check(new LabShell(restored).Run(restored.Get(source.Id),command) == result,"Save/reopen changed the seeded probe.");
        try { Persistence.Decode(before.Replace("\"DelayMs\": 10","\"DelayMs\": -1")); throw new Exception("Invalid timing accepted."); }
        catch (InvalidDataException) { }
        var rejected = shell.Run(source,$"linkprofile {bridge.Name} 10 11 0");
        Check(rejected.StartsWith("Use delay") && left.Timing is { DelayMs: 10, JitterMs: 0 },"Invalid settings changed the cable.");

        left.Timing = new(10,5,0);
        var engine = new NetworkEngine(lab);
        var outcomes = Enumerable.Range(0,64).Select(i=>engine.Send(source,destination.Network.IPv4,linkTimingSeed:(uint)i)).ToList();
        Check(outcomes.All(x=>x.Success && x.SimulatedElapsedMs is >= 70 and <= 90) &&
            outcomes.Select(x=>x.SimulatedElapsedMs).Distinct().Count() > 1,"Jitter was absent or outside the round-trip bounds.");
        right.Timing = new(30,0,10000);
        var dropped = engine.Send(source,destination.Network.IPv4,linkTimingSeed:13);
        Check(!dropped.Success && dropped.Message.Contains("configured link loss") &&
            dropped.Steps.Any(s=>s.Stage == PacketStage.Failed && s.CableId == right.Id) &&
            !dropped.Steps.Any(s=>s.Stage == PacketStage.Receive && s.DeviceId == destination.Id),"Configured loss was not attributed to the dropped cable.");
        Check(engine.Send(source,destination.Network.IPv4).Success,"Ordinary ping should stay unchanged in this opt-in slice.");
        right.Enabled = false;
        var disabled = engine.Send(source,destination.Network.IPv4,linkTimingSeed:13);
        Check(!disabled.Success && !disabled.Message.Contains("configured link loss"),"Disabled cable must not be reported as configured loss.");
        Check(shell.Run(source,$"linkprofile {bridge.Name} clear") == "Link timing profile cleared." && left.Timing is null,"Clear failed.");
    }
}
