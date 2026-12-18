using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Eits.Core;
using NetAccess = Eits.Core.Access;

var tests = new (string Name,Action Test)[] {
    ("seeded link timing repeats, survives reopen, and reports cable loss",LinkTimingTests.SeededProbe),
    ("First Steps lab starts unsolved, grades each objective and reaches 4/4 when solved",FirstSteps),
    ("First Steps requires the right cable, address and a logged ping and survives save",FirstStepsGrading),
    ("First Steps does not credit a successful ping to a third PC as the PC02 ping",FirstStepsRejectsWrongPing),
    ("First Steps does not credit a reply from 10.77.1.200 as the 10.77.1.20 ping",FirstStepsRejectsPrefixMatch),
    ("First Steps text in Tutorial 11 and the observer scorecard matches the lab, its exact results and save/reopen",FirstStepsMatchesTutorialText),
    ("First Steps step 5 shows the ping command and its expected output on their own lines",FirstStepsCommandStandsApart),
    ("Text Size has three saved choices, a larger Standard default, and stays separate from the theme",TextSizeSettings),
    ("desktop font sizes all follow the shared Text Size resources",DesktopTextSizeResources),
    ("runnable commands show the command word in capitals, keep arguments as typed, and still run",CommandDisplay),
    ("console help lists one command per line under headings",ConsoleHelpReadable),
    ("tutorial steps mark the commands they ask you to run",TutorialInlineCommands),
    ("the Practice lab brief uses a reading line height that follows Text Size",ReadingLineHeight),
    ("practice lab briefs show commands on their own lines, separate from expected output",BriefCommands),
    ("first launch opens First Steps and Routing stays the next suggested lab",FirstLaunchLab),
    ("minimizing a workspace says how to bring it back, and only a running PC promises its session",WorkspaceMinimizeStatus),
    ("first-run tour script and settings are safe and complete",FirstRunTourSettings),
    ("Start Here opens First Steps and will not replace an unsaved lab without a yes",StartHereEntry),
    ("workspace theme text stays readable on the dark blue workspace and was not on white",WorkspaceThemeContrast),
    ("light and dark themes share brush keys and meet WCAG AA",LightAndDarkThemeContrast),
    ("light theme focus rings, primary button contrast, high-contrast pairings, and pinned Windows screens",LightThemeFocusAndHighContrastAudit),
    ("theme preference defaults to Dark and round-trips without clearing the tour",ThemePreferenceRoundTrip),
    ("window placement keeps a centered or restored window inside the work area",WindowPlacementFits),
    ("DHCP relay selects per-VLAN scopes and preserves leases and helper configuration",DhcpRelayScopes),
    ("Address Plan flags conflicts without editing the lab",AddressPlanInventory),
    ("Address Plan warns about duplicate IPv4 on one broadcast domain and static addresses in a pool that serves them, not on isolated VLANs",AddressPlanWarningReview),
    ("canvas shortcuts fire only with canvas focus and no modifier",CanvasShortcutGating),
    ("grade report keeps the pane text and summarizes pass or fail",GradeReportSummary),
    ("Legacy DHCP scopes reopen with their original gateway settings",DhcpLegacyGateway),
    ("Editing a selected DHCP scope replaces only that scope",DhcpScopeEdits),
    ("DHCP relay obeys the forward and return firewall policies",DhcpRelayFirewall),
    ("router startup config preserves routes, address and safe hostname reload",RouterStartupConfig),
    ("switch startup config restores by link identity and survives save",SwitchStartupConfig),
    ("router reload restores tagged config and leaves peer ARP transient",TaggedStartupConfig),
    ("offline help searches and allows only bundled official references",StudyHelp),
    ("Workstation local roles, monotonic session boundaries and restricted settings", WorkstationRoles),
    ("a standard account cannot change PC DNS and the address stays",StandardCannotChangePcDns),
    ("PC DNS approval validates the current session and changes only DNS",PcDnsApprovalTest.Run),
    ("TCP transport: deterministic ephemeral port, 3-way handshake, graceful close and RST refusal",TransportOsiTests.TcpHandshakeRefusedAndClose),
    ("firewall rules distinguish TCP/UDP transport and port, detect asymmetric return timeout and persist",TransportOsiTests.FirewallDistinguishesTransportAndPortAndReturnPath),
    ("UDP transport: request/reply, one-way Syslog/514 and ICMP port unreachable refusal",TransportOsiTests.UdpExchangeOneWayAndPortUnreachable),
    ("OSI 7-layer breakdown pinpoints healthy, L4 refused and L1 offline states",TransportOsiTests.OsiSevenLayerBreakdownPinpointsFailureLayer),
    ("console commands netstat, tnc/test-netconnection and osi work offline",TransportOsiTests.ConsoleCommandsNetstatTncAndOsi),
    ("router extended ACLs match tcp/udp and eq port, format in IOS style, persist and reload",TransportOsiTests.RouterExtendedAclMatchesTcpUdpAndPort),
    ("stateful firewall allows established return traffic without reverse rules and validates on load",TransportOsiTests.StatefulFirewallAllowsEstablishedReturnTrafficAndPersists),
    ("Transport & OSI guided lab grades staged router ACL and service listener repairs and survives save/reopen",TransportOsiTests.TransportOsiGuidedLabWalkthroughAndGrading),
    ("PAT overload shares one outside IP across multiple inside PCs with distinct ports and survives reload",TransportOsiTests.PatOverloadSharesSingleOutsideIpAcrossMultipleInsidePcsAndReloads),
    ("asymmetric routing across two stateful firewalls drops return SYN-ACK until symmetry is restored",TransportOsiTests.AsymmetricRoutingThroughTwoStatefulFirewallsDropsReturnTraffic),
    ("unmapped TCP/UDP ports never match legacy ICMP rules and refused vs timed-out outcomes are deterministic",TransportOsiTests.UnmappedTcpUdpPortsDoNotMatchIcmpRulesAndOutcomesAreDeterministic),
    ("router extended ACL eq port matches destination port only and persistence rejects port without transport or bad TransportProtocol",TransportOsiTests.RouterAclDestinationPortAndFirewallPersistenceValidation),
    ("a standard sign-in on a server cannot change DNS and the record list stays",StandardOnServerCannotChangeDns),
    ("a standard sign-in on a server cannot change directory objects and the user list stays",StandardOnServerCannotChangeDirectory),
    ("Dns Admins can change server DNS but not a PC adapter or users",DnsAdminsCanChangeDnsButNotUsers),
    ("a promoted DC with an empty Domain still treats Domain Admins as Administrator",PromotedDcDomainAdminIsAdministrator),
    ("shares, ACLs and DHCP require an administrator sign-in",ServerShareAclAndDhcpNeedAnAdministrator),
    ("an unsigned server console can still change DNS and directory objects",UnsignedServerConsoleIsLocalAdmin),
    ("signin-local is a local account and signin is a domain account",SignInLocalIsNotDomain),
    ("a failed domain sign-in leaves the current session in place",FailedDomainSignInKeepsTheSession),
    ("PC sign-in tiles: local tiles on every PC, Other user only when joined",PcSignInTiles),
    ("Server Manager dashboard lists installed roles and does not invent health data",ServerManagerDashboardTiles),
    ("Add Roles and Features: Cancel on any page leaves the lab unchanged",AddRolesWizardCancelChangesNothing),
    ("Add Roles and Features installs only the selected roles through the existing role paths",AddRolesWizardInstallsSelectedRoles),
    ("Add Roles and Features installs DNS and DHCP on a fresh server with no scope",AddRolesWizardFreshDnsAndDhcp),
    ("Add Roles and Features blocks a multi-role install when the DHCP scope is invalid and changes nothing",AddRolesWizardBlocksInvalidScope),
    ("Add Roles and Features keeps the server rights checks and a refusal installs nothing",AddRolesWizardKeepsRights),
    ("Add Roles and Features replaces the dashboard Add roles panel and names every wizard control",AddRolesWizardMarkup),
    ("a local sign-in ends the domain session",LocalSignInEndsDomainSession),
    ("a server sign-in name selects local or domain",ServerLogonChoosesLocalOrDomain),
    ("the server console signs in a local administrator or a directory account",ServerConsoleSignsInLocalAndDomain),
    ("joined member server console signs in domain users through its controller",MemberServerConsoleSignsInDomainUsers),
    ("the credential prompt names a member server's joined domain",CredentialPromptNamesJoinedMemberDomain),
    ("a wrong server password starts no session",ServerWrongPasswordStartsNoSession),
    ("a wrong server password keeps the other kind of session on a DC and a member server",ServerWrongPasswordKeepsOtherSession),
    ("simulated elevation checks an administrator and leaves the session",ServerElevationLeavesTheSession),
    ("a UAC approval lasts only for the desktop session that gave it",ElevationGrantEndsWithSession),
    ("Server Manager tiers and UAC: administrators allowed, standard users denied, member servers ask their controller",ServerManagerElevationTiers),
    ("an MMC refusal is the Core message and changes nothing",MmcRefusalIsTheCoreMessage),
    ("ADUC: Domain Admins and the local administrator manage users and groups; standard and Dns Admins sign-ins change nothing",AducRightsMatrix),
    ("a host record type has to match the address family",HostRecordTypeMatchesAddress),
    ("DHCP address leases list the client and the reservation",DhcpLeaseReportNamesTheClient),
    ("IPv4 properties select DHCP only from a matching lease",Ipv4PropertiesSelectDhcpOrStatic),
    ("DHCP address leases show a renewed reservation once, as active, sorted by address",DhcpLeaseReportMergesActiveReservations),
    ("Simulated files share model state, persist, and reject invalid paths", WorkstationDisk),
    ("Fresh simulated disk counts default folders before mutation at the lab limit", WorkstationDiskLimit),
    ("IPv4 and IPv6 parsing, subnet masks, boundaries",Ip),
    ("endpoint and cable validation",ValidateTopology),
    ("same VLAN IPv4 and IPv6 and disabled port",SameVlan),
    ("VLAN isolation and mismatched trunk",Vlans),
    ("IPv4 and IPv6 connected route with return path",Routing),
    ("longest-prefix static route",Static),
    ("router console mode, shared interface config and persistence",RouterInterfaceConsole),
    ("router contextual ? help lists next words for the current mode and changes nothing",RouterContextHelp),
    ("switch contextual ? help follows the mode and port-channel scope and changes nothing",SwitchContextHelp),
    ("contextual ? help covers every command named in router and switch help in each mode",ContextHelpCoversHelp),
    ("change-window snapshots record router show output and compare pre- and post-check without changing the lab",RouterChangeSnapshots),
    ("change-window snapshots record switch show output, refuse mismatched devices and survive a powered-off device",SwitchChangeSnapshots),
    ("change-window snapshot store keeps one in-memory pair per device, clears on lab switch, and wires router/switch desktop consoles",ChangeSnapshotStorePerDeviceAndLabSwitch),
    ("router show archive config differences lists running vs startup changes and changes nothing",RouterConfigDifferences),
    ("switch show archive config differences lists running vs startup changes and changes nothing",SwitchConfigDifferences),
    ("router route table reflects IPv4 and IPv6 configuration and link eligibility",RouteTable),
    ("router CLI static route affects simulated forwarding",RouterRouteConsole),
    ("tagged router subinterfaces route both ways and obey trunk membership",RouterOnAStick),
    ("router subinterface save imports reject duplicate tags and wrong devices",RouterSubinterfaceInvalid),
    ("switch CLI modes, port status, VLAN and trunk views read the shared lab",SwitchConsoleViews),
    ("switch CLI access VLAN, trunk and shutdown change simulated forwarding and persist",SwitchConsoleForwarding),
    ("switch CLI rejects malformed VLANs, ports and modes without changing the lab",SwitchConsoleRejects),
    ("RSTP elects a root, blocks one redundant link and reconverges after failure",RstpTriangle),
    ("RSTP bridge priority and port cost change the root and forwarding path",RstpPriorityAndCost),
    ("RSTP full mesh forwards on a loop-free tree in every custom topology",RstpMesh),
    ("RSTP settings save, reopen, reload from startup-config and reject bad values",RstpPersistence),
    ("RSTP root path cost past the 32-bit signed range still prefers the cheaper route",RstpLongPathCost),
    ("routing loop is detected",Loop),
    ("firewall default deny and ordered allow rules",Firewall),
    ("EtherChannel bundles parallel switch cables, balances by source MAC and survives member loss",LacpBundle),
    ("EtherChannel suspends mode, VLAN and neighbor mismatches and configures port-channels as one",LacpMismatch),
    ("EtherChannel CLI rejects bad groups, mixed modes and oversized bundles without changing the lab",LacpRejects),
    ("EtherChannel settings save, reopen, reload from startup-config and reject bad lab files",LacpPersistence),
    ("RSTP treats a port-channel as one port with a bandwidth-based cost and fails over around it",LacpSpanningTree),
    ("port security learns up to its maximum and err-disables on violation; checks stay read-only",PortSecurityShutdown),
    ("port security restrict, protect, static addresses and maximum behave like IOS",PortSecurityModes),
    ("port security CLI rejects trunks, port-channels and bad addresses without changing the lab",PortSecurityRejects),
    ("port security settings save, reopen, reload from startup-config and reject bad lab files",PortSecurityPersistence),
    ("lab clock and NTP sync routers through the simulated path, fail closed and save only settings and lab time",NtpChain),
    ("clock set, NTP commands and malformed NTP or lab time in lab files are rejected",NtpRejects),
    ("routers send Syslog one way to lab servers with their own clock, filter by trap level and report drops",SyslogDelivery),
    ("Syslog settings and collected messages save, reload from startup-config and reject malformed lab files",SyslogPersistence),
    ("read-only SNMP answers lab PCs only with the right community over a working round trip",SnmpPolling),
    ("SNMP dashboard reads leave ARP and port security untouched; console queries are real traffic",SnmpReadsDoNotCommit),
    ("SNMP agent settings keep their case, save, reload from startup-config and reject malformed lab files",SnmpPersistence),
    ("SNMP polls over OSPF-learned routes and through static NAT; startup-config and reload keep OSPF and the agent together",SnmpOverOspfAndNat),
    ("Syslog crosses OSPF-learned routes, leaving router ospf mode logs CONFIG_I, and a collector behind static NAT sees the translated source",SyslogOverOspfAndNat),
    ("NTP syncs over OSPF-learned routes; running-config, reload and save/reopen keep OSPF and NTP together",NtpOverOspf),
    ("DHCP snooping drops a rogue server's offers on untrusted ports and learns bindings for trusted leases",DhcpSnoopingBlocksRogueServer),
    ("DHCP snooping checks relayed replies on the client-side and server-side switches",DhcpSnoopingRelayPaths),
    ("DHCP snooping checks the reply's own EtherChannel member, which can differ from the discover's",DhcpSnoopingEtherChannelReply),
    ("a DHCP reply that cannot reach the client leases nothing and learns no snooping binding",DhcpSnoopingUnreachableReply),
    ("DHCP snooping saves to running and startup config, survives reload and reopen, and rejects malformed files",DhcpSnoopingConfigAndFiles),
    ("VRRP elects a master, fails over with the same gateway and virtual MAC, honors preemption and the address owner, and fails clearly",VrrpGatewayFailover),
    ("VRRP elects per LAN, so separate LANs can reuse a group, and decides preemption per backup",VrrpSegmentsAndPreemption),
    ("VRRP saves to running and startup config, survives reload, the cable inspector and reopen, works on subinterfaces and rejects bad input",VrrpConfigAndFiles),
    ("VRRP ARP entries and one-way segments",VrrpArpAndOneWaySegments),
    ("a VRRP virtual gateway enforces the master port inbound ACL before and after takeover",VrrpGatewayAppliesIngressAcl),
    ("VRRP with OSPF uplinks: backup takeover and preemptive restore, real hop addresses in tracert, save/reopen mid-failover, no tracking",VrrpOspfTakeoverAndRestore),
    ("tracert shows per-hop time exceeded, unreachable reports and timeouts",TracertHops),
    ("tracert handles firewalls and routing loops",TracertFirewallAndLoop),
    ("tracert probes stop where their TTL runs out and reach past 24 hops",TracertTtlLimits),
    ("tracert stays bounded through forward loops after a tail, return-path loops and the 255-hop limit",TracertBoundedLoops),
    ("tracert through static NAT: outside hops answer the global address and the NAT router translates back",TracertThroughNat),
    ("legacy fault corpus: load, legacy form, re-save, grade, export and reads never repair a learner fault",LegacyFaultCorpus),
    ("Tutorial 12 starter lab opens with the link fault, survives save/reopen and grades the NAT goal",SmallOfficeStarterLab),
    ("seeded fault preview: same seed gives the same repairable fault, the source is never changed or overwritten, and No Hints reveals no fix",SeededFaultPreview),
    ("generate practice copy flow: seed parsing, incompatible topologies, untouched source file, repeatable repairable copy and No Hints isolation",GeneratePracticeCopyFlowAndIncompatibleTopologies),
    ("VLSM planner: prefix boundaries, /31 and /32, non-overlap with full coverage, the capacity rule, stable output and all-or-nothing failures",VlsmPlannerCore),
    ("LACP lab: passive/passive fault, bundle and connectivity before, during and after a member failure, saved and variants",LacpMemberFailureLab),
    ("VLAN trunk lab: mode and allowed-list faults, every quoted output, save/reload/reopen and variants",VlanTrunkLab),
    ("IPv4 duplicate-address lab: checked baseline, Address Plan warnings, both fixes, variants and save/reopen",Ipv4DuplicateAddressLab),
    ("router ACLs isolate a guest LAN inbound, deny stateless return traffic, count console matches and permit undefined lists",RouterAclGuestIsolation),
    ("capstone evidence worksheet: every command runs on the failover lab, links resolve, and it holds no cause or fix",CapstoneEvidenceWorksheet),
    ("router ACLs filter forwarded traffic outbound, skip router-originated traffic, apply per VLAN subinterface and only to IPv4",RouterAclOutboundAndSubinterfaces),
    ("router ACLs save to running and startup config, survive reload and reopen, report CLI errors and reject malformed files",RouterAclConfigAndFiles),
    ("router ACLs and static NAT follow IOS order: inbound before outside-to-inside NAT, outbound after inside-to-outside NAT",RouterAclNatOrder),
    ("shared product version: Core and tests use the versions declared in Directory.Build.props",SharedProductVersion),
    ("DNS-result goal: correct name and wrong IP, unreachable DNS, save/reopen, validation and older labs unchanged",DnsResultGoal),
    ("capstone goal checks: FULL adjacency with the expected peer, reach after reload on a copy, passive toward a LAN",CapstoneGoalChecks),
    ("capstone goal kinds: older labs re-save byte-identical, numbers are stable, and unknown kinds are refused",CapstoneGoalCompatibility),
    ("lab catalog: every shipped lab links existing files and opens at the grade it lists",LabCatalog),
    ("enterprise capstone baseline: HQ and two branches reach HQ services over OSPF, with relayed DHCP and DNS, and survive save/reopen",EnterpriseCapstoneBaseline),
    ("Capstone grading-gap matrix: candidate goal checks against every saved variant match the developer doc",CapstoneGradingGaps),
    ("capstone failover ticket: BR1 isolated by a carrier outage fails over through BR2 once the backup adjacency is repaired, survives reload and reopen, and returns to baseline",EnterpriseCapstoneFailover),
    ("capstone failover key: solved, unsaved, carrier, static-route, wrong-place and over-correction variants grade as documented, with the by-hand evidence that separates them",EnterpriseCapstoneGrading),
    ("DHCP relay classroom lab: a wrong VLAN 10 helper, repaired to the right scope, lease and gateway, kept after reopen and reload, with wrong-fix variants",DhcpRelayClassroomLab),
    ("DHCP scope exhaustion is per VLAN: a full Staff scope never allocates from the Servers scope, reservations hold, and the state survives save/reopen",DhcpScopeExhaustionIsolated),
    ("DNS or connectivity lab: same browser symptom, a DNS client fault and a gateway fault told apart by simulator output, both repaired and reopened",DnsOrConnectivityLab),
    ("cable inspector edits keep port security, EtherChannel, STP and subinterfaces, and reject trunks on secured ports",CableInspectorKeepsSettings),
    ("OSPF forms neighbors, installs shortest-path routes, follows cost changes and fails over",OspfRoutes),
    ("OSPF explains timer, subnet and router-ID mismatches and respects L2 reachability",OspfAdjacencyProblems),
    ("OSPF CLI rejects bad input; settings save, reopen, reload from startup-config and reject bad lab files",OspfPersistence),
    ("OSPF withdraws routes when links, routers or switches fail, recovers them exactly, and survives save and reopen mid-failure",OspfWithdrawalAndRecovery),
    ("DHCP exclusions: local and relayed allocation, reservation precedence, scope edits, exhaustion and saved labs",DhcpScopeExclusions),
    ("DHCP relay diagnostics: a reachable server with no DHCP service and a DHCP server with no matching scope give different errors; leases and success output are unchanged",DhcpRelayDiagnostics),
    ("static NAT translates inside sources and outside destinations, both directions, only across inside/outside",NatTranslates),
    ("static NAT CLI rejects conflicts; settings save, reopen, reload from startup-config and reject bad lab files",NatPersistence),
    ("static NAT keeps the router's own addresses, explains a clashing global, works over OSPF through a link failure, and reopens from a file",NatConflictsOspfAndReopen),
    ("router far interface answers IPv4 and IPv6 ping, not when down",GatewayInterfaces),
    ("firewall rules apply to traffic addressed to the firewall",FirewallSelf),
    ("duplicate on-link IP is rejected",Duplicate),
    ("clean-profile QA fixtures written by the .NET 8 baseline open, keep every setting, grade and behave as the baseline showed",QaCleanProfileFixtures),
    ("explicit packets learn scoped ARP next hops and stable MACs",ArpBehavior),
    ("ipconfig /all prints one field per line and preserves missing settings",IpconfigLayout),
    ("contiguous IPv4 masks normalize",IPv4MaskInputs),
    ("packet steps follow the topology and locate failures",PacketSteps),
    ("Office lab starter and complete console workflow",Office),
    ("DNS/DHCP lab grades repair stages and save/reopen",ClientConnectivity),
    ("Sales mapped drive workflow, policy scope, and share ACLs",SalesDriveWorkflow),
    ("Mapped drive policy validates paths, links and saved conflicts",MappedDrivePolicy),
    ("Sales onboarding accepts DriveMap S and a mapped S: drive",SalesOnboardingAcceptsMappedDrive),
    ("DHCP exhaustion, reserved IP, same lease and isolation",Dhcp),
    ("DNS A/AAAA and unreachable DNS",Dns),
    ("nslookup diagnostics: answer, non-existent name, wrong, stopped, duplicate and unreachable servers, named server, no side effects",NslookupDiagnostics),
    ("simulated browser resolves lab DNS and distinguishes service and path failures",Web),
    ("simulated browser falls back across DNS addresses",WebDnsFallback),
    ("served web image makes a separate simulated HTTP request and persists",WebImageHttp),
    ("HTTP follows simulated routing and protocol-specific rules in both directions",WebFirewall),
    ("custom lab export removes author state; guided copy supports repair and grading", CustomLabFlow),
    ("custom lab rejects invalid goals and ignores stale devices during learner grading", CustomLabValidation),
    ("Lab Builder stepper readiness does not grade or change the lab", LabBuilderStepper),
    ("Lab Builder preview leaves a no-preempt VRRP master in the live lab", LabBuilderPreviewLeavesNoPreemptMaster),
    ("DNS variants share the ticket but need different repairs and preserve saved progress",DnsOutageVariants),
    ("branch incident separates trunk, lease and DNS faults while keeping guests blocked",BranchIncident),
    ("help desk services lab grades staged repairs and actual mail without mutation",ServiceDesk),
    ("ticket queue lifecycle, notes, resolution and save/reopen",Tickets),
    ("ticket import validation and unchanged saves without tickets",TicketFiles),
    ("ticket numbers stay in range, reopen keeps full resolution, one active sample",TicketReviewFixes),
    ("lab mail preserves isolated inboxes and validates saved ownership",MailRoundTrip),
    ("SMTP and POP3 follow separate stateless ACLs",MailFirewall),
    ("domain join cannot use wrong DNS domain or offline DC",Join),
    ("Directory account properties and password reset preserve OU and memberships", DirectoryPropertiesReset),
    ("Deleted directory users preserve parent and groups, and restore with conflict checks", DirectoryRecycle),
    ("lab password is hashed and authentication checked",Auth),
    ("Group Policy follows computer or user OU",Policies),
    ("effective share/NTFS access, group allows, deny precedence",Shares),
    ("JSON round trip preserves cables, scopes, and directory, not sessions",RoundTrip),
    ("invalid files, schema, broken links, duplicate IDs rejected",InvalidFiles),
    ("legacy 0.x lab files from five earlier builds open, keep every setting on save, reopen, grade and run as before",LegacyLabFixtures),
    ("a newer lab schema or an unknown setting is refused with an update message and the file is left unchanged",FutureSchemaRefused),
    ("malformed enum, name, exercise and lease values rejected",MalformedImports),
    ("valid save with every enum value reopens unchanged",ValidImportRoundTrip),
    ("terminal history is bounded, restores drafts and skips credentials",TerminalHistorySafety),
    ("console does not invoke shell or echo credentials",ShellSafety),
    ("event log retention and grade is read-only",Events),
    ("pinned signed update manifest and SHA-256 verify exact installer bytes",UpdateManifestVerification),
    ("upgrade notice requires confirmed newer version and signed release notes",UpdateNoticePolicy),
    ("user guide bundles every docs/user-guide chapter in contents order",UserGuideCoverage),
    ("user guide links and anchors resolve inside the bundle or are flagged",UserGuideLinks),
    ("user guide keeps code, tables, lists and emphasis without raw Markdown",UserGuideRendering)
};
int failed=0;
foreach(var test in tests)
{
    try {test.Test();Console.WriteLine("PASS " +test.Name);}
    catch(Exception e) {failed++;Console.Error.WriteLine($"FAIL {test.Name}\n{e}");}
}
Console.WriteLine($"{tests.Length-failed}/{tests.Length} passed");
return failed>0?1:0;

static void T(bool ok,string? message=null){if(!ok) throw new Exception(message??"Expected true.");}
static void Eq<TValue>(TValue expected,TValue actual){if(!EqualityComparer<TValue>.Default.Equals(expected,actual)) throw new Exception($"Expected {expected}; got {actual}.");}
static string Rejected(Action a)
{
    try{a();}catch(InvalidOperationException e){return e.Message;}
    throw new Exception("Expected rejection.");
}
static void Reject(Action a)
{
    try{a();}catch(Exception e) when(e is InvalidOperationException or InvalidDataException or JsonException or ArgumentException){return;}
    throw new Exception("Expected rejection.");
}

static void DirectoryPropertiesReset()
{
    var lab=Exercises.Create(SalesDriveLab.Id,solved:true);var pc=lab.Find("PC01")!;var server=lab.Find("SRV01")!;
    var svc=new WindowsServices(lab);
    var user=SalesDriveLab.SalesUser;
    var profile=new DirectoryProfile("Sales Practice User","Lab user","sales1@corp.test","Training");
    svc.SetAccountProfile(server,user,profile);
    Reject(()=>svc.ResetAccountPassword(pc,user,"Practice-Updated!"));
    Reject(()=>svc.ResetAccountPassword(server,user,"short"));
    svc.ResetAccountPassword(server,user,"Practice-Updated!");
    Reject(()=>svc.SignIn(pc,user,SalesDriveLab.LabPassword));
    svc.SignIn(pc,user,"Practice-Updated!");
    var account=svc.GetAccountInfo(server,user);
    Eq("Sales",account.Ou);T(account.Groups.Contains("SalesStaff"));Eq(profile,account.Profile);
    T(svc.OpenMappedDrive(pc,'S'));
    T(lab.Events.All(e=>!e.Message.Contains("Practice-Updated!")));
    var json=Persistence.Encode(lab); T(!json.Contains("Practice-Updated!"));
    svc.SetAccountEnabled(server,user,false); Eq("",pc.SignedIn);
    Reject(()=>svc.SignIn(pc,user,"Practice-Updated!"));
    svc.SetAccountEnabled(server,user,true);
    svc.SignIn(pc,user,"Practice-Updated!");
    var reloaded=Persistence.Decode(Persistence.Encode(lab));var svc2=new WindowsServices(reloaded);
    Eq(profile,svc2.GetAccountInfo(reloaded.Find("SRV01")!,user).Profile);
}
static void DirectoryRecycle()
{
    var lab=Exercises.Create(SalesDriveLab.Id,solved:true);var pc=lab.Find("PC01")!;var server=lab.Find("SRV01")!;
    var svc=new WindowsServices(lab);var user=SalesDriveLab.SalesUser;
    svc.SignIn(pc,user,SalesDriveLab.LabPassword);
    svc.DeleteAccount(server,user);Eq("",pc.SignedIn);
    var item=svc.GetDeletedAccounts(server).Single();Eq("Sales",item.LastKnownOu);
    Reject(()=>svc.SignIn(pc,user,SalesDriveLab.LabPassword));
    var loaded=Persistence.Decode(Persistence.Encode(lab));
    var loadedServer=loaded.Find("SRV01")!;var loadedPc=loaded.Find("PC01")!;var loadedSvc=new WindowsServices(loaded);
    Eq(item.Id,loadedSvc.GetDeletedAccounts(loadedServer).Single().Id);
    Reject(()=>loadedSvc.RestoreAccount(loadedServer,item.Id,"Missing"));
    Eq(1,loadedSvc.GetDeletedAccounts(loadedServer).Count);
    loadedSvc.RestoreAccount(loadedServer,item.Id);
    loadedSvc.SignIn(loadedPc,user,SalesDriveLab.LabPassword);
    T(loadedSvc.GetAccountInfo(loadedServer,user).Groups.Contains("SalesStaff"));
    T(loadedSvc.OpenMappedDrive(loadedPc,'S'));
    loadedSvc.DeleteAccount(loadedServer,user);
    var newer=loadedSvc.GetDeletedAccounts(loadedServer).Single();
    loadedSvc.AddUser(loadedServer,user,"Users","Separate-123!");
    Reject(()=>loadedSvc.RestoreAccount(loadedServer,newer.Id));
    Eq("Users",loadedSvc.GetAccountInfo(loadedServer,user).Ou);
    Eq(1,loadedSvc.GetDeletedAccounts(loadedServer).Count);
}

static void RouterOnAStick()
{
    var lab=new LabState();
    var router=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);
    var a=lab.Add(DeviceKind.Computer,0,0);var b=lab.Add(DeviceKind.Server,0,0);
    var trunk=lab.Connect(router,sw);
    trunk.At(sw.Id).TaggedVlans=[10,20];
    lab.Connect(a,sw).At(sw.Id).AccessVlan=10;
    lab.Connect(b,sw).At(sw.Id).AccessVlan=20;
    a.Network.IPv4="10.10.10.50";a.Network.Gateway4="10.10.10.1";
    b.Network.IPv4="10.10.20.50";b.Network.Gateway4="10.10.20.1";
    var net=new NetworkEngine(lab);
    T(!net.Send(a,b.Network.IPv4).Success);
    var cli=new RouterConsole(lab,router);
    void Cmd(string line){var reply=cli.Execute(line);T(reply.Succeeded,reply.Text);}
    Cmd("enable");Cmd("configure terminal");Cmd("interface Gi0/0.10");
    T(!cli.Execute("ip address 10.10.10.1 255.255.255.0").Succeeded);
    T(!cli.Execute("encapsulation dot1q 20").Succeeded);
    Cmd("encapsulation dot1q 10");Cmd("ip address 10.10.10.1 255.255.255.0");
    Cmd("interface GigabitEthernet0/0.20");Cmd("encapsulation dot1q 20");Cmd("ip address 10.10.20.1 255.255.255.0");
    var ping=net.Send(a,b.Network.IPv4);
    T(ping.Success,ping.Message);
    T(ping.Trace.Any(x=>x.Contains("802.1Q VLAN 10")));
    T(ping.Steps.Any(x=>x.Stage==PacketStage.Reply && x.DeviceId==b.Id));
    T(net.Send(b,a.Network.IPv4).Success);
    T(cli.Routes().Any(row=>row.Destination=="10.10.20.0/24" && row.Interface=="Gi0/0.20"));
    Eq("",trunk.At(router.Id).Network.IPv4);

    b.Network.Gateway4="";
    var failed=net.Send(a,b.Network.IPv4);
    T(!failed.Success && failed.Message.StartsWith("Reply failed:"));
    b.Network.Gateway4="10.10.20.1";
    trunk.At(sw.Id).TaggedVlans.Remove(20);
    T(!net.Send(a,b.Network.IPv4).Success);
    trunk.At(sw.Id).TaggedVlans.Add(20);
    Cmd("shutdown");
    T(!net.Send(a,b.Network.IPv4).Success);
    T(net.Send(a,"10.10.10.1").Success);
    Cmd("no shutdown");
    Cmd("interface Gi0/0"); Cmd("shutdown");
    T(!net.Send(a,"10.10.10.1").Success);
    Cmd("no shutdown");Cmd("end");
    T(cli.Execute("show ip interface brief").Text.Contains("Gi0/0.20"));

    var reopened=Persistence.Decode(Persistence.Encode(lab));
    var second=new RouterConsole(reopened,reopened.Get(router.Id));
    T(new NetworkEngine(reopened).Send(reopened.Get(a.Id),b.Network.IPv4).Success);
    T(second.Execute("show ip route").Text.Contains("Gi0/0.20"));
    T(second.Execute("enable").Succeeded);
    T(second.Execute("configure terminal").Succeeded);
    T(second.Execute("no interface Gi0/0.20").Succeeded);
    T(!new NetworkEngine(reopened).Send(reopened.Get(a.Id),b.Network.IPv4).Success);
}
static void RouterSubinterfaceInvalid()
{
    var lab=new LabState();var r=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);
    var cable=lab.Connect(r,sw);
    cable.At(r.Id).Subinterfaces=[new(){Vlan=10},new(){Vlan=10}];
    Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    cable.At(r.Id).Subinterfaces=[new(){Vlan=4095}];
    Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    cable.At(r.Id).Subinterfaces=[new(){Vlan=10,Network=new(){IPv4="2001:db8::1"}}];
    Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    cable.At(r.Id).Subinterfaces=null;
    cable.At(sw.Id).Subinterfaces=[new(){Vlan=10}];
    Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
}
static void IPv4MaskInputs()
{
    foreach(var prefix in Enumerable.Range(0,33))
    {
        T(IpMath.TryIPv4Prefix(IpMath.IPv4Mask(prefix),out var bits));Eq(prefix,bits);
    }
    T(IpMath.TryIPv4Prefix("/26",out var slash));Eq(26,slash);
    T(!IpMath.TryIPv4Prefix("255.0.255.0",out _));
    T(!IpMath.TryIPv4Prefix("255.255.255.193",out _));
    T(!IpMath.TryIPv4Prefix("ffff:ffff::",out _));
    T(!IpMath.TryIPv4Prefix("33",out _));
    var shell=new LabShell(new());
    var cidr=shell.Run(null,"subnet 10.77.10.129/26");
    Eq(cidr,shell.Run(null,"subnet 10.77.10.129 255.255.255.192"));
    T(cidr.StartsWith("10.77.10.128/26"));
    T(shell.Run(null,"subnet 10.77.10.129 255.0.255.0").StartsWith("ERROR:"));
}
static void IpconfigLayout()
{
    var lab=new LabState();var pc=lab.Add(DeviceKind.Computer,0,0);
    var adapter=pc.Network;
    var shell=new LabShell(lab);
    string[] Lines()=>shell.Run(pc,"ipconfig /all").Split(Environment.NewLine,
        StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
    string Value(string[] lines,string label)
    {
        var line=lines.Single(x=>x.StartsWith(label+".",StringComparison.Ordinal));
        return line[(line.IndexOf(" : ",StringComparison.Ordinal)+3)..];
    }
    var unset=Lines();
    Eq("(not set)",Value(unset,"IPv4 Address"));Eq("(not set)",Value(unset,"Subnet Mask"));
    Eq("(not set)",Value(unset,"IPv6 Address"));Eq("(not set)",Value(unset,"DNS Server"));
    adapter.IPv4="10.77.30.100";adapter.Prefix4=24;adapter.Gateway4="10.77.30.1";
    adapter.IPv6="2001:db8:30::100";adapter.Prefix6=64;adapter.Gateway6="2001:db8:30::1";
    adapter.Dns="10.77.30.10";
    var data=Lines();
    Eq("Ethernet:",data[1]);Eq(9,data.Length);
    var mac=shell.Run(pc,"getmac").Split(' ',StringSplitOptions.RemoveEmptyEntries).Last();
    Eq(mac,Value(data,"Physical Address"));Eq("10.77.30.100",Value(data,"IPv4 Address"));
    Eq("255.255.255.0",Value(data,"Subnet Mask"));Eq("10.77.30.1",Value(data,"IPv4 Default Gateway"));
    Eq("2001:db8:30::100/64",Value(data,"IPv6 Address"));Eq("2001:db8:30::1",Value(data,"IPv6 Default Gateway"));
    Eq("10.77.30.10",Value(data,"DNS Server"));
    var sw=lab.Add(DeviceKind.Switch,20,0);
    T(shell.Run(sw,"ipconfig /all").Contains("No simulated IP adapters."));
}

static void ArpBehavior()
{
    var lab=new LabState();
    var router=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);
    var a=lab.Add(DeviceKind.Computer,0,0);var b=lab.Add(DeviceKind.Server,0,0);
    var trunk=lab.Connect(router,sw);
    trunk.At(sw.Id).TaggedVlans=[10,20];
    trunk.At(router.Id).Subinterfaces=[
        new(){Vlan=10,Network=new(){IPv4="10.10.10.1"}},
        new(){Vlan=20,Network=new(){IPv4="10.10.20.1"}}
    ];
    lab.Connect(a,sw).At(sw.Id).AccessVlan=10;
    lab.Connect(b,sw).At(sw.Id).AccessVlan=20;
    a.Network.IPv4="10.10.10.50";a.Network.Gateway4="10.10.10.1";
    b.Network.IPv4="10.10.20.50";b.Network.Gateway4="10.10.20.1";
    var net=new NetworkEngine(lab);var shell=new LabShell(lab);
    var aMac=AdapterMac.Of(net.Adapters(a).Single());
    var routerMac=AdapterMac.Of(net.Adapters(router).First());
    T(aMac!=routerMac);T(net.Adapters(router).All(i=>AdapterMac.Of(i)==routerMac));
    T(shell.Run(a,"getmac").Contains(aMac));T(shell.Run(a,"ipconfig /all").Contains(aMac));
    T(net.Send(a,b.Network.IPv4).Success);Eq(0,net.ArpEntries(a).Count);
    T(shell.Run(a,"ping SRV01").StartsWith("PASS"));
    var gateway=net.ArpEntries(a).Single();
    Eq("10.10.10.1",gateway.Address);Eq(routerMac,gateway.PhysicalAddress);
    T(shell.Run(a,"arp -a").Contains("dynamic"));
    Eq("Gi0/0.10",net.ArpEntries(router).Single(r=>r.Address==a.Network.IPv4).Adapter);
    Eq("Gi0/0.20",net.ArpEntries(router).Single(r=>r.Address==b.Network.IPv4).Adapter);
    var clash=lab.Add(DeviceKind.Computer,0,0);
    var clashPort=lab.Connect(clash,sw).At(sw.Id);
    clash.Network.IPv4=gateway.Address;clashPort.AccessVlan=20;
    T(net.Send(a,b.Network.IPv4,learnArp:true).Success);Eq(1,net.ArpEntries(a).Count);
    clashPort.AccessVlan=10;
    Eq(0,net.ArpEntries(a).Count);
    T(net.Send(a,b.Network.IPv4,learnArp:true).Message.Contains("duplicate"));
    Eq(0,net.ArpEntries(a).Count);
    clashPort.AccessVlan=20;
    Eq(0,net.ArpEntries(a).Count);
    T(net.Send(a,b.Network.IPv4,learnArp:true).Success);
    var reopened=Persistence.Decode(Persistence.Encode(lab));var other=new NetworkEngine(reopened);
    Eq(aMac,AdapterMac.Of(other.Adapters(reopened.Get(a.Id)).Single()));
    Eq(routerMac,AdapterMac.Of(other.Adapters(reopened.Get(router.Id)).First()));
    Eq(0,other.ArpEntries(reopened.Get(a.Id)).Count);
}
static void RouterStartupConfig()
{
    var l=new LabState();var r=l.Add(DeviceKind.Router,0,0);var sw=l.Add(DeviceKind.Switch,0,0);
    T(!Persistence.Encode(l).Contains("\"StartupConfig\""));
    var cable=l.Connect(r,sw);var port=cable.At(r.Id);var cli=new RouterConsole(l,r);
    T(!cli.Execute("copy running-config startup-config").Succeeded);
    T(cli.Execute("enable").Succeeded);
    T(!cli.Execute("reload confirm").Succeeded);
    T(!cli.Execute("show startup-config").Succeeded);
    port.Network.IPv4="10.1.1.1";port.Network.IPv6="2001:db8:1::1";port.Network.Prefix6=64;
    r.Routes=[new("10.2.0.0/16","10.1.1.2"),new("2001:db8:2::/64","2001:db8:1::2")];
    var initial=r.Name;
    T(cli.Execute("show running-config").Text.Contains("10.2.0.0/16"));
    T(cli.Execute("copy running-config startup-config").Succeeded);
    port.Network.IPv4="10.1.1.7";port.Enabled=false;r.Routes.Clear();r.Name="Modified";
    T(cli.Execute("show startup-config").Text.Contains("10.1.1.1"));
    T(cli.Execute("reload").Text.Contains("reload confirm"));Eq("10.1.1.7",port.Network.IPv4);
    var conflict=l.Add(DeviceKind.Computer,0,0);conflict.Name=initial.ToLowerInvariant();
    var before=Persistence.Encode(l);
    T(!cli.Execute("reload confirm").Succeeded);Eq(before,Persistence.Encode(l));
    conflict.Name="Safe";
    T(cli.Execute("reload confirm").Succeeded);Eq(initial+">",cli.Prompt);
    Eq("10.1.1.1",port.Network.IPv4);Eq("2001:db8:1::1",port.Network.IPv6);
    Eq(2,r.Routes.Count);T(port.Enabled);
    r.Routes.Clear();port.Network.IPv4="10.1.1.9";
    Eq(2,r.StartupConfig!.Routes.Count);Eq("10.1.1.1",r.StartupConfig.Ports.Single().Network.IPv4);
}
static void SwitchStartupConfig()
{
    var l=new LabState();var sw=l.Add(DeviceKind.Switch,0,0);var a=l.Add(DeviceKind.Computer,0,0);
    var b=l.Add(DeviceKind.Router,0,0);var c=l.Add(DeviceKind.Server,0,0);
    var gone=l.Connect(sw,a);var kept=l.Connect(sw,b);var port=kept.At(sw.Id);
    port.AccessVlan=11;port.TaggedVlans=[10,20];port.Enabled=false;
    var cli=new SwitchConsole(l,sw);T(cli.Execute("enable").Succeeded);
    T(cli.Execute("copy running-config startup-config").Succeeded);
    l.Links.Remove(gone);
    var fresh=l.Connect(sw,c);fresh.At(sw.Id).AccessVlan=99;
    port.AccessVlan=2;port.TaggedVlans.Clear();port.Enabled=true;
    kept.At(b.Id).Network.IPv4="10.9.8.7";
    var loaded=Persistence.Decode(Persistence.Encode(l));var reopened=loaded.Get(sw.Id);
    var second=new SwitchConsole(loaded,reopened);T(second.Execute("enable").Succeeded);
    var read=second.Execute("show startup-config");
    T(read.Succeeded&&read.Text.Contains("Removed cable")&&read.Text.Contains("10,20"));
    var reply=second.Execute("reload confirm");
    T(reply.Succeeded&&reply.Text.Contains("skipped 1 removed")&&reply.Text.Contains("left 1 new"));
    var restored=loaded.Links.Single(x=>x.Id==kept.Id);
    Eq(11,restored.At(sw.Id).AccessVlan);Eq("10,20",string.Join(",",restored.At(sw.Id).TaggedVlans));
    T(!restored.At(sw.Id).Enabled);Eq("10.9.8.7",restored.At(b.Id).Network.IPv4);
    Eq(99,loaded.Links.Single(x=>x.Id==fresh.Id).At(sw.Id).AccessVlan);
    Eq(2,loaded.Links.Count);
    var cfg=reopened.StartupConfig!;
    cfg.Ports.Add(cfg.Ports[0]);
    Reject(()=>Persistence.Decode(Persistence.Encode(loaded)));
    cfg.Ports.RemoveAt(cfg.Ports.Count-1);
    reopened.StartupConfig=cfg with {Routes=[new("not a route","?")]};
    Reject(()=>Persistence.Decode(Persistence.Encode(loaded)));
    reopened.StartupConfig=null;loaded.Get(a.Id).StartupConfig=cfg;
    Reject(()=>Persistence.Decode(Persistence.Encode(loaded)));
}
static void TaggedStartupConfig()
{
    var lab=new LabState();
    var r=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);
    var pc=lab.Add(DeviceKind.Computer,0,0);
    var link=lab.Connect(r,sw);var local=link.At(r.Id);var peer=link.At(sw.Id);
    peer.TaggedVlans=[10,20];
    lab.Connect(pc,sw).At(sw.Id).AccessVlan=10;
    pc.Network.IPv4="10.10.10.50";pc.Network.Gateway4="10.10.10.1";
    local.Network.IPv4="172.16.1.1";
    local.Subinterfaces=[
        new(){Vlan=10,Network=new(){IPv4="10.10.10.1",Prefix4=26}},
        new(){Vlan=20,Enabled=false,Network=new(){IPv4="10.10.20.1"}}];
    var net=new NetworkEngine(lab);
    T(net.Send(pc,"10.10.10.1",learnArp:true).Success);
    Eq(1,net.ArpEntries(pc).Count);Eq(1,net.ArpEntries(r).Count);
    var cli=new RouterConsole(lab,r);T(cli.Execute("enable").Succeeded);
    T(cli.Execute("copy running-config startup-config").Succeeded);
    Eq(1,net.ArpEntries(r).Count);
    T(cli.Execute("reload confirm").Succeeded);
    Eq(0,net.ArpEntries(r).Count);Eq(1,net.ArpEntries(pc).Count);
    local.Subinterfaces![0].Network.IPv4="10.10.10.2"; local.Subinterfaces[0].Enabled=false;
    local.Subinterfaces.RemoveAt(1);local.Subinterfaces.Add(new(){Vlan=30});
    peer.TaggedVlans.Add(30);link.Enabled=false;
    var restored=Persistence.Decode(Persistence.Encode(lab));
    var rr=restored.Get(r.Id);var second=new RouterConsole(restored,rr);T(second.Execute("enable").Succeeded);
    var saved=second.Execute("show startup-config").Text;
    T(saved.Contains("interface Gi0/0.10\n encapsulation dot1q 10\n ip address 10.10.10.1/26\n no shutdown"));
    T(saved.Contains("interface Gi0/0.20\n encapsulation dot1q 20\n ip address 10.10.20.1/24\n shutdown"));
    T(second.Execute("reload confirm").Succeeded);
    var reopened=restored.Links.Single(l=>l.Id==link.Id);var myPort=reopened.At(r.Id);
    T(myPort.Enabled);Eq("172.16.1.1",myPort.Network.IPv4);T(!reopened.Enabled);
    Eq("10,20,30",string.Join(",",reopened.At(sw.Id).TaggedVlans));
    Eq(2,myPort.Subinterfaces!.Count);var sub=myPort.Subinterfaces[0];
    Eq(10,sub.Vlan);Eq("10.10.10.1",sub.Network.IPv4);Eq(26,sub.Network.Prefix4);T(sub.Enabled);
    Eq(20,myPort.Subinterfaces[1].Vlan);T(!myPort.Subinterfaces[1].Enabled);
    var reopenedNet=new NetworkEngine(restored);
    Eq(0,reopenedNet.ArpEntries(rr).Count);Eq(0,reopenedNet.ArpEntries(restored.Get(pc.Id)).Count);
    reopened.Enabled=true;T(reopenedNet.Send(restored.Get(pc.Id),"10.10.10.1",learnArp:true).Success);
    sub.Network.IPv4="10.10.10.3";
    var snapshot=rr.StartupConfig!.Ports.Single().Subinterfaces!;
    Eq("10.10.10.1",snapshot[0].Network.IPv4);snapshot.Add(new(){Vlan=10});
    T(second.Execute("enable").Succeeded);
    T(!second.Execute("reload confirm").Succeeded);Eq("10.10.10.3",sub.Network.IPv4);
    Reject(()=>Persistence.Decode(Persistence.Encode(restored)));
}

static void UpdateManifestVerification()
{
    using var signer=RSA.Create(2048);using var other=RSA.Create(2048);
    var publicKey=signer.ExportSubjectPublicKeyInfo();
    byte[] payload=[1,2,3,4];
    string hash=Convert.ToHexString(SHA256.HashData(payload));
    byte[] Manifest(string version="0.2.0",string architecture="win-x64",string? installer=null,int length=4)=>
        JsonSerializer.SerializeToUtf8Bytes(new {schema=1,version,architecture,installer=installer??$"EITS-Setup-{version}-x64.exe",length,sha256=hash});
    byte[] Sign(byte[] bytes)=>signer.SignData(bytes,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
    VerifiedInstaller Verify(byte[] bytes)=>UpdateVerification.VerifyManifest(bytes,Sign(bytes),publicKey,"0.1.0");
    var original=Manifest();var valid=Verify(original);
    Eq(new Version(0,2,0),valid.Version);Eq("EITS-Setup-0.2.0-x64.exe",valid.FileName);
    valid.VerifyBytes(new MemoryStream(payload));
    Reject(()=>valid.VerifyBytes(new MemoryStream([1,2,3,5])));
    Reject(()=>valid.VerifyBytes(new MemoryStream([1,2,3])));
    Reject(()=>valid.VerifyBytes(new MemoryStream([1,2,3,4,5])));
    Reject(()=>UpdateVerification.VerifyManifest(original,Sign(original),other.ExportSubjectPublicKeyInfo(),"0.1.0"));
    Reject(()=>UpdateVerification.VerifyManifest(original,Sign(original),[..publicKey,0],"0.1.0"));
    Reject(()=>UpdateVerification.VerifyManifest(Manifest("0.3.0"),Sign(original),publicKey,"0.1.0"));
    Reject(()=>Verify(Manifest("0.1.0")));
    Reject(()=>Verify(Manifest("0.0.9")));
    Reject(()=>Verify(Manifest("0.02.0")));
    Reject(()=>Verify(Manifest("0.2.0.3")));
    Reject(()=>Verify(Manifest(architecture:"win-arm64")));
    Reject(()=>Verify(Manifest(installer:"../EITS-Setup-0.2.0-x64.exe")));
    Reject(()=>Verify(Manifest(length:0)));
    Reject(()=>Verify(Encoding.UTF8.GetBytes("{\"schema\":1,\"schema\":1}")));
    Reject(()=>Verify(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(original)[..^1]+",\"extra\":true}")));
    Reject(()=>Verify(new byte[UpdateVerification.ManifestLimit+1]));
}
static void UpdateNoticePolicy()
{
    using var signer=RSA.Create(2048);
    byte[] Accept(string[] notes)=>JsonSerializer.SerializeToUtf8Bytes(new {
        schema=1,version="0.2.0",architecture="win-x64",installer="EITS-Setup-0.2.0-x64.exe",length=4,
        sha256=new string('0',64),notes});
    VerifiedInstaller Load(byte[] bytes)=>UpdateVerification.VerifyManifest(bytes,
        signer.SignData(bytes,HashAlgorithmName.SHA256,RSASignaturePadding.Pss),signer.ExportSubjectPublicKeyInfo(),"0.1.0");
    var update=Load(Accept(["New simulator feature."]));
    Eq("New simulator feature.",update.ReleaseNotes.Single());
    T(UpgradeNotice.ShouldShow(update,"0.1.0","0.2.0",true,null));
    T(!UpgradeNotice.ShouldShow(update,null,"0.2.0",true,null));
    T(!UpgradeNotice.ShouldShow(update,"0.1.0","0.1.0",true,null));
    T(!UpgradeNotice.ShouldShow(update,"0.1.0","0.2.0",false,null));
    T(!UpgradeNotice.ShouldShow(update,"0.1.0","0.2.0",true,"0.2.0"));
    T(!UpgradeNotice.ShouldShow(update,"0.1.0","0.2.0",true,"0.3.0"));
    T(!UpgradeNotice.ShouldShow(Load(Accept([])),"0.1.0","0.2.0",true,null));
    Reject(()=>Load(Accept(["bad\ncontrol"])));
}
static void SalesDriveWorkflow()
{
    var lab=Exercises.Create(SalesDriveLab.Id);
    var pc=lab.Find("PC01")!;var server=lab.Find("SRV01")!;
    var win=new WindowsServices(lab);
    int Score()=>Exercises.Grade(lab).Count(x=>x.Pass);
    Eq(0,Score());
    win.Share(server,"Sales");
    Eq(1,Score());
    win.SetDriveMapping(server,"SalesDrive","Sales","s:",SalesDriveLab.SharePath);
    Eq(2,Score());
    Reject(()=>win.MappedDrives(pc));
    Reject(()=>win.SignIn(pc,SalesDriveLab.SalesUser,"bad-password"));
    win.SignIn(pc,SalesDriveLab.SalesUser,SalesDriveLab.LabPassword);
    Eq(SalesDriveLab.SharePath,win.MappedDrives(pc).Single().Path);
    T(!win.OpenMappedDrive(pc,'S'));
    win.SetAcl(server,"Sales",false,"SalesStaff",NetAccess.Read,true);
    T(!win.OpenMappedDrive(pc,'S'));
    win.SetAcl(server,"Sales",true,"SalesStaff",NetAccess.Read,true);
    T(win.OpenMappedDrive(pc,'s'));
    var before=Persistence.Encode(lab);
    Eq(5,Score());
    Eq(before,Persistence.Encode(lab));
    win.SignIn(pc,SalesDriveLab.AccountingUser,SalesDriveLab.LabPassword);
    Eq(0,win.MappedDrives(pc).Count);
    T(!win.AccessShare(pc,server,"Sales",NetAccess.Read));
    Reject(()=>win.OpenMappedDrive(pc,'S'));
    win.SignIn(pc,SalesDriveLab.SalesUser,SalesDriveLab.LabPassword);
    var cable=lab.Links.First(x=>x.Has(pc.Id));
    cable.Enabled=false;
    Reject(()=>win.OpenMappedDrive(pc,'S'));
    cable.Enabled=true;
    var reopened=Persistence.Decode(Persistence.Encode(lab));
    var reopenedPc=reopened.Find("PC01")!;
    var reopenedWin=new WindowsServices(reopened);
    Eq("",reopenedPc.SignedIn);
    reopenedWin.SignIn(reopenedPc,SalesDriveLab.SalesUser,SalesDriveLab.LabPassword);
    T(Exercises.Grade(reopened).All(i=>i.Pass));
}
static void SalesOnboardingAcceptsMappedDrive()
{
    var lab=Exercises.Create(Exercises.Office,solved:true);
    var rev=lab.Revision;
    T(Exercises.Grade(lab).Single(i=>i.Label.Contains("SalesDrive")).Pass);
    Eq(rev,lab.Revision);
    var policies=lab.Find("SRV01")!.Server.Directory!.Policies;
    policies.Clear();
    policies.Add(new("SalesDrive","Sales","MappedDrive",@"S: \\SRV01\Sales"));
    T(Exercises.SalesDriveObjective(policies[0]));
    T(Exercises.Grade(lab).Single(i=>i.Label.Contains("SalesDrive")).Pass);
    Eq(rev,lab.Revision);
    policies[0]=new("SalesDrive","Sales","drivemap","s");
    T(Exercises.Grade(lab).Single(i=>i.Label.Contains("SalesDrive")).Pass);
    policies[0]=new("SalesDrive","Sales","MappedDrive",@"T: \\SRV01\Sales");
    T(!Exercises.Grade(lab).Single(i=>i.Label.Contains("SalesDrive")).Pass);
    policies[0]=new("Other","Sales","DriveMap","S");
    T(!Exercises.Grade(lab).Single(i=>i.Label.Contains("SalesDrive")).Pass);
    policies[0]=new("SalesDrive","Sales","MappedDrive","S");
    T(!Exercises.SalesDriveObjective(policies[0]));
}
static void MappedDrivePolicy()
{
    var lab=Exercises.Create(SalesDriveLab.Id,solved:true);
    var pc=lab.Find("PC01")!;var server=lab.Find("SRV01")!;
    var win=new WindowsServices(lab);
    foreach(var path in new[]{@"C:\Users\test",@"\\SRV01\..\Secrets",@"\\\SRV01\Sales",@"https://example.test/path",@"\\SRV01\Sales\extra",@"\\SRV01\.."})
        Reject(()=>win.SetDriveMapping(server,"Bad","Sales","S:",path));
    Reject(()=>win.SetDriveMapping(server,"Bad","Sales","1:",SalesDriveLab.SharePath));
    Reject(()=>win.SetDriveMapping(server,"Bad","Wrong OU","S:",SalesDriveLab.SharePath));
    Eq("SalesDrive",server.Server.Directory!.Policies.Single().Name);
    win.SetDriveMapping(server,"Duplicate","Sales","s",@"\\srv01\sales");
    Eq(1,win.MappedDrives(pc).Count);
    win.SetDriveMapping(server,"Conflict","Computers","S:",@"\\SRV01\Other");
    Reject(()=>win.MappedDrives(pc));
    T(!Exercises.Grade(lab).Last().Pass);
    var copied=Persistence.Decode(Persistence.Encode(lab));
    var copiedPc=copied.Find("PC01")!;
    var copiedWin=new WindowsServices(copied);
    copiedWin.SignIn(copiedPc,SalesDriveLab.SalesUser,SalesDriveLab.LabPassword);
    Reject(()=>copiedWin.MappedDrives(copiedPc));
    win.SetDriveMapping(server,"Conflict","Computers","T:",@"\\SRV01\Other");
    Eq(2,win.MappedDrives(pc).Count);
    Reject(()=>win.OpenMappedDrive(pc,'T'));
    T(win.OpenMappedDrive(pc,'S'));
    win.SetPolicy(server,"BadImport","Sales","MappedDrive","broken entry");
    Reject(()=>win.MappedDrives(pc));
}

static void Ip()
{
    T(IpMath.Cidr("10.77.10.149/26",out var n,out int bits));Eq("10.77.10.128",IpMath.FirstAddress(n,bits).ToString());
    T(IpMath.Cidr("2001:db8:ab:77::1/56",out n,out bits));Eq("2001:db8:ab::",IpMath.FirstAddress(n,bits).ToString());
    T(!IpMath.Cidr("10.0.0.1/33",out _,out _));T(!IpMath.Cidr("2001:db8::1/129",out _,out _));
    T(!IpMath.Parse("127.1",out _));T(!IpMath.Parse("::ffff:192.0.2.1",out _));T(!IpMath.Parse("fe80::1%33",out _));
}
static (LabState l,Device a,Device b,Device s,Link first,Link second) Lan()
{
    var l=new LabState();
    var a=l.Add(DeviceKind.Computer,0,0); a.Network.IPv4="10.0.1.10";a.Network.IPv6="2001:db8:1::10";
    var b=l.Add(DeviceKind.Server,200,0); b.Network.IPv4="10.0.1.11";b.Network.IPv6="2001:db8:1::11";
    var s=l.Add(DeviceKind.Switch,100,150);
    return(l,a,b,s,l.Connect(a,s),l.Connect(b,s));
}
static void ValidateTopology()
{
    var (l,a,b,s,_,_)=Lan();Reject(()=>l.Connect(a,s));Reject(()=>l.Connect(a,b));Reject(()=>l.Connect(b,b));
    Reject(()=>l.Connect(s,new Device{Name="ghost"}));Eq(2,l.Links.Count);
}
static void SameVlan()
{
    var (l,a,b,s,x,y)=Lan();x.At(s.Id).AccessVlan=100;y.At(s.Id).AccessVlan=100;
    var n=new NetworkEngine(l);var p=n.Send(a,b.Network.IPv4);
    T(p.Success,p.Message);T(p.Trace.Any(t=>t.Contains("VLAN 100")));T(n.Send(a,b.Network.IPv6).Success);
    y.At(s.Id).Enabled=false;
    T(!n.Send(a,b.Network.IPv4).Success);
    y.At(s.Id).Enabled=true;b.Online=false;
    T(!n.Send(a,b.Network.IPv6).Success);
}
static void Vlans()
{
    var (l,a,b,s,x,y)=Lan(); l.Links.Remove(y);var s2=l.Add(DeviceKind.Switch,300,200);
    var trunk=l.Connect(s,s2);trunk.At(s.Id).TaggedVlans=[30,40];trunk.At(s2.Id).TaggedVlans=[40];
    x.At(s.Id).AccessVlan=30;var access=l.Connect(s2,b);access.At(s2.Id).AccessVlan=30;
    var n=new NetworkEngine(l);T(!n.Send(a,b.Network.IPv4).Success);
    trunk.At(s2.Id).TaggedVlans.Add(30);T(n.Send(a,b.Network.IPv4).Success);
    access.At(s2.Id).AccessVlan=40;T(!n.Send(a,b.Network.IPv4).Success);
}
static void Routing()
{
    var l=Exercises.Create(Exercises.Routing);
    T(Exercises.Grade(l).All(x=>!x.Pass));l=Exercises.Create(Exercises.Routing,true);
    var n=new NetworkEngine(l);var a=l.Find("PC01")!;var b=l.Find("SRV01")!;
    T(Exercises.Grade(l).All(x=>x.Pass));T(n.Send(a,b.Network.IPv6).Trace.Any(x=>x.Contains("Neighbor Discovery")));
    b.Network.Gateway4="";T(n.Send(a,b.Network.IPv4).Message.StartsWith("Reply failed"));T(n.Send(a,b.Network.IPv6).Success);
    l.Links.First(x=>x.Has(l.Find("SW02")!.Id)&&x.Has(l.Find("RTR01")!.Id)).Enabled=false;
    T(!n.Send(a,b.Network.IPv6).Success);
}
static void Static()
{
    var l=new LabState();var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.10.1.10";a.Network.Gateway4="10.10.1.1";
    var b=l.Add(DeviceKind.Server,0,0);b.Network.IPv4="10.10.3.10";b.Network.Gateway4="10.10.3.1";
    var r=l.Add(DeviceKind.Router,0,0);var s=l.Add(DeviceKind.Router,0,0);
    l.Connect(a,r).At(r.Id).Network.IPv4="10.10.1.1";
    l.Connect(b,s).At(s.Id).Network.IPv4="10.10.3.1";
    var inter=l.Connect(r,s);inter.At(r.Id).Network.IPv4="10.10.2.1";inter.At(s.Id).Network.IPv4="10.10.2.2";
    s.Routes.Add(new("10.10.1.0/24","10.10.2.1"));
    r.Routes.Add(new("10.10.0.0/16","10.10.2.200"));
    var n=new NetworkEngine(l);T(!n.Send(a,b.Name).Success);
    r.Routes.Add(new("10.10.3.0/24","10.10.2.2"));
    var p=n.Send(a,b.Name);T(p.Success,p.Message);T(p.Trace.Any(h=>h.Contains("10.10.2.2")));
}
static void Same(string[] expected,string[] actual)=>
    T(expected.SequenceEqual(actual),$"Expected {string.Join(", ",expected)}; got {string.Join(", ",actual)}.");
static string[] HelpChoices(Func<string,(bool Succeeded,string Text)> run,string line)
{
    var (ok,text)=run(line);T(ok,$"{line}: {text}");
    return text.Split('\n').Select(x=>x.Trim()).ToArray();
}
static void RouterContextHelp()
{
    var l=Exercises.Create(Exercises.Routing,true);var r=l.Find("RTR01")!;var cli=new RouterConsole(l,r);
    string[] Ask(string line)=>HelpChoices(x=>{var y=cli.Execute(x);return(y.Succeeded,y.Text);},line);
    void Run(string c){var x=cli.Execute(c);T(x.Succeeded,$"{c}: {x.Text}");}
    void Unknown(string line){var x=cli.Execute(line);T(!x.Succeeded,line);Eq(ConsoleHelp.Unrecognized,x.Text);}
    var before=Persistence.Encode(l);var revision=l.Revision;
    // Plain ? still prints the full mode summary.
    Eq(cli.Help,cli.Execute("?").Text);
    // User mode offers read-only show commands; privileged-only words are absent until enable.
    var shows=Ask("show ?");
    foreach(var word in new[]{"access-lists","clock","ip","ntp","vrrp"})T(shows.Contains(word),word);
    T(!shows.Contains("running-config")&&!shows.Contains("logging"));
    Same(["show"],Ask("sh?"));Same(["enable"],Ask("en?"));
    Unknown("conf?");Unknown("configure ?");Unknown("bogus ?");
    Same(["interface","neighbor","<cr>"],Ask("show ip ospf ?"));
    Same(["brief","<Gi0/n[.VLAN]>"],Ask("show ip interface ?"));
    Same(["<cr>"],Ask("show ip interface brief ?"));
    Same(["<cr>"],Ask("SHOW IP ROUTE ?"));
    Same(["<Gi0/n[.VLAN]>"],Ask("show ip interface Gi?"));
    Eq(before,Persistence.Encode(l));Eq(revision,l.Revision);Eq("RTR01>",cli.Prompt);
    Run("enable");
    shows=Ask("show ?");T(shows.Contains("running-config")&&shows.Contains("startup-config")&&shows.Contains("logging"));
    Same(["configure"],Ask("con?"));Same(["terminal"],Ask("configure ?"));
    Same(["confirm","<cr>"],Ask("reload ?"));
    Same(["<day>"],Ask("clock set 10:00:00 ?"));
    Run("configure terminal");
    Same(["access-list","nat","route"],Ask("ip ?"));
    Same(["<destination>"],Ask("ip route ?"));Same(["<next-hop>"],Ask("ip route 10.9.0.0 255.255.0.0 ?"));
    Same(["<cr>"],Ask("ip route 10.9.0.0 255.255.0.0 10.0.0.1 ?"));
    Same(["<text...>"],Ask("snmp-server location ?"));Same(["<text...>","<cr>"],Ask("snmp-server location Room 5 ?"));
    Same(["ro","<cr>"],Ask("snmp-server community labview ?"));
    // Free text keeps a ? typed straight after it, so these commands save the text instead of asking for help.
    Run("snmp-server location Room 5?");Eq("Room 5?",r.Snmp?.Location);
    Run("snmp-server contact Ask the Help Desk?");Eq("Ask the Help Desk?",r.Snmp?.Contact);
    Run("snmp-server community Lab?View ro");Run("snmp-server community Pub?");
    T(r.Snmp!.Communities.SequenceEqual(["Lab?View","Pub?"]),string.Join(",",r.Snmp.Communities));
    var copied=Persistence.Decode(Persistence.Encode(l)).Get(r.Id).Snmp!;
    Eq(("Room 5?","Ask the Help Desk?"),(copied.Location,copied.Contact));T(copied.Communities.Contains("Pub?"));
    Run("end");T(cli.Execute("show running-config").Text.Contains("snmp-server location Room 5?"));Run("configure terminal");
    // A space before the ? still asks, and so does a ? on a keyword.
    Same(["<text...>","<cr>"],Ask("snmp-server location Room 5?   ?"));
    Same(["location"],Ask("snmp-server loc?"));Same(["<string>"],Ask("no snmp-server community ?"));
    Run("no snmp-server community Pub?");Run("no snmp-server community Lab?View ro");
    Run("no snmp-server location Room 5?");Run("no snmp-server contact");
    Eq(null,r.Snmp);
    Run("interface Gi0/0");
    var ip=Ask("ip ?");
    // From an interface, ip access-list extended still opens an access list.
    Same(["access-group","access-list","address","helper-address","nat","ospf"],ip);
    Same(["inside","outside"],Ask("ip nat ?"));
    Same(["in","out","<name>"],Ask("no ip access-group ?"));
    Unknown("encapsulation ?");
    Run("exit");Run("interface Gi0/0.30");
    Same(["dot1q"],Ask("encapsulation ?"));Same(["<30>"],Ask("encapsulation dot1q ?"));
    Run("exit");Run("router ospf 1");
    Same(["<address>"],Ask("network ?"));Same(["0"],Ask("network 10.0.0.0 0.0.0.255 area ?"));
    Run("ip access-list extended HELP");
    var entry=Ask("permit ip ?");
    Same(["any","host","<A.B.C.D/len>","<A.B.C.D>"],entry);
    Same(["<A.B.C.D>"],Ask("permit ip host ?"));
    Same(["any","host","<A.B.C.D/len>","<A.B.C.D>"],Ask("10 deny ip any ?"));
    Same(["<cr>"],Ask("deny ip any any ?"));
    Same(["ip","router","<sequence>"],Ask("no ?"));
    Run("no ip access-list extended HELP");Run("end");
    // Asking for help never runs or saves a command: the prompt and the saved lab match after the questions above,
    // apart from the configuration they deliberately entered and removed.
    Eq("RTR01#",cli.Prompt);
    var asked=new RouterConsole(l,r);var reopened=Persistence.Encode(l);
    foreach(var q in new[]{"show ?","sh?","enable ?","reload ?","copy ?","bogus ?"})asked.Execute(q);
    Eq(reopened,Persistence.Encode(l));Eq("RTR01>",asked.Prompt);
    // A powered-off router still answers ? and changes nothing.
    r.Online=false;var off=Persistence.Encode(l);var offRevision=l.Revision;
    Same(["show"],HelpChoices(x=>{var y=asked.Execute(x);return(y.Succeeded,y.Text);},"sh?"));
    T(!asked.Execute("show ip route").Succeeded);
    Eq(off,Persistence.Encode(l));Eq(offRevision,l.Revision);
}
static void SwitchContextHelp()
{
    var(l,a,b,s,s2,cli)=SwitchLab();
    string[] Ask(string line)=>HelpChoices(x=>{var y=cli.Execute(x);return(y.Succeeded,y.Text);},line);
    void Run(string c){var x=cli.Execute(c);T(x.Succeeded,$"{c}: {x.Text}");}
    var before=Persistence.Encode(l);var revision=l.Revision;
    Eq(cli.Help,cli.Execute("?").Text);
    Same(["etherchannel","interfaces","ip","port-security","spanning-tree","vlan"],Ask("show ?"));
    Same(["detail","summary"],Ask("show etherchannel ?"));
    Same(["address","interface","<cr>"],Ask("show port-security ?"));
    T(!cli.Execute("show run?").Succeeded);
    Run("enable");Same(["running-config"],Ask("show run?"));
    Run("configure terminal");
    Same(["dhcp"],Ask("ip ?"));Same(["vlan","<cr>"],Ask("ip dhcp snooping ?"));
    Same(["port-channel","<Gi1/0/n>"],Ask("interface ?"));
    Run("interface Gi1/0/1");
    Same(["access","mode","port-security","trunk"],Ask("switchport ?"));
    Same(["access","trunk"],Ask("switchport mode ?"));
    Same(["add","remove","<list>"],Ask("switchport trunk allowed vlan ?"));
    Same(["<list>"],Ask("switchport trunk allowed vlan add ?"));
    Same(["protect","restrict","shutdown"],Ask("switchport port-security violation ?"));
    Same(["active","on","passive"],Ask("channel-group 1 mode ?"));
    Same(["channel-group"],Ask("ch?"));
    Eq(before,Persistence.Encode(l));Eq(revision,l.Revision);
    // A port-channel takes the shared settings only; membership and port security belong to physical ports.
    Run("channel-group 1 mode on");Run("exit");Run("interface port-channel 1");
    Same(["access","mode","trunk"],Ask("switchport ?"));
    T(!cli.Execute("channel-group ?").Succeeded);
    Run("end");Eq("SW01#",cli.Prompt);
    s.Online=false;var saved=Persistence.Encode(l);var savedRevision=l.Revision;
    Same(["show"],Ask("sh?"));T(!cli.Execute("show vlan brief").Succeeded);
    Eq(saved,Persistence.Encode(l));Eq(savedRevision,l.Revision);
}
static void ContextHelpCoversHelp()
{
    // Each command that the ? summary names in a mode has at least its first word in the contextual help for that mode.
    static string Unbracket(string help)
    {
        var text=new StringBuilder();int depth=0;
        foreach(var c in help){if(c=='[')depth++;else if(c==']')depth--;else if(depth==0)text.Append(c);}
        return text.ToString();
    }
    static IEnumerable<string> FirstWords(string help)=>Unbracket(help).Split(" | ").Select(x=>x.Split(' ')[0])
        .Where(x=>x is not "?" and not "[<sequence>]" && !x.StartsWith('(')).Select(x=>x.Split('|')[0]).Distinct();
    void Check(string mode,string help,Func<string,(bool,string)> run)
    {
        foreach(var word in FirstWords(help))
        {
            var (ok,text)=run(word+" ?");
            T(ok,$"{mode}: {word} ? gave {text}");
        }
    }
    var l=Exercises.Create(Exercises.Routing,true);var r=l.Find("RTR01")!;var router=new RouterConsole(l,r);
    (bool,string) R(string x){var y=router.Execute(x);return(y.Succeeded,y.Text);}
    void Go(string c)=>T(router.Execute(c).Succeeded,c);
    Check("user",router.Help,R);Go("enable");Check("privileged",router.Help,R);
    Go("configure terminal");Check("config",router.Help,R);
    Go("interface Gi0/0.40");Check("subinterface",router.Help,R);Go("exit");
    Go("interface Gi0/0");Check("interface",router.Help,R);
    Go("router ospf 1");Check("router",router.Help,R);
    Go("ip access-list extended COVER");Check("access-list",router.Help,R);Same(["deny","permit"],HelpChoices(R,"10 ?"));

    var(sl,_,_,sw,_,cli)=SwitchLab();
    (bool,string) S(string x){var y=cli.Execute(x);return(y.Succeeded,y.Text);}
    void SGo(string c)=>T(cli.Execute(c).Succeeded,c);
    Check("switch user",cli.Help,S);SGo("enable");Check("switch privileged",cli.Help,S);
    SGo("configure terminal");Check("switch config",cli.Help,S);
    SGo("interface Gi1/0/1");Check("switch interface",cli.Help,S);
    SGo("channel-group 2 mode on");SGo("exit");SGo("interface port-channel 2");Check("port-channel",cli.Help,S);
}
static void SnapshotCommands(string[] expected,string[] actual)=>
    T(expected.SequenceEqual(actual),$"Expected {string.Join(", ",expected)}; got {string.Join(", ",actual)}.");
static void RouterChangeSnapshots()
{
    var l=Exercises.Create(Exercises.Routing,true);var r=l.Find("RTR01")!;var cli=new RouterConsole(l,r);
    void Run(string c){var x=cli.Execute(c);T(x.Succeeded,$"{c}: {x.Text}");}
    ChangeSnapshot Take(LabState lab,Device device,string label,string? prompt=null)
    {
        var before=Persistence.Encode(lab);var revision=lab.Revision;
        var snap=ChangeSnapshot.Capture(lab,device,label);
        // Capturing never changes the lab, its event log or the learner's CLI mode, and nothing is saved in the lab file.
        Eq(before,Persistence.Encode(lab));Eq(revision,lab.Revision);if(prompt is not null)Eq(prompt,cli.Prompt);
        return snap;
    }
    Run("enable");Run("configure terminal");
    var pre=Take(l,r,ChangeSnapshot.PreCheck,"RTR01(config)#");
    SnapshotCommands(["show ip interface brief","show ip route","show ip ospf neighbor"],pre.Sections.Select(x=>x.Command).ToArray());
    Run("end");Eq(new RouterConsole(l,r).Execute("show ip route").Text,pre.Sections[1].Output);Run("configure terminal");
    // Two snapshots with no change in between compare clean.
    Eq("RTR01: Pre-check vs Pre-check (- only in Pre-check, + only in Pre-check)\nNo changes in any recorded command.",
        ChangeSnapshot.Compare(pre,Take(l,r,ChangeSnapshot.PreCheck)));
    Run("interface Gi0/1");Run("shutdown");Run("end");
    var post=Take(l,r,ChangeSnapshot.PostCheck,"RTR01#");
    Eq(string.Join("\n",
        "RTR01: Pre-check vs Post-check (- only in Pre-check, + only in Post-check)",
        "show ip interface brief",
        " - Gi0/1       10.77.20.1/24          up/up                   SW02",
        " + Gi0/1       10.77.20.1/24          administratively down   SW02",
        "show ip route",
        " - C  10.77.20.0/24 via Gi0/1",
        "Unchanged: show ip ospf neighbor."),ChangeSnapshot.Compare(pre,post));
    var changes=ChangeSnapshot.Changes(pre,post);
    T(changes.Select(c=>c.Changed).SequenceEqual([true,true,false]));
    Eq(pre.Sections[1].Output,changes[1].Before);Eq(post.Sections[1].Output,changes[1].After);
    // A powered-off router records the power message, so the comparison shows the outage rather than failing.
    r.Online=false;var off=Take(l,r,ChangeSnapshot.PostCheck);
    T(off.Sections.All(x=>x.Output.Contains("Power on")),off.Sections[0].Output);
    T(ChangeSnapshot.Changes(post,off).All(c=>c.Changed&&c.Added.Count==1));
    r.Online=true;

    // OSPF neighbors: on the capstone baseline, cutting the HQ to BR1 carrier drops that adjacency in the post-check.
    var cap=Persistence.Read(RepoFile(Path.Combine("docs","labs","enterprise-capstone-baseline.eits.json")));
    var hq=cap.Devices.Single(d=>d.Name=="HQ-RTR");var br1=cap.Devices.Single(d=>d.Name=="BR1-RTR");
    var before=Take(cap,hq,ChangeSnapshot.PreCheck);
    T(before.Sections[2].Output.Contains("FULL"),before.Sections[2].Output);
    cap.Links.Single(k=>k.Has(hq.Id)&&k.Has(br1.Id)).Enabled=false;
    var after=Take(cap,hq,ChangeSnapshot.PostCheck);
    var ospf=ChangeSnapshot.Changes(before,after).Single(c=>c.Command=="show ip ospf neighbor");
    T(ospf.Changed&&ospf.Removed.Any(x=>x.Contains("FULL")),ChangeSnapshot.Compare(before,after));
    T(ChangeSnapshot.Changes(before,after).Single(c=>c.Command=="show ip route").Changed);
}
static void SwitchChangeSnapshots()
{
    var(l,a,b,s,s2,cli)=SwitchLab();
    var pre=ChangeSnapshot.Capture(l,s,ChangeSnapshot.PreCheck);
    SnapshotCommands(["show interfaces status","show vlan brief","show interfaces trunk","show spanning-tree","show etherchannel summary"],pre.Sections.Select(x=>x.Command).ToArray());
    T(cli.Execute("enable").Succeeded);T(cli.Execute("configure terminal").Succeeded);T(cli.Execute("interface Gi1/0/1").Succeeded);
    T(cli.Execute("switchport access vlan 20").Succeeded);T(cli.Execute("end").Succeeded);
    var saved=Persistence.Encode(l);var revision=l.Revision;
    var post=ChangeSnapshot.Capture(l,s,ChangeSnapshot.PostCheck);
    Eq(saved,Persistence.Encode(l));Eq(revision,l.Revision);Eq("SW01#",cli.Prompt);
    var report=ChangeSnapshot.Compare(pre,post).Split('\n');
    Eq("SW01: Pre-check vs Post-check (- only in Pre-check, + only in Post-check)",report[0]);
    T(report.Contains("show interfaces status")&&report.Contains("show vlan brief"));
    T(report.Any(x=>x.StartsWith(" - Gi1/0/1")&&x.Contains(" 10 "))&&report.Any(x=>x.StartsWith(" + Gi1/0/1")&&x.Contains(" 20 ")),string.Join("\n",report));
    Eq("Unchanged: show interfaces trunk, show spanning-tree, show etherchannel summary.",report[^1]);
    // Only one device per comparison, and only routers and switches.
    var other=ChangeSnapshot.Capture(l,s2,ChangeSnapshot.PostCheck);
    T(Rejected(()=>ChangeSnapshot.Changes(pre,other)).Contains("same device"));
    Reject(()=>ChangeSnapshot.Capture(l,a,ChangeSnapshot.PreCheck));
    Reject(()=>ChangeSnapshot.Capture(new LabState(),s,ChangeSnapshot.PreCheck));
}

static void ChangeSnapshotStorePerDeviceAndLabSwitch()
{
    var lab=new LabState{Name="Snapshot store lab"};
    var r=lab.Add(DeviceKind.Router,100,100);
    var sw=lab.Add(DeviceKind.Switch,260,100);
    var pc=lab.Add(DeviceKind.Computer,420,100);
    var l1=lab.Connect(r,sw);
    l1.At(r.Id).Network=new(){IPv4="10.90.1.1",Prefix4=24};
    var l2=lab.Connect(sw,pc);
    pc.Network=new(){IPv4="10.90.1.10",Prefix4=24,Gateway4="10.90.1.1"};

    var store=new ChangeSnapshotStore();
    Eq(0,store.Count);
    T(!store.Get(r.Id).CanCompare&&!store.Get(sw.Id).CanCompare);
    Eq("Capture both Pre-check and Post-check snapshots first.",Rejected(()=>store.Compare(r.Id)));

    // Capture Pre-check independently for both router and switch without changing lab revision, events, or saved JSON.
    var revBefore=lab.Revision;var eventsBefore=lab.Events.Count;var jsonBefore=Persistence.Encode(lab);
    var rPre=store.CaptureBefore(lab,r);
    var swPre=store.CaptureBefore(lab,sw);
    Eq(2,store.Count);
    T(rPre.Before is not null&&rPre.After is null&&!rPre.CanCompare);
    T(swPre.Before is not null&&swPre.After is null&&!swPre.CanCompare);
    Eq(revBefore,lab.Revision);Eq(eventsBefore,lab.Events.Count);Eq(jsonBefore,Persistence.Encode(lab));
    T(ChangeSnapshot.Format(rPre.Before!).Contains("# show ip route",StringComparison.Ordinal));
    T(ChangeSnapshot.Format(swPre.Before!).Contains("# show interfaces status",StringComparison.Ordinal));

    // Apply a router change and a switch change, then capture Post-check for each device independently.
    var rCli=new RouterConsole(lab,r);
    foreach(var cmd in new[]{"enable","configure terminal","interface Gi0/0","shutdown","end"}) rCli.Execute(cmd);
    var swCli=new SwitchConsole(lab,sw);
    foreach(var cmd in new[]{"enable","configure terminal","interface Gi1/0/2","switchport access vlan 20","end"}) swCli.Execute(cmd);

    var revAfterChanges=lab.Revision;var eventsAfterChanges=lab.Events.Count;
    var rPair=store.CaptureAfter(lab,r);
    var swPair=store.CaptureAfter(lab,sw);
    T(rPair.CanCompare&&swPair.CanCompare);
    Eq(revAfterChanges,lab.Revision);Eq(eventsAfterChanges,lab.Events.Count);

    var rDiff=store.Compare(r.Id);
    var swDiff=store.Compare(sw.Id);
    T(rDiff.Contains("show ip interface brief",StringComparison.Ordinal)&&rDiff.Contains(" - ",StringComparison.Ordinal)&&rDiff.Contains(" + ",StringComparison.Ordinal),rDiff);
    T(swDiff.Contains("show interfaces status",StringComparison.Ordinal)&&swDiff.Contains(" - ",StringComparison.Ordinal)&&swDiff.Contains(" + ",StringComparison.Ordinal),swDiff);

    // Capturing a fresh Pre-check on the router replaces only the router's pair and leaves the switch pair intact.
    store.CaptureBefore(lab,r);
    T(!store.Get(r.Id).CanCompare&&store.Get(r.Id).After is null);
    T(store.Get(sw.Id).CanCompare);

    // Removing one device leaves the other; Clear (lab switch) removes all pairs.
    store.Remove(r.Id);
    Eq(1,store.Count);
    T(store.Get(sw.Id).CanCompare);
    store.Clear();
    Eq(0,store.Count);
    T(!store.Get(sw.Id).CanCompare);

    // Desktop wiring audit: RouterWindow & SwitchWindow expose snapshot controls beside CLI, and MainWindow clears store in Replace().
    foreach(var xamlFile in new[]{"RouterWindow.xaml","SwitchWindow.xaml"})
    {
        var text=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop",xamlFile)));
        foreach(var name in new[]{"SnapshotsTab","CapturePreCheckButton","CapturePostCheckButton","CompareSnapshotsButton","ClearSnapshotsButton","SnapshotReport"})
            T(text.Contains($"x:Name=\"{name}\"",StringComparison.Ordinal),$"{xamlFile} is missing {name}.");
    }
    var mainCs=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","MainWindow.xaml.cs")));
    T(mainCs.Contains("changeSnapshots.Clear();",StringComparison.Ordinal),"MainWindow.Replace must clear changeSnapshots when switching labs.");
    T(mainCs.Contains("new RouterWindow(lab,target,changeSnapshots)",StringComparison.Ordinal),"MainWindow must pass changeSnapshots to RouterWindow.");
    T(mainCs.Contains("new SwitchWindow(lab,target,changeSnapshots)",StringComparison.Ordinal),"MainWindow must pass changeSnapshots to SwitchWindow.");
}
static void RouterConfigDifferences()
{
    var l=Exercises.Create(Exercises.Routing,true);var r=l.Find("RTR01")!;var cli=new RouterConsole(l,r);
    void Run(string c){var x=cli.Execute(c);T(x.Succeeded,$"{c}: {x.Text}");}
    string Diff()
    {
        var before=Persistence.Encode(l);var revision=l.Revision;var prompt=cli.Prompt;
        var x=cli.Execute("show archive config differences");
        // Comparing never saves, logs or changes anything.
        Eq(before,Persistence.Encode(l));Eq(revision,l.Revision);Eq(prompt,cli.Prompt);
        T(x.Succeeded,x.Text);return x.Text;
    }
    T(!cli.Execute("show archive config differences").Succeeded,"user mode");
    string[] Ask(string line)=>HelpChoices(x=>{var y=cli.Execute(x);return(y.Succeeded,y.Text);},line);
    T(!Ask("show ?").Contains("archive"),"User mode must not offer archive.");
    Run("enable");
    T(Ask("show ?").Contains("archive"),"Privileged mode must offer archive.");
    Same(["config"],Ask("show archive ?"));
    Same(["differences"],Ask("show archive config ?"));
    Same(["<cr>"],Ask("show archive config differences ?"));
    r.StartupConfig=null;
    var none=cli.Execute("show archive config differences");T(!none.Succeeded);T(none.Text.Contains("No startup-config"),none.Text);
    Run("copy running-config startup-config");
    Eq("No differences. The running-config matches the startup-config.",Diff());
    Run("configure terminal");
    Run("interface Gi0/0");Run("ip address 10.77.10.5 255.255.255.0");Run("exit");
    Run("interface Gi0/1");Run("shutdown");Run("exit");
    Run("interface Gi0/0.30");Run("encapsulation dot1q 30");Run("ip address 10.77.30.1 255.255.255.0");Run("exit");
    Run("ip route 10.99.0.0 255.255.0.0 10.77.10.200");
    Run("snmp-server location Lab bench");
    Run("end");
    var expected=string.Join("\n",
        "Contextual Config Diffs (+ only in running-config, - only in startup-config):",
        "interface Gi0/0"," -ip address 10.77.10.1/24"," +ip address 10.77.10.5/24",
        "+interface Gi0/0.30"," +encapsulation dot1q 30"," +ip address 10.77.30.1/24"," +no shutdown",
        "interface Gi0/1"," -no shutdown"," +shutdown",
        "+ip route 10.99.0.0/16 10.77.10.200",
        "+snmp-server location Lab bench");
    Eq(expected,Diff());
    // The saved startup-config travels with the lab, so a reopened copy reports the same differences.
    var copy=Persistence.Decode(Persistence.Encode(l));var reopened=new RouterConsole(copy,copy.Find("RTR01")!);
    T(reopened.Execute("enable").Succeeded);Eq(expected,reopened.Execute("show archive config differences").Text);
    // Saving clears the differences; removing a saved line shows it with a minus.
    Run("copy running-config startup-config");Eq("No differences. The running-config matches the startup-config.",Diff());
    Run("configure terminal");Run("no ip route 10.99.0.0 255.255.0.0 10.77.10.200");Run("no interface Gi0/0.30");Run("end");
    Eq(string.Join("\n","Contextual Config Diffs (+ only in running-config, - only in startup-config):",
        "-interface Gi0/0.30"," -encapsulation dot1q 30"," -ip address 10.77.30.1/24"," -no shutdown",
        "-ip route 10.99.0.0/16 10.77.10.200"),Diff());
    // Cabling changes: the diff compares saved and running text, so it lists a saved port whose cable is gone and a port
    // on a new cable, and its note says reload skips the first and leaves the second alone.
    Run("copy running-config startup-config");
    var gone=l.Links.Where(x=>x.Has(r.Id)).ElementAt(1);l.Links.Remove(gone);
    var extra=l.Add(DeviceKind.Computer,0,0);l.Connect(r,extra);
    var moved=string.Join("\n","Contextual Config Diffs (+ only in running-config, - only in startup-config):",
        "+interface Gi0/1"," +no shutdown",
        "-! Saved port on a removed cable"," -ip address 10.77.20.1/24"," -ipv6 address 2001:db8:20::1/64"," -shutdown",
        "Note: this compares saved and running text; it is not a reload preview. The cabling has changed since saving: "+
        "reload skips 1 saved port whose cable was removed and leaves 1 port on a new cable unchanged.");
    Eq(moved,Diff());
    // Reload does what the note says: the new cable's port keeps its running settings and the removed one is not recreated.
    var reloaded=cli.Execute("reload confirm");T(reloaded.Succeeded&&reloaded.Text.Contains("skipped 1 removed; left 1 new unchanged"),reloaded.Text);
    T(l.Links.Last().At(r.Id).Enabled&&!l.Links.Contains(gone));
    Run("enable");Eq(moved,Diff());
    // Configuration modes do not offer it, and a powered-off router answers with the power message only.
    Run("configure terminal");T(!cli.Execute("show archive config differences").Succeeded);Run("end");
    r.Online=false;var off=cli.Execute("show archive config differences");T(!off.Succeeded&&off.Text.Contains("Power on"),off.Text);
}
static void SwitchConfigDifferences()
{
    var(l,a,b,s,s2,cli)=SwitchLab();
    void Run(string c){var x=cli.Execute(c);T(x.Succeeded,$"{c}: {x.Text}");}
    string[] Ask(string line)=>HelpChoices(x=>{var y=cli.Execute(x);return(y.Succeeded,y.Text);},line);
    T(!Ask("show ?").Contains("archive"),"User mode must not offer archive.");
    Run("enable");
    T(Ask("show ?").Contains("archive"),"Privileged mode must offer archive.");
    Same(["config"],Ask("show archive ?"));
    Same(["differences"],Ask("show archive config ?"));
    Same(["<cr>"],Ask("show archive config differences ?"));
    Run("copy running-config startup-config");
    string Diff()
    {
        var before=Persistence.Encode(l);var revision=l.Revision;
        var x=cli.Execute("show archive config differences");
        Eq(before,Persistence.Encode(l));Eq(revision,l.Revision);T(x.Succeeded,x.Text);return x.Text;
    }
    Eq("No differences. The running-config matches the startup-config.",Diff());
    Run("configure terminal");Run("spanning-tree priority 4096");Run("interface Gi1/0/1");Run("switchport access vlan 20");Run("end");
    Eq(string.Join("\n","Contextual Config Diffs (+ only in running-config, - only in startup-config):",
        "+spanning-tree priority 4096","interface Gi1/0/1"," -switchport access vlan 10"," +switchport access vlan 20"),Diff());
    Run("disable");T(!cli.Execute("show archive config differences").Succeeded,"user mode");
}
static void RouterInterfaceConsole()
{
    var l=Exercises.Create(Exercises.Routing,true);
    var r=l.Find("RTR01")!;
    var cli=new RouterConsole(l,r);
    void Run(string command){var result=cli.Execute(command);T(result.Succeeded,result.Text);}
    Eq("RTR01>",cli.Prompt);
    var revision=l.Revision;
    T(!cli.Execute("configure terminal").Succeeded);
    T(!cli.Execute("cmd /c whoami").Succeeded);
    T(cli.Execute("show ip interface brief").Text.Contains("10.77.10.1/24"));
    Eq(revision,l.Revision);
    Run("ENABLE");Run("configure terminal");Run("interface gigabitethernet0/0");
    Eq("RTR01(config-if)#",cli.Prompt);
    T(!cli.Execute("ip address 10.77.10.2 255.0.255.0").Succeeded);
    T(!cli.Execute("ip address 2001:db8::1 255.255.255.0").Succeeded);
    T(!cli.Execute("interface Gi0/99").Succeeded);
    Eq(revision,l.Revision);
    Run("ip address 10.77.10.2 255.255.255.128");
    Eq("10.77.10.2",cli.Interfaces()[0].IPv4);
    Eq(25,cli.Interfaces()[0].Prefix);
    Eq("2001:db8:10::1",l.Links.First(x=>x.Has(r.Id)).At(r.Id).Network.IPv6);
    Run("shutdown");
    T(!cli.Interfaces()[0].Enabled && !cli.Interfaces()[0].LinkUp);
    T(!new NetworkEngine(l).Send(l.Find("PC01")!,"10.77.20.10").Success);
    cli.ConfigureInterface("Gi0/0","10.77.10.1",24,true);
    T(new NetworkEngine(l).Send(l.Find("PC01")!,"10.77.20.10").Success);
    Run("end");Eq("RTR01#",cli.Prompt);
    T(cli.Execute("show ip interface brief").Text.Contains("10.77.10.1/24"));
    var copy=Persistence.Decode(Persistence.Encode(l));
    var saved=new RouterConsole(copy,copy.Find("RTR01")!);
    Eq(cli.Interfaces()[0],saved.Interfaces()[0]);Eq("RTR01>",saved.Prompt);
    Run("configure terminal");Run("interface Gi0/0");Run("no ip address");
    Eq("",cli.Interfaces()[0].IPv4);
    r.Online=false;T(!cli.Execute("no shutdown").Succeeded);
    T(cli.Execute("?").Succeeded);
    Reject(()=>cli.ConfigureInterface("Gi0/0","10.77.10.1",24,true));
    var unconnected=l.Add(DeviceKind.Router,0,0);
    T(new RouterConsole(l,unconnected).Execute("show ip interface brief").Text.StartsWith("No interfaces"));
}
static (LabState l,Device a,Device b,Device s,Device s2,SwitchConsole cli) SwitchLab()
{
    // PC01 -- SW01 Gi1/0/1 (VLAN 10); SW01 Gi1/0/2 trunk 10,20 -- SW02; SW02 -- SRV01 (VLAN 10).
    var l=new LabState();
    var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.0.10.10";a.Network.IPv6="2001:db8:10::10";
    var b=l.Add(DeviceKind.Server,0,0);b.Network.IPv4="10.0.10.11";b.Network.IPv6="2001:db8:10::11";
    var s=l.Add(DeviceKind.Switch,0,0);var s2=l.Add(DeviceKind.Switch,0,0);
    l.Connect(a,s).At(s.Id).AccessVlan=10;
    var trunk=l.Connect(s,s2);trunk.PortA.TaggedVlans=[10,20];trunk.PortB.TaggedVlans=[10,20];
    l.Connect(s2,b).At(s2.Id).AccessVlan=10;
    return(l,a,b,s,s2,new SwitchConsole(l,s));
}
static void SwitchConsoleViews()
{
    var(l,a,b,s,s2,cli)=SwitchLab();
    string Run(string command){var result=cli.Execute(command);T(result.Succeeded,$"{command}: {result.Text}");return result.Text;}
    Eq("SW01>",cli.Prompt);
    var ports=cli.Ports();Eq(2,ports.Count);
    Eq(("Gi1/0/1","PC01",false,10,"Connected"),(ports[0].Alias,ports[0].Peer,ports[0].Trunk,ports[0].AccessVlan,ports[0].Status));
    Eq(("Gi1/0/2","SW02",true,"10,20"),(ports[1].Alias,ports[1].Peer,ports[1].Trunk,ports[1].Vlans));
    var status=Run("show interfaces status");
    T(status.Contains("Gi1/0/1   connected      10            access  PC01"),status);
    T(status.Contains("Gi1/0/2   connected      trunk         trunk   SW02"),status);
    var vlans=Run("show vlan brief");
    T(vlans.Contains("10    Gi1/0/1                           Gi1/0/2"),vlans);
    T(vlans.Contains("20    -                                 Gi1/0/2"),vlans);
    Eq("1,10,20",string.Join(",",cli.Vlans().Select(v=>v.Id)));
    T(Run("show interfaces trunk").Contains("Gi1/0/2   trunking       10,20"));
    T(!cli.Execute("show running-config").Succeeded,"running-config must need privileged mode");
    Run("enable");Eq("SW01#",cli.Prompt);
    var running=Run("show running-config");
    T(running.Contains("interface Gi1/0/2\n description to SW02\n switchport mode trunk\n switchport trunk allowed vlan 10,20\n!"),running);
    T(running.Contains("interface Gi1/0/1\n description to PC01\n switchport mode access\n switchport access vlan 10\n!"),running);
    // Link status follows the peer, the cable and both port admin states.
    b.Online=true;s2.Online=false;
    Eq("Not connected",cli.Ports()[1].Status);T(Run("show interfaces trunk").Contains("not connected"));
    s2.Online=true;l.Links.Single(x=>x.Has(s.Id)&&x.Has(s2.Id)).At(s2.Id).Enabled=false;
    Eq("Not connected",cli.Ports()[1].Status);
    l.Links.Single(x=>x.Has(s.Id)&&x.Has(s2.Id)).At(s2.Id).Enabled=true;
    Eq("Connected",cli.Ports()[1].Status);
    // Compact VLAN list formatting and parsing.
    Eq("1-3,5,7,8",SwitchConsole.Format([8,7,5,3,2,1,1]));
    Eq("10,11,12,30",string.Join(",",SwitchConsole.ParseList("10-12, 30,11")));
    // The switch reads only its own ports; a switch with no cables reports that plainly.
    var lone=l.Add(DeviceKind.Switch,0,0);
    T(new SwitchConsole(l,lone).Execute("show interfaces status").Text.StartsWith("No ports"));
    Reject(()=>new SwitchConsole(l,a));
    Reject(()=>new SwitchConsole(l,new Device{Kind=DeviceKind.Switch,Name="ghost"}));
}
static void SwitchConsoleForwarding()
{
    var(l,a,b,s,_,cli)=SwitchLab();var n=new NetworkEngine(l);
    void Run(string command){var result=cli.Execute(command);T(result.Succeeded,$"{command}: {result.Text}");}
    var ping=n.Send(a,b.Network.IPv4);T(ping.Success,ping.Message);T(ping.Trace.Any(t=>t.Contains("SW01 [VLAN 10]")));
    Run("enable");Run("configure terminal");Run("interface gigabitethernet1/0/1");Eq("SW01(config-if)#",cli.Prompt);
    var revision=l.Revision;
    Run("switchport access vlan 20");T(l.Revision>revision,"VLAN change must be logged");
    T(l.Events[^1].Message=="Gi1/0/1: access VLAN 20; enabled.",l.Events[^1].Message);
    T(!n.Send(a,b.Network.IPv4).Success,"VLAN 20 is not carried to SRV01's access VLAN 10");
    Run("switchport access vlan 10");T(n.Send(a,b.Network.IPv6).Success);
    revision=l.Revision;Run("switchport access vlan 10");Eq(revision,l.Revision);
    Run("shutdown");Eq("Disabled",cli.Ports()[0].Status);T(!n.Send(a,b.Network.IPv4).Success);
    Run("no shutdown");T(n.Send(a,b.Network.IPv4).Success);
    // Trunk edits: removing VLAN 10 from SW01's side breaks the path; add restores it.
    Run("interface Gi1/0/2");Run("switchport trunk allowed vlan remove 10");
    Eq("20",cli.Ports()[1].Vlans);T(!n.Send(a,b.Network.IPv4).Success);
    Run("switchport trunk allowed vlan add 10,30-31");Eq("10,20,30,31",cli.Ports()[1].Vlans);T(n.Send(a,b.Network.IPv4).Success);
    Run("switchport trunk allowed vlan 10");Eq("10",cli.Ports()[1].Vlans);T(n.Send(a,b.Network.IPv4).Success);
    Run("switchport mode trunk");
    // Access mode on the inter-switch link: SW01 now sends untagged frames SW02 does not accept on its trunk.
    Run("switchport mode access");T(!cli.Ports()[1].Trunk);T(!n.Send(a,b.Network.IPv4).Success);
    Run("switchport trunk allowed vlan 10");T(n.Send(a,b.Network.IPv4).Success);
    Run("end");Eq("SW01#",cli.Prompt);Run("disable");Eq("SW01>",cli.Prompt);
    // The window's apply path uses the same model and validation.
    cli.ConfigurePort("Gi1/0/1",true,30,[]);T(!n.Send(a,b.Network.IPv4).Success);
    cli.ConfigurePort("Gi1/0/1",true,10,[]);T(n.Send(a,b.Network.IPv4).Success);
    Reject(()=>cli.ConfigurePort("Gi1/0/1",true,0,[]));
    Reject(()=>cli.ConfigurePort("Gi1/0/1",true,10,[4095]));
    Reject(()=>cli.ConfigurePort("Gi1/0/9",true,10,[]));
    // Changes are ordinary lab state: they save, reopen and still forward the same way.
    cli.ConfigurePort("Gi1/0/1",false,40,[]);
    var copy=Persistence.Decode(Persistence.Encode(l));var reopened=new SwitchConsole(copy,copy.Find("SW01")!);
    static object Key(SwitchConsole.PortInfo p)=>(p.Alias,p.Peer,p.Trunk,p.AccessVlan,p.Vlans,p.Enabled,p.LinkUp);
    Eq(Key(cli.Ports()[0]),Key(reopened.Ports()[0]));Eq(Key(cli.Ports()[1]),Key(reopened.Ports()[1]));
    Eq((false,40),(reopened.Ports()[0].Enabled,reopened.Ports()[0].AccessVlan));
    T(reopened.Execute("enable").Succeeded);
    foreach(var line in new[]{"configure terminal","interface Gi1/0/1","switchport access vlan 10","no shutdown"})T(reopened.Execute(line).Succeeded,line);
    T(new NetworkEngine(copy).Send(copy.Find("PC01")!,"10.0.10.11").Success);
}
static void SwitchConsoleRejects()
{
    var(l,a,b,s,_,cli)=SwitchLab();
    var before=Persistence.Encode(l);var revision=l.Revision;
    void No(string command,string? starts=null)
    {
        var r=cli.Execute(command);
        T(!r.Succeeded,$"{command} should fail");
        if(starts is not null)T(r.Text.StartsWith(starts,StringComparison.Ordinal),$"{command}: {r.Text}");
    }
    No("configure terminal","Unsupported command");No("interface Gi1/0/1");No("switchport access vlan 10");
    T(cli.Execute("enable").Succeeded);No("switchport access vlan 10");No("show running-config extra");
    T(cli.Execute("configure terminal").Succeeded);
    No("interface Gi1/0/9","Interface not found");No("interface Fa0/1","Interface not found");No("show vlan brief");
    T(cli.Execute("interface Gi1/0/1").Succeeded);
    foreach(var bad in new[]{"0","4095","-1","+5","1e3","10.0","abc","","１０"})
        if(bad.Length>0)No("switchport access vlan "+bad,"VLAN IDs must be whole numbers");
    No("switchport access vlan");
    No("switchport mode trunk","Choose the trunk VLANs");
    No("switchport trunk allowed vlan remove 10","This port is in access mode");
    No("switchport trunk allowed vlan 12-10","A VLAN range must go from low to high");
    No("switchport trunk allowed vlan 10-20-30","Enter VLAN ranges");
    No("switchport trunk allowed vlan 10,,20","Enter VLAN IDs");
    No("switchport trunk allowed vlan 1-200","A trunk can list at most");
    No("switchport trunk allowed vlan 1-100,201-300","A trunk can list at most");
    No("switchport mode dynamic");No("ip address 10.0.0.1 255.255.255.0");
    No(new string('x',257),"Use a command up to 256 characters");
    T(cli.Execute("interface Gi1/0/2").Succeeded);
    No("switchport trunk allowed vlan remove 10,20","A trunk must carry at least one VLAN");
    No("switchport trunk allowed vlan add 100-227","A trunk can list at most");
    Eq(before,Persistence.Encode(l));Eq(revision,l.Revision);
    // A powered-off switch accepts help but no commands, and nothing changes.
    s.Online=false;
    T(cli.Execute("?").Succeeded);No("show interfaces status","Power on the switch");No("shutdown","Power on the switch");
    Reject(()=>cli.ConfigurePort("Gi1/0/1",false,10,[]));
    s.Online=true;Eq(revision,l.Revision);
    // A removed cable makes its port unavailable instead of editing a detached link.
    T(cli.Execute("interface Gi1/0/1").Succeeded);
    l.Links.RemoveAll(x=>x.Has(a.Id));
    No("shutdown","This port is no longer connected");No("interface Gi1/0/1","Interface not found");
    Eq(1,cli.Ports().Count);
}
static void RouteTable()
{
    var l=Exercises.Create(Exercises.Routing,true);var r=l.Find("RTR01")!;var cli=new RouterConsole(l,r);
    r.Routes.Add(new("0.0.0.0/0","10.77.20.10"));
    r.Routes.Add(new("2001:db8:99::/64","2001:db8:20::10"));
    r.Routes.Add(new("198.51.100.0/24","10.99.0.10"));
    var rows=cli.Routes();
    T(rows.Any(x=>x is {Family:"IPv4",Kind:"Connected",Destination:"10.77.10.0/24"}));
    T(rows.Any(x=>x is {Family:"IPv4",Kind:"Static",Destination:"0.0.0.0/0",Status:"Eligible",Interface:"Gi0/1"}));
    T(rows.Any(x=>x is {Family:"IPv6",Kind:"Static",Destination:"2001:db8:99::/64",Status:"Eligible",Interface:"Gi0/1"}));
    T(rows.Any(x=>x.Destination=="198.51.100.0/24"&&x.Status.StartsWith("Inactive")));
    l.Links.Single(x=>x.Has(r.Id)&&x.Has(l.Find("SW02")!.Id)).Enabled=false;
    rows=cli.Routes();
    T(rows.All(x=>x.Destination!="2001:db8:20::/64"));
    T(rows.Any(x=>x.Destination=="2001:db8:99::/64"&&x.Status.StartsWith("Inactive")));
}
static void RouterRouteConsole()
{
    var l=new LabState();var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.10.1.10";a.Network.Gateway4="10.10.1.1";
    var b=l.Add(DeviceKind.Server,0,0);b.Network.IPv4="10.10.3.10";b.Network.Gateway4="10.10.3.1";
    var r=l.Add(DeviceKind.Router,0,0);var peer=l.Add(DeviceKind.Router,0,0);
    l.Connect(a,r).At(r.Id).Network.IPv4="10.10.1.1";
    l.Connect(b,peer).At(peer.Id).Network.IPv4="10.10.3.1";
    var wire=l.Connect(r,peer);wire.At(r.Id).Network.IPv4="10.10.2.1";wire.At(peer.Id).Network.IPv4="10.10.2.2";
    peer.Routes.Add(new("10.10.1.0/24","10.10.2.1"));
    r.Routes.Add(new("2001:db8:30::/64","2001:db8:20::2"));
    var cli=new RouterConsole(l,r);var n=new NetworkEngine(l);
    void Run(string command){var result=cli.Execute(command);T(result.Succeeded,result.Text);}
    T(!n.Send(a,b.Name).Success);
    Run("enable");Run("configure terminal");
    Run("ip route 10.10.3.9 255.255.255.0 10.10.2.2");
    T(n.Send(a,b.Name).Success);
    T(r.Routes.Contains(new("10.10.3.0/24","10.10.2.2")));
    var revision=l.Revision;
    Run("ip route 10.10.3.9 255.255.255.0 10.10.2.2");
    Eq(revision,l.Revision);
    T(!cli.Execute("no ip route 10.10.3.0 255.255.255.0 10.10.2.3").Succeeded);
    Eq(revision,l.Revision);
    Run("exit");T(cli.Execute("show ip route").Text.Contains("S  10.10.3.0/24 via 10.10.2.2"));
    wire.Enabled=false;T(cli.Execute("show ip route").Text.Contains("inactive"));
    wire.Enabled=true;
    Run("configure terminal");Run("no ip route 10.10.3.0 255.255.255.0 10.10.2.2");
    T(!n.Send(a,b.Name).Success);
    Run("ip route 0.0.0.0 0.0.0.0 10.10.2.2");
    T(n.Send(a,b.Name).Success);
    T(r.Routes.Any(route=>route.Network.Contains(':')));
    var copy=Persistence.Decode(Persistence.Encode(l));
    T(new NetworkEngine(copy).Send(copy.Find(a.Name)!,b.Name).Success);
}

static void Loop()
{
    var l=new LabState();var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.1.1.10";a.Network.Gateway4="10.1.1.1";
    var r=l.Add(DeviceKind.Router,0,0);var s=l.Add(DeviceKind.Router,0,0);l.Connect(a,r).At(r.Id).Network.IPv4="10.1.1.1";
    var wire=l.Connect(r,s);wire.At(r.Id).Network.IPv4="192.0.2.1";wire.At(s.Id).Network.IPv4="192.0.2.2";
    r.Routes.Add(new("0.0.0.0/0","192.0.2.2"));s.Routes.Add(new("0.0.0.0/0","192.0.2.1"));
    T(new NetworkEngine(l).Send(a,"203.0.113.9").Message.Contains("Routing loop"));
}
static void Firewall()
{
    var l=new LabState();var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.9.1.5";a.Network.Gateway4="10.9.1.1";
    var b=l.Add(DeviceKind.Server,0,0);b.Network.IPv4="10.9.2.5";b.Network.Gateway4="10.9.2.1";
    var f=l.Add(DeviceKind.Firewall,0,0);l.Connect(a,f).At(f.Id).Network.IPv4="10.9.1.1";l.Connect(b,f).At(f.Id).Network.IPv4="10.9.2.1";
    var n=new NetworkEngine(l);T(n.Send(a,b.Name).Message.Contains("default deny"));
    f.Rules.Add(new("10.9.1.0/24","10.9.2.0/24",Traffic.Icmp,true));T(n.Send(a,b.Name).Message.Contains("Reply failed"));
    f.Rules.Add(new("10.9.2.0/24","10.9.1.0/24",Traffic.Icmp,true));T(n.Send(a,b.Name).Success);
    T(!n.Send(a,b.Name,Traffic.Smb).Success);
    f.Rules.Insert(0,new("*","*",Traffic.Icmp,false));T(n.Send(a,b.Name).Message.Contains("matched deny"));
}
static void GatewayInterfaces()
{
    var l=Exercises.Create(Exercises.Routing,true);var n=new NetworkEngine(l);var pc=l.Find("PC01")!;var srv=l.Find("SRV01")!;
    foreach(var (from,ip) in new[]{(pc,"10.77.20.1"),(pc,"2001:db8:20::1"),(pc,"10.77.10.1"),(srv,"10.77.10.1"),(srv,"2001:db8:10::1")})
    { var p=n.Send(from,ip);T(p.Success,$"{from.Name} -> {ip}: {p.Message}");T(p.Message.StartsWith("RTR01 replied"),p.Message); T(p.Steps.Any(step=>step.Stage==PacketStage.Reply&&step.DeviceId==l.Find("RTR01")!.Id)); }
    l.Links.First(x=>x.Has(l.Find("SW02")!.Id)&&x.Has(l.Find("RTR01")!.Id)).Enabled=false;
    T(!n.Send(pc,"10.77.20.1").Success);T(n.Send(pc,"10.77.10.1").Success);
}
static void FirewallSelf()
{
    var l=new LabState();var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.9.1.5";a.Network.Gateway4="10.9.1.1";
    var b=l.Add(DeviceKind.Server,0,0);b.Network.IPv4="10.9.2.5";b.Network.Gateway4="10.9.2.1";
    var f=l.Add(DeviceKind.Firewall,0,0);l.Connect(a,f).At(f.Id).Network.IPv4="10.9.1.1";l.Connect(b,f).At(f.Id).Network.IPv4="10.9.2.1";
    var n=new NetworkEngine(l);
    T(n.Send(a,"10.9.1.1").Message.Contains("default deny"));T(n.Send(a,"10.9.1.1",Traffic.Smb).Message.Contains("default deny"));
    var blocked=n.Send(a,"10.9.2.1");T(blocked.Message.Contains("default deny"));
    Eq(PacketStage.Failed,blocked.Steps.Last().Stage);Eq(f.Id,blocked.Steps.Last().DeviceId);
    T(!blocked.Steps.Any(step=>step.Stage is PacketStage.Reply or PacketStage.Delivered));
    f.Rules.Add(new("10.9.1.0/24","10.9.1.1/32",Traffic.Icmp,true));
    var p=n.Send(a,"10.9.1.1");T(p.Success,p.Message);T(p.Trace.Any(t=>t.Contains("FW01: allowed Icmp")));
    T(!n.Send(a,"10.9.1.1",Traffic.Smb).Success);T(n.Send(a,"10.9.2.1").Message.Contains("default deny"));
    f.Rules.Add(new("10.9.1.0/24","10.9.2.1/32",Traffic.Icmp,true));p=n.Send(a,"10.9.2.1");T(p.Success,p.Message);
    f.Rules.Insert(0,new("*","10.9.1.1/32",null,false));T(n.Send(a,"10.9.1.1").Message.Contains("matched deny"));
    T(!n.Send(a,b.Name).Success);f.Rules.Add(new("10.9.1.0/24","10.9.2.0/24",Traffic.Icmp,true));f.Rules.Add(new("10.9.2.0/24","10.9.1.0/24",Traffic.Icmp,true));
    T(n.Send(a,b.Name).Success);
}
static void Duplicate()
{
    var(l,a,b,s,_,_)=Lan();var other=l.Add(DeviceKind.Printer,0,0);other.Network.IPv4=b.Network.IPv4;l.Connect(other,s);
    T(new NetworkEngine(l).Send(a,b.Name).Message.Contains("duplicate"));
}
static void PacketSteps()
{
    var (l,a,b,s,x,y)=Lan();var net=new NetworkEngine(l);
    foreach(var address in new[]{b.Network.IPv4,b.Network.IPv6})
    {
        var p=net.Send(a,address);
        Eq(PacketStage.Origin,p.Steps.First().Stage);
        Eq(a.Id,p.Steps.First().DeviceId);
        Eq(PacketStage.Delivered,p.Steps.Last().Stage);
        Eq(a.Id,p.Steps.Last().DeviceId);
        var switchSteps=p.Steps.Where(step=>step.Stage==PacketStage.Switch).ToArray();
        Eq(2,switchSteps.Length);Eq(s.Id,switchSteps[0].DeviceId);
        Eq(x.Id,switchSteps[0].CableId);Eq(y.Id,switchSteps[1].CableId);
        T(p.Steps.Any(step=>step.Stage==PacketStage.Reply&&step.DeviceId==b.Id));
    }
    y.Enabled=false;var broken=net.Send(a,b.Network.IPv4);
    Eq(PacketStage.Failed,broken.Steps.Last().Stage);Eq(a.Id,broken.Steps.Last().DeviceId);
    T(!broken.Steps.Any(step=>step.Stage==PacketStage.Delivered));
}
static void Office()
{
    var l=Exercises.Create(Exercises.Office);T(Exercises.Grade(l).All(x=>!x.Pass));
    var s=new LabShell(l);var a=l.Find("PC01");var b=l.Find("SRV01");
    foreach(string cmd in new[]{"domain new corp.test","ou add Sales","user add sales1 Sales LabPass1","group add SalesStaff","group member SalesStaff sales1","dhcp scope 10.77.10.100 10.77.10.119 24 - 10.77.10.10","gpo link SalesDrive Sales DriveMap S","share add Sales","acl Sales share SalesStaff read allow","acl Sales ntfs SalesStaff read allow"})
    { var answer=s.Run(b,cmd);T(!answer.StartsWith("ERROR:"),answer); }
    foreach(string cmd in new[]{"ipconfig /renew","Add-Computer -DomainName corp.test","signin sales1 LabPass1","gpresult /r",@"net use \\SRV01\Sales"})
    {var answer=s.Run(a,cmd);T(!answer.StartsWith("ERROR:"),answer);}
    T(Exercises.Grade(l).All(x=>x.Pass));Eq("Access granted.",s.Run(a,@"net use \\SRV01\Sales"));
}
static void ClientConnectivity()
{
    var lab=Exercises.Create(Exercises.ClientConnectivity);
    var pc=lab.Find("PC01")!; var srv=lab.Find("SRV01")!;
    var shell=new LabShell(lab);
    string Score()=>string.Concat(Exercises.Grade(lab).Select(item=>item.Pass ? '1' : '0'));

    Eq("000",Score());
    Eq("DHCP lease: 10.77.30.100",shell.Run(pc,"ipconfig /renew"));
    Eq("110",Score());
    Eq("DHCP scope enabled.",shell.Run(srv,"dhcp scope 10.77.30.100 10.77.30.119 24 - 10.77.30.10"));
    Eq("010",Score()); // The new scope has not leased anything and PC01 still holds the wrong DNS option.
    Eq("DHCP lease: 10.77.30.100",shell.Run(pc,"ipconfig /renew"));
    Eq("print.corp.test → 10.77.30.20",shell.Run(pc,"nslookup print.corp.test"));
    Eq("111",Score());
    var saved=Persistence.Encode(lab);
    Eq("111",Score()); Eq(saved,Persistence.Encode(lab)); // Grading must not alter the lab.
    T(Exercises.Grade(Persistence.Decode(saved)).All(item=>item.Pass));
    T(Exercises.Grade(Exercises.Create(Exercises.ClientConnectivity,true)).All(item=>item.Pass));

    srv.Server.Scope!.Gateway="10.77.30.1";
    Eq("011",Score()); // Incorrect advertised gateway even though PC01's current gateway is blank.
    srv.Server.Scope.Gateway="";
    pc.Network.Gateway4="10.77.30.1";
    Eq("011",Score()); // Incorrect applied gateway even though the scope is correct.
    pc.Network.Gateway4="";
    Eq("111",Score());

    lab.Links.Single(link=>link.Has(lab.Find("PRN01")!.Id)).Enabled=false;
    Eq("101",Score()); // A valid lease and name resolution do not imply that the printer is reachable.
    srv.Server.Scope!.Leases[pc.Id]="10.77.30.200";
    pc.Network.IPv4="10.77.30.200";
    Eq("001",Score()); // A forged/out-of-pool lease is not credit.
}

static void Dhcp()
{
    var(l,a,b,s,x,_)=Lan();var svc=new WindowsServices(l);
    Reject(()=>svc.SetScope(b,"10.0.1.0","10.0.1.10",24,"","10.0.1.11"));
    svc.SetScope(b,"10.0.1.11","10.0.1.12",24,"","10.0.1.11");
    Eq("10.0.1.12",svc.Renew(a));Eq("10.0.1.12",svc.Renew(a));
    var other = l.Add(DeviceKind.Printer,0,0);l.Connect(other,s);Reject(()=>svc.Renew(other));
    x.At(s.Id).AccessVlan=42;Reject(()=>svc.Renew(a));
}
static void NslookupDiagnostics()
{
    var(l,a,b,_,_,y)=Lan();var shell=new LabShell(l);var svc=new WindowsServices(l);
    string Run(string command)=>shell.Run(a,command);
    Eq("ERROR: Configure the client DNS server address.",Run("nslookup app.corp.test"));
    a.Network.Dns="10.0.1.99";
    Eq("ERROR: No unique simulated DNS server at that address.",Run("nslookup app.corp.test"));
    // The address belongs to a device, but nothing there answers DNS.
    a.Network.Dns=b.Network.IPv4;
    Eq($"ERROR: {b.Name} has the DNS server address 10.0.1.11 but is not running DNS.",Run("nslookup app.corp.test"));
    Reject(()=>svc.Join(a,"corp.test"));
    svc.DnsEnable(b);svc.DnsAdd(b,"app.corp.test","10.0.1.88");svc.DnsAdd(b,"app.corp.test","2001:db8:1::88");
    // An authoritative answer, and an authoritative "no such name", which is not an error: the server was reached.
    Eq("app.corp.test → 10.0.1.88\napp.corp.test → 2001:db8:1::88",Run("nslookup APP.corp.test").Replace("\r\n","\n").Replace("APP","app"));
    Eq($"*** {b.Name} (10.0.1.11) can't find none.corp.test: Non-existent domain",Run("nslookup none.corp.test"));
    Eq($"*** {b.Name} (10.0.1.11) can't find none.corp.test: Non-existent domain",Run("Resolve-DnsName none.corp.test"));
    Eq("ERROR: Reverse lookups (PTR records) are not simulated. Enter a DNS name.",Run("nslookup 10.0.1.88"));
    Eq("ERROR: Enter a DNS name, such as print.corp.test.",Run("nslookup bad_name!"));
    var saved=Persistence.Encode(l);Run("nslookup app.corp.test");Run("nslookup none.corp.test");Eq(saved,Persistence.Encode(l));
    // Query a named server: the usual way to test a server while the client still points at a wrong one.
    a.Network.Dns="10.0.1.99";
    Eq("ERROR: No unique simulated DNS server at that address.",Run("nslookup app.corp.test"));
    T(Run("nslookup app.corp.test 10.0.1.11").StartsWith("app.corp.test → 10.0.1.88"));
    T(Run("nslookup app.corp.test 2001:db8:1::11").StartsWith("app.corp.test → 10.0.1.88"));
    T(Run("Resolve-DnsName app.corp.test -Server 10.0.1.11").StartsWith("app.corp.test → 10.0.1.88"));
    Eq($"*** {b.Name} (2001:db8:1::11) can't find none.corp.test: Non-existent domain",Run("nslookup none.corp.test 2001:db8:1::11"));
    Eq("ERROR: Enter the DNS server as an IPv4 or IPv6 address.",Run($"nslookup app.corp.test {b.Name}"));
    Eq("ERROR: No unique simulated DNS server at that address.",Run("nslookup app.corp.test 10.0.1.98"));
    a.Network.Dns=b.Network.IPv4;
    // A stopped server, two servers on one address, and a server the client cannot reach each read differently.
    b.Online=false;
    Eq($"ERROR: {b.Name} has the DNS server address 10.0.1.11 but is powered off.",Run("nslookup app.corp.test"));
    b.Online=true;
    var twin=l.Add(DeviceKind.Server,300,0);twin.Network.IPv4="10.0.1.11";svc.DnsEnable(twin);
    Eq($"ERROR: {b.Name} and {twin.Name} both run DNS at 10.0.1.11. Give each server its own address.",Run("nslookup app.corp.test"));
    l.Devices.Remove(twin);
    y.Enabled=false;
    Eq("ERROR: The configured DNS server is unreachable.",Run("nslookup app.corp.test"));
    Eq("ERROR: DNS server 10.0.1.11 is unreachable.",Run("nslookup app.corp.test 10.0.1.11"));
    y.Enabled=true;
    T(Run("nslookup app.corp.test").StartsWith("app.corp.test → 10.0.1.88"));
}
static void Dns()
{
    var(l,a,b,_,_,y)=Lan();var svc=new WindowsServices(l);svc.DnsEnable(b);
    svc.DnsAdd(b,"app.corp.test","10.0.1.88");svc.DnsAdd(b,"app.corp.test","2001:db8:1::88");
    a.Network.Dns=b.Network.IPv4;Eq(2,svc.Resolve(a,"APP.corp.test").Length);Eq(0,svc.Resolve(a,"none.corp.test").Length);
    y.Enabled=false;Reject(()=>svc.Resolve(a,"app.corp.test"));
}
static (LabState l,Device a,Device b,WindowsServices svc) Happy()
{
    var l=Exercises.Create(Exercises.Office,true);return(l,l.Find("PC01")!,l.Find("SRV01")!,new WindowsServices(l));
}
static void Join()
{
    var (l,a,b,svc)=Happy();var c=l.Add(DeviceKind.Computer,0,0);l.Connect(c,l.Find("SW01")!);
    c.Network.IPv4="10.77.10.40";c.Network.Dns=b.Network.IPv4;
    Reject(()=>svc.Join(c,"wrong.test"));Reject(()=>svc.Join(c,"corp.test","Wrong OU"));
    b.Online=false;Reject(()=>svc.Join(c,"corp.test"));b.Online=true;
    svc.Join(c,"corp.test");Eq("corp.test",c.Domain);
    a.Network.Dns="10.77.10.55";Reject(()=>svc.SignIn(a,"sales1","Demo-Sales-1"));
}
static void Auth()
{
    var(l,a,b,svc)=Happy();a.SignedIn="";Reject(()=>svc.SignIn(a,"sales1","Wrong-Pass"));
    svc.SignIn(a,"SALES1","Demo-Sales-1");Eq("sales1",a.SignedIn);
    T(!b.Server.Directory!.Users.Single().Password.Contains("Demo-Sales-1"));
    T(!Persistence.Encode(l).Contains("Demo-Sales-1"));
}
static void Policies()
{
    var(_,a,b,svc)=Happy();
    svc.SetPolicy(b,"Computer baseline","Computers","Baseline","On");
    svc.SetPolicy(b,"Other policy","Users","Never","No");
    Eq(2,svc.AppliedPolicies(a).Length);a.SignedIn="";Eq(1,svc.AppliedPolicies(a).Length);
}
static void Shares()
{
    var(_,a,b,svc)=Happy();
    T(svc.AccessShare(a,b,"Sales",NetAccess.Read));T(!svc.AccessShare(a,b,"Sales",NetAccess.Write));
    svc.SetAcl(b,"Sales",true,"Everyone",NetAccess.Read,false);T(!svc.AccessShare(a,b,"Sales",NetAccess.Read));
    svc.SetAcl(b,"Sales",true,"Everyone",NetAccess.Read,true);
    svc.SetAcl(b,"Sales",false,"SalesStaff",NetAccess.Read,false);T(!svc.AccessShare(a,b,"Sales",NetAccess.Read));
}
static void RoundTrip()
{
    var(l,_,_,_)=Happy();var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".eits.json");
    try{
        Persistence.Write(file,l);var copy=Persistence.Read(file);Eq(3,copy.Devices.Count);Eq(2,copy.Links.Count);
        Eq("corp.test",copy.Find("SRV01")!.Server.Directory!.Name);Eq("",copy.Find("PC01")!.SignedIn);
        var w=new WindowsServices(copy);w.SignIn(copy.Find("PC01")!,"sales1","Demo-Sales-1");T(Exercises.Grade(copy).All(x=>x.Pass));
        copy.Name="Updated";Persistence.Write(file,copy);Eq("Updated",Persistence.Read(file).Name);
    }finally{File.Delete(file);}
}
static string LegacyLabFolder()
{
    for(var dir=new DirectoryInfo(AppContext.BaseDirectory);dir is not null;dir=dir.Parent)
        if(File.Exists(Path.Combine(dir.FullName,"EITS.sln")))return Path.Combine(dir.FullName,"tests","Eits.Tests","LegacyLabs");
    throw new InvalidOperationException("EITS.sln not found above the test output folder.");
}
static void Keeps(System.Text.Json.Nodes.JsonNode? old,System.Text.Json.Nodes.JsonNode? now,string path)
{
    switch(old)
    {
        case System.Text.Json.Nodes.JsonObject o:
            if(now is not System.Text.Json.Nodes.JsonObject n)throw new Exception($"{path} is no longer an object.");
            foreach(var (key,value) in o){if(!n.ContainsKey(key))throw new Exception($"{path}.{key} was dropped on save.");Keeps(value,n[key],$"{path}.{key}");}
            break;
        case System.Text.Json.Nodes.JsonArray a:
            if(now is not System.Text.Json.Nodes.JsonArray b||a.Count!=b.Count)throw new Exception($"{path} changed length on save.");
            for(int i=0;i<a.Count;i++)Keeps(a[i],b[i],$"{path}[{i}]");
            break;
        default:
            if(old?.ToJsonString()!=now?.ToJsonString())throw new Exception($"{path} changed on save: {old?.ToJsonString()} became {now?.ToJsonString()}.");
            break;
    }
}
static void LegacyLabFixtures()
{
    // Each file was written by that build's own Persistence before routing (OSPF, NAT) existed. The grade is the one that build gave the file.
    var expected=new (string File,int Devices,string? Grade)[]{
        ("2026-11-30-mvp-office-01-solved",3,"111000"),("2026-11-30-mvp-routing-01-solved",5,"111"),("2026-11-30-web-connectivity-01",4,"000"),
        ("2026-12-01-services-01-solved",5,"111111"),("2026-12-05-services-01",5,"000001"),("2026-12-08-pre-routing-first-steps-01",2,"0000"),
        ("2026-12-08-pre-routing-branch-outage",9,"110000"),("2026-12-08-pre-routing-dns-outage-01a",3,"1001"),("2026-12-08-pre-routing-sales-drive-solved",3,"11100"),
        ("2026-12-08-pre-routing-switching-features",6,null)};
    var folder=LegacyLabFolder();
    Eq(expected.Length,Directory.GetFiles(folder,"*.eits.json").Length);
    static string Lf(string text)=>text.Replace("\r\n","\n");
    foreach(var (file,devices,grade) in expected)
    {
        var path=Path.Combine(folder,file+".eits.json");var original=File.ReadAllText(path);
        var lab=Persistence.Read(path);
        Eq(devices,lab.Devices.Count);
        // Saving a legacy lab keeps every setting the old build wrote, with the same value. Later builds may add new settings with defaults.
        var saved=Persistence.Encode(lab);
        Keeps(System.Text.Json.Nodes.JsonNode.Parse(original),System.Text.Json.Nodes.JsonNode.Parse(saved),"$");
        Eq(saved,Persistence.Encode(Persistence.Decode(saved)));
        if(grade is not null)
        {
            Eq(grade,string.Concat(Exercises.Grade(lab).Select(g=>g.Pass?'1':'0')));
            Eq(saved,Persistence.Encode(lab)); // Grading changes nothing.
        }
        // Save to a new file and reopen it, as the desktop does.
        var copy=Path.Combine(Path.GetTempPath(),$"eits-legacy-{Guid.NewGuid():N}.eits.json");
        try{Persistence.Write(copy,lab);Eq(Persistence.Encode(lab),Persistence.Encode(Persistence.Read(copy)));}
        finally{File.Delete(copy);}
        Eq(Lf(original),Lf(File.ReadAllText(path))); // Opening never rewrites the file.
    }
    // The switching lab still behaves as it did: EtherChannel, spanning tree, port security, router-on-a-stick, DHCP relay and DNS.
    var sw=Persistence.Read(Path.Combine(folder,"2026-12-08-pre-routing-switching-features.eits.json"));
    Device D(string name)=>sw.Find(name)!;
    var shell=new LabShell(sw);
    T(shell.Run(D("PC01"),"ping 10.10.20.10").StartsWith("PASS"),shell.Run(D("PC01"),"ping 10.10.20.10"));
    Eq("files.branch.test → 10.10.20.10",shell.Run(D("PC01"),"nslookup files.branch.test"));
    Eq("DHCP lease: 10.10.10.100",Lf(shell.Run(D("PC01"),"ipconfig /renew")).Split('\n')[0]);
    string Sw(string device,string command)=>new SwitchConsole(sw,D(device)).Execute(command).Text;
    T(Sw("SW01","show etherchannel summary").Contains("Po1"),Sw("SW01","show etherchannel summary"));
    T(Sw("SW01","show spanning-tree").Contains("This bridge is the root"),Sw("SW01","show spanning-tree"));
    T(Sw("SW02","show port-security").Contains("Restrict"),Sw("SW02","show port-security"));
    var startup=RShow(sw,D("RTR01"),"show startup-config");
    T(startup.Contains("interface Gi0/0.10")&&startup.Contains("ip helper-address 10.10.20.10")&&!startup.Contains("router ospf"),startup);
    T(RShow(sw,D("RTR01"),"show ip ospf").Contains("not"),RShow(sw,D("RTR01"),"show ip ospf"));
    // New features can be added to a legacy lab, and the result saves and reopens.
    RCli(sw,D("RTR01"),"enable","configure terminal","router ospf 1","network 10.10.0.0 0.0.255.255 area 0","end","copy running-config startup-config");
    var upgraded=Persistence.Decode(Persistence.Encode(sw));
    Eq(Persistence.Encode(sw),Persistence.Encode(upgraded));
    T(RShow(upgraded,upgraded.Find("RTR01")!,"show startup-config").Contains("router ospf 1"));
}
static void FutureSchemaRefused()
{
    var text=Persistence.Encode(Exercises.Create(Exercises.Office));
    string Refusal(string json){try{Persistence.Decode(json);}catch(InvalidDataException e){return e.Message;}throw new Exception("A future lab was accepted.");}
    var newer=text.Replace("\"SchemaVersion\": 1","\"SchemaVersion\": 2");T(newer!=text);
    Eq("This lab was saved by a newer version of EITS (lab schema 2). This version opens schema 1. Update EITS to open it; the file was not changed.",Refusal(newer));
    // A newer schema is reported even when it also has settings this build does not know.
    Eq(Refusal(newer),Refusal(newer.Replace("\"Name\": ","\"Holograms\": [], \"Name\": ")));
    // Same schema number but an unknown setting, at the top level or inside a device: refused, not silently dropped on the next save.
    var top=Refusal(text.Replace("\"SchemaVersion\": 1","\"SchemaVersion\": 1, \"Satellites\": 3"));
    T(top.StartsWith("This lab has a setting this version of EITS does not know ($.Satellites)."),top);
    var first=text.IndexOf("\"Devices\": [",StringComparison.Ordinal);var brace=text.IndexOf('{',first);
    var nested=Refusal(text[..(brace+1)]+"\"Quantum\": true,"+text[(brace+1)..]);
    T(nested.Contains("($.Devices[0].Quantum)")&&nested.Contains("Update EITS"),nested);
    // Older or nonsensical numbers stay refused as before.
    T(Refusal(text.Replace("\"SchemaVersion\": 1","\"SchemaVersion\": 0")).StartsWith("Unsupported lab version"));
    // Incorrect JSON types still get a normal JSON refusal, not an invalid JsonElement operation.
    foreach(var bad in new[]{"\"2\"","null","{}","[]","true"})
    {
        var malformed=text.Replace("\"SchemaVersion\": 1","\"SchemaVersion\": "+bad);
        try{Persistence.Decode(malformed);throw new Exception($"Invalid schema type accepted: {bad}");}
        catch(System.Text.Json.JsonException){}
    }
    // The desktop opens files with Read; a refused file is left exactly as it was.
    var path=Path.Combine(Path.GetTempPath(),$"eits-future-{Guid.NewGuid():N}.eits.json");
    try{File.WriteAllText(path,newer);Reject(()=>Persistence.Read(path));Eq(newer,File.ReadAllText(path));}
    finally{File.Delete(path);}
    Eq(text,Persistence.Encode(Persistence.Decode(text)));
}
static void InvalidFiles()
{
    var(l,a,b,_,_,_)=Lan();Reject(()=>Persistence.Decode("{} { }"));Reject(()=>Persistence.Decode("""{"Devices":null}"""));Reject(()=>Persistence.Decode("""{"SchemaVersion":9}"""));
    Reject(()=>Persistence.Decode(new string(' ',4_000_001)));
    l.Links.Add(new Link{A=a.Id,B=Guid.NewGuid()});Reject(()=>Persistence.Decode(Persistence.Encode(l)));
    l.Links.RemoveAt(l.Links.Count-1);l.Devices.Add(new Device {Name="dup",Id=b.Id});Reject(()=>Persistence.Decode(Persistence.Encode(l)));
}
static string Mutate(string json,string from,string to)
{
    var i=json.IndexOf(from,StringComparison.Ordinal);T(i>=0,$"Fixture text not found: {from}");
    return json[..i]+to+json[(i+from.Length)..];
}
static LabState EnumLab()
{
    var l=Exercises.Create(Exercises.Office,true);var srv=l.Find("SRV01")!;
    foreach(var kind in new[]{DeviceKind.Router,DeviceKind.Firewall,DeviceKind.Printer})l.Add(kind,10,10);
    var fw=l.Find("FW01")!;
    fw.Rules.Add(new("*","*",null,false));fw.Rules.Add(new("10.0.0.0/8","*",Traffic.Icmp,true));
    foreach(var t in Enum.GetValues<Traffic>().Where(t=>t!=Traffic.Icmp))fw.Rules.Add(new("*","*",t,true));
    new WindowsServices(l).SetAcl(srv,"Sales",true,"Everyone",NetAccess.Write,false);
    return l;
}
static void MalformedImports()
{
    var json=Persistence.Encode(EnumLab());Persistence.Decode(json);
    foreach(var bad in new[]{
        Mutate(json,"\"Kind\": \"Computer\"","\"Kind\": \"Server, Computer\""),
        Mutate(json,"\"Kind\": \"Computer\"","\"Kind\": \"7\""),
        Mutate(json,"\"Kind\": \"Computer\"","\"Kind\": \"1\""),
        Mutate(json,"\"Kind\": \"Computer\"","\"Kind\": \"\""),
        Mutate(json,"\"Kind\": \"Computer\"","\"Kind\": 4"),
        Mutate(json,"\"Kind\": \"Computer\"","\"Kind\": null"),
        Mutate(json,"\"Right\": \"Read\"","\"Right\": \"Read, Write\""),
        Mutate(json,"\"Right\": \"Read\"","\"Right\": \"-1\""),
        Mutate(json,"\"Protocol\": \"Icmp\"","\"Protocol\": \"Icmp, Smb\""),
        Mutate(json,"\"Protocol\": \"Icmp\"","\"Protocol\": \"9\""),
        Mutate(json,"\"Name\": \"Sales office walkthrough\"","\"Name\": null"),
        Mutate(json,"\"Exercise\": \"office-01\"","\"Exercise\": null"),
        Mutate(json,"\"Kind\": \"Computer\",",""),
        Mutate(json,"\"Right\": \"Read\",","")})
        Reject(()=>Persistence.Decode(bad));
    var lease=EnumLab();var leases=lease.Find("SRV01")!.Server.Scope!.Leases;
    leases[leases.Keys.Single()]=null!;Reject(()=>Persistence.Decode(Persistence.Encode(lease)));
}
static void ValidImportRoundTrip()
{
    var l=EnumLab();var json=Persistence.Encode(l);var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".eits.json");
    try{
        Persistence.Write(file,l);var copy=Persistence.Read(file);Eq(json,Persistence.Encode(copy));
        Eq(Enum.GetValues<DeviceKind>().Length,copy.Devices.Select(d=>d.Kind).Distinct().Count());
        T(copy.Find("FW01")!.Rules.Any(r=>r.Protocol is null)&&copy.Find("FW01")!.Rules.Any(r=>r.Protocol==Traffic.Smb));
        T(copy.Find("SRV01")!.Server.Shares[0].NtfsAcl.Any(a=>a is {Right:NetAccess.Write,Allow:false}));
        new WindowsServices(copy).SignIn(copy.Find("PC01")!,"sales1","Demo-Sales-1");T(Exercises.Grade(copy).All(x=>x.Pass));
        var lower=Persistence.Decode(Mutate(json,"\"Kind\": \"Computer\"","\"Kind\": \"computer\""));Eq(DeviceKind.Computer,lower.Find("PC01")!.Kind);
        var anyProtocol=Persistence.Decode(Mutate(json,"\"Protocol\": null,",""));T(anyProtocol.Find("FW01")!.Rules[0].Protocol is null);
    }finally{File.Delete(file);}
}
static void Web()
{
    var l=Exercises.Create(Exercises.ClientConnectivity,true);
    var pc=l.Find("PC01")!;var server=l.Find("SRV01")!;
    var web=new WebSimulation(l);var dns=new WindowsServices(l);
    dns.DnsAdd(server,"portal.corp.test",server.Network.IPv4);
    Eq(WebOutcome.ServiceOff,web.Open(pc,"portal.corp.test").Outcome);
    Reject(()=>web.Configure(pc,new("Invalid","Wrong device")));
    Reject(()=>web.Configure(server,new("", "Missing title")));
    var home=new WebPage("Lab portal","<script>this remains plain text</script>");
    web.Configure(server,home);
    var page=web.Open(pc,"http://portal.corp.test/");
    Eq(WebOutcome.Ok,page.Outcome);Eq(home,page.Page);Eq(server.Id,page.Packet?.ResponderId);
    Eq(WebOutcome.NotFound,web.Open(pc,"portal.corp.test/missing").Outcome);
    Eq(WebOutcome.DnsFailed,web.Open(pc,"not-in-lab.test").Outcome);
    pc.Network.Dns="";
    Eq(WebOutcome.DnsFailed,web.Open(pc,"portal.corp.test").Outcome);
    Eq(WebOutcome.Ok,web.Open(pc,"http://10.77.30.10:80/").Outcome);
    foreach(var input in new[]{"","https://portal.corp.test","file:///C:/","http://portal.corp.test:8080","http://user:secret@portal.corp.test"})
        Eq(WebOutcome.InvalidAddress,web.Open(pc,input).Outcome);
    var copy=Persistence.Decode(Persistence.Encode(l));
    Eq(home,new WebSimulation(copy).Open(copy.Find("PC01")!,"10.77.30.10").Page);
    web.Configure(server,null);
    Eq(WebOutcome.ServiceOff,web.Open(pc,"10.77.30.10").Outcome);
    pc.Online=false;
    Eq(WebOutcome.Offline,web.Open(pc,"10.77.30.10").Outcome);
}
static void WebDnsFallback()
{
    var l=Exercises.Create(Exercises.ClientConnectivity,true);
    var client=l.Find("PC01")!;var server=l.Find("SRV01")!;
    server.Network.IPv6="2001:db8:30::10";
    var dns=new WindowsServices(l);var web=new WebSimulation(l);
    web.Configure(server,new("Dual-stack portal","Hello."));
    dns.DnsAdd(server,"dual.corp.test",server.Network.IPv6);
    dns.DnsAdd(server,"dual.corp.test","10.77.30.20"); // reachable printer, no HTTP
    dns.DnsAdd(server,"dual.corp.test",server.Network.IPv4);
    Eq(WebOutcome.NetworkFailed,web.Open(client,"http://[2001:db8:30::10]/").Outcome);
    var result=web.Open(client,"dual.corp.test");
    Eq(WebOutcome.Ok,result.Outcome);Eq(server.Id,result.Packet?.ResponderId);
    Eq(WebOutcome.NotFound,web.Open(client,"dual.corp.test/missing").Outcome);
    web.Configure(server,null);
    Eq(WebOutcome.ServiceOff,web.Open(client,"dual.corp.test").Outcome);
    var count=l.Events.Count;
    Eq(WebOutcome.DnsFailed,web.Open(client,"unknown.corp.test").Outcome);
    Eq(count,l.Events.Count);
}
static void WebImageHttp()
{
    var lab=Exercises.Create(Exercises.ServiceDesk,true);
    var pc=lab.Find("PC01")!;var srv=lab.Find("SRV01")!;var fw=lab.Find("FW01")!;
    var web=new WebSimulation(lab);
    string host=Exercises.ServiceDeskHost;
    var plain=web.Open(pc,host);
    Eq(WebOutcome.Ok,plain.Outcome);T(!plain.HasImage);T(plain.Image is null);
    Eq(WebOutcome.NotFound,web.OpenPageImage(pc,plain).Outcome);
    Reject(()=>web.ConfigureImage(pc,new(1,1,[0,0,255,255])));
    Reject(()=>web.ConfigureImage(srv,new(513,1,new byte[513*4])));
    Reject(()=>web.ConfigureImage(srv,new(1,1,[0,0,255])));

    var pixels=new byte[]{0,0,255,255,0,255,0,255};
    web.ConfigureImage(srv,new(2,1,pixels));
    pixels[0]=255;
    var home=web.Open(pc,host);
    Eq(WebOutcome.Ok,home.Outcome);T(home.HasImage);T(home.Image is null);
    var asset=web.OpenPageImage(pc,home);
    Eq(WebOutcome.Ok,asset.Outcome);Eq(srv.Id,asset.Packet?.ResponderId);
    T(asset.Page is null&&asset.Image?.Width==2&&asset.Image.Bgra[0]==0);
    T(web.Open(pc,host+WebSimulation.ImagePath).Image?.Bgra.SequenceEqual(asset.Image!.Bgra)==true);
    Eq(WebOutcome.NotFound,web.Open(pc,host+"/wrong-image").Outcome);

    fw.Rules.Insert(0,new("*","*",Traffic.Http,false));
    var denied=web.OpenPageImage(pc,home);
    Eq(WebOutcome.NetworkFailed,denied.Outcome);T(denied.Image is null);
    T(denied.Detail.Contains("blocked Http"));
    Eq(WebOutcome.NetworkFailed,web.Open(pc,host+WebSimulation.ImagePath).Outcome);
    fw.Rules.RemoveAt(0);

    web.Configure(srv,new("Edited","The home page text changed."));
    var copy=Persistence.Decode(Persistence.Encode(lab));var reopened=new WebSimulation(copy);
    var copyPc=copy.Find("PC01")!;
    var reloadedHome=reopened.Open(copyPc,host);
    Eq("Edited",reloadedHome.Page?.Title);
    T(reopened.OpenPageImage(copyPc,reloadedHome).Image?.Bgra.SequenceEqual(asset.Image!.Bgra)==true);
    web.ConfigureImage(srv,null);
    Eq(WebOutcome.NotFound,web.OpenPageImage(pc,home).Outcome);
    web.Configure(srv,null);
    Eq(WebOutcome.ServiceOff,web.Open(pc,host+WebSimulation.ImagePath).Outcome);

    copy.Find("SRV01")!.Server.WebImage=new(1,1,[0,0,255]);
    Reject(()=>Persistence.Decode(Persistence.Encode(copy)));
}
static void WebFirewall()
{
    var l=new LabState();var pc=l.Add(DeviceKind.Computer,0,0);var server=l.Add(DeviceKind.Server,0,0);
    var fw=l.Add(DeviceKind.Firewall,0,0);
    pc.Network=new(){IPv6="2001:db8:1::10",Gateway6="2001:db8:1::1",Dns="2001:db8:2::10"};
    server.Network=new(){IPv6="2001:db8:2::10",Gateway6="2001:db8:2::1"};
    l.Connect(pc,fw).At(fw.Id).Network.IPv6="2001:db8:1::1";
    l.Connect(server,fw).At(fw.Id).Network.IPv6="2001:db8:2::1";
    var web=new WebSimulation(l);var dns=new WindowsServices(l);
    dns.DnsEnable(server);dns.DnsAdd(server,"portal.test",server.Network.IPv6);
    web.Configure(server,new("IPv6 portal","Hello from the other subnet."));
    fw.Rules.Add(new("*","*",Traffic.Icmp,true));
    T(new NetworkEngine(l).Send(pc,server.Network.IPv6).Success);
    Eq(WebOutcome.DnsFailed,web.Open(pc,"portal.test").Outcome);
    fw.Rules.Add(new("*","*",Traffic.Dns,true));
    var blocked=web.Open(pc,"portal.test");
    Eq(WebOutcome.NetworkFailed,blocked.Outcome);T(blocked.Detail.Contains("blocked Http"));
    fw.Rules.Add(new("2001:db8:1::/64","2001:db8:2::/64",Traffic.Http,true));
    T(web.Open(pc,"http://[2001:db8:2::10]/").Detail.Contains("Reply failed"));
    fw.Rules.Add(new("2001:db8:2::/64","2001:db8:1::/64",Traffic.Http,true));
    Eq(WebOutcome.Ok,web.Open(pc,"portal.test").Outcome);
    var copy=Persistence.Decode(Persistence.Encode(l));
    Eq(WebOutcome.Ok,new WebSimulation(copy).Open(copy.Find("PC01")!,"portal.test").Outcome);
}
static void BranchIncident()
{
    var lab=Exercises.Create(BranchOutage.Id);
    var sales=lab.Find("PC01")!;var ops=lab.Find("PC02")!;var guest=lab.Find("PC03")!;
    var sw1=lab.Find("SW01")!;var sw2=lab.Find("SW02")!;
    var dhcp=lab.Find("SRV01")!;var fw=lab.Find("FW01")!;
    var svc=new WindowsServices(lab);var web=new WebSimulation(lab);
    void Score(int expected)
    {
        var before=lab.Revision;var saved=Persistence.Encode(lab);
        var grade=Exercises.Grade(lab);
        Eq(6,grade.Count);Eq(expected,grade.Count(x=>x.Pass));
        Eq(before,lab.Revision);Eq(saved,Persistence.Encode(lab));
    }
    Eq(WebOutcome.Ok,web.Open(ops,BranchOutage.Portal).Outcome);
    Eq(WebOutcome.NetworkFailed,web.Open(guest,BranchOutage.PortalIp).Outcome);
    Score(2);
    Reject(()=>svc.Renew(sales));
    lab.Links.Single(l=>l.Has(sw1.Id)&&l.Has(sw2.Id)).At(sw1.Id).TaggedVlans.Add(10);
    Score(3);
    Eq("10.66.10.100",svc.Renew(sales));
    Eq(WebOutcome.Ok,web.Open(sales,BranchOutage.PortalIp).Outcome);
    Eq(WebOutcome.DnsFailed,web.Open(sales,BranchOutage.Portal).Outcome);
    Score(4);
    svc.SetScope(dhcp,"10.66.10.100","10.66.10.119",24,"10.66.10.1",BranchOutage.PortalIp);
    Eq(WebOutcome.DnsFailed,web.Open(sales,BranchOutage.Portal).Outcome);
    svc.Renew(sales);Score(6);
    T(Exercises.Grade(Persistence.Decode(Persistence.Encode(lab))).All(g=>g.Pass));
    T(Exercises.Grade(Exercises.Create(BranchOutage.Id,true)).All(g=>g.Pass));
    fw.Rules.Insert(0,new("*","*",Traffic.Http,true));
    Eq(WebOutcome.Ok,web.Open(guest,BranchOutage.PortalIp).Outcome);
    Score(5);
}
static void Tickets()
{
    var lab=Exercises.Create(Exercises.ServiceDesk);var desk=new TicketDesk(lab);
    var grade=string.Concat(Exercises.Grade(lab).Select(g=>g.Pass?'1':'0'));
    Eq(0,desk.Queue.Count);T(lab.Tickets is null);
    var sample=desk.OpenSample();
    Eq(TicketDesk.FirstNumber,sample.Number);Eq(TicketStatus.New,sample.Status);Eq(TicketPriority.High,sample.Priority);Eq("PC01",sample.Device);
    Reject(()=>desk.OpenSample()); // one open sample at a time
    Eq(grade,string.Concat(Exercises.Grade(lab).Select(g=>g.Pass?'1':'0'))); // tickets do not touch lab grading
    var other=desk.Open("  Printer jam  ","Tray 2 jams on every job.",TicketPriority.Low,"pc02");
    Eq(1002,other.Number);Eq("Printer jam",other.Title);Eq("PC02",other.Device);
    Reject(()=>desk.Open("","x",TicketPriority.Low));Reject(()=>desk.Open("Two\nlines","x",TicketPriority.Low));
    Reject(()=>desk.Open("t","",TicketPriority.Low));Reject(()=>desk.Open("t","x",TicketPriority.Low,"NO-SUCH-PC"));
    Reject(()=>desk.Open("t","x",(TicketPriority)9));Reject(()=>desk.Open(new string('a',81),"x",TicketPriority.Low));
    Reject(()=>desk.Resolve(sample.Number," "));Reject(()=>desk.Close(sample.Number));Reject(()=>desk.Reopen(sample.Number,"Tech"));
    desk.AddNote(sample.Number,"Tech","ipconfig /all on PC01 shows DNS 10.77.42.10.");
    Eq(TicketStatus.InProgress,sample.Status); // a note starts work on a new ticket
    Reject(()=>desk.Start(sample.Number));Reject(()=>desk.AddNote(sample.Number,"","x"));Reject(()=>desk.AddNote(sample.Number,"Tech"," "));
    desk.SetPriority(sample.Number,TicketPriority.Critical);Eq(TicketPriority.Critical,sample.Priority);
    desk.Start(other.Number);Eq(TicketStatus.InProgress,other.Status);
    desk.Resolve(sample.Number,"FW01 had no Dns rule. Allowed Dns both ways; nslookup now works.");
    Eq(TicketStatus.Resolved,sample.Status);
    Reject(()=>desk.AddNote(sample.Number,"Tech","late"));Reject(()=>desk.SetPriority(sample.Number,TicketPriority.Low));
    desk.Reopen(sample.Number,"Lead");Eq(TicketStatus.InProgress,sample.Status);Eq("",sample.Resolution);
    T(sample.Notes[^1].Text.StartsWith("Reopened. Previous resolution: FW01 had no Dns rule.",StringComparison.Ordinal));
    desk.Resolve(sample.Number,"Confirmed with the user after a second test.");desk.Close(sample.Number);
    Eq(TicketStatus.Closed,sample.Status);
    Reject(()=>desk.Reopen(sample.Number,"Lead"));Reject(()=>desk.AddNote(sample.Number,"Tech","x"));
    var again=desk.OpenSample();Eq(1003,again.Number); // the sample can be practised again once closed
    T(lab.Events.Any(e=>e.Source=="Tickets"&&e.Message.Contains("#1001 closed.")));
    var reopened=Persistence.Decode(Persistence.Encode(lab));
    Eq(Persistence.Encode(lab),Persistence.Encode(reopened));
    var copy=new TicketDesk(reopened).Get(1001);
    Eq(TicketStatus.Closed,copy.Status);Eq(TicketPriority.Critical,copy.Priority);Eq(2,copy.Notes.Count);
    Eq("Confirmed with the user after a second test.",copy.Resolution);Eq(sample.Opened,copy.Opened);
    Eq(TicketStatus.InProgress,new TicketDesk(reopened).Get(1002).Status);
    new TicketDesk(reopened).AddNote(1003,"Tech","Still works after reopening the lab.");
}
static void TicketReviewFixes()
{
    // 1. Allocation never leaves the accepted range: an imported #999999 must not lead to an unopenable #1000000.
    var lab=Exercises.Create(Exercises.ServiceDesk);var desk=new TicketDesk(lab);desk.Open("Top","t",TicketPriority.Low);
    var top=Persistence.Decode(Mutate(Persistence.Encode(lab),"\"Number\": 1001",$"\"Number\": {TicketDesk.MaxNumber}"));
    var next=new TicketDesk(top).Open("After top","x",TicketPriority.Low);
    T(next.Number is >=1 and <=TicketDesk.MaxNumber,$"allocated {next.Number}");Eq(TicketDesk.FirstNumber,next.Number);
    Eq(2,Persistence.Decode(Persistence.Encode(top)).Tickets!.Count);
    Reject(()=>Persistence.Decode(Mutate(Persistence.Encode(lab),"\"Number\": 1001",$"\"Number\": {TicketDesk.MaxNumber+1}")));
    // 2. Reopen keeps a full 500-character resolution, also after save/reopen.
    var full=new string('r',TicketDesk.ResolutionMax-1)+"!";
    var r=Exercises.Create(Exercises.ServiceDesk);var rd=new TicketDesk(r);var t=rd.Open("Long fix","x",TicketPriority.Low);
    rd.Resolve(t.Number,full);rd.Reopen(t.Number,"Lead");
    Eq(TicketDesk.ReopenPrefix+full,t.Notes[^1].Text);
    var back=new TicketDesk(Persistence.Decode(Persistence.Encode(r))).Get(t.Number);
    Eq(TicketDesk.ReopenPrefix+full,back.Notes[^1].Text);Eq(TicketStatus.InProgress,back.Status);
    Reject(()=>rd.AddNote(t.Number,"Tech",new string('n',TicketDesk.NoteMax+1))); // typed notes keep the normal limit
    // 3. At most one active (not closed) sample, identified by a marker rather than the title.
    var s=Exercises.Create(Exercises.ServiceDesk);var sd=new TicketDesk(s);
    var first=sd.OpenSample();T(first.Sample);sd.Resolve(first.Number,"Done.");
    Reject(()=>sd.OpenSample()); // resolved is still active
    sd.Reopen(first.Number,"Lead");Reject(()=>sd.OpenSample());
    sd.Resolve(first.Number,"Done again.");sd.Close(first.Number);
    var second=sd.OpenSample();Eq(1,sd.Queue.Count(x=>x.Sample&&x.Status!=TicketStatus.Closed));
    var plain=sd.Open(TicketDesk.SampleTitle,"Same title, not the sample.",TicketPriority.Low);T(!plain.Sample);
    var json=Persistence.Encode(s);var back3=Persistence.Decode(json);
    T(new TicketDesk(back3).Get(second.Number).Sample);T(!new TicketDesk(back3).Get(plain.Number).Sample);
    Reject(()=>new TicketDesk(back3).OpenSample());
    // Two active samples in an imported file are rejected.
    var two=Exercises.Create(Exercises.ServiceDesk);var td=new TicketDesk(two);td.OpenSample();td.Open("Other","o",TicketPriority.Low);
    var twoJson=Persistence.Encode(two);T(twoJson.Contains("\"Sample\": true"));
    Reject(()=>Persistence.Decode(Mutate(twoJson,"\"Description\": \"o\"","\"Description\": \"o\",\n      \"Sample\": true")));
    T(!Persistence.Encode(Exercises.Create(Exercises.ServiceDesk)).Contains("\"Sample\""));
}
static void TicketFiles()
{
    foreach(var id in new[]{Exercises.Office,Exercises.Routing,Exercises.ClientConnectivity,Exercises.ServiceDesk})
    { var json=Persistence.Encode(Exercises.Create(id,true)); T(!json.Contains("\"Tickets\"")); Eq(json,Persistence.Encode(Persistence.Decode(json))); }
    var lab=Exercises.Create(Exercises.ServiceDesk);var desk=new TicketDesk(lab);
    var t=desk.OpenSample();desk.AddNote(t.Number,"Tech","Checked the cable.");
    var json2=Persistence.Encode(lab);Persistence.Decode(json2);
    var r=new TicketDesk(lab);var resolved=Exercises.Create(Exercises.ServiceDesk);var rd=new TicketDesk(resolved);
    var rt=rd.OpenSample();rd.Resolve(rt.Number,"Fixed the rule.");var rjson=Persistence.Encode(resolved);
    foreach(var bad in new[]{
        Mutate(json2,"\"Status\": \"InProgress\"","\"Status\": \"Escalated\""),
        Mutate(json2,"\"Status\": \"InProgress\"","\"Status\": \"InProgress, Closed\""),
        Mutate(json2,"\"Priority\": \"High\"","\"Priority\": \"2\""),
        Mutate(json2,"\"Priority\": \"High\",",""),
        Mutate(json2,"\"Status\": \"InProgress\",",""),
        Mutate(json2,"\"Number\": 1001","\"Number\": 0"),
        Mutate(json2,$"\"Title\": \"{TicketDesk.SampleTitle}\"","\"Title\": \"\""),
        Mutate(json2,$"\"Title\": \"{TicketDesk.SampleTitle}\"","\"Title\": \"two\\nlines\""),
        Mutate(json2,"\"Author\": \"Tech\"","\"Author\": null"),
        Mutate(json2,"\"Text\": \"Checked the cable.\"","\"Text\": \"\""),
        Mutate(json2,"\"Resolution\": \"\"","\"Resolution\": \"Not resolved yet\""),
        Mutate(rjson,"\"Resolution\": \"Fixed the rule.\"","\"Resolution\": \"\""),
        Mutate(json2,"\"Tickets\": [","\"Tickets\": [null,")})
        Reject(()=>Persistence.Decode(bad));
    var dup=Exercises.Create(Exercises.ServiceDesk);var dd=new TicketDesk(dup);dd.Open("A","a",TicketPriority.Low);dd.Open("B","b",TicketPriority.Low);
    Reject(()=>Persistence.Decode(Mutate(Persistence.Encode(dup),"\"Number\": 1002","\"Number\": 1001")));
    Eq(TicketDesk.SampleTitle,r.Get(t.Number).Title);
}
static void ServiceDesk()
{
    var lab=Exercises.Create(Exercises.ServiceDesk);
    var server=lab.Find("SRV01")!;var pc=lab.Find("PC01")!;var fw=lab.Find("FW01")!;
    var mail=new MailSimulation(lab);
    void Score(int expected)
    {
        var before=lab.Revision;var prior=Persistence.Encode(lab);
        var result=Exercises.Grade(lab);
        Eq(6,result.Count);Eq(expected,result.Count(g=>g.Pass));
        Eq(before,lab.Revision);Eq(prior,Persistence.Encode(lab));
    }
    void Allow(Traffic protocol)
    {
        fw.Rules.Add(new("10.77.41.0/24","10.77.42.10/32",protocol,true));
        fw.Rules.Add(new("10.77.42.10/32","10.77.41.0/24",protocol,true));
    }
    Score(1);
    Allow(Traffic.Dns);Score(2);
    Allow(Traffic.Http);Score(2);
    new WebSimulation(lab).Configure(server,new("Help desk","Online"));
    Score(3);
    Allow(Traffic.Smtp);Score(4);
    mail.Send(pc,Exercises.ServiceDeskHost,"bob@corp.test",Exercises.ServiceDeskMailSubject,"Hello!");
    Score(4);
    Allow(Traffic.Pop3);Score(6);
    var copy=Persistence.Decode(Persistence.Encode(lab));
    T(Exercises.Grade(copy).All(g=>g.Pass));
    T(Exercises.Grade(Exercises.Create(Exercises.ServiceDesk,true)).All(g=>g.Pass));
    Allow(Traffic.Icmp);Score(5);
    fw.Online=false;Score(0);
}
static void MailRoundTrip()
{
    var l=Exercises.Create(Exercises.ClientConnectivity,true);
    var alice=l.Find("PC01")!;var srv=l.Find("SRV01")!;var sw=l.Find("SW01")!;
    var bob=l.Add(DeviceKind.Computer,0,0);l.Connect(bob,sw);
    bob.Network=new(){IPv4="10.77.30.21",Dns=srv.Network.IPv4};
    var guest=l.Add(DeviceKind.Computer,0,0);l.Connect(guest,sw);guest.Network.IPv4="10.77.30.22";
    var dns=new WindowsServices(l); dns.DnsAdd(srv,"mail.corp.test",srv.Network.IPv4);
    var mail=new MailSimulation(l);
    Reject(()=>mail.Configure(srv,"example.com",true));
    mail.Configure(srv,"corp.test",true);
    mail.AddMailbox(srv,alice,"alice");mail.AddMailbox(srv,bob,"bob");
    Reject(()=>mail.AddMailbox(srv,guest,"BOB"));
    Reject(()=>mail.Read(guest,srv.Network.IPv4));
    Reject(()=>mail.Send(alice,"mail.corp.test","bob@example.com","Outside","Must not relay."));
    Reject(()=>mail.Send(alice,"mail.corp.test","bob@corp.test","Bad\nsubject","Body"));
    Eq("bob@corp.test",mail.Send(alice,"mail.corp.test","BOB@corp.test","First","Inside only."));
    Eq(0,mail.Read(alice,"mail.corp.test").Messages.Count);
    var before=l.Revision;
    var inbox=mail.Read(bob,"mail.corp.test");Eq(1,inbox.Messages.Count);Eq("alice@corp.test",inbox.Messages[0].From);
    Eq(before,l.Revision);
    mail.Configure(srv,"corp.test",false);
    Reject(()=>mail.Read(bob,"mail.corp.test"));
    mail.Configure(srv,"corp.test",true);
    for(int n=0;n<MailRole.MaxInbox;n++)mail.Send(alice,"mail.corp.test","bob@corp.test",$"Message {n}","Lab message");
    var copy=Persistence.Decode(Persistence.Encode(l));
    var copyInbox=new MailSimulation(copy).Read(copy.Find("PC02")!,"mail.corp.test");
    Eq(MailRole.MaxInbox,copyInbox.Messages.Count);Eq("Message 19",copyInbox.Messages[0].Subject);
    T(copyInbox.Messages.All(m=>m.Subject!="First"));
    bob.Online=false;Reject(()=>mail.Read(bob,srv.Network.IPv4));
    srv.Server.Mail!.Mailboxes.Add(new(){PcId=Guid.NewGuid(),User="orphan"});
    Reject(()=>Persistence.Decode(Persistence.Encode(l)));
}
static void MailFirewall()
{
    var l=new LabState();
    var pc=l.Add(DeviceKind.Computer,0,0);var server=l.Add(DeviceKind.Server,0,0);var fw=l.Add(DeviceKind.Firewall,0,0);
    var local=l.Add(DeviceKind.Computer,0,0);
    pc.Network=new(){IPv4="10.91.1.10",Gateway4="10.91.1.1"};
    server.Network=new(){IPv4="10.91.2.10",Gateway4="10.91.2.1"};
    l.Connect(pc,fw).At(fw.Id).Network.IPv4="10.91.1.1";
    l.Connect(server,fw).At(fw.Id).Network.IPv4="10.91.2.1";
    var mail=new MailSimulation(l);mail.Configure(server,"corp.test",true);
    mail.AddMailbox(server,pc,"alice");mail.AddMailbox(server,local,"bob");
    fw.Rules.Add(new("*","*",Traffic.Icmp,true));
    T(new NetworkEngine(l).Send(pc,server.Network.IPv4).Success);
    Reject(()=>mail.Send(pc,server.Network.IPv4,"bob@corp.test","Hi","First attempt"));
    fw.Rules.Add(new("10.91.1.0/24","10.91.2.0/24",Traffic.Smtp,true));
    Reject(()=>mail.Send(pc,server.Network.IPv4,"bob@corp.test","Hi","TCP reply blocked"));
    fw.Rules.Add(new("10.91.2.0/24","10.91.1.0/24",Traffic.Smtp,true));
    mail.Send(pc,server.Network.IPv4,"bob@corp.test","Hi","SMTP permitted");
    Eq(1,server.Server.Mail!.Mailboxes.Single(b=>b.User=="bob").Inbox.Count);
    Reject(()=>mail.Read(pc,server.Network.IPv4));
    fw.Rules.Add(new("*","*",Traffic.Pop3,true));
    Eq("alice@corp.test",mail.Read(pc,server.Network.IPv4).Address);
}
static void TerminalHistorySafety()
{
    var h=new TerminalHistory();
    Eq("draft",h.Previous("draft"));Eq("draft",h.Next("draft"));
    h.Record("  ipconfig /all  ");h.Record("ipconfig /all");
    h.Record("SIGNIN alice do-not-store");h.Record("user add bob Users another-secret");
    h.Record("signin \"unfinished");h.Record("ping SRV01");
    Eq("ping SRV01",h.Previous("nslookup "));
    Eq("ipconfig /all",h.Previous(""));
    Eq("ipconfig /all",h.Previous(""));
    Eq("ping SRV01",h.Next(""));Eq("nslookup ",h.Next(""));
    Eq("ping SRV01",h.Previous("signin alice do-not-store-draft"));
    Eq("",h.Next(""));
    for(var n=0;n<60;n++)h.Record("ping PC"+n);
    for(var n=59;n>=10;n--)Eq("ping PC"+n,h.Previous(""));
    Eq("ping PC10",h.Previous(""));
    h.ResetNavigation();Eq("ping PC59",h.Previous(""));
}
static void ShellSafety()
{
    var(l,a,_,_)=Happy();var shell=new LabShell(l);
    Eq("Command or arguments not supported. Enter help for the simulated command list.",shell.Run(a,"powershell -NoP -Command 'Get-Process'"));
    T(LabShell.IsSecret("SiGnin sales1 abcDEF"));T(LabShell.IsSecret("user add a b abcDEF"));
    T(!LabShell.IsSecret("help"));T(shell.Run(a,"subnet 10.77.10.129/26").StartsWith("10.77.10.128/26"));
    T(shell.Run(a,"signin \"broken").StartsWith("ERROR:"));
}

static void CustomLabFlow()
{
    var lab=new LabState{Name="Author work"};var a=lab.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.12.1.10";
    var b=lab.Add(DeviceKind.Server,200,0);b.Network.IPv4="10.12.1.20";
    var cable=lab.Connect(a,b);lab.Log("Author","Private solution note.");
    var c=new CustomLab("Repair link","Restore the workstation connection.",[new(GoalKind.ReachIPv4,a.Id,b.Id)],["Inspect the physical link."]);
    LabBuilder.Apply(lab,c);
    T(Exercises.Grade(lab).Single().Pass);Reject(()=>LabBuilder.LearnerCopy(lab,c,true));
    cable.Enabled=false;
    var before=Persistence.Encode(lab);
    var guided=LabBuilder.LearnerCopy(lab,c,true);
    var noHints=LabBuilder.LearnerCopy(lab,c,false);
    Eq(1,guided.CustomExercise!.Hints.Count);Eq(0,noHints.CustomExercise!.Hints.Count);
    Eq(0,noHints.Events.Count);T(!Persistence.Encode(noHints).Contains("Inspect the physical link."));
    T(!Persistence.Encode(guided).Contains("Private solution note."));
    Eq(before,Persistence.Encode(lab));
    foreach(var starter in new[]{guided,noHints})
    {
        var reopened=Persistence.Decode(Persistence.Encode(starter));
        var prior=reopened.Revision;
        T(!Exercises.Grade(reopened).Single().Pass);Eq(prior,reopened.Revision);
        reopened.Links.Single().Enabled=true;
        T(Exercises.Grade(reopened).Single().Pass);
    }
}
static void CustomLabValidation()
{
    var l=Exercises.Create(SalesDriveLab.Id,solved:true);var pc=l.Find("PC01")!;var server=l.Find("SRV01")!;
    var goal=new LabGoal(GoalKind.DomainMembership,pc.Id,server.Id);
    var c=new CustomLab("Domain ticket","Join the workstation to the lab domain.",[goal],[]);
    LabBuilder.Apply(l,c);
    T(Exercises.Grade(l).Single().Pass);
    Reject(()=>LabBuilder.Apply(l,c with {Goals=[goal,goal]}));
    Reject(()=>LabBuilder.Apply(l,c with {Hints=["Invalid\tHint"]}));
    T(!LabBuilder.Valid(c with {Goals=[goal with {Kind=(GoalKind)999}]}));
    l.Devices.Remove(pc);
    T(!Exercises.Grade(l).Single().Pass);
    T(Exercises.Grade(l).Single().Label.Contains("(missing device)"));
    Reject(()=>LabBuilder.LearnerCopy(l,c,false));
}
static void LabBuilderStepper()
{
    Eq("Brief|Goals|Hints|Review", string.Join("|", LabBuilder.Steps.Select(LabBuilder.StepTitle)));
    var lab=new LabState{Name="Author work"};
    var pc=lab.Add(DeviceKind.Computer,0,0);pc.Network.IPv4="10.12.1.10";
    var server=lab.Add(DeviceKind.Server,200,0);server.Network.IPv4="10.12.1.20";
    var cable=lab.Connect(pc,server);
    var sw=lab.Add(DeviceKind.Switch,40,40);
    var goal=new LabGoal(GoalKind.ReachIPv4,pc.Id,server.Id);
    var goals=new List<LabGoal>{goal};
    var encoded=Persistence.Encode(lab);
    string Lines()=>string.Join("|", LabBuilder.Grade(lab, new("Repair link","Restore the workstation connection.",goals,[])).Select(g=>(g.Pass?"P":"-")+g.Label));
    var before=Lines();
    T(before.StartsWith("P",StringComparison.Ordinal));
    T(!LabBuilder.StepReady(LabBuilderStep.Brief,lab,"","Restore the workstation connection.",goals,[]));
    T(LabBuilder.StepProblem(LabBuilderStep.Brief,lab,"  ","",[],[]) is {Length:>0});
    T(LabBuilder.StepReady(LabBuilderStep.Brief,lab,"Repair link","Restore the workstation connection.",[],[]));
    T(!LabBuilder.StepReady(LabBuilderStep.Goals,lab,"Repair link","Restore the workstation connection.",[],[]));
    T(LabBuilder.StepReady(LabBuilderStep.Goals,lab,"Repair link","Restore the workstation connection.",goals,[]));
    T(LabBuilder.StepReady(LabBuilderStep.Hints,lab,"Repair link","Restore the workstation connection.",goals,[]));
    T(!LabBuilder.StepReady(LabBuilderStep.Hints,lab,"Repair link","Restore the workstation connection.",goals,Enumerable.Repeat("nudge",6).ToArray()));
    T(!LabBuilder.StepReady(LabBuilderStep.Hints,lab,"Repair link","Restore the workstation connection.",goals,["bad\thint"]));
    T(LabBuilder.StepReady(LabBuilderStep.Hints,lab,"Repair link","Restore the workstation connection.",goals,["Inspect the physical link."]));
    Eq<string?>(null, LabBuilder.StepProblem(LabBuilderStep.Review,lab,"Repair link","Restore the workstation connection.",goals,["Inspect the physical link."]));
    T(!LabBuilder.StepReady(LabBuilderStep.Review,lab,"","Restore the workstation connection.",goals,[]));
    T(!LabBuilder.StepReady(LabBuilderStep.Goals,lab,"Repair link","Restore the workstation connection.",[goal,goal],[]));
    T(!LabBuilder.StepReady(LabBuilderStep.Goals,lab,"Repair link","Restore the workstation connection.",[new(GoalKind.ReachIPv4,pc.Id,sw.Id)],[]));
    Eq(before,Lines());
    Eq(encoded,Persistence.Encode(lab));
    T(lab.CustomExercise is null);
    cable.Enabled=false;
    var failed=Lines();
    T(failed.StartsWith("-",StringComparison.Ordinal)&&failed.Contains("IPv4",StringComparison.Ordinal));
    T(failed!=before);
    T(LabBuilder.StepReady(LabBuilderStep.Goals,lab,"Repair link","Restore the workstation connection.",goals,[]));
    T(LabBuilder.StepReady(LabBuilderStep.Review,lab,"Repair link","Restore the workstation connection.",goals,["Inspect the physical link."]));
    cable.Enabled=true;
    Eq(before,Lines());
    Eq(encoded,Persistence.Encode(lab));
}
static string VrrpMasterMemory(LabState lab)=>string.Join(";",lab.VrrpMasters
    .OrderBy(p=>p.Key.Group).ThenBy(p=>p.Key.Address,StringComparer.Ordinal)
    .Select(p=>$"{p.Key.Group}/{p.Key.Address}:"+string.Join(",",p.Value.OrderBy(v=>(v.Router,v.Cable,v.Vlan))
        .Select(v=>$"{v.Router:N}/{v.Cable:N}/{v.Vlan}"))));
static void LabBuilderPreviewLeavesNoPreemptMaster()
{
    var(l,r1,r2,pc,srv)=VrrpLab();
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","no vrrp 1 preempt","end");
    r1.Online=false;
    T(Brief(l,r2).Contains("Master  10.50.10.3"),Brief(l,r2));
    r1.Online=true;
    var backup=Brief(l,r1);
    T(backup.Contains("Backup")&&backup.Contains("10.50.10.3"),backup);
    // R01 is the higher priority, but it cannot reach the server. Only the remembered master can.
    var serverSwitch=l.Devices.Where(d=>d.Kind==DeviceKind.Switch).ElementAt(1);
    l.Links.Single(link=>link.Has(r1.Id)&&link.Has(serverSwitch.Id)).Enabled=false;
    var draft=new CustomLab("Preview","Reach the server.",[new(GoalKind.ReachIPv4,pc.Id,srv.Id)],[]);
    var remembered=VrrpMasterMemory(l);
    var encoded=Persistence.Encode(l);
    var forgotten=LabBuilder.Grade(Persistence.Decode(encoded),draft).Single();
    T(!forgotten.Pass,"grading without the remembered master should follow the higher router and fail");
    var isolated=Persistence.Decode(encoded);
    foreach(var (key,masters) in l.VrrpMasters)isolated.VrrpMasters[key]=[..masters];
    var expected=LabBuilder.Grade(isolated,draft).Single();
    T(expected.Pass,expected.Label);
    var preview=LabBuilder.Preview(l,draft).Single();
    Eq(expected.Pass,preview.Pass);Eq(expected.Label,preview.Label);
    Eq(remembered,VrrpMasterMemory(l));
    Eq(encoded,Persistence.Encode(l));
    T(l.CustomExercise is null);
    var still=Brief(l,r1);
    T(still.Contains("Backup")&&still.Contains("10.50.10.3"),still);
}
static void DnsOutageVariants()
{
    Eq(DnsOutage.Brief,Exercises.Brief(DnsOutage.First));
    Eq(DnsOutage.Brief,Exercises.Brief(DnsOutage.Alternate));
    Eq(DnsOutage.Alternate,DnsOutage.Next(DnsOutage.First));
    Eq(DnsOutage.First,DnsOutage.Next(DnsOutage.Alternate));
    var a=Exercises.Create(DnsOutage.First);
    var b=Exercises.Create(DnsOutage.Alternate);
    T(Exercises.Grade(a).SequenceEqual(Exercises.Grade(b)));
    foreach(var lab in new[]{a,b})
    {
        var pc=lab.Find("PC01")!;var web=new WebSimulation(lab);
        var before=Persistence.Encode(lab);var revision=lab.Revision;
        Eq(WebOutcome.Ok,web.Open(pc,DnsOutage.PortalIp).Outcome);
        Eq(WebOutcome.DnsFailed,web.Open(pc,DnsOutage.Portal).Outcome);
        Eq(2,Exercises.Grade(lab).Count(x=>x.Pass));
        Eq(before,Persistence.Encode(lab)); Eq(revision,lab.Revision);
        T(lab.Events.Count==0);
    }
    var pcA=a.Find("PC01")!;
    var fwB=b.Find("FW01")!;
    Eq(DnsOutage.PortalIp,b.Find("PC01")!.Network.Dns);
    T(pcA.Network.Dns!=DnsOutage.PortalIp);
    var repairs=a.Find("FW01")!.Rules.Where(r=>r.Protocol==Traffic.Dns).ToArray();
    pcA.Network.Dns=DnsOutage.PortalIp;
    T(Exercises.Grade(a).All(x=>x.Pass));
    T(!Exercises.Grade(b).All(x=>x.Pass));
    fwB.Rules.AddRange(repairs);
    T(Exercises.Grade(b).All(x=>x.Pass));
    foreach(var repaired in new[]{a,b})
    {
        var saved=Persistence.Encode(repaired);
        var reopen=Persistence.Decode(saved);
        Eq(repaired.Exercise,reopen.Exercise);
        T(Exercises.Grade(reopen).All(x=>x.Pass));
        var fresh=Exercises.Create(DnsOutage.Next(reopen.Exercise));
        T(fresh.Exercise!=reopen.Exercise);
        Eq(2,Exercises.Grade(fresh).Count(x=>x.Pass));
        Eq(saved,Persistence.Encode(repaired));
    }
    // Changing only the client configuration cannot bypass the blocked case.
    var blocked=Exercises.Create(DnsOutage.Alternate);
    blocked.Find("PC01")!.Network.Dns=DnsOutage.PortalIp;
    Eq(2,Exercises.Grade(blocked).Count(x=>x.Pass));
}
static void FirstRunTourSettings()
{
    var steps=FirstRunTour.Steps;
    T(steps.Count>=8 && steps[0].Target is null && steps[^1].Target is null);
    T(steps.Select(x=>x.Id).Distinct().Count()==steps.Count);
    T(steps.All(x=>x.Title.Length is >0 and <=40 && x.Body.Length is >0 and <=200));
    T(steps.All(x=>x.Body.Count(c=>c=='.'||c=='?'||c=='!')<=2),"Coach marks are at most two sentences.");
    // Steps whose control may move into a menu or collapsed panel carry a stand-in target and its own wording.
    var movable=steps.Where(x=>x.MenuTargets is not null).ToArray();
    // Labs and Grade stay visible (menu bar and top-right Grade). Palette, cable and Inspector can hide (collapsed rail or Address Plan drawer).
    T(movable.Select(x=>x.Id).Intersect(["palette","cable","inspector"]).Count()==3);
    T(!steps.First(x=>x.Id=="labs").Target!.Equals("LabToolbar") && steps.First(x=>x.Id=="labs").Target=="LabsMenu");
    T(steps.First(x=>x.Id=="grade").Target=="GradeButton");
    T(steps.First(x=>x.Id=="welcome").Body.Contains("Light",StringComparison.Ordinal)&&steps.First(x=>x.Id=="welcome").Body.Contains("Dark",StringComparison.Ordinal));
    T(steps.First(x=>x.Id=="help").Body.Contains("User Guide",StringComparison.Ordinal));
    T(movable.All(x=>x.Target is not null&&x.MenuTargets!.Length>0&&x.MenuTargets.All(n=>n.Length>0&&n!=x.Target)));
    T(movable.All(x=>x.MenuBody is {Length:>0 and <=200} m&&m!=x.Body&&m.Count(c=>c=='.'||c=='?'||c=='!')<=2));
    T(steps.Where(x=>x.MenuTargets is null).All(x=>x.MenuBody is null));
    // The last step opens First Steps; that lab and its tutorial must exist and Routing stays next.
    Eq(FirstStepsLab.Id,FirstRunTour.LaunchLabId);
    Eq(FirstRunTour.LaunchLabName,Exercises.Create(FirstRunTour.LaunchLabId).Name);
    T(steps[^1].Body.Contains(FirstRunTour.LaunchLabName,StringComparison.Ordinal));
    Eq(FirstRunTour.LaunchLabTitle,StudyCatalog.Search(StudySection.Tutorials,"beginner").Single().Title);
    Eq(Exercises.Routing,Exercises.NextAfterFirstSteps);
    var folder=Path.Combine(Path.GetTempPath(),"eits-settings-"+Guid.NewGuid().ToString("N"));
    try
    {
        var file=Path.Combine(folder,"settings.json");
        T(AppSettings.Load(file).ShouldShowTour);
        new AppSettings{TourVersionCompleted=FirstRunTour.Version}.Save(file);
        T(!AppSettings.Load(file).ShouldShowTour);
        T(Directory.GetFiles(folder).Length==1);
        File.WriteAllText(file,"{ not json");
        T(AppSettings.Load(file).ShouldShowTour);
        File.WriteAllText(file,"{\"TourVersionCompleted\":-5}");
        T(AppSettings.Load(file).ShouldShowTour);
        File.WriteAllText(file,new string(' ',20000)+"{}");
        T(AppSettings.Load(file).ShouldShowTour);
        new AppSettings{TourVersionCompleted=FirstRunTour.Version-1}.Save(file);
        T(AppSettings.Load(file).ShouldShowTour);
        // --smoke must not consult the real profile: an isolated empty path is always first-run.
        var profile=Path.Combine(folder,"profile","settings.json");
        new AppSettings{TourVersionCompleted=FirstRunTour.Version}.Save(profile);
        T(!AppSettings.Load(profile).ShouldShowTour);
        Eq("",Exercises.OpenAtLaunch(AppSettings.Load(profile).ShouldShowTour).Exercise);
        var isolated=AppSettings.IsolatedSmokePath();
        try
        {
            T(AppSettings.Load(isolated).ShouldShowTour);
            Eq(FirstStepsLab.Id,Exercises.OpenAtLaunch(AppSettings.Load(isolated).ShouldShowTour).Exercise);
            T(!string.Equals(Path.GetFullPath(isolated),Path.GetFullPath(AppSettings.DefaultPath()),StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            var isolatedFolder=Path.GetDirectoryName(isolated);
            if(isolatedFolder is not null&&Directory.Exists(isolatedFolder)) Directory.Delete(isolatedFolder,true);
        }
    }
    finally { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
}
static void WindowPlacementFits()
{
    // Main window design size from MainWindow.xaml. CenterScreen uses
    // left = workLeft + (workWidth - windowWidth) / 2 and does not shrink, so these origins are what WPF opens with.
    const double designW=1440, designH=900, minW=1000, minH=650;
    var fullHd=new PlacementRect(0,0,1920,1040);
    var at125=new PlacementRect(0,0,1536,824);
    var at150=new PlacementRect(0,0,1280,680);
    var small150=new PlacementRect(0,0,910,472);
    PlacementRect CenteredOn(PlacementRect area)=>new(area.Left+(area.Width-designW)/2,area.Top+(area.Height-designH)/2,designW,designH);
    void Inside(PlacementRect window,params PlacementRect[] areas)=>
        T(WindowPlacement.IsInsideAny(window,areas),$"{window} is outside {string.Join(" | ",areas)}.");
    void Near(PlacementRect expected,PlacementRect actual)=>
        T(Math.Abs(expected.Left-actual.Left)<0.01&&Math.Abs(expected.Top-actual.Top)<0.01
          &&Math.Abs(expected.Width-actual.Width)<0.01&&Math.Abs(expected.Height-actual.Height)<0.01,
          $"Expected {expected}; got {actual}.");

    // 100%: 1440×900 already fits a 1080p work area, centered with the same inset on every side.
    var firstOpen=WindowPlacement.Fit(new(double.NaN,double.NaN,designW,designH),minW,minH,[fullHd]);
    Near(new(240,70,designW,designH),firstOpen);
    Inside(firstOpen,fullHd);

    // 125% on 1920×1080: width still fits, height does not. The unclamped center puts the title bar above the work area.
    var centered125=CenteredOn(at125);
    T(!WindowPlacement.IsInsideAny(centered125,[at125]),"125% CenterScreen rect should be the off-screen case this fixes.");
    var fitted125=WindowPlacement.Fit(centered125,minW,minH,[at125]);
    Near(new(48,8,1440,808),fitted125);
    Inside(fitted125,at125);
    T(fitted125.Top>=at125.Top&&fitted125.Height<designH);

    // 150% on 1920×1080: both axes stick out. The fitted window is inset inside the work area.
    var centered150=CenteredOn(at150);
    T(!WindowPlacement.IsInsideAny(centered150,[at150]));
    var fitted150=WindowPlacement.Fit(centered150,minW,minH,[at150]);
    Near(new(8,8,1264,664),fitted150);
    Inside(fitted150,at150);
    T(fitted150.Width>=minW&&fitted150.Width<=at150.Width-16&&fitted150.Height<=at150.Height-16);

    // 150% on 1366×768: the work area is smaller than the 1000×650 design minimum. The screen wins.
    var fittedSmall=WindowPlacement.Fit(CenteredOn(small150),minW,minH,[small150]);
    Near(new(8,8,894,456),fittedSmall);
    Inside(fittedSmall,small150);
    T(fittedSmall.Width<minW&&fittedSmall.Height<minH);

    // A restored window that still fits is not moved or resized, on the primary or on a monitor to its right.
    var kept=new PlacementRect(100,80,1100,700);
    Near(kept,WindowPlacement.Fit(kept,minW,minH,[fullHd]));
    var second=new PlacementRect(1920,0,1600,900);
    var onSecond=new PlacementRect(2100,80,1100,700);
    Near(onSecond,WindowPlacement.Fit(onSecond,minW,minH,[fullHd,second]));
    Near(second,WindowPlacement.HostArea(onSecond,[fullHd,second]));
    // No origin yet: the first work area (the monitor under the cursor) is the host.
    Near(second,WindowPlacement.HostArea(new(double.NaN,double.NaN,designW,designH),[second,fullHd]));

    // Hanging off the right of the primary, mostly on the second monitor: stay on that monitor, fully inside it.
    var straddling=WindowPlacement.Fit(new(1800,80,1100,700),minW,minH,[fullHd,second]);
    Near(new(1928,80,1100,700),straddling);
    Inside(straddling,second);

    // Partly past the primary's right edge, with no other monitor: slide left, keep the size.
    Near(new(812,100,1100,700),WindowPlacement.Fit(new(1500,100,1100,700),minW,minH,[fullHd]));

    // A monitor to the left of the primary uses negative coordinates. A window that fits there stays there.
    var leftMonitor=new PlacementRect(-1280,0,1280,1040);
    var onLeft=new PlacementRect(-1100,40,1100,700);
    Near(onLeft,WindowPlacement.Fit(onLeft,minW,minH,[fullHd,leftMonitor]));

    // Restored onto a monitor that is gone: center on the nearest remaining work area and honor the minimum.
    Near(new(2220,100,1000,700),WindowPlacement.Fit(new(8000,100,900,700),minW,minH,[fullHd,second]));

    // Tutorial window pinned to the right of a short work area (the tour's last step). Its bottom would otherwise hang off.
    var shortDesk=new PlacementRect(0,0,1000,480);
    var tutorial=WindowPlacement.Fit(new(1000-8-790,8,790,540),470,330,[shortDesk]);
    Inside(tutorial,shortDesk);
    T(tutorial.Bottom<=shortDesk.Bottom+0.01&&tutorial.Right<=shortDesk.Right+0.01);
    T(tutorial.Height<=shortDesk.Height-16);

    // A window already inside a screen that cannot hold the design minimum grows only up to that screen.
    var cramped=WindowPlacement.Fit(new(8,8,800,400),minW,minH,[small150]);
    Inside(cramped,small150);
    T(cramped.Width<minW&&cramped.Height<minH);

    // The margin must not consume a tiny work area.
    var tiny=new PlacementRect(0,0,10,10);
    var fittedTiny=WindowPlacement.Fit(new(double.NaN,double.NaN,1440,900),minW,minH,[tiny]);
    Near(new(0,0,10,10),fittedTiny);
    Inside(fittedTiny,tiny);

    // Empty or unusable areas keep a finite rectangle instead of a NaN origin.
    Near(new(0,0,designW,designH),WindowPlacement.Fit(new(double.NaN,double.NaN,designW,designH),minW,minH,[]));
    Near(new(12,34,designW,designH),WindowPlacement.Fit(new(12,34,designW,designH),minW,minH,null));
    Near(new(240,70,designW,designH),WindowPlacement.Fit(new(double.NaN,double.NaN,designW,designH),minW,minH,[new(0,0,0,0),fullHd]));
}

static void StudyHelp()
{
    var docs=StudyCatalog.Search(StudySection.Documentation,"");
    var tutorials=StudyCatalog.Search(StudySection.Tutorials,"");
    T(docs.Count>=10 && tutorials.Count==16);
    Eq("First steps: add a PC and ping it",tutorials[0].Title);
    Eq("Routing lab: repair the branch link",tutorials[1].Title);
    Eq(FirstRunTour.LaunchLabTitle,tutorials[0].Title);
    T(tutorials.All(x=>!x.Body.Contains("docs/",StringComparison.OrdinalIgnoreCase)),"In-app tutorials must not point at repo-only documentation paths.");
    T(docs.All(x=>x.Reference is {} r && StudyCatalog.IsBundledReference(r.Address)));
    T(tutorials.All(x=>x.Reference is null && x.Body.Contains("Expected:",StringComparison.Ordinal)));
    Eq("IPv4 subnets and CIDR",StudyCatalog.Search(StudySection.Documentation,"CIDR gateway").First().Title);
    Eq("Save a lab and reopen it",StudyCatalog.Search(StudySection.Tutorials,"save REOPEN").Single().Title);
    Eq("Troubleshoot DHCP relay across VLANs",StudyCatalog.Search(StudySection.Tutorials,"giaddr").Single().Title);
    Eq("First steps: add a PC and ping it",StudyCatalog.Search(StudySection.Tutorials,"beginner").Single().Title);
    var smallOffice=StudyCatalog.Search(StudySection.Tutorials,"OSPF NAT tracert").Single();
    Eq("Small-office routing: repair a link and verify static NAT",smallOffice.Title);
    T(smallOffice.Support.Contains("free build",StringComparison.Ordinal));
    T(smallOffice.Body.Contains("Grade does not score it",StringComparison.Ordinal));
    T(smallOffice.Body.Contains("[110/3] via 10.0.23.1",StringComparison.Ordinal));
    T(smallOffice.Body.Contains("unmapped PC fails",StringComparison.Ordinal));
    foreach(var protocol in new[]{"OSPF","NAT"})
        T(docs.Single(x=>x.Title==protocol).Support.StartsWith("Supported:",StringComparison.Ordinal));
    Eq(0,StudyCatalog.Search(StudySection.Tutorials,"BGP").Count);
    T(StudyCatalog.Search(StudySection.Documentation,"BGP").Single().Support.StartsWith("Study only:",StringComparison.Ordinal));
    foreach(var bad in new[]{"file:///tmp/doc", "https://learn.microsoft.com.evil.test/", "https://attacker@learn.microsoft.com/",
                             "https://learn.microsoft.com/en-us/windows-server/networking/dns/dns-overview?redirect=1",
                             "http://www.rfc-editor.org/info/rfc826/", "https://www.rfc-editor.org/info/rfc826/#x"})
        T(!StudyCatalog.IsBundledReference(bad));
}

static void Events()
{
    var(l,_,_,_)=Happy();var revision=l.Revision;_ = Exercises.Grade(l);Eq(revision,l.Revision);
    for(int i=0;i<350;i++)l.Log("Test",i.ToString());Eq(300,l.Events.Count);Eq("349",l.Events.Last().Message);
}

static void WorkstationRoles()
{
    var lab=new LabState();var pc=lab.Add(DeviceKind.Computer,0,0);var shell=new LabShell(lab);
    Reject(()=>WorkstationAccounts.SignInLocal(pc,"student","bad"));
    Eq(Guid.Empty,pc.DesktopSessionId);
    WorkstationAccounts.SignInLocal(pc,"Student",WorkstationAccounts.PracticePassword);
    T(WorkstationAccounts.IsSignedIn(pc));Eq(LocalPcRole.Standard,pc.LocalRole);
    Eq(pc.Name+@"\student",shell.Run(pc,"whoami"));
    T(shell.Run(pc,"dnsclient 10.0.0.1").StartsWith("ERROR:")); Eq("",pc.Network.Dns);
    var first=pc.DesktopSessionId;
    WorkstationAccounts.SignInLocal(pc,"administrator",WorkstationAccounts.PracticePassword);
    T(first!=pc.DesktopSessionId);Eq(LocalPcRole.Administrator,pc.LocalRole);
    Eq("Simulated DNS settings updated.",shell.Run(pc,"dnsclient 10.0.0.1"));
    Eq("10.0.0.1",pc.Network.Dns);
    Reject(()=>WorkstationAccounts.SetDns(lab,pc,"bad"));
    var reloaded=Persistence.Decode(Persistence.Encode(lab)).Get(pc.Id);
    T(!WorkstationAccounts.IsSignedIn(reloaded)); Eq(Guid.Empty,reloaded.DesktopSessionId);
    WorkstationAccounts.SignOut(pc); pc.Online=false;
    Reject(()=>WorkstationAccounts.SignInLocal(pc,"student",WorkstationAccounts.PracticePassword));
}
static (LabState Lab,Device Dc,Device Pc,WindowsServices Svc) RightsLab()
{
    var lab=new LabState();
    var dc=lab.Add(DeviceKind.Server,0,0);dc.Network.IPv4="10.1.0.10";
    var pc=lab.Add(DeviceKind.Computer,80,0);pc.Network.IPv4="10.1.0.20";pc.Network.Dns="";
    var svc=new WindowsServices(lab);
    svc.CreateDomain(dc,"corp.test");
    svc.AddUser(dc,"admin1","Users","Admin-123!");
    svc.AddUser(dc,"dns1","Users","Dnsadm-1!");
    svc.AddUser(dc,"std1","Users","Standard-1!");
    svc.AddGroup(dc,WindowsRights.DomainAdmins);
    svc.AddGroup(dc,WindowsRights.DnsAdmins);
    svc.AddMember(dc,WindowsRights.DomainAdmins,"admin1");
    svc.AddMember(dc,WindowsRights.DnsAdmins,"dns1");
    pc.Domain="corp.test";
    return (lab,dc,pc,svc);
}
static void ServerManagerDashboardTiles()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";srv.Network.Prefix4=24;
    Eq("Server Manager  ▸  Dashboard",ServerManagerDashboard.Breadcrumb(ServerManagerPage.Dashboard));
    Eq("Server Manager  ▸  Local Server",ServerManagerDashboard.Breadcrumb(ServerManagerPage.LocalServer));
    Eq("Dashboard|Local Server|All Servers|File and Storage Services",string.Join("|",ServerManagerDashboard.Navigation(srv).Select(n=>n.Title)));
    T(ServerManagerDashboard.QuickStart.Contains("Configure this local server")&&ServerManagerDashboard.QuickStart.Contains("Add roles and features"));
    T(ServerManagerDashboard.NotSimulatedQuickStart.Contains("Add other servers to manage")&&ServerManagerDashboard.NotSimulatedQuickStart.Contains("Connect this server to cloud services"));
    Eq(0,ServerManagerDashboard.RoleEvents(lab,srv,"dhcp"));
    Eq(ServerManagerDashboard.NotSimulated,"Not simulated");
    Eq(ServerManagerDashboard.ServerGroup,"All Servers");
    var svc=new WindowsServices(lab);
    svc.DnsEnable(srv);
    svc.AddScope(srv,"10.1.0.50","10.1.0.80",24,"","");
    svc.CreateDomain(srv,"corp.test");
    Eq("AD DS|DHCP|DNS|File and Storage Services",
        string.Join("|",ServerManagerDashboard.Roles(srv).Select(r=>r.Name)));
    T(ServerManagerDashboard.RoleEvents(lab,srv,"dhcp")>=1);
    T(ServerManagerDashboard.RoleEvents(lab,srv,"dns")>=1);
    T(!ServerManagerDashboard.RoleHasSevereEvent(lab,srv,"dhcp"));
    T(!ServerManagerDashboard.RoleHasSevereEvent(lab,srv,"dns"));
    lab.Log(srv.Name,"Created user critical");
    lab.Log(srv.Name,"Created user error-name");
    T(ServerManagerDashboard.RoleEvents(lab,srv,"ad")>=1);
    T(!ServerManagerDashboard.RoleHasSevereEvent(lab,srv,"ad"));
    Eq(0,ServerManagerDashboard.RoleEvents(lab,srv,"files"));
    T(ServerManagerDashboard.Navigation(srv).Count(n=>n.RoleKey is not null)==4);
    T(!ServerManagerDashboard.Roles(srv).Any(r=>r.Name.Contains("event",StringComparison.OrdinalIgnoreCase)));
}
static void AddRolesWizardCancelChangesNothing()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";srv.Network.Prefix4=24;
    var before=Persistence.Encode(lab);var events=lab.Events.Count;
    void Same(){Eq(before,Persistence.Encode(lab));Eq(events,lab.Events.Count);}
    var wizard=new AddRolesWizard(lab,srv);
    Eq(AddRolesPage.BeforeYouBegin,wizard.Page);
    T(!wizard.CanGoBack&&wizard.CanGoNext&&!wizard.CanInstall);
    Same();
    Eq(null,wizard.Next());Eq(AddRolesPage.InstallationType,wizard.Page);Same();
    Eq(null,wizard.Next());Eq(AddRolesPage.ServerSelection,wizard.Page);Same();
    Eq(null,wizard.Next());Eq(AddRolesPage.ServerRoles,wizard.Page);
    T(wizard.Next() is not null,"Server Roles must ask for a role.");Eq(AddRolesPage.ServerRoles,wizard.Page);
    T(!wizard.CanSelect(SimulatedRole.FileAndStorage)&&wizard.IsInstalled(SimulatedRole.FileAndStorage));
    T(AddRolesWizard.Roles.Where(r=>r.Role is null).All(r=>!wizard.CanSelect(r.Role)));
    foreach(var role in new[]{SimulatedRole.ActiveDirectory,SimulatedRole.Dns,SimulatedRole.Dhcp})wizard.Select(role,true);
    Same();
    Eq(null,wizard.Next());Eq(AddRolesPage.Features,wizard.Page);Same();
    Eq(null,wizard.Next());Eq(AddRolesPage.DnsServer,wizard.Page);Same();
    Eq(null,wizard.Next());Eq(AddRolesPage.DhcpServer,wizard.Page);
    wizard.ScopeStart="10.1.0.100";wizard.ScopeEnd="10.1.0.150";
    wizard.ScopePrefix="99";T(wizard.Next() is not null);Eq(AddRolesPage.DhcpServer,wizard.Page);
    wizard.ScopePrefix="24";wizard.ScopeGateway="10.1.0.1";wizard.ScopeDns="10.1.0.10";
    Eq(null,wizard.Next());Eq(AddRolesPage.AdDs,wizard.Page);
    T(wizard.Next() is not null);wizard.DomainName="corp.test";Same();
    Eq(null,wizard.Next());Eq(AddRolesPage.Confirmation,wizard.Page);
    T(wizard.CanInstall&&!wizard.CanGoNext);
    Eq(3,wizard.Summary().Count());T(wizard.Summary().First().Contains("corp.test",StringComparison.Ordinal));
    wizard.Previous();Eq(AddRolesPage.AdDs,wizard.Page);
    wizard.GoTo(AddRolesPage.ServerRoles);Eq(AddRolesPage.ServerRoles,wizard.Page);
    wizard.Select(SimulatedRole.Dhcp,false);
    T(!wizard.Pages.Contains(AddRolesPage.DhcpServer));
    // Cancel is discarding the draft: nothing above reached the lab.
    Same();
    T(srv.Server.Directory is null&&!srv.Server.DnsEnabled&&srv.Server.Scope is null&&!srv.Server.DhcpScopes.Any());
    // A second wizard on the same lab starts clean.
    Eq(0,new AddRolesWizard(lab,srv).SelectedRoles.Count());
}
static void AddRolesWizardInstallsSelectedRoles()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";srv.Network.Prefix4=24;
    var svc=new WindowsServices(lab);
    var wizard=new AddRolesWizard(lab,srv);
    while(wizard.Page!=AddRolesPage.ServerRoles)Eq(null,wizard.Next());
    wizard.Select(SimulatedRole.Dns,true);wizard.Select(SimulatedRole.Dhcp,true);
    while(wizard.Page!=AddRolesPage.DhcpServer)Eq(null,wizard.Next());
    wizard.ScopeStart="10.1.0.100";wizard.ScopeEnd="10.1.0.150";wizard.ScopePrefix="255.255.255.0";
    Eq(null,wizard.Next());Eq(AddRolesPage.Confirmation,wizard.Page);
    var results=wizard.Install(svc);
    Eq(AddRolesPage.Results,wizard.Page);
    Eq(2,results.Count);T(results.All(r=>r.Succeeded));
    T(srv.Server.DnsEnabled);T(srv.Server.Directory is null,"AD DS was not selected.");
    var scope=srv.Server.DhcpScopes.Single();Eq("10.1.0.100",scope.Start);Eq(24,scope.Prefix);
    T(!wizard.CanGoBack&&!wizard.CanInstall);
    var after=Persistence.Encode(lab);
    Eq(2,wizard.Install(svc).Count);Eq(after,Persistence.Encode(lab));
    // AD DS through the wizard is the same promotion as the console's domain new.
    var again=new AddRolesWizard(lab,srv);
    T(again.IsInstalled(SimulatedRole.Dns)&&!again.CanSelect(SimulatedRole.Dns)&&!again.CanSelect(SimulatedRole.Dhcp));
    while(again.Page!=AddRolesPage.ServerRoles)Eq(null,again.Next());
    again.Select(SimulatedRole.ActiveDirectory,true);
    while(again.Page!=AddRolesPage.AdDs)Eq(null,again.Next());
    again.DomainName=" corp.test ";Eq(null,again.Next());
    T(again.Install(svc).Single().Succeeded);
    Eq("corp.test",srv.Server.Directory!.Name);
    T(srv.Server.Records.Any(r=>r.Name==$"{srv.Name}.corp.test"));
}
static void AddRolesWizardFreshDnsAndDhcp()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.8.0.10";srv.Network.Prefix4=24;
    T(srv.Server.Scope is null&&!srv.Server.DnsEnabled&&srv.Server.Directory is null&&!srv.Server.DhcpScopes.Any());
    var wizard=new AddRolesWizard(lab,srv);
    while(wizard.Page!=AddRolesPage.ServerRoles)Eq(null,wizard.Next());
    wizard.Select(SimulatedRole.Dns,true);wizard.Select(SimulatedRole.Dhcp,true);
    T(!wizard.Pages.Contains(AddRolesPage.AdDs));
    while(wizard.Page!=AddRolesPage.DhcpServer)Eq(null,wizard.Next());
    wizard.ScopeStart="10.8.0.50";wizard.ScopeEnd="10.8.0.80";wizard.ScopePrefix="24";
    Eq(null,wizard.Next());Eq(AddRolesPage.Confirmation,wizard.Page);
    var results=wizard.Install(new WindowsServices(lab));
    Eq(2,results.Count);T(results.All(r=>r.Succeeded));
    T(srv.Server.DnsEnabled&&srv.Server.Directory is null);
    var scope=srv.Server.DhcpScopes.Single();Eq("10.8.0.50",scope.Start);Eq("10.8.0.80",scope.End);Eq(24,scope.Prefix);
}
static void AddRolesWizardBlocksInvalidScope()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";srv.Network.Prefix4=24;
    var before=Persistence.Encode(lab);var events=lab.Events.Count;
    var wizard=new AddRolesWizard(lab,srv);
    while(wizard.Page!=AddRolesPage.ServerRoles)Eq(null,wizard.Next());
    wizard.Select(SimulatedRole.ActiveDirectory,true);
    wizard.Select(SimulatedRole.Dns,true);
    wizard.Select(SimulatedRole.Dhcp,true);
    while(wizard.Page!=AddRolesPage.DhcpServer)Eq(null,wizard.Next());
    // The DHCP page only checks that the fields are filled. AddScope rejects a reversed range.
    wizard.ScopeStart="10.1.0.200";wizard.ScopeEnd="10.1.0.100";wizard.ScopePrefix="24";
    Eq(null,wizard.Next());
    wizard.DomainName="corp.test";Eq(null,wizard.Next());
    Eq(AddRolesPage.Confirmation,wizard.Page);
    var results=wizard.Install(new WindowsServices(lab));
    Eq(0,results.Count);Eq(AddRolesPage.Confirmation,wizard.Page);T(!wizard.Installed);
    T(wizard.BlockedReason is {} reason && reason.Contains("Installation did not start.",StringComparison.Ordinal)
        && reason.Contains("Invalid DHCP scope",StringComparison.Ordinal) && reason.Contains("Nothing was changed.",StringComparison.Ordinal));
    Eq(before,Persistence.Encode(lab));Eq(events,lab.Events.Count);
    T(srv.Server.Directory is null&&!srv.Server.DnsEnabled&&srv.Server.Scope is null&&!srv.Server.DhcpScopes.Any());
}
static void AddRolesWizardKeepsRights()
{
    var (lab,dc,_,svc)=RightsLab();
    dc.SignedIn="std1";
    var before=Persistence.Encode(lab);
    var wizard=new AddRolesWizard(lab,dc);
    T(wizard.IsInstalled(SimulatedRole.ActiveDirectory)&&!wizard.CanSelect(SimulatedRole.ActiveDirectory));
    while(wizard.Page!=AddRolesPage.ServerRoles)Eq(null,wizard.Next());
    wizard.Select(SimulatedRole.Dhcp,true);
    while(wizard.Page!=AddRolesPage.DhcpServer)Eq(null,wizard.Next());
    wizard.ScopeStart="10.1.0.100";wizard.ScopeEnd="10.1.0.150";wizard.ScopePrefix="24";
    Eq(null,wizard.Next());
    var results=wizard.Install(svc);
    Eq(0,results.Count);Eq(AddRolesPage.Confirmation,wizard.Page);T(!wizard.Installed);
    T(wizard.BlockedReason is {} reason && reason.Contains("Installation did not start.",StringComparison.Ordinal)
        && reason.Contains(WindowsRights.DirectoryRefusal,StringComparison.Ordinal));
    Eq(before,Persistence.Encode(lab));
    // An offline server cannot get past Server Selection.
    var lab2=new LabState();var off=lab2.Add(DeviceKind.Server,0,0);off.Online=false;
    var offline=new AddRolesWizard(lab2,off);
    offline.Next();offline.Next();
    Eq(AddRolesPage.ServerSelection,offline.Page);T(offline.Next() is not null);Eq(AddRolesPage.ServerSelection,offline.Page);
}
static void AddRolesWizardMarkup()
{
    XNamespace ui="http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    XNamespace x="http://schemas.microsoft.com/winfx/2006/xaml";
    var server=XDocument.Load(Path.Combine(DesktopDir(),"ServerWindow.xaml"));
    T(!server.Descendants(ui+"Expander").Any(e=>(string?)e.Attribute("Header")=="Add roles"),"The old Add roles panel is still on the dashboard.");
    T(!server.Descendants().Any(e=>(string?)e.Attribute(x+"Name") is "PromoteDomain" or "DomainName"),"The old Promote server control is still on the dashboard.");
    T(server.Descendants(ui+"Button").Any(b=>(string?)b.Attribute(x+"Name")=="AddRolesFeatures"&&(string?)b.Attribute("Click")=="AddRolesFeaturesClick"));
    var wizard=XDocument.Load(Path.Combine(DesktopDir(),"AddRolesWizardWindow.xaml")).Root!;
    Eq("Add Roles and Features Wizard",(string?)wizard.Attribute("Title"));
    T(double.Parse((string)wizard.Attribute("MinWidth")!,System.Globalization.CultureInfo.InvariantCulture)<=400,"The wizard must open in a narrow window.");
    Eq("Cycle",(string?)wizard.Attribute("KeyboardNavigation.TabNavigation"));
    T((string?)wizard.Attribute("PreviewKeyDown") is {Length:>0},"The wizard needs Enter and Esc handling.");
    var buttons=wizard.Descendants(ui+"Button").Select(b=>(string?)b.Attribute("AutomationProperties.Name")).ToHashSet();
    foreach(var name in new[]{"Previous","Next","Install","Cancel"})T(buttons.Contains(name),"Missing wizard button "+name);
    foreach(var box in wizard.Descendants(ui+"TextBox"))
        T((string?)box.Attribute("AutomationProperties.Name") is {Length:>0},"Unnamed wizard field "+(string?)box.Attribute(x+"Name"));
    var panels=wizard.Descendants().Select(e=>(string?)e.Attribute(x+"Name")).Where(n=>n?.EndsWith("Page",StringComparison.Ordinal)==true).ToHashSet();
    foreach(var page in Enum.GetValues<AddRolesPage>())T(panels.Contains(page+"Page"),"Missing wizard page "+page);
}
static string RecordList(Device dc)=>string.Join("|",dc.Server.Records.Select(r=>$"{r.Name} {r.Address}"));
static string UserList(Device dc)=>string.Join("|",dc.Server.Directory!.Users.Select(u=>u.Name));
static void StandardCannotChangePcDns()
{
    var bare=new LabState();var local=bare.Add(DeviceKind.Computer,0,0);local.Network.Dns="";
    WorkstationAccounts.SignInLocal(local,"student",WorkstationAccounts.PracticePassword);
    Reject(()=>WorkstationAccounts.SetDns(bare,local,"10.0.0.1"));
    Eq("",local.Network.Dns);
    T(new LabShell(bare).Run(local,"dnsclient 10.0.0.1").StartsWith("ERROR:",StringComparison.Ordinal));
    Eq("",local.Network.Dns);
    var (lab,_,pc,_)=RightsLab();
    pc.SignedIn="std1";
    Eq(SessionTier.Standard,WindowsRights.TierOf(lab,pc));
    Reject(()=>WorkstationAccounts.SetDns(lab,pc,"10.1.0.10"));
    Eq("",pc.Network.Dns);
}
static void StandardOnServerCannotChangeDns()
{
    var (lab,dc,_,svc)=RightsLab();
    dc.SignedIn="std1";
    var records=RecordList(dc);
    var events=lab.Events.Count;
    Reject(()=>svc.DnsAdd(dc,"blocked.corp.test","10.1.0.50"));
    Eq(records,RecordList(dc));
    Reject(()=>svc.DnsEnable(dc));
    Eq(records,RecordList(dc));
    Eq(events,lab.Events.Count);
    T(dc.Server.DnsEnabled);
}
static void StandardOnServerCannotChangeDirectory()
{
    var (_,dc,_,svc)=RightsLab();
    dc.SignedIn="std1";
    var users=UserList(dc);
    var ous=string.Join("|",dc.Server.Directory!.Ous);
    Reject(()=>svc.AddUser(dc,"blocked","Users","Blocked-1!"));
    Eq(users,UserList(dc));
    Reject(()=>svc.AddOu(dc,"BlockedOu"));
    Eq(ous,string.Join("|",dc.Server.Directory.Ous));
}
static void DnsAdminsCanChangeDnsButNotUsers()
{
    var (lab,dc,pc,svc)=RightsLab();
    pc.SignedIn="dns1";
    Eq(SessionTier.DelegatedDns,WindowsRights.TierOf(lab,pc));
    T(!WindowsRights.CanChangeClientDns(lab,pc));
    Reject(()=>WorkstationAccounts.SetDns(lab,pc,"10.1.0.10"));
    Eq("",pc.Network.Dns);
    pc.SignedIn="admin1";
    WorkstationAccounts.SetDns(lab,pc,"10.1.0.11");
    Eq("10.1.0.11",pc.Network.Dns);
    dc.SignedIn="dns1";
    var users=UserList(dc);
    svc.DnsAdd(dc,"ok.corp.test","10.1.0.51");
    T(dc.Server.Records.Any(r=>r.Name=="ok.corp.test"&&r.Address=="10.1.0.51"));
    Reject(()=>svc.AddUser(dc,"nope","Users","Blocked-1!"));
    Eq(users,UserList(dc));
}
static void PromotedDcDomainAdminIsAdministrator()
{
    var (lab,dc,_,_)=RightsLab();
    Eq("",dc.Domain);
    T(dc.Server.Directory is {Name:"corp.test"});
    dc.SignedIn="admin1";
    Eq(SessionTier.Administrator,WindowsRights.TierOf(lab,dc));
}
static void ServerShareAclAndDhcpNeedAnAdministrator()
{
    var (lab,dc,pc,svc)=RightsLab();
    Eq("",dc.SignedIn);
    svc.Share(dc,"Lab");
    svc.SetAcl(dc,"Lab",false,"Everyone",Access.Read,true);
    svc.SetAcl(dc,"Lab",true,"Everyone",Access.Read,true);
    svc.SetScope(dc,"10.1.0.100","10.1.0.120",24,"10.1.0.1","10.1.0.10");
    T(dc.Server.Shares.Count==1 && dc.Server.Scope is {Start:"10.1.0.100",Gateway:"10.1.0.1"});
    void Refuse(string user)
    {
        dc.SignedIn=user;
        var shares=dc.Server.Shares.Count;
        var shareAce=dc.Server.Shares[0].ShareAcl.Single();
        var ntfsAce=dc.Server.Shares[0].NtfsAcl.Single();
        var gateway=dc.Server.Scope!.Gateway;
        var scopes=dc.Server.DhcpScopes.Count();
        var reserved=dc.Server.Scope.Reservations?.Count??0;
        Reject(()=>svc.Share(dc,"Blocked"));
        Reject(()=>svc.SetAcl(dc,"Lab",false,"Everyone",Access.Read,false));
        Reject(()=>svc.SetAcl(dc,"Lab",true,"Everyone",Access.Read,false));
        Reject(()=>svc.SetScope(dc,"10.1.0.100","10.1.0.120",24,"10.1.0.2","10.1.0.10"));
        Reject(()=>svc.EditScope(dc,dc.Server.Scope,"10.1.0.100","10.1.0.120",24,"10.1.0.9","10.1.0.10"));
        Reject(()=>svc.AddScope(dc,"10.2.0.100","10.2.0.120",24,"10.2.0.1","10.1.0.10"));
        Reject(()=>svc.RemoveScope(dc,"10.1.0.100"));
        Reject(()=>svc.ReserveAddress(dc,pc,"10.1.0.110"));
        Eq(shares,dc.Server.Shares.Count);
        Eq(shareAce,dc.Server.Shares[0].ShareAcl.Single());
        Eq(ntfsAce,dc.Server.Shares[0].NtfsAcl.Single());
        Eq(gateway,dc.Server.Scope.Gateway);
        Eq(scopes,dc.Server.DhcpScopes.Count());
        Eq(reserved,dc.Server.Scope.Reservations?.Count??0);
    }
    Refuse("std1");
    Refuse("dns1");
    dc.SignedIn="admin1";
    Eq(SessionTier.Administrator,WindowsRights.TierOf(lab,dc));
    svc.Share(dc,"Admin");
    svc.SetAcl(dc,"Admin",true,"Domain Admins",Access.Read,true);
    svc.ReserveAddress(dc,pc,"10.1.0.110");
    T(dc.Server.Shares.Any(s=>s.Name=="Admin"));
    Eq("10.1.0.110",dc.Server.Scope!.Reservations![pc.Id]);
    dc.SignedIn="";
    svc.Share(dc,"Open");
    T(dc.Server.Shares.Any(s=>s.Name=="Open"));
}
static void UnsignedServerConsoleIsLocalAdmin()
{
    var (lab,dc,_,svc)=RightsLab();
    Eq("",dc.SignedIn);
    T(WindowsRights.CanChangeServerDns(lab,dc));
    T(WindowsRights.CanAdministerDirectory(lab,dc));
    svc.DnsAdd(dc,"author.corp.test","10.1.0.52");
    T(dc.Server.Records.Any(r=>r.Name=="author.corp.test"&&r.Address=="10.1.0.52"));
    svc.AddUser(dc,"author-user","Users","Author-1!");
    T(dc.Server.Directory!.Users.Any(u=>u.Name=="author-user"));
}
static void SignInLocalIsNotDomain()
{
    var lab=new LabState();var pc=lab.Add(DeviceKind.Computer,0,0);var shell=new LabShell(lab);
    Eq($"Signed in as {pc.Name}\\student.",shell.Run(pc,"signin-local Student "+WorkstationAccounts.PracticePassword));
    Eq(LocalPcRole.Standard,pc.LocalRole);Eq("",pc.SignedIn);
    Eq(pc.Name+@"\student",shell.Run(pc,"whoami"));
    Eq($"Signed in as {pc.Name}\\administrator.",shell.Run(pc,"signin-local administrator "+WorkstationAccounts.PracticePassword));
    Eq(LocalPcRole.Administrator,pc.LocalRole);Eq("",pc.SignedIn);
    Eq(pc.Name+@"\administrator",shell.Run(pc,"whoami"));
    T(LabShell.IsSecret("signin-local student "+WorkstationAccounts.PracticePassword));
}
static void FailedDomainSignInKeepsTheSession()
{
    var lab=new LabState();var pc=lab.Add(DeviceKind.Computer,0,0);var shell=new LabShell(lab);
    shell.Run(pc,"signin-local student "+WorkstationAccounts.PracticePassword);
    var session=pc.DesktopSessionId;
    T(shell.Run(pc,"signin sales1 Demo-Sales-1").StartsWith("ERROR:",StringComparison.Ordinal));
    Eq(session,pc.DesktopSessionId);Eq(LocalPcRole.Standard,pc.LocalRole);Eq("",pc.SignedIn);
    var(office,a,_,svc)=Happy();
    svc.SignIn(a,"sales1","Demo-Sales-1");
    var domainSession=a.DesktopSessionId;
    Reject(()=>svc.SignIn(a,"sales1","Wrong-Pass"));
    Eq("sales1",a.SignedIn);Eq(domainSession,a.DesktopSessionId);Eq(LocalPcRole.None,a.LocalRole);
    T(new LabShell(office).Run(a,"signin sales1 Wrong-Pass").StartsWith("ERROR:",StringComparison.Ordinal));
    Eq("sales1",a.SignedIn);Eq(domainSession,a.DesktopSessionId);
}
static void PcSignInTiles()
{
    // An unjoined PC offers only the two local tiles, and Other user cannot sign in.
    var lab=new LabState();var pc=lab.Add(DeviceKind.Computer,0,0);var svc=new WindowsServices(lab);
    Eq("Student,Administrator",string.Join(",",PcSignIn.Tiles(pc)));
    Eq("student",PcSignIn.LocalAccount(PcSignInTile.Student));Eq("administrator",PcSignIn.LocalAccount(PcSignInTile.Administrator));
    Eq(null,PcSignIn.LocalAccount(PcSignInTile.OtherUser));
    T(PcSignIn.Hint(pc,null).Contains(WorkstationAccounts.PracticePassword,StringComparison.Ordinal));
    Reject(()=>PcSignIn.SignIn(svc,pc,PcSignInTile.OtherUser,"sales1","Demo-Sales-1"));
    Eq(Guid.Empty,pc.DesktopSessionId);
    // A local tile uses its own account, whatever is typed, and a wrong password starts no session.
    Reject(()=>PcSignIn.SignIn(svc,pc,PcSignInTile.Student,"student","wrong"));
    Eq(Guid.Empty,pc.DesktopSessionId);Eq(LocalPcRole.None,pc.LocalRole);
    PcSignIn.SignIn(svc,pc,PcSignInTile.Administrator,"student",WorkstationAccounts.PracticePassword);
    Eq(LocalPcRole.Administrator,pc.LocalRole);Eq(pc.Name+@"\administrator",WorkstationAccounts.Identity(pc));
    PcSignIn.SignIn(svc,pc,PcSignInTile.Student,"",WorkstationAccounts.PracticePassword);
    Eq(LocalPcRole.Standard,pc.LocalRole);
    pc.Online=false;Eq("Power on this PC from the topology first.",PcSignIn.Hint(pc,PcSignInTile.Student));

    // A joined PC adds Other user, which accepts user, user@domain and DOMAIN\user from its own domain only.
    var(office,a,dc,ws)=Happy();
    Eq("Student,Administrator,OtherUser",string.Join(",",PcSignIn.Tiles(a)));
    Eq("Use a lab account in "+a.Domain+".",PcSignIn.Hint(a,PcSignInTile.OtherUser));
    var netbios=a.Domain.Split('.')[0].ToUpperInvariant();
    Eq("sales1",PcSignIn.DomainAccount(a," sales1 "));
    Eq("sales1",PcSignIn.DomainAccount(a,"sales1@"+a.Domain.ToUpperInvariant()));
    Eq("sales1",PcSignIn.DomainAccount(a,netbios+@"\sales1"));
    Eq("sales1",PcSignIn.DomainAccount(a,a.Domain+@"\sales1"));
    Reject(()=>PcSignIn.DomainAccount(a,"sales1@other.test"));
    Reject(()=>PcSignIn.DomainAccount(a,@"OTHER\sales1"));
    foreach(var typed in new[]{"sales1","sales1@"+a.Domain,netbios+@"\sales1"})
    {
        PcSignIn.SignIn(ws,a,PcSignInTile.OtherUser,typed,"Demo-Sales-1");
        Eq("sales1",a.SignedIn);Eq(a.Domain+@"\sales1",WorkstationAccounts.Identity(a));
    }
    // A wrong domain password, or an unreachable controller, keeps the current session.
    var session=a.DesktopSessionId;
    Reject(()=>PcSignIn.SignIn(ws,a,PcSignInTile.OtherUser,"sales1","Wrong-Pass"));
    Eq("sales1",a.SignedIn);Eq(session,a.DesktopSessionId);
    dc.Online=false;
    Reject(()=>PcSignIn.SignIn(ws,a,PcSignInTile.OtherUser,"sales1","Demo-Sales-1"));
    Eq("sales1",a.SignedIn);Eq(session,a.DesktopSessionId);
    // Local tiles still work while the domain is unavailable, and end the domain session.
    PcSignIn.SignIn(ws,a,PcSignInTile.Student,"",WorkstationAccounts.PracticePassword);
    Eq("",a.SignedIn);Eq(LocalPcRole.Standard,a.LocalRole);T(a.DesktopSessionId!=session);
}
static void ServerLogonChoosesLocalOrDomain()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);
    var bare=ServerLogonName.Parse("Administrator",srv);
    T(!bare.IsDomain);Eq("Administrator",bare.Account);Eq(srv.Name,bare.SignInTo);
    var dot=ServerLogonName.Parse(@".\Administrator",srv);
    T(!dot.IsDomain);Eq("Administrator",dot.Account);Eq(srv.Name,dot.SignInTo);
    var machine=ServerLogonName.Parse(srv.Name+@"\Administrator",srv);
    T(!machine.IsDomain);Eq("Administrator",machine.Account);Eq(srv.Name,machine.SignInTo);
    srv.Network.IPv4="10.1.0.10";
    new WindowsServices(lab).CreateDomain(srv,"corp.test");
    var domain=ServerLogonName.Parse("jsmith",srv);
    T(domain.IsDomain);Eq("jsmith",domain.Account);Eq("CORP",domain.SignInTo);
    var netbios=ServerLogonName.Parse(@"CORP\jsmith",srv);
    T(netbios.IsDomain);Eq("jsmith",netbios.Account);Eq("CORP",netbios.SignInTo);
    var upn=ServerLogonName.Parse("jsmith@corp.test",srv);
    T(upn.IsDomain);Eq("jsmith",upn.Account);Eq("corp.test",upn.SignInTo);
    var stillLocal=ServerLogonName.Parse(@".\Administrator",srv);
    T(!stillLocal.IsDomain);Eq(srv.Name,stillLocal.SignInTo);
    Eq("CORP",ServerLogonName.Parse("",srv).SignInTo);
    T(ServerLogonName.Parse("",srv).IsDomain);
}
static void MemberServerConsoleSignsInDomainUsers()
{
    var(l,a,b,svc)=Happy();
    var m=l.Add(DeviceKind.Server,0,0);l.Connect(m,l.Find("SW01")!);
    m.Network.IPv4="10.77.10.41";m.Network.Dns=b.Network.IPv4;
    var shell=new LabShell(l);
    // Before joining, a bare name is the local administrator only.
    T(!ServerLogonName.Parse("sales1",m).IsDomain);
    T(shell.Run(m,"signin sales1 Demo-Sales-1").StartsWith("ERROR:",StringComparison.Ordinal));
    svc.Join(m,"corp.test");
    var bare=ServerLogonName.Parse("sales1",m);
    T(bare.IsDomain);Eq("CORP",bare.SignInTo);
    Eq("CORP",ServerLogonName.Parse("",m).SignInTo);T(ServerLogonName.Parse("",m).IsDomain);
    shell.Run(m,"signin sales1 Demo-Sales-1");
    Eq("sales1",m.SignedIn);Eq(LocalPcRole.None,m.LocalRole);
    var session=m.DesktopSessionId;
    WorkstationAccounts.SignOut(m);
    svc.SignInConsole(m,@"CORP\sales1","Demo-Sales-1");Eq("sales1",m.SignedIn);
    WorkstationAccounts.SignOut(m);
    svc.SignInConsole(m,"sales1@corp.test","Demo-Sales-1");Eq("sales1",m.SignedIn);
    session=m.DesktopSessionId;
    // Wrong password or wrong realm: the console message, and the session is unchanged.
    var bad=Rejected(()=>svc.SignInConsole(m,"sales1","Wrong-Pass"));
    Eq(WindowsServices.IncorrectSignIn,bad);Eq("sales1",m.SignedIn);Eq(session,m.DesktopSessionId);
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>svc.SignInConsole(m,@"OTHER\sales1","Demo-Sales-1")));
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>svc.SignInConsole(m,"sales1@other.test","Demo-Sales-1")));
    Eq("sales1",m.SignedIn);Eq(session,m.DesktopSessionId);
    // The local administrator still works on a joined member server.
    Eq($@"Signed in as {m.Name}\administrator.",shell.Run(m,"signin-local administrator "+WorkstationAccounts.PracticePassword));
    Eq(LocalPcRole.Administrator,m.LocalRole);Eq("",m.SignedIn);
    // Unreachable controller: the reason is reported, not a password error.
    l.Find("SW01")!.Online=false;
    var down=Rejected(()=>svc.SignInConsole(m,"sales1","Demo-Sales-1"));
    T(down!=WindowsServices.IncorrectSignIn);Eq(LocalPcRole.Administrator,m.LocalRole);
}
static void CredentialPromptNamesJoinedMemberDomain()
{
    var lab=new LabState();
    var alone=lab.Add(DeviceKind.Server,0,0);alone.Network.IPv4="10.1.0.10";
    Eq("",ServerLogonName.PromptDomain(alone));
    Eq("Domain: this simulated server",ServerLogonName.PromptDomainLabel(alone));
    var svc=new WindowsServices(lab);
    svc.CreateDomain(alone,"corp.test");
    Eq("corp.test",ServerLogonName.PromptDomain(alone));
    Eq("Domain: corp.test",ServerLogonName.PromptDomainLabel(alone));

    var(l,_,b,msvc)=Happy();
    var member=l.Add(DeviceKind.Server,0,0);l.Connect(member,l.Find("SW01")!);
    member.Network.IPv4="10.77.10.41";member.Network.Dns=b.Network.IPv4;
    msvc.Join(member,"corp.test");
    T(member.Server.Directory is null);
    Eq("corp.test",member.Domain);
    Eq("corp.test",ServerLogonName.PromptDomain(member));
    Eq("Domain: corp.test",ServerLogonName.PromptDomainLabel(member));
}
static void ServerConsoleSignsInLocalAndDomain()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";
    var shell=new LabShell(lab);
    var svc=new WindowsServices(lab);
    Eq($@"Signed in as {srv.Name}\administrator.",shell.Run(srv,"signin-local administrator "+WorkstationAccounts.PracticePassword));
    Eq(LocalPcRole.Administrator,srv.LocalRole);Eq("",srv.SignedIn);
    Eq(srv.Name+@"\administrator",shell.Run(srv,"whoami"));
    WorkstationAccounts.SignOut(srv);
    svc.SignInConsole(srv,@".\Administrator",WorkstationAccounts.PracticePassword);
    Eq(LocalPcRole.Administrator,srv.LocalRole);Eq("",srv.SignedIn);
    svc.CreateDomain(srv,"corp.test");
    svc.AddUser(srv,"admin1","Users","Admin-123!");
    svc.AddGroup(srv,WindowsRights.DomainAdmins);
    svc.AddMember(srv,WindowsRights.DomainAdmins,"admin1");
    Eq(@"Signed in as CORP\admin1.",shell.Run(srv,@"signin CORP\admin1 Admin-123!"));
    Eq("admin1",srv.SignedIn);Eq(LocalPcRole.None,srv.LocalRole);Eq("",srv.Domain);
    Eq(SessionTier.Administrator,WindowsRights.TierOf(lab,srv));
    Eq(@"CORP\admin1",shell.Run(srv,"whoami"));
    WorkstationAccounts.SignOut(srv);
    svc.SignInConsole(srv,"admin1@corp.test","Admin-123!");
    Eq("admin1",srv.SignedIn);Eq(SessionTier.Administrator,WindowsRights.TierOf(lab,srv));
}
static void ServerWrongPasswordKeepsOtherSession()
{
    // Domain controller: a wrong local password keeps a domain session, and a wrong domain password keeps a local one.
    var lab=new LabState();
    var dc=lab.Add(DeviceKind.Server,0,0);dc.Network.IPv4="10.1.0.10";
    var svc=new WindowsServices(lab);var shell=new LabShell(lab);
    svc.CreateDomain(dc,"corp.test");
    svc.AddUser(dc,"admin1","Users","Admin-123!");
    svc.SignInConsole(dc,@"CORP\admin1","Admin-123!");
    var session=dc.DesktopSessionId;
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>svc.SignInConsole(dc,@".\Administrator","Wrong-Pass")));
    Eq("ERROR: "+WindowsServices.IncorrectSignIn,shell.Run(dc,"signin-local administrator Wrong-Pass"));
    Eq("admin1",dc.SignedIn);Eq(LocalPcRole.None,dc.LocalRole);Eq(session,dc.DesktopSessionId);
    svc.SignInConsole(dc,@".\Administrator",WorkstationAccounts.PracticePassword);
    session=dc.DesktopSessionId;
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>svc.SignInConsole(dc,"admin1@corp.test","Wrong-Pass")));
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>svc.SignInConsole(dc,@"CORP\nobody","Admin-123!")));
    Eq("",dc.SignedIn);Eq(LocalPcRole.Administrator,dc.LocalRole);Eq(session,dc.DesktopSessionId);

    // Joined member server: no session is started from signed out, and a domain session survives a wrong local password.
    var(l,_,b,msvc)=Happy();
    var m=l.Add(DeviceKind.Server,0,0);l.Connect(m,l.Find("SW01")!);
    m.Network.IPv4="10.77.10.41";m.Network.Dns=b.Network.IPv4;
    msvc.Join(m,"corp.test");
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>msvc.SignInConsole(m,"sales1","Wrong-Pass")));
    Eq(Guid.Empty,m.DesktopSessionId);Eq("",m.SignedIn);Eq(LocalPcRole.None,m.LocalRole);
    msvc.SignInConsole(m,@"CORP\sales1","Demo-Sales-1");
    session=m.DesktopSessionId;
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>msvc.SignInConsole(m,@".\Administrator","Wrong-Pass")));
    Eq("sales1",m.SignedIn);Eq(LocalPcRole.None,m.LocalRole);Eq(session,m.DesktopSessionId);
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>msvc.SignInConsole(m,"sales1@corp.test","Wrong-Pass")));
    Eq("sales1",m.SignedIn);Eq(LocalPcRole.None,m.LocalRole);Eq(session,m.DesktopSessionId);
    var text=string.Join("|",lab.Events.Concat(l.Events).Select(e=>e.Message));
    T(!text.Contains("Wrong-Pass"));
}
static void ElevationGrantEndsWithSession()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";
    var svc=new WindowsServices(lab);
    var grant=new ElevationGrant();
    svc.SignInConsole(srv,@".\Administrator",WorkstationAccounts.PracticePassword);
    T(!grant.Covers(srv));
    grant.Grant(srv);T(grant.Covers(srv));
    // Signing in again, even as the same account, starts a new session that must ask again.
    svc.SignInConsole(srv,@".\Administrator",WorkstationAccounts.PracticePassword);
    T(!grant.Covers(srv));
    grant.Grant(srv);
    WorkstationAccounts.SignOut(srv);T(!grant.Covers(srv));
    svc.CreateDomain(srv,"corp.test");
    svc.AddUser(srv,"std1","Users","Standard-1!");
    svc.SignInConsole(srv,@"CORP\std1","Standard-1!");
    T(!grant.Covers(srv));
    grant.Grant(srv);T(grant.Covers(srv));
    // A wrong password does not start a new session, so the approval stands.
    Rejected(()=>svc.SignInConsole(srv,@".\Administrator","Wrong-Pass"));
    T(grant.Covers(srv));
    grant.Clear();T(!grant.Covers(srv));
}
static void ServerManagerElevationTiers()
{
    // Domain controller: the local administrator and Domain Admins get the Yes/No prompt (and the Server Manager offer);
    // a standard user gets the credential prompt, and only administrator credentials pass it.
    var lab=new LabState();
    var dc=lab.Add(DeviceKind.Server,0,0);dc.Network.IPv4="10.1.0.10";
    var svc=new WindowsServices(lab);
    svc.SignInConsole(dc,@".\Administrator",WorkstationAccounts.PracticePassword);
    Eq(SessionTier.Administrator,WindowsRights.TierOf(lab,dc));
    svc.CreateDomain(dc,"corp.test");
    svc.AddUser(dc,"admin1","Users","Admin-123!");
    svc.AddUser(dc,"std1","Users","Standard-1!");
    svc.AddGroup(dc,WindowsRights.DomainAdmins);
    svc.AddMember(dc,WindowsRights.DomainAdmins,"admin1");
    svc.SignInConsole(dc,@"CORP\admin1","Admin-123!");
    Eq(SessionTier.Administrator,WindowsRights.TierOf(lab,dc));
    svc.SignInConsole(dc,@"CORP\std1","Standard-1!");
    Eq(SessionTier.Standard,WindowsRights.TierOf(lab,dc));
    T(!svc.ConfirmsAdministrator(dc,@"CORP\std1","Standard-1!"));
    T(!svc.ConfirmsAdministrator(dc,@"CORP\admin1","Wrong-Pass"));
    T(svc.ConfirmsAdministrator(dc,@"CORP\admin1","Admin-123!"));
    Eq("std1",dc.SignedIn);

    // Joined member server: Domain Admins credentials are checked by the controller, as at sign-in.
    var(l,_,b,msvc)=Happy();
    var directory=b.Server.Directory!;
    if(!directory.Groups.Any(g=>g.Name.Equals(WindowsRights.DomainAdmins,StringComparison.OrdinalIgnoreCase)))msvc.AddGroup(b,WindowsRights.DomainAdmins);
    msvc.AddUser(b,"admin1","Users","Admin-123!");
    msvc.AddMember(b,WindowsRights.DomainAdmins,"admin1");
    var m=l.Add(DeviceKind.Server,0,0);l.Connect(m,l.Find("SW01")!);
    m.Network.IPv4="10.77.10.41";m.Network.Dns=b.Network.IPv4;
    msvc.Join(m,"corp.test");
    msvc.SignInConsole(m,@"CORP\admin1","Admin-123!");
    Eq(SessionTier.Administrator,WindowsRights.TierOf(l,m));
    msvc.SignInConsole(m,@"CORP\sales1","Demo-Sales-1");
    var session=m.DesktopSessionId;
    Eq(SessionTier.Standard,WindowsRights.TierOf(l,m));
    T(!msvc.ConfirmsAdministrator(m,@"CORP\sales1","Demo-Sales-1"));
    T(!msvc.ConfirmsAdministrator(m,@"CORP\admin1","Wrong-Pass"));
    T(!msvc.ConfirmsAdministrator(m,@"OTHER\admin1","Admin-123!"));
    T(msvc.ConfirmsAdministrator(m,@"CORP\admin1","Admin-123!"));
    T(msvc.ConfirmsAdministrator(m,"admin1@corp.test","Admin-123!"));
    T(msvc.ConfirmsAdministrator(m,@".\Administrator",WorkstationAccounts.PracticePassword));
    Eq("sales1",m.SignedIn);Eq(LocalPcRole.None,m.LocalRole);Eq(session,m.DesktopSessionId);
    // With the controller off, domain credentials are refused and nothing changes; the local administrator still works.
    b.Online=false;
    T(!msvc.ConfirmsAdministrator(m,@"CORP\admin1","Admin-123!"));
    T(msvc.ConfirmsAdministrator(m,@".\Administrator",WorkstationAccounts.PracticePassword));
    Eq("sales1",m.SignedIn);Eq(session,m.DesktopSessionId);
    var text=string.Join("|",lab.Events.Concat(l.Events).Select(e=>e.Message));
    T(!text.Contains("Admin-123!"));T(!text.Contains("Standard-1!"));T(!text.Contains("Wrong-Pass"));T(!text.Contains("Demo-Sales-1"));
}
static void ServerWrongPasswordStartsNoSession()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";
    var shell=new LabShell(lab);
    var svc=new WindowsServices(lab);
    Eq("ERROR: "+WindowsServices.IncorrectSignIn,shell.Run(srv,"signin-local administrator Wrong-Pass"));
    Eq(Guid.Empty,srv.DesktopSessionId);Eq(LocalPcRole.None,srv.LocalRole);Eq("",srv.SignedIn);
    svc.SignInConsole(srv,@".\Administrator",WorkstationAccounts.PracticePassword);
    var local=srv.DesktopSessionId;
    Eq("ERROR: "+WindowsServices.IncorrectSignIn,shell.Run(srv,"signin-local administrator Wrong-Pass"));
    Eq(local,srv.DesktopSessionId);Eq(LocalPcRole.Administrator,srv.LocalRole);Eq("",srv.SignedIn);
    svc.CreateDomain(srv,"corp.test");
    svc.AddUser(srv,"admin1","Users","Admin-123!");
    svc.AddUser(srv,"std1","Users","Standard-1!");
    svc.AddGroup(srv,WindowsRights.DomainAdmins);
    svc.AddMember(srv,WindowsRights.DomainAdmins,"admin1");
    svc.SignInConsole(srv,@"CORP\admin1","Admin-123!");
    var domain=srv.DesktopSessionId;
    try { svc.SignInConsole(srv,@"CORP\admin1","Wrong-Pass"); throw new Exception("Wrong password was accepted."); }
    catch(InvalidOperationException ex) { Eq(WindowsServices.IncorrectSignIn,ex.Message); }
    Eq("admin1",srv.SignedIn);Eq(domain,srv.DesktopSessionId);Eq(LocalPcRole.None,srv.LocalRole);
    Eq("ERROR: "+WindowsServices.IncorrectSignIn,shell.Run(srv,"signin admin1@elsewhere.test Admin-123!"));
    Eq("admin1",srv.SignedIn);Eq(domain,srv.DesktopSessionId);
    svc.SetAccountEnabled(srv,"std1",false);
    Eq("ERROR: "+WindowsServices.IncorrectSignIn,shell.Run(srv,"signin CORP\\std1 Standard-1!"));
    Eq("admin1",srv.SignedIn);Eq(domain,srv.DesktopSessionId);
    var text=string.Join("|",lab.Events.Select(e=>e.Message));
    T(!text.Contains("Wrong-Pass"));T(!text.Contains("Admin-123!"));T(!text.Contains("Standard-1!"));
    T(!text.Contains(WorkstationAccounts.PracticePassword));
}
static void ServerElevationLeavesTheSession()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.1.0.10";
    var svc=new WindowsServices(lab);
    svc.SignInConsole(srv,@".\Administrator",WorkstationAccounts.PracticePassword);
    var session=srv.DesktopSessionId;
    T(svc.ConfirmsAdministrator(srv,@".\Administrator",WorkstationAccounts.PracticePassword));
    Eq(session,srv.DesktopSessionId);Eq(LocalPcRole.Administrator,srv.LocalRole);Eq("",srv.SignedIn);
    T(!svc.ConfirmsAdministrator(srv,@".\Administrator","Wrong-Pass"));
    Eq(session,srv.DesktopSessionId);
    svc.CreateDomain(srv,"corp.test");
    svc.AddUser(srv,"admin1","Users","Admin-123!");
    svc.AddUser(srv,"std1","Users","Standard-1!");
    svc.AddGroup(srv,WindowsRights.DomainAdmins);
    svc.AddMember(srv,WindowsRights.DomainAdmins,"admin1");
    svc.SignInConsole(srv,@"CORP\std1","Standard-1!");
    var standard=srv.DesktopSessionId;
    T(!svc.ConfirmsAdministrator(srv,@"CORP\std1","Standard-1!"));
    T(svc.ConfirmsAdministrator(srv,"admin1@corp.test","Admin-123!"));
    Eq("std1",srv.SignedIn);Eq(standard,srv.DesktopSessionId);Eq(LocalPcRole.None,srv.LocalRole);
    var text=string.Join("|",lab.Events.Select(e=>e.Message));
    T(!text.Contains("Admin-123!"));T(!text.Contains("Standard-1!"));T(!text.Contains(WorkstationAccounts.PracticePassword));
}
static void AducRightsMatrix()
{
    // Every write the Active Directory Users and Computers console calls, for each sign-in tier.
    var (lab,dc,_,svc)=RightsLab();
    var d=dc.Server.Directory!;
    svc.AddUser(dc,"victim","Users","Victim-1!");
    svc.DeleteAccount(dc,"victim");
    var deleted=d.DeletedUsers![0].Id;
    var profile=new DirectoryProfile("Blocked","Blocked","blocked@corp.test","Nowhere");
    var writes=new (string Name,Action Write)[]{
        ("new OU",()=>svc.AddOu(dc,"BlockedOu")),
        ("new user",()=>svc.AddUser(dc,"blocked","Users","Blocked-1!")),
        ("new group",()=>svc.AddGroup(dc,"Blocked Group")),
        ("add to Domain Admins",()=>svc.AddMember(dc,WindowsRights.DomainAdmins,"std1")),
        ("properties",()=>svc.SetAccountProfile(dc,"admin1",profile)),
        ("reset password",()=>svc.ResetAccountPassword(dc,"admin1","Taken-Over-1!")),
        ("delete",()=>svc.DeleteAccount(dc,"admin1")),
        ("restore",()=>svc.RestoreAccount(dc,deleted)),
    };
    string Snapshot()=>System.Text.Json.JsonSerializer.Serialize(d);
    foreach(var (user,password) in new[]{("std1","Standard-1!"),("dns1","Dnsadm-1!")})
    {
        svc.SignInConsole(dc,@"CORP\"+user,password);
        var before=Snapshot();var shell=new LabShell(lab);
        foreach(var (name,write) in writes)
        {
            try{write();throw new Exception($"{user} could {name}.");}
            catch(InvalidOperationException ex){Eq(WindowsRights.DirectoryRefusal,ex.Message);}
            Eq(before,Snapshot());
        }
        Eq("ERROR: "+WindowsRights.DirectoryRefusal,shell.Run(dc,"user add blocked2 Users Blocked-2!"));
        Eq(before,Snapshot());
        Eq(user,dc.SignedIn);
    }
    T(!string.Join("|",lab.Events.Select(e=>e.Message)).Contains("Taken-Over-1!"));
    T(!svc.ConfirmsAdministrator(dc,@"CORP\admin1","Taken-Over-1!"));
    T(svc.ConfirmsAdministrator(dc,@"CORP\admin1","Admin-123!"));

    // Domain Admins: the same writes succeed.
    svc.SignInConsole(dc,@"CORP\admin1","Admin-123!");
    svc.AddOu(dc,"Sales");
    svc.AddUser(dc,"sales9","Sales","Sales-9-Pass!");
    svc.AddGroup(dc,"Sales Team");
    svc.AddMember(dc,"Sales Team","sales9");
    svc.SetAccountProfile(dc,"sales9",new DirectoryProfile("Sales Nine","Seller","sales9@corp.test","HQ"));
    svc.ResetAccountPassword(dc,"sales9","Sales-9-New!");
    svc.RestoreAccount(dc,deleted,"Sales");
    var info=svc.GetAccountInfo(dc,"sales9");
    Eq("Sales",info.Ou);Eq("Sales Nine",info.Profile!.DisplayName);T(info.Groups.Contains("Sales Team"));
    Eq("Sales",svc.GetAccountInfo(dc,"victim").Ou);
    svc.DeleteAccount(dc,"victim");
    T(!d.Users.Any(u=>u.Name=="victim"));Eq(1,svc.GetDeletedAccounts(dc).Count);
    // The new password signs in; the old one does not; neither is logged.
    Eq(WindowsServices.IncorrectSignIn,Rejected(()=>svc.SignInConsole(dc,@"CORP\sales9","Sales-9-Pass!")));
    Eq("admin1",dc.SignedIn);
    // The local administrator may also manage the directory.
    WorkstationAccounts.SignOut(dc);
    svc.SignInConsole(dc,@".\Administrator",WorkstationAccounts.PracticePassword);
    svc.AddGroup(dc,"Local Admin Group");
    T(d.Groups.Any(g=>g.Name=="Local Admin Group"));
    var text=string.Join("|",lab.Events.Select(e=>e.Message));
    T(!text.Contains("Sales-9-Pass!"));T(!text.Contains("Sales-9-New!"));

    // Save and reopen keep the managed directory.
    var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".eits.json");
    try
    {
        Persistence.Write(file,lab);
        var copy=Persistence.Read(file);
        var cdc=copy.Devices.Single(x=>x.Id==dc.Id);var csvc=new WindowsServices(copy);
        Eq(Snapshot(),System.Text.Json.JsonSerializer.Serialize(cdc.Server.Directory));
        T(!File.ReadAllText(file).Contains("Sales-9-New!"));
        WorkstationAccounts.SignOut(cdc);
        csvc.SignInConsole(cdc,@"CORP\sales9","Sales-9-New!");
        Eq("sales9",cdc.SignedIn);
        Eq("ERROR: "+WindowsRights.DirectoryRefusal,new LabShell(copy).Run(cdc,"user add blocked3 Users Blocked-3!"));
    }
    finally{File.Delete(file);}
}
static void MmcRefusalIsTheCoreMessage()
{
    T(WindowsRights.IsRefusal(WindowsRights.ServerDnsRefusal));
    T(WindowsRights.IsRefusal(WindowsRights.DirectoryRefusal));
    T(!WindowsRights.IsRefusal("Enter a DNS name."));
    T(WindowsRights.ServerDnsRefusal.Contains("Nothing was changed",StringComparison.Ordinal));
    T(WindowsRights.DirectoryRefusal.Contains("Nothing was changed",StringComparison.Ordinal));
    var (lab,dc,_,svc)=RightsLab();
    dc.SignedIn="std1";
    var records=RecordList(dc);
    var users=UserList(dc);
    try{svc.DnsAdd(dc,"blocked.corp.test","10.1.0.50");throw new Exception("DNS write was accepted.");}
    catch(InvalidOperationException ex){Eq(WindowsRights.ServerDnsRefusal,ex.Message);}
    try{svc.AddUser(dc,"blocked","Users","Blocked-1!");throw new Exception("Directory write was accepted.");}
    catch(InvalidOperationException ex){Eq(WindowsRights.DirectoryRefusal,ex.Message);}
    Eq(records,RecordList(dc));
    Eq(users,UserList(dc));
    Eq("ERROR: "+WindowsRights.ServerDnsRefusal,new LabShell(lab).Run(dc,"dns add blocked.corp.test 10.1.0.50"));
    Eq(records,RecordList(dc));
}
static void HostRecordTypeMatchesAddress()
{
    T(WindowsServices.HostAddressMatches("A","10.1.0.10"));
    T(!WindowsServices.HostAddressMatches("A","2001:db8::10"));
    T(WindowsServices.HostAddressMatches("AAAA","2001:db8::10"));
    T(!WindowsServices.HostAddressMatches("AAAA","10.1.0.10"));
    T(!WindowsServices.HostAddressMatches("A","not-an-address"));
    T(!WindowsServices.HostAddressMatches("CNAME","10.1.0.10"));
}
static void Ipv4PropertiesSelectDhcpOrStatic()
{
    var lab=new LabState();
    var pc=lab.Add(DeviceKind.Computer,0,0);
    var server=lab.Add(DeviceKind.Server,80,0);server.Network.IPv4="10.1.0.10";
    Eq(Ipv4AddressSource.Unknown,WindowsServices.Ipv4Source(lab,pc));
    pc.Network.IPv4="10.1.0.20";pc.Network.Prefix4=24;pc.Network.Gateway4="10.1.0.1";
    Eq(Ipv4AddressSource.Unknown,WindowsServices.Ipv4Source(lab,pc));
    var scope=new DhcpScope{Start="10.1.0.20",End="10.1.0.40",Prefix=24,Gateway="10.1.0.1",Dns="10.1.0.10"};
    server.Server.Scope=scope;
    scope.Leases[pc.Id]="10.1.0.50";
    Eq(Ipv4AddressSource.Unknown,WindowsServices.Ipv4Source(lab,pc));
    scope.Leases[pc.Id]=pc.Network.IPv4;
    Eq(Ipv4AddressSource.Dhcp,WindowsServices.Ipv4Source(lab,pc));
    pc.Network.IPv4="";
    Eq(Ipv4AddressSource.Unknown,WindowsServices.Ipv4Source(lab,pc));
    // Renew, then delete the DHCP server. The client keeps the address, and the mode is unknown.
    var(office,client,dhcp,_)=Happy();
    new LabShell(office).Run(client,"ipconfig /renew");
    T(client.Network.IPv4.Length>0);
    Eq(Ipv4AddressSource.Dhcp,WindowsServices.Ipv4Source(office,client));
    var leased=client.Network.IPv4;
    office.Links.RemoveAll(x=>x.Has(dhcp.Id));
    office.Devices.Remove(dhcp);
    Eq(leased,client.Network.IPv4);
    Eq(Ipv4AddressSource.Unknown,WindowsServices.Ipv4Source(office,client));
}
static void DhcpLeaseReportNamesTheClient()
{
    var lab=new LabState();
    var server=lab.Add(DeviceKind.Server,0,0);server.Network.IPv4="10.1.0.10";
    var pc=lab.Add(DeviceKind.Computer,40,0);pc.Network.IPv4="10.1.0.20";
    Eq("Select a scope to see its address leases.",WindowsServices.LeaseReport(lab,null));
    var scope=new DhcpScope{Start="10.1.0.100",End="10.1.0.120",Prefix=24};
    Eq("No address leases in this scope.",WindowsServices.LeaseReport(lab,scope));
    scope.Leases[pc.Id]="10.1.0.110";
    scope.Reservations=new(){{pc.Id,"10.1.0.111"}};
    var report=WindowsServices.LeaseReport(lab,scope);
    T(report.Contains("10.1.0.110  "+pc.Name+"  lease",StringComparison.Ordinal));
    T(report.Contains("10.1.0.111  "+pc.Name+"  reservation",StringComparison.Ordinal));
    scope.Leases[Guid.NewGuid()]="10.1.0.112";
    T(WindowsServices.LeaseReport(lab,scope).Contains("10.1.0.112  unknown client  lease",StringComparison.Ordinal));
}
static void DhcpLeaseReportMergesActiveReservations()
{
    // A renewed reservation is one row marked active; rows sort by address, not text; each scope lists only its own clients.
    var(l,_,b,svc)=Happy();
    var pc=l.Find("PC01")!;
    var scope=b.Server.Scope!;
    svc.ReserveAddress(b,pc,"10.77.10.115");
    StringAssert(WindowsServices.LeaseReport(l,scope),"10.77.10.115  PC01  reservation (inactive)");
    Eq("DHCP lease: 10.77.10.115",new LabShell(l).Run(pc,"ipconfig /renew"));
    var report=WindowsServices.LeaseReport(l,scope);
    StringAssert(report,"10.77.10.115  PC01  reservation (active)");
    T(!report.Contains("10.77.10.115  PC01  lease",StringComparison.Ordinal));
    Eq(1,report.Split(Environment.NewLine).Count(x=>x.Contains("PC01",StringComparison.Ordinal)));
    var other=new DhcpScope{Start="10.1.0.90",End="10.1.0.120",Prefix=24};
    var a=Guid.NewGuid();var c=Guid.NewGuid();
    other.Leases[a]="10.1.0.100";other.Leases[c]="10.1.0.99";
    var lines=WindowsServices.LeaseReport(l,other).Split(Environment.NewLine);
    Eq(2,lines.Length);T(lines[0].StartsWith("10.1.0.99 ",StringComparison.Ordinal));T(lines[1].StartsWith("10.1.0.100 ",StringComparison.Ordinal));
    T(!WindowsServices.LeaseReport(l,other).Contains("PC01",StringComparison.Ordinal));
    static void StringAssert(string text,string expected){if(!text.Contains(expected,StringComparison.Ordinal))throw new Exception($"Missing '{expected}' in: {text}");}
}
static void LocalSignInEndsDomainSession()
{
    var(office,a,_,svc)=Happy();
    svc.SignIn(a,"sales1","Demo-Sales-1");
    Eq("sales1",a.SignedIn);Eq(LocalPcRole.None,a.LocalRole);
    Eq($"Signed in as {a.Name}\\student.",new LabShell(office).Run(a,"signin-local student "+WorkstationAccounts.PracticePassword));
    Eq("",a.SignedIn);Eq(LocalPcRole.Standard,a.LocalRole);
    Eq(a.Name+@"\student",new LabShell(office).Run(a,"whoami"));
}
static void WorkstationDisk()
{
    var lab=new LabState();var a=lab.Add(DeviceKind.Computer,0,0);var b=lab.Add(DeviceKind.Computer,0,0);
    var af=new WorkstationFiles(lab,a);var bf=new WorkstationFiles(lab,b);var shell=new LabShell(lab);
    Reject(()=>af.List());
    WorkstationAccounts.SignInLocal(a,"student",WorkstationAccounts.PracticePassword);
    WorkstationAccounts.SignInLocal(b,"student",WorkstationAccounts.PracticePassword);
    Eq("Folder created.",shell.Run(a,"mkdir \"Student Notes\""));
    Eq(@"C:\Student Notes",shell.Run(a,"cd \"STUDENT NOTES\""));
    Eq("File ready.",shell.Run(a,"touch Welcome.txt"));af.Write("Welcome.txt","Test note");
    Eq("Test note",shell.Run(a,"cat welcome.txt"));
    Eq("File copied.",shell.Run(a,"cp Welcome.txt copy.txt"));
    Eq("Test note",af.Read("copy.txt"));
    T(shell.Run(a,"ls").Contains("copy.txt"));T(!bf.Folders().Contains(@"C:\Student Notes"));
    Reject(()=>af.Touch(@"D:\host.txt"));Reject(()=>af.Read(@"\\real\share"));Reject(()=>af.Mkdir("NUL"));
    Eq(@"C:\",af.ChangeDirectory(@"..\.."));
    T(!Persistence.Encode(lab).Contains(WorkstationAccounts.PracticePassword));
    var restored=Persistence.Decode(Persistence.Encode(lab));var fresh=restored.Get(a.Id);
    WorkstationAccounts.SignInLocal(fresh,"student",WorkstationAccounts.PracticePassword);
    Eq("Test note",new WorkstationFiles(restored,fresh).Read(@"C:\Student Notes\copy.txt"));
    a.LocalFiles!.Add(new(@"C:\missing\broken.txt",false,""));
    try { Persistence.Decode(Persistence.Encode(lab));throw new Exception("Orphan file accepted."); }
    catch(InvalidDataException) {}
}

static void WorkstationDiskLimit()
{
    var lab=new LabState();
    var source=lab.Add(DeviceKind.Computer,0,0);
    var fresh=lab.Add(DeviceKind.Computer,1,0);
    WorkstationAccounts.SignInLocal(source,"student",WorkstationAccounts.PracticePassword);
    WorkstationAccounts.SignInLocal(fresh,"student",WorkstationAccounts.PracticePassword);
    var sourceDisk=new WorkstationFiles(lab,source);
    int size=@"C:\Desktop".Length+@"C:\Documents".Length;
    const int limit=200_000;
    const int freshCost=26; // Two default folders plus C:\z.
    string last="";
    for(int i=0;size<limit-freshCost+1;i++)
    {
        last=$@"C:\pad{i:D3}";
        int count=Math.Min(4096,limit-freshCost+1-size-last.Length);
        T(count>=1);
        sourceDisk.Touch(last);
        sourceDisk.Write(last,new string('x',count));
        size+=last.Length+count;
    }
    T(fresh.LocalFiles is null);
    var before=Persistence.Encode(lab);
    var freshDisk=new WorkstationFiles(lab,fresh);
    Reject(()=>freshDisk.Touch("z"));
    T(fresh.LocalFiles is null);
    Eq(before,Persistence.Encode(lab));
    var text=sourceDisk.Read(last);
    sourceDisk.Write(last,text[..^1]);
    freshDisk.Touch("z");
    var restored=Persistence.Decode(Persistence.Encode(lab));
    Eq(limit,restored.Devices.Sum(d=>d.LocalFiles?.Sum(f=>f.Path.Length+f.Text.Length)??0));
    var reopened=restored.Devices.Single(d=>d.Id==fresh.Id);
    WorkstationAccounts.SignInLocal(reopened,"student",WorkstationAccounts.PracticePassword);
    Eq("",new WorkstationFiles(restored,reopened).Read("z"));
}

static void DhcpRelayScopes()
{
    var lab=new LabState();
    var r=lab.Add(DeviceKind.Router,0,0); var sw=lab.Add(DeviceKind.Switch,10,0);
    var a=lab.Add(DeviceKind.Computer,20,0); var b=lab.Add(DeviceKind.Computer,30,0);
    var c=lab.Add(DeviceKind.Computer,40,0); var overflow=lab.Add(DeviceKind.Computer,50,0);
    var server=lab.Add(DeviceKind.Server,60,0);
    var trunk=lab.Connect(r,sw);
    trunk.At(sw.Id).TaggedVlans=[10,20];
    foreach(var pc in new[]{a,b,c,overflow})
        lab.Connect(pc,sw).At(sw.Id).AccessVlan=pc==b?20:10;
    lab.Connect(r,server);
    server.Network.IPv4="10.4.30.10";server.Network.Gateway4="10.4.30.1";
    var rc=new RouterConsole(lab,r);
    void Command(string command)
    {
        var result=rc.Execute(command);if(!result.Succeeded)throw new Exception($"{command}: {result.Text}");
    }
    foreach(var cmd in new[]{"enable","configure terminal","interface Gi0/1","ip address 10.4.30.1 /24",
        "interface Gi0/0.10","encapsulation dot1q 10","ip address 10.4.10.1 /24",
        "interface Gi0/0.20","encapsulation dot1q 20","ip address 10.4.20.1 /24"})Command(cmd);
    var svc=new WindowsServices(lab);
    var shell=new LabShell(lab);
    void Fails(Device pc,string contains)
    {
        var output=shell.Run(pc,"ipconfig /renew");
        T(output.StartsWith("ERROR:",StringComparison.Ordinal)&&output.Contains(contains,StringComparison.OrdinalIgnoreCase));
        Eq("",pc.Network.IPv4);
    }
    Fails(a,"helper");
    Command("ip helper-address 10.4.30.10");
    Fails(b,"runs no DHCP service");
    svc.SetScope(server,"10.4.20.100","10.4.20.100",24,"10.4.20.1","10.4.30.11");
    svc.SetScope(server,"10.4.10.100","10.4.10.101",24,"10.4.10.1","10.4.30.10");
    Reject(()=>svc.SetScope(server,"10.4.10.65","10.4.10.70",26,"",""));
    svc.ReserveAddress(server,c,"10.4.10.100");
    server.Network.Gateway4="";
    Fails(b,"reply failed");
    server.Network.Gateway4="10.4.30.1";
    server.Online=false;
    Fails(b,"no route");
    server.Online=true;
    Command("interface Gi0/0.10");Command("ip helper-address 10.4.30.10");Command("end");
    Command("copy running-config startup-config");
    T(rc.Execute("show startup-config").Text.Contains("ip helper-address 10.4.30.10",StringComparison.Ordinal));
    var output=shell.Run(a,"ipconfig /renew");
    T(output.Contains("giaddr 10.4.10.1",StringComparison.Ordinal));
    Eq("10.4.10.101",a.Network.IPv4); Eq("10.4.10.1",a.Network.Gateway4); Eq("10.4.30.10",a.Network.Dns);
    Eq("10.4.10.100",svc.Renew(c));
    Fails(overflow,"exhausted");
    Eq("10.4.20.100",svc.Renew(b)); Eq("10.4.30.11",b.Network.Dns);
    Eq("10.4.10.101",svc.Renew(a));
    var replay=Persistence.Decode(Persistence.Encode(lab));
    var rr=replay.Get(r.Id); var ss=replay.Get(server.Id);
    Eq(2,ss.Server.DhcpScopes.Count());Eq(3,ss.Server.DhcpScopes.Sum(s=>s.Leases.Count));
    var sub=replay.Links.Single(l=>l.Id==trunk.Id).At(rr.Id).Subinterfaces!.Single(x=>x.Vlan==10);
    Eq("10.4.10.100",new WindowsServices(replay).Renew(replay.Get(c.Id)));
    sub.Network.DhcpHelper=null;
    new StartupConfiguration(replay,rr).Reload();
    Eq("10.4.30.10",replay.Links.Single(l=>l.Id==trunk.Id).At(rr.Id).Subinterfaces!.Single(x=>x.Vlan==10).Network.DhcpHelper);
    replay.Links.Single(l=>l.Id==trunk.Id).At(rr.Id).Subinterfaces!.Single(x=>x.Vlan==10).Network.DhcpHelper="::1";
    try { Persistence.Decode(Persistence.Encode(replay));throw new Exception("Malformed DHCP helper reopened."); }
    catch(InvalidDataException){}
}

static void AddressPlanWarningReview()
{
    // One switch, two VLANs with no router between them: VLAN 10 and VLAN 20 are separate broadcast domains.
    LabState Lab(out Device sw)
    {
        var lab=new LabState();
        sw=lab.Add(DeviceKind.Switch,0,0);sw.Name="SW01";
        return lab;
    }
    Device Host(LabState lab,Device sw,DeviceKind kind,string name,string ip,int vlan)
    {
        var d=lab.Add(kind,lab.Devices.Count*40,100);d.Name=name;d.Network.IPv4=ip;d.Network.Prefix4=24;
        var cable=lab.Connect(sw,d)!;cable.At(sw.Id).AccessVlan=vlan;
        return d;
    }
    string[] Dup(AddressPlanReport r)=>r.Warnings.Where(w=>w.StartsWith("Duplicate IPv4")).ToArray();
    string[] Pool(AddressPlanReport r)=>r.Warnings.Where(w=>w.Contains("DHCP pool but is not recorded")).ToArray();

    // 1. Duplicate IPv4 on one broadcast domain: one warning naming both devices, also across a second switch in the same VLAN.
    var a=Lab(out var sw);
    Host(a,sw,DeviceKind.Computer,"PC01","192.168.1.10",10);Host(a,sw,DeviceKind.Computer,"PC02","192.168.1.10",10);Host(a,sw,DeviceKind.Computer,"PC03","192.168.1.11",10);
    var before=Persistence.Encode(a);
    var dup=Dup(AddressPlan.Build(a));
    T(dup.SequenceEqual(new[]{"Duplicate IPv4 192.168.1.10 on one broadcast domain: PC01 Ethernet and PC02 Ethernet."}),string.Join("\n",dup));
    T(Persistence.Encode(a)==before);
    var sw2=a.Add(DeviceKind.Switch,0,200);sw2.Name="SW02";
    var uplink=a.Connect(sw,sw2)!;uplink.PortA.TaggedVlans=[10];uplink.PortB.TaggedVlans=[10];
    Host(a,sw2,DeviceKind.Printer,"PRN01","192.168.1.11",10);
    dup=Dup(AddressPlan.Build(a));
    T(dup.Length==2&&dup.Contains("Duplicate IPv4 192.168.1.11 on one broadcast domain: PC03 Ethernet and PRN01 Ethernet."),string.Join("\n",dup));

    // 2. Identical addresses on isolated VLANs, and on unconnected devices: no duplicate or overlap warning.
    var b=Lab(out sw);
    Host(b,sw,DeviceKind.Computer,"PC10","192.168.1.10",10);Host(b,sw,DeviceKind.Computer,"PC20","192.168.1.10",20);
    var loose=b.Add(DeviceKind.Computer,0,300);loose.Name="SPARE";loose.Network.IPv4="192.168.1.10";
    var isolated=AddressPlan.Build(b);
    T(Dup(isolated).Length==0&&!isolated.Warnings.Any(w=>w.Contains("Overlapping")),string.Join("\n",isolated.Warnings));
    // A router joining both VLANs on one subnet is a real overlap, not a false positive.
    var rtr=b.Add(DeviceKind.Router,0,-100);
    var trunk=b.Connect(sw,rtr)!;trunk.At(sw.Id).TaggedVlans=[10,20];
    RCli(b,rtr,"enable","configure terminal","interface Gi0/0.10","encapsulation dot1q 10","ip address 192.168.1.1 255.255.255.0","interface Gi0/0.20","encapsulation dot1q 20","ip address 192.168.2.1 255.255.255.0","end");
    T(Dup(AddressPlan.Build(b)).Length==0);

    // 3. Static addresses inside a DHCP pool.
    var c=Lab(out sw);
    var srv=Host(c,sw,DeviceKind.Server,"SRV10","192.168.1.5",10);
    new WindowsServices(c).AddScope(srv,"192.168.1.100","192.168.1.150",24,"192.168.1.1","");
    var stat=Host(c,sw,DeviceKind.Computer,"STATIC10","192.168.1.120",10);
    var lease=Host(c,sw,DeviceKind.Computer,"LEASE10","",10);
    T(new LabShell(c).Run(lease,"ipconfig /renew")=="DHCP lease: 192.168.1.100");
    // The same numbers in isolated VLAN 20, which SRV10 cannot serve: neither a pool conflict nor a duplicate.
    var other=Host(c,sw,DeviceKind.Computer,"STATIC20","192.168.1.120",20);
    var pools=Pool(AddressPlan.Build(c));
    T(pools.SequenceEqual(new[]{"STATIC10 Ethernet: 192.168.1.120 is inside SRV10's DHCP pool but is not recorded as its lease. Check for a static-address conflict."}),string.Join("\n",pools));
    T(Dup(AddressPlan.Build(c)).Length==0);
    // Relayed: a router in VLAN 20 with a helper to SRV10 and a VLAN 20 scope makes that pool apply there too.
    rtr=c.Add(DeviceKind.Router,0,-100);
    trunk=c.Connect(sw,rtr)!;trunk.At(sw.Id).TaggedVlans=[10,20];
    RCli(c,rtr,"enable","configure terminal","interface Gi0/0.10","encapsulation dot1q 10","ip address 192.168.1.1 255.255.255.0","end");
    other.Network.IPv4="192.168.2.120";other.Network.Gateway4="192.168.2.1";
    new WindowsServices(c).AddScope(srv,"192.168.2.100","192.168.2.150",24,"192.168.2.1","");
    T(Pool(AddressPlan.Build(c)).Length==1);
    RCli(c,rtr,"enable","configure terminal","interface Gi0/0.20","encapsulation dot1q 20","ip address 192.168.2.1 255.255.255.0","ip helper-address 192.168.1.5","end");
    pools=Pool(AddressPlan.Build(c));
    T(pools.Length==2&&pools.Any(p=>p.StartsWith("STATIC20 Ethernet: 192.168.2.120 is inside SRV10's DHCP pool")),string.Join("\n",pools));
    // Unconnected devices keep the conservative warning: nothing shows they are isolated.
    var plan=Lab(out sw);
    var s2=plan.Add(DeviceKind.Server,0,0);s2.Network.IPv4="10.9.0.10";
    new WindowsServices(plan).AddScope(s2,"10.9.0.100","10.9.0.115",24,"10.9.0.1","");
    var p2=plan.Add(DeviceKind.Computer,20,0);p2.Network.IPv4="10.9.0.110";p2.Name="PLAN";
    T(Pool(AddressPlan.Build(plan)).Length==1);
}

static void AddressPlanInventory()
{
    var lab=new LabState();
    var srv=lab.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.9.0.10";
    var pc=lab.Add(DeviceKind.Computer,20,0);pc.Network.IPv4="10.9.0.110";pc.Network.Gateway4="10.9.1.1";
    var leased=lab.Add(DeviceKind.Computer,30,0);leased.Network.IPv4="10.9.0.111";
    var overlapping=lab.Add(DeviceKind.Computer,40,0);overlapping.Network.IPv4="10.9.0.120";overlapping.Network.Prefix4=25;
    var ptp=lab.Add(DeviceKind.Computer,50,0);ptp.Network.IPv4="10.12.0.0";ptp.Network.Prefix4=31;
    var host=lab.Add(DeviceKind.Computer,60,0);host.Network.IPv4="10.12.0.9";host.Network.Prefix4=32;
    var services=new WindowsServices(lab);
    services.AddScope(srv,"10.9.0.100","10.9.0.115",24,"10.9.0.1","");
    srv.Server.Scope!.Leases[leased.Id]=leased.Network.IPv4;
    var before=Persistence.Encode(lab);var revision=lab.Revision;
    var result=AddressPlan.Build(lab);
    var local=result.Subnets.Single(x=>x.Network=="10.9.0.0/24");
    Eq("255.255.255.0",local.Mask);Eq("10.9.0.1–10.9.0.254",local.UsableRange);
    T(result.Warnings.Any(w=>w.Contains("Overlapping")));
    T(result.Warnings.Any(w=>w.Contains($" {pc.Network.IPv4} is inside ")));
    T(!result.Warnings.Any(w=>w.Contains($" {leased.Network.IPv4} is inside ")));
    T(result.Warnings.Any(w=>w.Contains("gateway 10.9.1.1")));
    Eq("10.12.0.0–10.12.0.1",result.Subnets.Single(x=>x.Network=="10.12.0.0/31").UsableRange);
    Eq("10.12.0.9",result.Subnets.Single(x=>x.Network=="10.12.0.9/32").UsableRange);
    T(local.DeviceIds.Contains(srv.Id)&&local.DeviceIds.Contains(pc.Id)&&local.DeviceIds.Contains(leased.Id)&&!local.DeviceIds.Contains(ptp.Id));
    Eq(local.DeviceIds.Count,local.DeviceIds.Distinct().Count());
    Eq(before,Persistence.Encode(lab));Eq(revision,lab.Revision);
}

static void CanvasShortcutGating()
{
    Eq(CanvasCommand.Select,CanvasShortcuts.Resolve("V",true,false));
    Eq(CanvasCommand.ConnectCable,CanvasShortcuts.Resolve("C",true,false));
    Eq(CanvasCommand.AddressPlan,CanvasShortcuts.Resolve("A",true,false));
    Eq(CanvasCommand.DeleteSelection,CanvasShortcuts.Resolve("Delete",true,false));
    Eq(CanvasCommand.Cancel,CanvasShortcuts.Resolve("Escape",true,false));
    foreach(var key in new[]{"V","C","A","Delete","Escape"})
    {
        // Typing in the Inspector or console: the canvas does not have focus.
        Eq(CanvasCommand.None,CanvasShortcuts.Resolve(key,false,false));
        // Ctrl+C, Ctrl+A and friends belong to text fields and menus.
        Eq(CanvasCommand.None,CanvasShortcuts.Resolve(key,true,true));
    }
    Eq(CanvasCommand.None,CanvasShortcuts.Resolve("Back",true,false));
    Eq(CanvasCommand.None,CanvasShortcuts.Resolve("v",true,false));
}

static void GradeReportSummary()
{
    var free=GradeReport.Of(new LabState());
    T(!free.HasGrade);Eq("Free build has no grade. Open a practice lab.",free.PaneText);Eq("Nothing to grade",free.Headline);
    var lab=Exercises.Create(Exercises.Routing);
    var revision=lab.Revision;var before=Persistence.Encode(lab);
    var items=Exercises.Grade(lab);
    var report=GradeReport.Of(lab);
    // The pane text is byte-for-byte what MainWindow.GradeClick printed before the redesign.
    Eq($"{items.Count(x=>x.Pass)} / {items.Count} objectives met\n"+string.Join("\n",items.Select(x=>$"{(x.Pass?"PASS":"TODO")}  {x.Label}")),report.PaneText);
    Eq($"{report.Passed}/{report.Total}",report.Score);
    Eq(report.Passed==report.Total?"Passed":"Not passed yet",report.Headline);
    var pass=new GradeReport([new("a",true),new("b",true)]);
    T(pass.AllPassed);Eq("Passed",pass.Headline);Eq("2/2",pass.Score);
    var partial=new GradeReport([new("a",true),new("b",false)]);
    T(!partial.AllPassed);Eq("Not passed yet",partial.Headline);T(partial.PaneText.EndsWith("TODO  b",StringComparison.Ordinal));
    Eq(before,Persistence.Encode(lab));Eq(revision,lab.Revision);
}

static void DhcpLegacyGateway()
{
    foreach(var gateway in new[]{"10.9.0.0","10.9.0.255"})
    {
        // Schema-1 fixture: pre-relay saves used only Server.Scope and allowed either subnet endpoint as gateway.
        var old=new LabState();var srv=old.Add(DeviceKind.Server,0,0);var pc=old.Add(DeviceKind.Computer,10,0);
        old.Connect(srv,pc);srv.Network.IPv4="10.9.0.10";
        srv.Server.Scope=new() {Start="10.9.0.100",End="10.9.0.110",Gateway=gateway};
        var fixture=Persistence.Encode(old);
        T(!fixture.Contains("AdditionalScopes",StringComparison.Ordinal));
        var lab=Persistence.Decode(fixture);var server=lab.Get(srv.Id);var client=lab.Get(pc.Id);
        var services=new WindowsServices(lab);
        Eq(gateway,server.Server.Scope!.Gateway);
        Eq("10.9.0.100",services.Renew(client));Eq(gateway,client.Network.Gateway4);
        Eq(gateway,Persistence.Decode(Persistence.Encode(lab)).Get(srv.Id).Server.Scope!.Gateway);
        Reject(()=>services.EditScope(server,server.Server.Scope!,"10.9.0.100","10.9.0.110",24,gateway,""));
        Eq(gateway,server.Server.Scope!.Gateway);
        services.EditScope(server,server.Server.Scope!,"10.9.0.100","10.9.0.110",24,"10.9.0.1","");
        Eq("10.9.0.1",server.Server.Scope!.Gateway);
    }
}

static void DhcpScopeEdits()
{
    var lab=new LabState();var server=lab.Add(DeviceKind.Server,0,0);var pc=lab.Add(DeviceKind.Computer,10,0);
    server.Network.IPv4="10.9.0.10";
    var services=new WindowsServices(lab);
    services.AddScope(server,"10.9.0.100","10.9.0.110",24,"10.9.0.1","");
    services.AddScope(server,"10.9.1.100","10.9.1.110",24,"10.9.1.1","");
    var original=server.Server.AdditionalScopes!.Single();var local=server.Server.Scope;
    services.ReserveAddress(server,pc,"10.9.1.105");
    Reject(()=>services.AddScope(server,"10.9.1.100","10.9.1.110",24,"10.9.1.1",""));
    Reject(()=>services.EditScope(server,original,"10.9.0.100","10.9.0.110",24,"10.9.0.1",""));
    T(ReferenceEquals(original,server.Server.AdditionalScopes!.Single()));
    services.EditScope(server,original,"10.9.1.100","10.9.1.110",25,"10.9.1.1","");
    var narrowed=server.Server.AdditionalScopes!.Single();
    Eq(25,narrowed.Prefix);Eq("10.9.1.105",narrowed.Reservations![pc.Id]);
    Reject(()=>services.EditScope(server,original,"10.9.2.100","10.9.2.110",24,"10.9.2.1",""));
    services.EditScope(server,narrowed,"10.9.2.100","10.9.2.110",24,"10.9.2.1","");
    Eq("10.9.2.100",server.Server.AdditionalScopes!.Single().Start);
    T(server.Server.AdditionalScopes!.Single().Reservations is null);
    T(ReferenceEquals(local,server.Server.Scope));
    Eq(2,Persistence.Decode(Persistence.Encode(lab)).Get(server.Id).Server.DhcpScopes.Count());
}

static void DhcpRelayFirewall()
{
    var lab=new LabState();
    var client=lab.Add(DeviceKind.Computer,0,0);var router=lab.Add(DeviceKind.Router,10,0);
    var edge=lab.Add(DeviceKind.Firewall,20,0);var server=lab.Add(DeviceKind.Server,30,0);
    var inside=lab.Connect(client,router);var transit=lab.Connect(router,edge);var outside=lab.Connect(edge,server);
    inside.At(router.Id).Network=new(){IPv4="10.6.10.1",DhcpHelper="10.6.30.10"};
    transit.At(router.Id).Network.IPv4="10.6.99.1";
    transit.At(edge.Id).Network.IPv4="10.6.99.2";
    outside.At(edge.Id).Network.IPv4="10.6.30.1";
    server.Network.IPv4="10.6.30.10";server.Network.Gateway4="10.6.30.1";
    router.Routes.Add(new("10.6.30.0/24","10.6.99.2"));
    edge.Routes.Add(new("10.6.10.0/24","10.6.99.1"));
    var svc=new WindowsServices(lab);
    svc.SetScope(server,"10.6.10.100","10.6.10.120",24,"10.6.10.1","");
    string Run()=>new LabShell(lab).Run(client,"ipconfig /renew");
    T(Run().Contains("blocked Dhcp",StringComparison.Ordinal));
    Eq("",client.Network.IPv4);
    edge.Rules.Add(new("10.6.10.1/32","10.6.30.10/32",Traffic.Dhcp,true));
    T(Run().Contains("DHCP reply failed",StringComparison.Ordinal));
    Eq(0,server.Server.DhcpScopes.Single().Leases.Count);
    edge.Rules.Add(new("10.6.30.10/32","10.6.10.1/32",Traffic.Dhcp,true));
    T(Run().StartsWith("DHCP lease: 10.6.10.100",StringComparison.Ordinal));
}

// --- Rapid Spanning Tree (#36) ---
static (LabState l,Device pc,Device srv,Device s1,Device s2,Device s3,Link l12,Link l13,Link l23) RstpTriangleLab()
{
    // SW01 -- SW02 -- SW03 -- SW01 triangle; PC01 on SW02, SRV01 on SW03, all in VLAN 1.
    var l=new LabState();
    var pc=l.Add(DeviceKind.Computer,0,0);pc.Network.IPv4="10.36.0.10";
    var srv=l.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.36.0.20";
    var s1=l.Add(DeviceKind.Switch,0,0);var s2=l.Add(DeviceKind.Switch,0,0);var s3=l.Add(DeviceKind.Switch,0,0);
    var l12=l.Connect(s1,s2);var l13=l.Connect(s1,s3);var l23=l.Connect(s2,s3);
    l.Connect(s2,pc);l.Connect(s3,srv);
    return(l,pc,srv,s1,s2,s3,l12,l13,l23);
}
static SpanningTree.PortStatus StpPort(LabState l,Device sw,Link cable)=>
    new SpanningTree(l).Bridge(sw)!.Ports.Single(p=>p.Cable==cable);
static string PingPath(LabState l,Device from,Device to)
{
    var ping=new NetworkEngine(l).Send(from,to.Network.IPv4);
    T(ping.Success,ping.Message);
    return string.Join(" | ",ping.Trace);
}
static void RstpTriangle()
{
    var(l,pc,srv,s1,s2,s3,l12,l13,l23)=RstpTriangleLab();
    s1.BridgePriority=4096;
    var tree=new SpanningTree(l);
    var root=tree.Bridge(s1)!;T(root.IsRoot);Eq(0,root.RootCost);T(root.Ports.All(p=>p.Role==StpRole.Designated&&p.Forwarding));
    Eq(StpRole.Root,StpPort(l,s2,l12).Role);Eq(StpRole.Root,StpPort(l,s3,l13).Role);
    Eq(20000,tree.Bridge(s2)!.RootCost);Eq(20000,tree.Bridge(s3)!.RootCost);
    // Equal cost on SW02-SW03: the lower bridge ID keeps the designated port, the other end blocks as alternate.
    var(low,high)=SpanningTree.Identity(s2).CompareTo(SpanningTree.Identity(s3))<0?(s2,s3):(s3,s2);
    Eq(StpRole.Designated,StpPort(l,low,l23).Role);
    var blocked=StpPort(l,high,l23);Eq(StpRole.Alternate,blocked.Role);Eq(StpState.Discarding,blocked.State);
    // Endpoint ports are edge designated ports and forward.
    T(tree.Bridge(s2)!.Ports.Single(p=>p.Edge).Forwarding);
    // Frames follow the tree through the root, not the blocked direct link.
    T(PingPath(l,pc,srv).Contains("SW02 [VLAN 1] → SW01 [VLAN 1] → SW03 [VLAN 1] → SRV01"),PingPath(l,pc,srv));
    // Link failure: SW03 loses its root port and the alternate path takes over immediately.
    l13.Enabled=false;
    Eq(StpRole.Root,StpPort(l,s3,l23).Role);Eq(StpRole.Designated,StpPort(l,s2,l23).Role);Eq(StpRole.Disabled,StpPort(l,s3,l13).Role);
    Eq(40000,new SpanningTree(l).Bridge(s3)!.RootCost);
    T(PingPath(l,pc,srv).Contains("SW02 [VLAN 1] → SW03 [VLAN 1] → SRV01"));
    // Recovery restores the original tree; a powered-off root hands the role to the next-best bridge.
    l13.Enabled=true;Eq(StpRole.Alternate,StpPort(l,high,l23).Role);
    s1.Online=false;
    var next=new SpanningTree(l);T(next.Bridge(low)!.IsRoot);Eq(StpRole.Root,StpPort(l,high,l23).Role);
    T(next.Bridge(s1) is null);
    T(PingPath(l,pc,srv).Contains("SW02 [VLAN 1] → SW03 [VLAN 1]"));
    s1.Online=true;
    // The CLI view reads the same tree.
    var cli=new SwitchConsole(l,high);var shown=cli.Execute("show spanning-tree");T(shown.Succeeded,shown.Text);
    T(shown.Text.StartsWith("Spanning tree enabled protocol rstp"),shown.Text);
    T(shown.Text.Contains("Root ID    Priority    4096"),shown.Text);
    T(shown.Text.Contains("(SW01 is root)"),shown.Text);
    var alias=StpPort(l,high,l23).Alias;
    T(shown.Text.Contains($"{alias,-12}Altn BLK 20000     128.{StpPort(l,high,l23).Id.Number}"),shown.Text);
    T(shown.Text.Contains("P2p Edge"),shown.Text);
    var rootView=new SwitchConsole(l,s1).Execute("show spanning-tree").Text;
    T(rootView.Contains("This bridge is the root"),rootView);T(!rootView.Contains("BLK"),rootView);
    // An administratively down port is disabled, not blocking.
    l12.At(s1.Id).Enabled=false;
    T(new SwitchConsole(l,s1).Execute("show spanning-tree").Text.Contains("Disb DIS"));
    l12.At(s1.Id).Enabled=true;
}
static void RstpPriorityAndCost()
{
    var(l,pc,srv,s1,s2,s3,l12,l13,l23)=RstpTriangleLab();
    s1.BridgePriority=4096;
    var cli=new SwitchConsole(l,s3);
    void Run(SwitchConsole c,string command){var r=c.Execute(command);T(r.Succeeded,$"{command}: {r.Text}");}
    Run(cli,"enable");Run(cli,"configure terminal");
    var revision=l.Revision;
    Run(cli,"spanning-tree priority 0");T(l.Revision>revision);Eq(0,s3.BridgePriority);
    T(new SpanningTree(l).Bridge(s3)!.IsRoot);
    Eq(StpRole.Root,StpPort(l,s1,l13).Role);Eq(StpRole.Root,StpPort(l,s2,l23).Role);
    // SW01 (4096) beats SW02 (32768) on their shared link, so SW02's end blocks.
    Eq(StpRole.Designated,StpPort(l,s1,l12).Role);Eq(StpRole.Alternate,StpPort(l,s2,l12).Role);
    T(PingPath(l,pc,srv).Contains("SW02 [VLAN 1] → SW03 [VLAN 1] → SRV01"));
    Run(cli,"no spanning-tree priority");T(s3.BridgePriority is null);T(new SpanningTree(l).Bridge(s1)!.IsRoot);
    // Port cost: make SW02's direct uplink to the root expensive; it now reaches SW01 through SW03.
    var c2=new SwitchConsole(l,s2);Run(c2,"enable");Run(c2,"configure terminal");
    var uplink=StpPort(l,s2,l12).Alias;
    Run(c2,$"interface {uplink}");Run(c2,"spanning-tree cost 100000");Eq(100000,l12.At(s2.Id).StpCost);
    Eq(StpRole.Root,StpPort(l,s2,l23).Role);Eq(40000,new SpanningTree(l).Bridge(s2)!.RootCost);
    Eq(StpRole.Alternate,StpPort(l,s2,l12).Role);
    T(PingPath(l,pc,srv).Contains("SW02 [VLAN 1] → SW03 [VLAN 1] → SRV01"));
    Run(c2,"spanning-tree port-priority 64");Eq(64,l12.At(s2.Id).StpPriority);
    var shown=new SwitchConsole(l,s2).Execute("show spanning-tree").Text;
    T(shown.Contains($"{uplink,-12}Altn BLK 100000    64."),shown);
    Run(c2,"no spanning-tree cost");Run(c2,"no spanning-tree port-priority");
    T(l12.At(s2.Id).StpCost is null&&l12.At(s2.Id).StpPriority is null);
    Eq(StpRole.Root,StpPort(l,s2,l12).Role);
    // Repeating the current value does not log a change.
    revision=l.Revision;Run(c2,"no spanning-tree cost");Eq(revision,l.Revision);
    // Common spanning tree: a blocked trunk blocks every VLAN, so a VLAN missing from the forwarding trunks is cut off.
    foreach(var link in new[]{l12,l13,l23}){link.PortA.TaggedVlans=[10];link.PortB.TaggedVlans=[10];}
    l23.PortA.TaggedVlans=[10,20];l23.PortB.TaggedVlans=[10,20];
    pc.Network.IPv4="10.36.20.10";srv.Network.IPv4="10.36.20.20";
    l.Links.Single(x=>x.Has(pc.Id)).At(s2.Id).AccessVlan=20;l.Links.Single(x=>x.Has(srv.Id)).At(s3.Id).AccessVlan=20;
    T(!new NetworkEngine(l).Send(pc,srv.Network.IPv4).Success,"VLAN 20 rides only the blocked SW02-SW03 trunk");
    l13.Enabled=false;
    T(new NetworkEngine(l).Send(pc,srv.Network.IPv4).Success,"failover unblocks the only trunk that carries VLAN 20");
}
static void RstpMesh()
{
    // A fresh 5-switch full mesh: 10 inter-switch links, so exactly 10-(5-1)=6 must block, and the forwarding
    // links must still connect every switch. Endpoints on opposite corners stay reachable as links fail.
    var l=new LabState();
    var sw=Enumerable.Range(0,5).Select(_=>l.Add(DeviceKind.Switch,0,0)).ToArray();
    for(var i=0;i<sw.Length;i++)for(var j=i+1;j<sw.Length;j++)l.Connect(sw[i],sw[j]);
    var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.36.1.10";l.Connect(sw[0],a);
    var b=l.Add(DeviceKind.Server,0,0);b.Network.IPv4="10.36.1.20";l.Connect(sw[4],b);
    void CheckTree()
    {
        var tree=new SpanningTree(l);
        var up=l.Links.Where(x=>sw.Any(s=>s.Id==x.A)&&sw.Any(s=>s.Id==x.B)&&x.Enabled).ToArray();
        var forwarding=up.Where(x=>tree.Forwards(l.Get(x.A),x)&&tree.Forwards(l.Get(x.B),x)).ToArray();
        Eq(sw.Length-1,forwarding.Length);
        // Every link has at most one discarding end, and every non-root switch has exactly one root port.
        T(up.All(x=>tree.Forwards(l.Get(x.A),x)||tree.Forwards(l.Get(x.B),x)));
        Eq(1,sw.Count(s=>tree.Bridge(s)!.IsRoot));
        T(sw.Where(s=>!tree.Bridge(s)!.IsRoot).All(s=>tree.Bridge(s)!.Ports.Count(p=>p.Role==StpRole.Root)==1));
        var reached=new HashSet<Guid>{sw[0].Id};
        for(var grew=true;grew;)
        {
            grew=false;
            foreach(var x in forwarding)
                if(reached.Contains(x.A)^reached.Contains(x.B)){reached.Add(x.A);reached.Add(x.B);grew=true;}
        }
        Eq(sw.Length,reached.Count);
        T(new NetworkEngine(l).Send(a,b.Network.IPv4).Success);
        // Determinism: recomputing gives the same roles.
        var again=new SpanningTree(l);
        T(sw.All(s=>tree.Bridge(s)!.Ports.Select(p=>p.Role).SequenceEqual(again.Bridge(s)!.Ports.Select(p=>p.Role))));
    }
    CheckTree();
    // Fail a forwarding inter-switch link three times; each time a blocked link must take over.
    for(var round=0;round<3;round++)
    {
        var tree=new SpanningTree(l);
        var victim=l.Links.First(x=>x.Enabled&&sw.Any(s=>s.Id==x.A)&&sw.Any(s=>s.Id==x.B)&&tree.Forwards(l.Get(x.A),x)&&tree.Forwards(l.Get(x.B),x));
        victim.Enabled=false;
        var remaining=l.Links.Count(x=>x.Enabled&&sw.Any(s=>s.Id==x.A)&&sw.Any(s=>s.Id==x.B));
        var stillUp=new SpanningTree(l);
        var fwd=l.Links.Count(x=>x.Enabled&&sw.Any(s=>s.Id==x.A)&&sw.Any(s=>s.Id==x.B)&&stillUp.Forwards(l.Get(x.A),x)&&stillUp.Forwards(l.Get(x.B),x));
        Eq(sw.Length-1,fwd);T(remaining>=sw.Length-1);
        T(new NetworkEngine(l).Send(a,b.Network.IPv4).Success,$"round {round}");
    }
}
static void RstpLongPathCost()
{
    // Eleven maximum-cost hops add up to 2.2 billion, past int.MaxValue. A wrapped (negative) total would make the
    // long route look cheapest, so the root path cost must stay exact.
    const int max=SpanningTree.MaxPortCost;
    var l=new LabState();
    var sw=Enumerable.Range(0,12).Select(_=>l.Add(DeviceKind.Switch,0,0)).ToArray();
    sw[0].BridgePriority=0;
    void MaxCost(Link link){link.PortA.StpCost=max;link.PortB.StpCost=max;}
    var chain=Enumerable.Range(1,11).Select(i=>l.Connect(sw[i-1],sw[i])).ToArray();
    foreach(var link in chain)MaxCost(link);
    Eq(11L*max,new SpanningTree(l).Bridge(sw[11])!.RootCost);
    Eq(10L*max,new SpanningTree(l).Bridge(sw[10])!.RootCost);
    // A direct maximum-cost cable to the root is one hop and must win over the 11-hop chain.
    var direct=l.Connect(sw[0],sw[11]);MaxCost(direct);
    var tree=new SpanningTree(l);
    Eq(StpRole.Root,StpPort(l,sw[11],direct).Role);Eq((long)max,tree.Bridge(sw[11])!.RootCost);
    Eq(StpRole.Designated,StpPort(l,sw[11],chain[10]).Role);
    // The 12-switch ring now splits evenly: the far switch is 6 hops away either way, and exactly one ring link blocks.
    Eq(5L*max,tree.Bridge(sw[5])!.RootCost);Eq(5L*max,tree.Bridge(sw[7])!.RootCost);Eq(6L*max,tree.Bridge(sw[6])!.RootCost);
    var ring=chain.Append(direct).ToArray();
    Eq(1,ring.Count(x=>!tree.Forwards(l.Get(x.A),x)||!tree.Forwards(l.Get(x.B),x)));
    T(ring.All(x=>tree.Forwards(l.Get(x.A),x)||tree.Forwards(l.Get(x.B),x)));
}
static void RstpPersistence()
{
    var(l,pc,srv,s1,s2,s3,l12,l13,l23)=RstpTriangleLab();
    var cli=new SwitchConsole(l,s2);
    void Run(string command){var r=cli.Execute(command);T(r.Succeeded,$"{command}: {r.Text}");}
    Run("enable");Run("configure terminal");Run("spanning-tree priority 8192");
    var uplink=StpPort(l,s2,l12).Alias;
    Run($"interface {uplink}");Run("spanning-tree cost 5000");Run("spanning-tree port-priority 32");Run("end");
    var running=cli.Execute("show running-config").Text;
    T(running.Contains("hostname SW02\n!\nspanning-tree priority 8192\n!"),running);
    T(running.Contains(" spanning-tree cost 5000\n spanning-tree port-priority 32\n"),running);
    Run("copy running-config startup-config");
    var startup=cli.Execute("show startup-config").Text;
    T(startup.Contains("spanning-tree priority 8192"),startup);T(startup.Contains(" spanning-tree cost 5000"),startup);
    // Save and reopen: the settings and the resulting tree are identical.
    var text=Persistence.Encode(l);
    T(text.Contains("\"BridgePriority\": 8192")&&text.Contains("\"StpCost\": 5000")&&text.Contains("\"StpPriority\": 32"));
    var copy=Persistence.Decode(text);
    Eq(8192,copy.Get(s2.Id).BridgePriority);Eq(5000,copy.Links.Single(x=>x.Id==l12.Id).At(s2.Id).StpCost);
    var before=new SpanningTree(l);var after=new SpanningTree(copy);
    foreach(var s in new[]{s1,s2,s3})
        T(before.Bridge(s)!.Ports.Select(p=>(p.Alias,p.Role,p.Cost,p.Id)).SequenceEqual(after.Bridge(copy.Get(s.Id))!.Ports.Select(p=>(p.Alias,p.Role,p.Cost,p.Id))));
    Eq(8192,Persistence.Decode(Persistence.Encode(copy)).Get(s2.Id).StartupConfig!.BridgePriority);
    // Reload restores the snapshot after unsaved edits.
    Run("configure terminal");Run("no spanning-tree priority");Run($"interface {uplink}");Run("no spanning-tree cost");Run("end");
    T(s2.BridgePriority is null&&l12.At(s2.Id).StpCost is null);
    Run("reload confirm");
    Eq(8192,s2.BridgePriority);Eq(5000,l12.At(s2.Id).StpCost);Eq(32,l12.At(s2.Id).StpPriority);
    // Labs without spanning-tree settings save exactly as before.
    var(plain,_,_,_,_,_,_,_,_)=RstpTriangleLab();
    var plainText=Persistence.Encode(plain);T(!plainText.Contains("BridgePriority")&&!plainText.Contains("Stp"));
    // CLI rejects bad values and leaves the lab unchanged.
    var c3=new SwitchConsole(l,s3);T(c3.Execute("enable").Succeeded);T(c3.Execute("configure terminal").Succeeded);
    var saved=Persistence.Encode(l);var revision=l.Revision;
    foreach(var bad in new[]{"spanning-tree priority 100","spanning-tree priority 65536","spanning-tree priority -4096","spanning-tree priority x",
        "spanning-tree cost 10"})
        T(!c3.Execute(bad).Succeeded,bad);
    T(c3.Execute($"interface {StpPort(l,s3,l13).Alias}").Succeeded);
    foreach(var bad in new[]{"spanning-tree cost 0","spanning-tree cost 200000001","spanning-tree cost 99999999999","spanning-tree port-priority 15",
        "spanning-tree port-priority 256","spanning-tree priority 4096"})
        T(!c3.Execute(bad).Succeeded,bad);
    Eq(saved,Persistence.Encode(l));Eq(revision,l.Revision);
    // Imports: out-of-range or misplaced spanning-tree values are rejected.
    static string Edit(string json,Action<System.Text.Json.Nodes.JsonNode> change)
    {
        var node=System.Text.Json.Nodes.JsonNode.Parse(json)!;change(node);return node.ToJsonString();
    }
    var good=Persistence.Encode(plain);
    var swIndex=plain.Devices.FindIndex(d=>d.Kind==DeviceKind.Switch);
    var pcIndex=plain.Devices.FindIndex(d=>d.Kind==DeviceKind.Computer);
    var pcLink=plain.Links.FindIndex(x=>x.Has(plain.Devices[pcIndex].Id));
    var pcSide=plain.Links[pcLink].A==plain.Devices[pcIndex].Id?"PortA":"PortB";
    T(Persistence.Decode(Edit(good,n=>n["Devices"]![swIndex]!["BridgePriority"]=4096)).Devices[swIndex].BridgePriority==4096);
    foreach(var bad in new[]{
        Edit(good,n=>n["Devices"]![swIndex]!["BridgePriority"]=100),
        Edit(good,n=>n["Devices"]![swIndex]!["BridgePriority"]=65536),
        Edit(good,n=>n["Devices"]![swIndex]!["BridgePriority"]=-4096),
        Edit(good,n=>n["Devices"]![pcIndex]!["BridgePriority"]=4096),
        Edit(good,n=>n["Links"]![0]!["PortA"]!["StpCost"]=0),
        Edit(good,n=>n["Links"]![0]!["PortA"]!["StpCost"]=200000001),
        Edit(good,n=>n["Links"]![0]!["PortA"]!["StpPriority"]=8),
        Edit(good,n=>n["Links"]![0]!["PortA"]!["StpPriority"]=256),
        Edit(good,n=>n["Links"]![0]!["PortA"]!["StpCost"]="20000"),
        Edit(good,n=>n["Links"]![pcLink]![pcSide]!["StpCost"]=20000),
        Edit(good,n=>n["Links"]![pcLink]![pcSide]!["StpPriority"]=128)})
        Reject(()=>Persistence.Decode(bad));
    // A saved startup-config with an invalid or misplaced spanning-tree value is rejected too.
    var withStartup=Persistence.Encode(l);
    var s2Index=l.Devices.IndexOf(s2);
    Reject(()=>Persistence.Decode(Edit(withStartup,n=>n["Devices"]![s2Index]!["StartupConfig"]!["BridgePriority"]=1)));
    Reject(()=>Persistence.Decode(Edit(withStartup,n=>n["Devices"]![s2Index]!["StartupConfig"]!["Ports"]![0]!["StpCost"]=0)));
    Reject(()=>Persistence.Decode(Edit(withStartup,n=>n["Devices"]![s2Index]!["StartupConfig"]!["Ports"]![0]!["StpPriority"]=17)));
    var router=l.Add(DeviceKind.Router,0,0);l.Connect(router,s1);
    var rc=new RouterConsole(l,router);T(rc.Execute("enable").Succeeded);T(rc.Execute("copy running-config startup-config").Succeeded);
    var routerJson=Persistence.Encode(l);var rIndex=l.Devices.IndexOf(router);
    Reject(()=>Persistence.Decode(Edit(routerJson,n=>n["Devices"]![rIndex]!["StartupConfig"]!["BridgePriority"]=4096)));
    Reject(()=>Persistence.Decode(Edit(routerJson,n=>n["Devices"]![rIndex]!["StartupConfig"]!["Ports"]![0]!["StpCost"]=20000)));
}

// --- LACP/EtherChannel (#40) ---
static (LabState l,Device s1,Device s2,Device[] pcs,Device srv,Link m1,Link m2) LacpLab()
{
    // SW01 and SW02 share two parallel cables (Gi1/0/1 and Gi1/0/2 on each switch). Four PCs on SW01, SRV01 on SW02, all VLAN 1.
    var l=new LabState();
    var s1=l.Add(DeviceKind.Switch,0,0);var s2=l.Add(DeviceKind.Switch,0,0);
    var m1=l.Connect(s1,s2);var m2=l.Connect(s1,s2);
    var pcs=Enumerable.Range(1,4).Select(i=>{var pc=l.Add(DeviceKind.Computer,0,0);pc.Network.IPv4=$"10.40.0.{10+i}";l.Connect(pc,s1);return pc;}).ToArray();
    var srv=l.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.40.0.100";l.Connect(srv,s2);
    return(l,s1,s2,pcs,srv,m1,m2);
}
static string[] Cli(LabState l,Device sw,params string[] lines)
{
    var cli=new SwitchConsole(l,sw);
    return lines.Select(line=>{var r=cli.Execute(line);if(!r.Succeeded)throw new Exception($"{line}: {r.Text}");return r.Text;}).ToArray();
}
static void Bundle(LabState l,Device sw,string mode,params string[] ports)
{
    // A group keeps one mode, so ports leave it first and then rejoin with the new mode, as on a real switch.
    var cli=new SwitchConsole(l,sw);
    foreach(var line in new[]{"enable","configure terminal"})T(cli.Execute(line).Succeeded);
    foreach(var p in ports){T(cli.Execute($"interface {p}").Succeeded);cli.Execute("no channel-group");}
    foreach(var p in ports){T(cli.Execute($"interface {p}").Succeeded);var r=cli.Execute($"channel-group 1 mode {mode}");T(r.Succeeded,r.Text);}
}
static string Summary(LabState l,Device sw)=>Cli(l,sw,"show etherchannel summary")[0];
static string Detail(LabState l,Device sw)=>Cli(l,sw,"show etherchannel detail")[0];
/// <summary>The cable a ping's outbound frame used to reach <paramref name="sw"/>.</summary>
static Guid? Arrival(PacketResult r,Device sw)=>r.Steps.First(s=>s.DeviceId==sw.Id).CableId;
static void LacpBundle()
{
    var(l,s1,s2,pcs,srv,m1,m2)=LacpLab();
    var engine=new NetworkEngine(l);
    // Unbundled parallel cables form a loop that spanning tree breaks; nothing is a port-channel yet.
    T(engine.Send(pcs[0],srv.Network.IPv4).Success);
    T(Summary(l,s1).StartsWith("No port-channels",StringComparison.Ordinal));
    Bundle(l,s1,"active","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"passive","Gi1/0/1","Gi1/0/2");
    var summary=Summary(l,s1);
    T(summary.Contains("Po1(SU)")&&summary.Contains("LACP")&&summary.Contains("2 Gb/s")&&summary.Contains("Gi1/0/1(P) Gi1/0/2(P)"),summary);
    T(Detail(l,s2).Contains($"partner {s1.Name} Po1"),Detail(l,s2));
    var channel=new EtherChannel(l);
    foreach(var pc in pcs)
    {
        // Each sender stays on the member its MAC picks: the last MAC byte modulo the bundled members, in port order.
        var mac=AdapterMac.Of(engine.Interfaces(pc).Single());
        var expected=new[]{m1,m2}[Convert.ToByte(mac[^2..],16)%2];
        Eq(expected,channel.Egress(s1,m1,mac));Eq(expected,channel.Egress(s1,m2,mac));
        var first=engine.Send(pc,srv.Network.IPv4);var again=engine.Send(pc,srv.Network.IPv4);
        T(first.Success&&again.Success,first.Message);
        Eq<Guid?>(expected.Id,Arrival(first,s2));Eq<Guid?>(expected.Id,Arrival(again,s2));
        T(first.Steps.Any(s=>s.DeviceId==s2.Id&&s.Description.Contains("Po1")));
    }
    // Losing one member halves capacity; every sender moves to the survivor and keeps working.
    m1.Enabled=false;
    summary=Summary(l,s1);
    T(summary.Contains("Po1(SU)")&&summary.Contains("1 Gb/s")&&summary.Contains("Gi1/0/1(D) Gi1/0/2(P)"),summary);
    foreach(var pc in pcs){var r=engine.Send(pc,srv.Network.IPv4);T(r.Success,r.Message);Eq<Guid?>(m2.Id,Arrival(r,s2));}
    // A member shut down at the far end counts as down too.
    m1.Enabled=true;Cli(l,s2,"enable","configure terminal","interface Gi1/0/2","shutdown","end");
    T(Summary(l,s1).Contains("Gi1/0/1(P) Gi1/0/2(D)"));
    foreach(var pc in pcs)Eq<Guid?>(m1.Id,Arrival(engine.Send(pc,srv.Network.IPv4),s2));
    // With every member down the port-channel is down and nothing crosses it.
    m1.Enabled=false;
    summary=Summary(l,s1);T(summary.Contains("Po1(SD)")&&summary.Contains("0 Gb/s"),summary);
    T(!engine.Send(pcs[0],srv.Network.IPv4).Success);
    m1.Enabled=true;Cli(l,s2,"enable","configure terminal","interface Gi1/0/2","no shutdown","end");
    T(Summary(l,s1).Contains("Gi1/0/1(P) Gi1/0/2(P)"));
    T(pcs.All(pc=>engine.Send(pc,srv.Network.IPv4).Success));
    // A ninth cable between the same two switches is refused; other pairs still get only one cable.
    for(var i=2;i<EtherChannel.MaxMembers;i++)l.Connect(s1,s2);
    Reject(()=>l.Connect(s1,s2));Reject(()=>l.Connect(pcs[0],s1));
}
static void LacpMismatch()
{
    var(l,s1,s2,pcs,srv,m1,m2)=LacpLab();
    var engine=new NetworkEngine(l);
    bool Ping()=>engine.Send(pcs[0],srv.Network.IPv4).Success;
    // Static "on" needs "on" at the far end: against LACP both members suspend and the only path is gone.
    Bundle(l,s1,"on","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"active","Gi1/0/1","Gi1/0/2");
    T(Summary(l,s1).Contains("Po1(SD)")&&Summary(l,s1).Contains("Gi1/0/1(s) Gi1/0/2(s)"));
    T(Detail(l,s1).Contains("mode mismatch: static on here, LACP active on"),Detail(l,s1));
    T(!Ping());
    // Two passive ends never start negotiation.
    Bundle(l,s1,"passive","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"passive","Gi1/0/1","Gi1/0/2");
    T(Detail(l,s2).Contains("both ends are LACP passive"));T(!Ping());
    // Static on at both ends bundles without LACP.
    Bundle(l,s1,"on","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"on","Gi1/0/1","Gi1/0/2");
    var summary=Summary(l,s1);T(summary.Contains("Po1(SU)")&&summary.Contains(" -  ")&&summary.Contains("2 Gb/s"),summary);T(Ping());
    // A member whose VLAN settings differ from the group's first member suspends; the rest keep forwarding.
    Bundle(l,s1,"active","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"active","Gi1/0/1","Gi1/0/2");
    var reply=Cli(l,s1,"enable","configure terminal","interface Gi1/0/2","switchport access vlan 10","end");
    T(Detail(l,s1).Contains("Gi1/0/2  suspended: VLAN settings differ from Gi1/0/1"),Detail(l,s1));
    T(Detail(l,s2).Contains($"suspended: {s1.Name}'s VLAN settings differ from its other members"),Detail(l,s2));
    T(Summary(l,s1).Contains("1 Gb/s"));
    foreach(var pc in pcs){var r=engine.Send(pc,srv.Network.IPv4);T(r.Success,r.Message);Eq<Guid?>(m1.Id,Arrival(r,s2));}
    // Losing the reference member must not promote the misconfigured one: Gi1/0/2 stays suspended and Po1 goes down.
    m1.Enabled=false;
    T(Detail(l,s1).Contains("Gi1/0/2  suspended: VLAN settings differ from Gi1/0/1"),Detail(l,s1));
    T(Summary(l,s1).Contains("Po1(SD)")&&Summary(l,s1).Contains("Gi1/0/1(D) Gi1/0/2(s)"),Summary(l,s1));
    T(!Ping());
    m1.Enabled=true;T(Ping());
    // Configuring the port-channel interface changes every member at once, so the bundle is consistent again.
    Cli(l,s1,"enable","configure terminal","interface port-channel 1","switchport access vlan 1","switchport trunk allowed vlan 1,10","end");
    Cli(l,s2,"enable","configure terminal","interface Po1","switchport trunk allowed vlan 1,10","end");
    foreach(var sw in new[]{s1,s2})foreach(var m in new[]{m1,m2})Eq("1,10",string.Join(",",m.At(sw.Id).TaggedVlans));
    T(Summary(l,s1).Contains("Gi1/0/1(P) Gi1/0/2(P)"));
    var running=Cli(l,s1,"enable","show running-config")[1];
    T(running.Contains(" channel-group 1 mode active")&&running.Contains("interface Port-channel1")&&running.Contains($" description to {s2.Name}"),running);
    // Trunk add/remove through the port-channel stays all-or-nothing.
    Cli(l,s1,"enable","configure terminal","interface port-channel1","switchport trunk allowed vlan add 20","end");
    Eq("1,10,20",string.Join(",",m2.At(s1.Id).TaggedVlans));
    Cli(l,s1,"enable","configure terminal","interface port-channel1","switchport trunk allowed vlan remove 20","shutdown","end");
    T(!m1.At(s1.Id).Enabled&&!m2.At(s1.Id).Enabled&&Summary(l,s1).Contains("Po1(SD)"));
    Cli(l,s1,"enable","configure terminal","interface port-channel1","no shutdown","end");
    T(Ping());
    // A member that reaches a different switch than the bundle's partner suspends.
    var s3=l.Add(DeviceKind.Switch,0,0);var stray=l.Connect(s1,s3);
    var joined=Cli(l,s1,"enable","configure terminal","interface Gi1/0/7","channel-group 1 mode active");
    T(joined[3].Contains("Suspended") && joined[3].Contains($"{s3.Name}'s port is not in a channel group"),joined[3]);
    Bundle(l,s3,"active","Gi1/0/1");
    T(Detail(l,s1).Contains($"Gi1/0/7  suspended: connects to {s3.Name}, but Po1 pairs with {s2.Name}"),Detail(l,s1));
    T(Detail(l,s3).Contains($"pairs with another switch"),Detail(l,s3));
    T(Ping());
    // Losing every link to SW02 takes Po1 down; it must not re-pair with SW03 through the stray member.
    m1.Enabled=false;m2.Enabled=false;
    T(Detail(l,s1).Contains($"Gi1/0/7  suspended: connects to {s3.Name}, but Po1 pairs with {s2.Name}"),Detail(l,s1));
    T(Summary(l,s1).Contains("Po1(SD)"),Summary(l,s1));
    T(Detail(l,s3).Contains($"pairs with another switch"),Detail(l,s3));
    m1.Enabled=true;m2.Enabled=true;T(Ping());
    // A channel group facing a PC suspends, cutting that PC off.
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/3","channel-group 2 mode on","end");
    T(Detail(l,s1).Contains($"suspended: {pcs[0].Name} is not a switch"));
    T(!Ping());T(engine.Send(pcs[1],srv.Network.IPv4).Success);
    var left=Cli(l,s1,"enable","configure terminal","interface Gi1/0/3","no channel-group","end");
    T(left[3].Contains("left Port-channel2"));T(Ping());
}
static void LacpRejects()
{
    var(l,s1,s2,_,_,_,_)=LacpLab();
    Bundle(l,s1,"active","Gi1/0/1");
    var before=Persistence.Encode(l);
    var cli=new SwitchConsole(l,s1);
    foreach(var line in new[]{"enable","configure terminal"})T(cli.Execute(line).Succeeded);
    foreach(var bad in new[]{"interface po2","interface port-channel 0","interface port-channel 65","interface port-channelx"})
        T(!cli.Execute(bad).Succeeded,bad);
    T(cli.Execute("interface Gi1/0/2").Succeeded);
    foreach(var bad in new[]{"channel-group 0 mode active","channel-group 65 mode active","channel-group 1 mode desirable",
        "channel-group 1 mode passive","channel-group 1 mode on","no channel-group x"})
    {var r=cli.Execute(bad);T(!r.Succeeded,bad);}
    T(cli.Execute("channel-group 1 mode passive").Text.Contains("uses LACP active"));
    T(cli.Execute("interface Gi1/0/3").Succeeded);T(cli.Execute("no channel-group").Text.Contains("not in a channel group"));
    T(cli.Execute("interface port-channel 1").Succeeded);
    T(cli.Execute("channel-group 1 mode active").Text.Contains("physical port"));
    T(cli.Execute("no channel-group").Text.Contains("physical port"));
    T(cli.Execute("switchport trunk allowed vlan remove 10").Text.Contains("access mode"));
    T(cli.Execute("?").Text.Contains("every member port"));
    Eq(before,Persistence.Encode(l));
    // A console opened before a cable was added still checks the whole switch, so the saved lab stays valid.
    var stale=new SwitchConsole(l,s1);foreach(var line in new[]{"enable","configure terminal","interface Gi1/0/2"})T(stale.Execute(line).Succeeded);
    l.Connect(s1,s2);Cli(l,s1,"enable","configure terminal","interface Gi1/0/7","channel-group 9 mode on","end");
    var mixed=stale.Execute("channel-group 9 mode active");T(!mixed.Succeeded&&mixed.Text.Contains("uses static on"),mixed.Text);
    T(stale.Execute("end").Succeeded);T(stale.Execute("show etherchannel detail").Text.Contains("Gi1/0/7"));
    // A port-channel command from that older console also reaches the member another console added.
    T(stale.Execute("configure terminal").Succeeded);T(stale.Execute("interface port-channel 9").Succeeded);
    T(stale.Execute("shutdown").Succeeded);
    T(!l.Links.Last().At(s1.Id).Enabled,"Po9 shutdown skipped the member added after the console opened");
    T(stale.Execute("no shutdown").Succeeded);T(l.Links.Last().At(s1.Id).Enabled);T(stale.Execute("end").Succeeded);
    Persistence.Decode(Persistence.Encode(l));
    // Nine ports may not share a group: the ninth is refused.
    var hub=l.Add(DeviceKind.Switch,0,0);
    for(var i=0;i<EtherChannel.MaxMembers+1;i++){var far=l.Add(DeviceKind.Switch,0,0);l.Connect(hub,far);}
    var hubCli=new SwitchConsole(l,hub);T(hubCli.Execute("enable").Succeeded);T(hubCli.Execute("configure terminal").Succeeded);
    for(var i=1;i<=EtherChannel.MaxMembers;i++){T(hubCli.Execute($"interface Gi1/0/{i}").Succeeded);T(hubCli.Execute("channel-group 5 mode on").Succeeded);}
    T(hubCli.Execute($"interface Gi1/0/{EtherChannel.MaxMembers+1}").Succeeded);
    T(hubCli.Execute("channel-group 5 mode on").Text.Contains("already has 8 member ports"));
    Persistence.Decode(Persistence.Encode(l));
}
/// <summary>SW01 Gi1/0/1 reaches SW02, a small switch with PC01 and PC02 behind it; SRV01 is on SW01 Gi1/0/2. All VLAN 1.</summary>
static (LabState l,Device s1,Device pc1,Device pc2,Device srv) SecureLab()
{
    var l=new LabState();
    var s1=l.Add(DeviceKind.Switch,0,0);var s2=l.Add(DeviceKind.Switch,0,0);
    l.Connect(s1,s2);
    var srv=l.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.54.0.100";l.Connect(srv,s1);
    var pc1=l.Add(DeviceKind.Computer,0,0);pc1.Network.IPv4="10.54.0.11";l.Connect(pc1,s2);
    var pc2=l.Add(DeviceKind.Computer,0,0);pc2.Network.IPv4="10.54.0.12";l.Connect(pc2,s2);
    return(l,s1,pc1,pc2,srv);
}
static string Mac(Device d)=>AdapterMac.Of(new NetworkEngine.Interface(d,null,d.Network));
static string Secure(LabState l,Device sw,string what="")=>Cli(l,sw,"show port-security"+what)[0];
static void PortSecurityShutdown()
{
    var(l,s1,pc1,pc2,srv)=SecureLab();
    var engine=new NetworkEngine(l);
    T(Secure(l,s1).StartsWith("No ports have port security"));
    var on=Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","switchport port-security","end");
    T(on[3].Contains("up to 1 secure MAC address, violation shutdown"),on[3]);
    T(Secure(l,s1).Contains("Gi1/0/1      1              0            0                  Shutdown"),Secure(l,s1));
    // Checks and graders evaluate without learning: PC02 could take the free slot, but nothing is recorded.
    T(engine.Send(pc2,srv.Network.IPv4).Success);
    Eq("No secure MAC addresses.",Secure(l,s1," address"));
    // A console ping learns PC01 as the one dynamic secure address.
    var events=l.Events.Count;
    T(engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);
    T(Secure(l,s1," address").Contains($"1     {PortSecurity.Dotted(Mac(pc1))}  SecureDynamic     Gi1/0/1"),Secure(l,s1," address"));
    // PC02 is now a violation. A check reports it without counting it or shutting the port.
    var check=engine.Send(pc2,srv.Network.IPv4);
    T(!check.Success&&check.Message.Contains($"{s1.Name} Gi1/0/1 port security dropped a frame from {PortSecurity.Dotted(Mac(pc2))}"),check.Message);
    T(Secure(l,s1," interface Gi1/0/1").Contains("Security Violation Count   : 0"));
    T(engine.Send(pc1,srv.Network.IPv4).Success);
    // A committed ping from PC02 err-disables the port, which then carries nothing, not even PC01's traffic.
    T(!engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);
    var detail=Secure(l,s1," interface Gi1/0/1");
    T(detail.Contains("Port Status                : Secure-shutdown")&&detail.Contains("Security Violation Count   : 1")&&
        detail.Contains($"Last Source Address        : {PortSecurity.Dotted(Mac(pc2))}"),detail);
    T(Cli(l,s1,"show interfaces status")[0].Contains("Gi1/0/1   err-disabled"),Cli(l,s1,"show interfaces status")[0]);
    T(new SwitchConsole(l,s1).Ports().Single(p=>p.Alias=="Gi1/0/1").Status=="Err-disabled");
    T(l.Events.Skip(events).Any(e=>e.Message.Contains("port-security violation")&&e.Message.Contains("err-disabled")));
    var blocked=engine.Send(pc1,srv.Network.IPv4);
    T(!blocked.Success&&blocked.Message.Contains("is err-disabled by port security"),blocked.Message);
    T(Secure(l,s1).Contains("Shutdown (err-disabled)"));
    // The far switch sees the link down: notconnect, not connected and not err-disabled.
    var s2=l.Devices.Single(d=>d.Kind==DeviceKind.Switch&&d!=s1);
    var farEnd=new SwitchConsole(l,s2).Ports().Single(p=>p.Peer==s1.Name);
    T(!farEnd.LinkUp&&!farEnd.ErrDisabled&&farEnd.Status=="Not connected",farEnd.Status);
    T(Cli(l,s2,"show interfaces status")[0].Contains("Gi1/0/1   notconnect"),Cli(l,s2,"show interfaces status")[0]);
    // A router on the far end also sees its interface down.
    var r=l.Add(DeviceKind.Router,0,0);var toRouter=l.Connect(s1,r);
    toRouter.At(r.Id).Network.IPv4="10.54.0.1";toRouter.At(r.Id).Network.Prefix4=24;
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/3","switchport port-security",$"switchport port-security mac-address {PortSecurity.Dotted(Mac(pc1))}","end");
    T(new RouterConsole(l,r).Interfaces()[0].LinkUp);
    T(!engine.Send(r,srv.Network.IPv4,learnArp:true).Success);
    T(new PortSecurity(l).ErrDisabled(s1,toRouter));
    T(!new RouterConsole(l,r).Interfaces()[0].LinkUp);
    l.Links.Remove(toRouter);
    // Traffic toward a host behind the err-disabled port is dropped too, with the same explanation.
    var inbound=engine.Send(srv,pc1.Network.IPv4);
    T(!inbound.Success&&inbound.Message.Contains("is err-disabled by port security"),inbound.Message);
    // no shutdown alone does not recover the port; shutdown then no shutdown does, and forgets learned addresses.
    T(Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","no shutdown")[3].Contains("Use shutdown, then no shutdown"));
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","shutdown","no shutdown","end");
    T(Secure(l,s1," interface Gi1/0/1").Contains("Port Status                : Secure-up"));
    Eq("No secure MAC addresses.",Secure(l,s1," address"));
    T(Secure(l,s1," interface Gi1/0/1").Contains("Security Violation Count   : 1"));
    // Whoever sends first after recovery takes the slot.
    T(engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);T(!engine.Send(pc1,srv.Network.IPv4).Success);
    // Turning port security off clears its state and lets everyone through.
    T(Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","no switchport port-security")[3].Contains("disabled"));
    T(engine.Send(pc1,srv.Network.IPv4).Success&&engine.Send(pc2,srv.Network.IPv4).Success);
    T(Secure(l,s1).StartsWith("No ports have port security"));
}
static void PortSecurityModes()
{
    var(l,s1,pc1,pc2,srv)=SecureLab();
    var engine=new NetworkEngine(l);
    // Restrict drops and counts each violating ping but keeps the port up for PC01.
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","switchport port-security","switchport port-security violation restrict","end");
    T(engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);
    T(!engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);T(!engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);
    T(Secure(l,s1," interface Gi1/0/1").Contains("Security Violation Count   : 2"));
    T(Secure(l,s1," interface Gi1/0/1").Contains("Secure-up"));T(engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);
    // Protect drops silently: no count.
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","no switchport port-security","switchport port-security","switchport port-security violation protect","end");
    T(engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);T(!engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);
    T(Secure(l,s1," interface Gi1/0/1").Contains("Security Violation Count   : 0"));
    // A higher maximum admits both.
    T(Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","switchport port-security maximum 2")[3]=="Maximum 2 secure MAC addresses.");
    T(engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success&&engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);
    T(Secure(l,s1).Contains("Gi1/0/1      2              2            0                  Protect"),Secure(l,s1));
    // Lowering the maximum drops learned addresses that no longer fit.
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","no switchport port-security maximum","end");
    T(Secure(l,s1).Contains("Gi1/0/1      1              1"),Secure(l,s1));
    // A static address (any notation) owns the only slot: PC02 is admitted, PC01 is now a violation. Learned PC01 is dropped.
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","no switchport port-security","switchport port-security","end");
    var dashed=Mac(pc2).ToLowerInvariant();
    T(Cli(l,s1,"enable","configure terminal","interface Gi1/0/1",$"switchport port-security mac-address {dashed}")[3].Contains(PortSecurity.Dotted(Mac(pc2))));
    T(engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);
    T(!engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);
    T(Secure(l,s1," address").Contains($"{PortSecurity.Dotted(Mac(pc2))}  SecureConfigured  Gi1/0/1"),Secure(l,s1," address"));
    T(Secure(l,s1," interface Gi1/0/1").Contains("Configured MAC Addresses   : 1"));
    // A static address can't exceed the maximum, and the maximum can't drop below the static count.
    var cli=new SwitchConsole(l,s1);foreach(var line in new[]{"enable","configure terminal","interface Gi1/0/1","shutdown","no shutdown"})T(cli.Execute(line).Succeeded);
    var full=cli.Execute($"switchport port-security mac-address {PortSecurity.Dotted(Mac(pc1))}");
    T(!full.Succeeded&&full.Text.Contains("Raise switchport port-security maximum first"),full.Text);
    T(cli.Execute("switchport port-security maximum 2").Succeeded);
    T(cli.Execute($"switchport port-security mac-address {PortSecurity.Dotted(Mac(pc1))}").Succeeded);
    var low=cli.Execute("switchport port-security maximum 1");T(!low.Succeeded&&low.Text.Contains("2 static secure addresses"),low.Text);
    T(engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success&&engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);
    T(cli.Execute($"no switchport port-security mac-address {PortSecurity.Dotted(Mac(pc1))}").Succeeded);
    T(l.Links[0].At(s1.Id).SecureMacs!.SequenceEqual([Mac(pc2)]));
    T(cli.Execute($"no switchport port-security mac-address {PortSecurity.Dotted(Mac(pc2))}").Succeeded);
    T(l.Links[0].At(s1.Id).SecureMacs is null);
}
static void PortSecurityRejects()
{
    var(l,s1,pc1,pc2,srv)=SecureLab();
    var s2=l.Devices.Single(d=>d.Kind==DeviceKind.Switch&&d!=s1);
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/2","switchport port-security","end");
    var before=Persistence.Encode(l);
    var cli=new SwitchConsole(l,s1);foreach(var line in new[]{"enable","configure terminal"})T(cli.Execute(line).Succeeded);
    void No(string line,string text){var r=cli.Execute(line);T(!r.Succeeded&&r.Text.Contains(text),$"{line}: {r.Text}");}
    T(cli.Execute("interface Gi1/0/2").Succeeded);
    No("switchport trunk allowed vlan 10","needs an access port");
    No("channel-group 1 mode on","port-channel member");
    foreach(var bad in new[]{"0100.5e00.0001","ffff.ffff.ffff","0000.0000.0000","0201.a2b3","zz01.a2b3.c4d5","02-01-a2-b3-c4","02:01-a2-b3-c4-d5"})
        No($"switchport port-security mac-address {bad}","unicast MAC");
    No("switchport port-security maximum 0","from 1 to 64");No("switchport port-security maximum 65","from 1 to 64");
    No("switchport port-security maximum x","whole number");No("switchport port-security violation shut","protect, restrict or shutdown");
    No("no switchport port-security mac-address 0201.a2b3.c4d5","not a static secure address");
    T(cli.Execute("?").Text.Contains("switchport port-security violation protect|restrict|shutdown"));
    // The switch workspace's Ports tab can't make a secured port a trunk either.
    try{new SwitchConsole(l,s1).ConfigurePort("Gi1/0/2",true,1,[10]);T(false,"trunk accepted");}catch(InvalidOperationException e){T(e.Message.Contains("needs an access port"));}
    Eq(before,Persistence.Encode(l));
    // A trunk or a port-channel member can't enable port security; nor can a port-channel interface.
    T(cli.Execute("interface Gi1/0/1").Succeeded&&cli.Execute("switchport trunk allowed vlan 1,10").Succeeded);
    No("switchport port-security","needs an access port");
    T(cli.Execute("switchport mode access").Succeeded&&cli.Execute("no switchport port-security").Text.Contains("not enabled"));
    l.Connect(s1,s2);
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/3","channel-group 1 mode on","end");Cli(l,s2,"enable","configure terminal","interface Gi1/0/4","channel-group 1 mode on","end");
    var po=new SwitchConsole(l,s1);foreach(var line in new[]{"enable","configure terminal","interface Gi1/0/3"})T(po.Execute(line).Succeeded);
    T(po.Execute("switchport port-security").Text.Contains("port-channel member"));
    T(po.Execute("interface port-channel 1").Succeeded);T(po.Execute("switchport port-security").Text.Contains("physical port"));
    Persistence.Decode(Persistence.Encode(l));
}
static void PortSecurityPersistence()
{
    // Labs without port security keep exactly their old file shape.
    var(plain,_,_,_,_)=SecureLab();
    T(!Persistence.Encode(plain).Contains("Secure",StringComparison.Ordinal));
    var(l,s1,pc1,pc2,srv)=SecureLab();
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","switchport port-security","switchport port-security maximum 2",
        "switchport port-security violation restrict",$"switchport port-security mac-address {PortSecurity.Dotted(Mac(pc2))}","end");
    var running=Cli(l,s1,"enable","show running-config")[1];
    T(running.Contains(" switchport port-security\n switchport port-security maximum 2\n switchport port-security violation restrict\n"+
        $" switchport port-security mac-address {PortSecurity.Dotted(Mac(pc2))}"),running);
    var engine=new NetworkEngine(l);
    T(engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);
    // Settings are saved; learned addresses are runtime state and are not.
    var text=Persistence.Encode(l);
    T(text.Contains("\"SecureViolation\": \"Restrict\"")&&!text.Contains(Mac(pc1)),text);
    var copy=Persistence.Decode(text);var c1=copy.Get(s1.Id);
    T(Secure(copy,c1," address").Contains("SecureConfigured")&&!Secure(copy,c1," address").Contains("SecureDynamic"));
    // Startup-config captures the settings; a reload restores them and drops learned addresses and err-disabled state.
    var saved=Cli(l,s1,"enable","copy running-config startup-config","show startup-config")[2];
    T(saved.Contains(" switchport port-security maximum 2")&&saved.Contains(" switchport port-security mac-address"),saved);
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","no switchport port-security","no switchport port-security maximum","end");
    T(Secure(l,s1).StartsWith("No ports"));
    T(Cli(l,s1,"enable","reload confirm")[1].Contains("Restored"));
    T(Secure(l,s1).Contains("Gi1/0/1      2              1            0                  Restrict"),Secure(l,s1));
    // Bad lab files are rejected when opened.
    void Bad(Action<LabState,Port> edit)
    {
        var(lab,sw,a,b,_)=SecureLab();
        Cli(lab,sw,"enable","configure terminal","interface Gi1/0/1","switchport port-security","switchport port-security maximum 2",$"switchport port-security mac-address {PortSecurity.Dotted(Mac(b))}","end");
        Persistence.Decode(Persistence.Encode(lab));
        edit(lab,lab.Links[0].At(sw.Id));
        Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    }
    Bad((_,p)=>p.SecurePort=false);
    Bad((_,p)=>p.SecureMaximum=0);Bad((_,p)=>p.SecureMaximum=PortSecurity.MaxAddresses+1);
    Bad((_,p)=>p.SecureMacs![0]=p.SecureMacs[0].ToLowerInvariant());
    Bad((_,p)=>p.SecureMacs!.Add(p.SecureMacs[0]));
    Bad((_,p)=>p.SecureMacs!.Add("01-00-5E-00-00-01"));
    Bad((_,p)=>p.SecureMacs!.Add(null!));
    Bad((_,p)=>p.TaggedVlans=[10]);
    Bad((_,p)=>{p.ChannelGroup=1;p.ChannelMode=ChannelMode.On;});
    Bad((lab,_)=>{var pc=lab.Devices.First(d=>d.Kind==DeviceKind.Computer);lab.Links.First(k=>k.Has(pc.Id)).At(pc.Id).SecurePort=true;});
    Bad((lab,_)=>{var pc=lab.Devices.First(d=>d.Kind==DeviceKind.Computer);lab.Links.First(k=>k.Has(pc.Id)).At(pc.Id).SecureMaximum=2;});
    Bad((lab,p)=>{var sw=lab.Devices[0];sw.StartupConfig=new(sw.Name,[new(lab.Links[0].Id,true,1,[10],new()){SecurePort=true}],[]);});
    Bad((lab,p)=>{var sw=lab.Devices[0];sw.StartupConfig=new(sw.Name,[new(lab.Links[0].Id,true,1,[],new()){SecureMacs=["02-01-A2-B3-C4-D5","02-01-A2-B3-C4-D6"]}],[]);});
    // Enum values must be one declared name, not a number.
    Reject(()=>Persistence.Decode(text.Replace("\"SecureViolation\": \"Restrict\"","\"SecureViolation\": \"1\"")));
    Reject(()=>Persistence.Decode(text.Replace("\"SecureViolation\": \"Restrict\"","\"SecureViolation\": \"Restrict, Shutdown\"")));
}
// --- Router interface ACLs (#51) ---
static void RouterAclNatOrder()
{
    // NatLab: PC01 10.1.0.10 is mapped to 203.0.113.10 on RTR01 (Gi0/0 inside, Gi0/1 outside); SRV01 198.51.100.10 is beyond the ISP.
    // Each case binds one list, checks the address it should see passes and the address it should not see is denied,
    // using the order of operations IOS documents for NAT: input ACL, outside-to-inside NAT, routing, inside-to-outside NAT, output ACL.
    LabState Bound(string port,string dir,string deny)
    {
        var(l,edge,_,_,_,_)=NatLab();
        RCli(l,edge,"enable","configure terminal","ip access-list extended T",$"deny ip {deny}","permit ip any any","exit",
            $"interface {port}",$"ip access-group T {dir}","end");
        return l;
    }
    Device D(LabState l,string name)=>l.Devices.Single(d=>d.Name==name);
    PacketResult Out(LabState l)=>new NetworkEngine(l).Send(D(l,"PC01"),"198.51.100.10");
    PacketResult In(LabState l)=>new NetworkEngine(l).Send(D(l,"SRV01"),"203.0.113.10");

    // Outside, outbound: runs after inside-to-outside NAT, so it sees the global source.
    T(Out(Bound("Gi0/1","out","host 10.1.0.10 any")).Success);
    var r=Out(Bound("Gi0/1","out","host 203.0.113.10 any"));
    T(!r.Success&&r.Message.Contains("RTR01 Gi0/1 out: access list T denied 203.0.113.10 → 198.51.100.10"),r.Message);
    // Outside, inbound: runs before outside-to-inside NAT, so it sees the global destination,
    // both for traffic from outside and for PC01's (stateless) replies.
    T(In(Bound("Gi0/1","in","any host 10.1.0.10")).Success);
    r=In(Bound("Gi0/1","in","any host 203.0.113.10"));
    T(!r.Success&&r.Message.Contains("RTR01 Gi0/1 in: access list T denied 198.51.100.10 → 203.0.113.10"),r.Message);
    r=Out(Bound("Gi0/1","in","any host 203.0.113.10"));
    T(!r.Success&&r.Message.StartsWith("Reply failed:")&&r.Message.Contains("denied 198.51.100.10 → 203.0.113.10"),r.Message);
    // Inside, inbound: before any translation, so it sees the local source.
    T(Out(Bound("Gi0/0","in","host 203.0.113.10 any")).Success);
    r=Out(Bound("Gi0/0","in","host 10.1.0.10 any"));
    T(!r.Success&&r.Message.Contains("RTR01 Gi0/0 in: access list T denied 10.1.0.10 → 198.51.100.10"),r.Message);
    // Inside, outbound: after outside-to-inside NAT, so traffic from outside shows the local destination.
    T(In(Bound("Gi0/0","out","any host 203.0.113.10")).Success);
    r=In(Bound("Gi0/0","out","any host 10.1.0.10"));
    T(!r.Success&&r.Message.Contains("RTR01 Gi0/0 out: access list T denied 198.51.100.10 → 10.1.0.10"),r.Message);

    // tracert agrees: with the global denied outbound, RTR01 still answers hop 1 (the TTL runs out before the output list),
    // and nothing past it answers. An inbound deny on the inside port drops even hop 1.
    var l2=Bound("Gi0/1","out","host 203.0.113.10 any");
    var trace=new Traceroute(l2).Run(D(l2,"PC01"),"198.51.100.10",3);
    var hops=Hops(trace);
    T(hops.Length==3&&hops[0].EndsWith("10.1.0.1")&&hops.Skip(1).All(h=>h.Contains("Request timed out.")),string.Join("\n",trace));
    T(trace.Any(x=>x.Contains("access list T denied 203.0.113.10 → 198.51.100.10")),string.Join("\n",trace));
    var l3=Bound("Gi0/0","in","host 10.1.0.10 any");
    var inbound=new Traceroute(l3).Run(D(l3,"PC01"),"198.51.100.10",2);
    T(Hops(inbound).All(h=>h.Contains("Request timed out."))&&inbound.Any(x=>x.Contains("RTR01 Gi0/0 in: access list T denied 10.1.0.10")),string.Join("\n",inbound));

    // NAT, ACLs and OSPF-free static routing save together: running-config lists both, and a reopened lab behaves the same.
    var(l,edge,_,_,_,_)=NatLab();
    RCli(l,edge,"enable","configure terminal","ip access-list extended EDGE-IN","deny ip any host 203.0.113.99","permit ip any any","exit",
        "interface Gi0/1","ip access-group EDGE-IN in","end","copy running-config startup-config");
    var run=RShow(l,edge,"show running-config");
    T(run.Contains("ip access-group EDGE-IN in")&&run.Contains("ip nat outside")&&run.Contains("ip nat inside source static 10.1.0.10 203.0.113.10")&&run.Contains("ip access-list extended EDGE-IN"),run);
    var back=Persistence.Decode(Persistence.Encode(l));
    T(Persistence.Encode(back)==Persistence.Encode(l));
    T(new NetworkEngine(back).Send(D(back,"PC01"),"198.51.100.10").Success&&new NetworkEngine(back).Send(D(back,"SRV01"),"203.0.113.10").Success);
    T(RShow(back,D(back,"RTR01"),"show running-config")==run);
    // reload confirm restores both from startup-config.
    RCli(back,D(back,"RTR01"),"enable","configure terminal","no ip nat inside source static 10.1.0.10 203.0.113.10","interface Gi0/1","no ip access-group EDGE-IN in","end","reload confirm");
    T(RShow(back,D(back,"RTR01"),"show running-config")==run,RShow(back,D(back,"RTR01"),"show running-config"));
}
static string[] Rcli(LabState l,Device r,params string[] lines)
{
    var cli=new RouterConsole(l,r);
    return lines.Select(line=>{var x=cli.Execute(line);if(!x.Succeeded)throw new Exception($"{line}: {x.Text}");return x.Text;}).ToArray();
}
// --- VRRP first-hop redundancy (#50) ---
static string[] Vcli(LabState l,Device r,params string[] lines)
{
    var cli=new RouterConsole(l,r);
    return lines.Select(line=>{var x=cli.Execute(line);if(!x.Succeeded)throw new Exception($"{line}: {x.Text}");return x.Text;}).ToArray();
}
static (LabState l,Device r,Device staff,Device guest,Device web) AclLab()
{
    // R01 Gi0/0 = staff 10.51.10.0/24, Gi0/1 = guest 10.51.20.0/24, Gi0/2 = web server 10.51.30.0/24.
    var l=new LabState();
    var r=l.Add(DeviceKind.Router,0,0);
    var staff=l.Add(DeviceKind.Computer,0,0);var guest=l.Add(DeviceKind.Computer,0,0);var web=l.Add(DeviceKind.Server,0,0);
    l.Connect(r,staff);l.Connect(r,guest);l.Connect(r,web);
    Rcli(l,r,"enable","configure terminal","interface Gi0/0","ip address 10.51.10.1 /24","interface Gi0/1","ip address 10.51.20.1 /24",
        "interface Gi0/2","ip address 10.51.30.1 /24","end");
    staff.Network.IPv4="10.51.10.10";staff.Network.Gateway4="10.51.10.1";
    guest.Network.IPv4="10.51.20.10";guest.Network.Gateway4="10.51.20.1";
    web.Network.IPv4="10.51.30.10";web.Network.Gateway4="10.51.30.1";
    return(l,r,staff,guest,web);
}
static void RouterAclGuestIsolation()
{
    var(l,r,staff,guest,web)=AclLab();
    var engine=new NetworkEngine(l);
    T(engine.Send(guest,"10.51.10.10").Success);
    Eq("No access lists are defined.",Rcli(l,r,"show access-lists")[0]);
    var made=Rcli(l,r,"enable","configure terminal","ip access-list extended GUEST","deny ip 10.51.20.0 0.0.0.255 10.51.10.0/24","permit ip any any",
        "interface Gi0/1","ip access-group GUEST in","end");
    Eq("Added 10 deny ip 10.51.20.0 0.0.0.255 10.51.10.0 0.0.0.255.",made[3]);Eq("Added 20 permit ip any any.",made[4]);
    // Guests reach the web server; the permit line is in the trace.
    var ok=engine.Send(guest,"10.51.30.10");
    T(ok.Success,ok.Message);
    T(ok.Trace.Contains($"{r.Name} Gi0/1 in: access list GUEST permitted 10.51.20.10 → 10.51.30.10 (line 20 permit ip any any)."),string.Join("\n",ok.Trace));
    // Guests cannot reach staff, or the router's staff-side address: inbound lists filter traffic to the router too.
    var denied=engine.Send(guest,"10.51.10.10");
    T(!denied.Success&&denied.Message==$"{r.Name} Gi0/1 in: access list GUEST denied 10.51.20.10 → 10.51.10.10 (line 10 deny ip 10.51.20.0 0.0.0.255 10.51.10.0 0.0.0.255).",denied.Message);
    T(!engine.Send(guest,"10.51.10.1").Success);
    T(engine.Send(guest,"10.51.20.1").Success);
    // The list is stateless: staff's request reaches the guest, but the reply is denied entering Gi0/1.
    var back=engine.Send(staff,"10.51.20.10");
    T(!back.Success&&back.Message.StartsWith("Reply failed: ")&&back.Message.Contains("access list GUEST denied 10.51.20.10 → 10.51.10.10"),back.Message);
    // Checks are read-only; console traffic counts matches.
    T(!Rcli(l,r,"show access-lists")[0].Contains("match"));
    T(engine.Send(guest,"10.51.30.10",learnArp:true).Success);
    T(!engine.Send(guest,"10.51.10.10",learnArp:true).Success);T(!engine.Send(guest,"10.51.10.10",learnArp:true).Success);
    var shown=Rcli(l,r,"show access-lists GUEST")[0];
    Eq("Extended IP access list GUEST\n    10 deny ip 10.51.20.0 0.0.0.255 10.51.10.0 0.0.0.255 (2 matches)\n    20 permit ip any any (1 match)",shown);
    T(new LabShell(l).Run(guest,"ping 10.51.10.10").Contains("access list GUEST denied"),new LabShell(l).Run(guest,"ping 10.51.10.10"));
    var iface=Rcli(l,r,"show ip interface Gi0/1")[0];
    T(iface.Contains("Gi0/1 is up, line protocol is up")&&iface.Contains("Outgoing access list is not set")&&iface.Contains("Inbound  access list is GUEST"),iface);
    Rcli(l,r,"enable","clear access-list counters GUEST");
    T(!Rcli(l,r,"show access-lists")[0].Contains("match"));
    // Removing the permit line leaves only the implicit deny for everything else.
    Rcli(l,r,"enable","configure terminal","ip access-list extended guest","no 20","end");
    var implicitDeny=engine.Send(guest,"10.51.30.10");
    T(implicitDeny.Message.EndsWith("(implicit deny)."),implicitDeny.Message);
    // Removing the last entry leaves an empty list, which permits everything, as on IOS.
    Rcli(l,r,"enable","configure terminal","ip access-list extended GUEST","no 10","end");
    var empty=engine.Send(guest,"10.51.10.10");
    T(empty.Success&&empty.Trace.Contains($"{r.Name} Gi0/1 in: access list GUEST has no entries, so traffic is permitted."),string.Join("\n",empty.Trace));
    T(Rcli(l,r,"show access-lists GUEST")[0].Contains("(no entries: permits all traffic until an entry is added)"));
    T(Rcli(l,r,"show ip interface Gi0/1")[0].Contains("Inbound  access list is GUEST (no entries, permits all)"));
    Rcli(l,r,"enable","configure terminal","ip access-list extended GUEST","deny ip any any","end");
    T(!engine.Send(guest,"10.51.30.10").Success);
    // An applied list that is not defined permits everything, as on IOS.
    var deleted=Rcli(l,r,"enable","configure terminal","no ip access-list extended GUEST","end")[2];
    T(deleted.Contains("Gi0/1 still name it"),deleted);
    var open=engine.Send(guest,"10.51.10.10");
    T(open.Success&&open.Trace.Contains($"{r.Name} Gi0/1 in: access list GUEST is not defined, so traffic is permitted."),string.Join("\n",open.Trace));
    T(Rcli(l,r,"show ip interface Gi0/1")[0].Contains("Inbound  access list is GUEST (not defined, permits all)"));
    Rcli(l,r,"enable","configure terminal","interface Gi0/1","no ip access-group in","end");
    T(Rcli(l,r,"show ip interface Gi0/1")[0].Contains("Inbound  access list is not set"));
}
static void RouterAclOutboundAndSubinterfaces()
{
    var(l,r,staff,guest,web)=AclLab();
    var engine=new NetworkEngine(l);
    // Only the web subnet may send into the staff LAN; host and wildcard forms both work.
    Rcli(l,r,"enable","configure terminal","ip access-list extended STAFF-OUT","permit ip 10.51.30.0 0.0.0.255 any",
        "5 permit ip host 10.51.20.10 host 10.51.10.10","interface Gi0/0","ip access-group STAFF-OUT out","end");
    Eq("Extended IP access list STAFF-OUT\n    5 permit ip host 10.51.20.10 host 10.51.10.10\n    10 permit ip 10.51.30.0 0.0.0.255 any",Rcli(l,r,"show access-lists")[0]);
    T(engine.Send(staff,"10.51.30.10").Success);
    T(engine.Send(guest,"10.51.10.10").Success);
    Rcli(l,r,"enable","configure terminal","ip access-list extended STAFF-OUT","no 5","end");
    var denied=engine.Send(guest,"10.51.10.10");
    T(denied.Message==$"{r.Name} Gi0/0 out: access list STAFF-OUT denied 10.51.20.10 → 10.51.10.10 (implicit deny).",denied.Message);
    // An outbound list does not filter what the router sends itself, and does not touch traffic to the router.
    T(engine.Send(r,"10.51.10.10").Success);
    T(engine.Send(guest,"10.51.10.1").Success);
    // Router-on-a-stick: a list on a VLAN subinterface filters only that VLAN.
    var lab=new LabState();
    var rr=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);
    var a=lab.Add(DeviceKind.Computer,0,0);var b=lab.Add(DeviceKind.Computer,0,0);var c=lab.Add(DeviceKind.Computer,0,0);
    lab.Connect(rr,sw).At(sw.Id).TaggedVlans=[10,20];
    lab.Connect(a,sw).At(sw.Id).AccessVlan=10;lab.Connect(b,sw).At(sw.Id).AccessVlan=20;lab.Connect(c,sw).At(sw.Id).AccessVlan=20;
    Rcli(lab,rr,"enable","configure terminal","interface Gi0/0.10","encapsulation dot1q 10","ip address 10.51.110.1 /24",
        "interface Gi0/0.20","encapsulation dot1q 20","ip address 10.51.120.1 /24","exit",
        "ip access-list extended V20","deny ip any 10.51.110.0/24","permit ip any any","interface Gi0/0.20","ip access-group V20 in","end");
    a.Network.IPv4="10.51.110.10";a.Network.Gateway4="10.51.110.1";
    b.Network.IPv4="10.51.120.10";b.Network.Gateway4="10.51.120.1";
    c.Network.IPv4="10.51.120.11";c.Network.Gateway4="10.51.120.1";
    var sub=new NetworkEngine(lab);
    var blocked=sub.Send(b,"10.51.110.10");
    T(!blocked.Success&&blocked.Message.StartsWith($"{rr.Name} Gi0/0.20 in: access list V20 denied"),blocked.Message);
    T(sub.Send(b,"10.51.120.11").Success);
    T(sub.Send(b,"10.51.120.1").Success);
    T(!sub.Send(a,"10.51.120.10").Success);
    var running=Rcli(lab,rr,"enable","show running-config")[1];
    T(running.Contains("ip access-list extended V20\n 10 deny ip any 10.51.110.0 0.0.0.255\n 20 permit ip any any\n!")&&
      running.Contains("interface Gi0/0.20\n encapsulation dot1q 20\n ip address 10.51.120.1/24\n ip access-group V20 in"),running);
    var x=Rcli(lab,rr,"show ip interface Gi0/0.20")[0];
    T(x.StartsWith("Gi0/0.20 is up")&&x.Contains("Inbound  access list is V20"),x);
    // IPv6 traffic is not filtered by IPv4 lists.
    Rcli(lab,rr,"enable","configure terminal","ip access-list extended V20","no 20","end");
    lab.Links[0].At(rr.Id).Subinterfaces!.Single(s=>s.Vlan==20).Network.IPv6="2001:db8:120::1";
    b.Network.IPv6="2001:db8:120::10";
    T(sub.Send(b,"2001:db8:120::1").Success);
    T(!sub.Send(b,"10.51.120.1").Success);
}
static void RouterAclConfigAndFiles()
{
    var(l,r,staff,guest,web)=AclLab();
    var engine=new NetworkEngine(l);
    Rcli(l,r,"enable","configure terminal","ip access-list extended GUEST","deny ip 10.51.20.0/24 10.51.10.0/24","permit ip any any",
        "interface Gi0/1","ip access-group GUEST in","interface Gi0/0","ip access-group Audit out","end");
    var running=Rcli(l,r,"enable","show running-config")[1];
    T(running.Contains("ip access-list extended GUEST\n 10 deny ip 10.51.20.0 0.0.0.255 10.51.10.0 0.0.0.255\n 20 permit ip any any\n!")&&
      running.Contains(" ip access-group GUEST in")&&running.Contains(" ip access-group Audit out"),running);
    // Startup-config saves lists and bindings; reload restores them and resets counters.
    Rcli(l,r,"enable","copy running-config startup-config");
    T(!engine.Send(guest,"10.51.10.10",learnArp:true).Success);
    T(Rcli(l,r,"show access-lists")[0].Contains("(1 match)"));
    Rcli(l,r,"enable","configure terminal","no ip access-list extended GUEST","interface Gi0/1","no ip access-group GUEST in","end");
    T(engine.Send(guest,"10.51.10.10").Success);
    T(Rcli(l,r,"enable","show startup-config")[1].Contains("ip access-list extended GUEST"));
    T(Rcli(l,r,"enable","reload confirm")[1].StartsWith("Reloaded"));
    T(!engine.Send(guest,"10.51.10.10",learnArp:true).Success);
    T(Rcli(l,r,"show access-lists")[0].Contains("(1 match)"));
    Rcli(l,r,"enable","reload confirm");
    var after=Rcli(l,r,"show access-lists")[0];T(!after.Contains("match"),after);
    // Save and reopen keeps lists and bindings, not counters.
    T(!engine.Send(guest,"10.51.10.10",learnArp:true).Success);
    var text=Persistence.Encode(l);
    T(text.Contains("\"AccessLists\"")&&text.Contains("\"AclIn\": \"GUEST\"")&&text.Contains("\"AclOut\": \"Audit\""),text);
    var copy=Persistence.Decode(text);
    T(!new NetworkEngine(copy).Send(copy.Get(guest.Id),"10.51.10.10").Success);
    Eq(Rcli(l,r,"show access-lists")[0].Replace(" (1 match)",""),Rcli(copy,copy.Get(r.Id),"show access-lists")[0]);
    // The cable inspector's address editor builds a fresh address; the bindings it does not show are kept.
    var guestLink=l.Links[1];
    PortEdit Edit(Port p)=>new(p.Enabled,p.AccessVlan,p.TaggedVlans,new Addressing {IPv4=p.Network.IPv4,Prefix4=p.Network.Prefix4});
    CableSettings.Apply(l,guestLink,true,Edit(guestLink.PortA),Edit(guestLink.PortB));
    Eq("GUEST",guestLink.At(r.Id).Network.AclIn);
    var staffLink=l.Links[0];
    CableSettings.Apply(l,staffLink,true,Edit(staffLink.PortA),Edit(staffLink.PortB));
    Eq("Audit",staffLink.At(r.Id).Network.AclOut);
    // A lab without lists writes none of the new fields.
    T(!Persistence.Encode(AclLab().l).Contains("Acl")&&!Persistence.Encode(AclLab().l).Contains("AccessLists"));
    // CLI errors.
    var cli=new RouterConsole(l,r);
    foreach(var line in new[]{"enable","configure terminal"})T(cli.Execute(line).Succeeded);
    T(!cli.Execute("ip access-list extended 1abc").Succeeded);
    T(!cli.Execute("ip access-list extended "+new string('a',33)).Succeeded);
    T(cli.Execute("ip access-list extended GUEST").Succeeded);Eq($"{r.Name}(config-ext-nacl)#",cli.Prompt);
    T(cli.Execute("permit gre any any").Text.Contains("Use ip, tcp, or udp"));
    T(cli.Execute("permit ip 10.0.0.0 0.0.255.0 any").Text.Contains("contiguous wildcard"));
    T(cli.Execute("permit ip any any log").Text.Contains("log are not simulated"));
    T(cli.Execute("permit ip any").Text.StartsWith("Use any, host"));
    T(cli.Execute("permit ip host 10.0.0.300 any").Text.StartsWith("Use any, host"));
    T(cli.Execute("10 permit ip any host 10.51.10.10").Text.Contains("Sequence number 10 is already in use"));
    T(cli.Execute("permit ip any any").Text.Contains("already exists as line 20"));
    T(cli.Execute("0 permit ip any host 10.0.0.1").Text.StartsWith("Use a sequence number"));
    T(cli.Execute("99999999999 permit ip any host 10.0.0.1").Text.StartsWith("Use a sequence number"));
    T(!cli.Execute("no 15").Succeeded);
    T(cli.Execute("2147483647 permit ip any host 10.0.0.1").Succeeded);
    T(cli.Execute("permit ip any host 10.0.0.2").Text.Contains("No sequence number is left"));
    T(cli.Execute("interface Gi0/1").Succeeded);
    T(cli.Execute("ip access-group GUEST both").Text.Contains("in or out"));
    T(!cli.Execute("no ip access-group out").Succeeded);
    T(!cli.Execute("no ip access-group Other in").Succeeded);
    T(cli.Execute("ip access-group Later out").Text.Contains("not defined yet"));
    T(cli.Execute("exit").Succeeded);
    T(!cli.Execute("no ip access-list extended Nope").Succeeded);
    for(var i=(r.AccessLists?.Count??0);i<RouterAcl.MaxLists;i++)T(cli.Execute($"ip access-list extended L{i}").Succeeded);
    T(cli.Execute("ip access-list extended OneMore").Text.Contains($"up to {RouterAcl.MaxLists}"));
    T(cli.Execute("ip access-list extended L5").Succeeded);
    for(var i=0;i<RouterAcl.MaxEntries;i++)T(cli.Execute($"permit ip any host 10.0.{i/256}.{i%256}").Succeeded);
    T(cli.Execute("permit ip any any").Text.Contains($"up to {RouterAcl.MaxEntries} entries"));
    T(!new RouterConsole(l,r).Execute("show access-lists Missing").Succeeded);
    // Bad lab files are rejected when opened.
    void Bad(Action<LabState,Device> edit)
    {
        var(lab,rt,_,_,_)=AclLab();
        Rcli(lab,rt,"enable","configure terminal","ip access-list extended GUEST","deny ip 10.51.20.0/24 10.51.10.0/24","interface Gi0/1","ip access-group GUEST in","end");
        Persistence.Decode(Persistence.Encode(lab));
        edit(lab,rt);
        Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    }
    Bad((_,rt)=>rt.AccessLists=[]);
    Bad((_,rt)=>rt.AccessLists!.Add(new(){Name="guest"}));
    Bad((_,rt)=>rt.AccessLists![0].Name="1guest");
    Bad((_,rt)=>rt.AccessLists![0].Entries.Add(new(5,true,"0.0.0.0/0","0.0.0.0/0")));
    Bad((_,rt)=>rt.AccessLists![0].Entries.Add(new(10,true,"0.0.0.0/0","0.0.0.0/0")));
    Bad((_,rt)=>rt.AccessLists![0].Entries.Add(new(20,true,"10.51.20.5/24","0.0.0.0/0")));
    Bad((_,rt)=>rt.AccessLists![0].Entries.Add(new(20,true,"2001:db8::/32","0.0.0.0/0")));
    Bad((_,rt)=>rt.AccessLists![0].Entries.Add(new(20,true,"any","0.0.0.0/0")));
    Bad((_,rt)=>rt.AccessLists![0].Entries.Add(new(0,true,"0.0.0.0/0","0.0.0.0/0")));
    Bad((_,rt)=>rt.AccessLists![0].Entries.AddRange(Enumerable.Range(1,RouterAcl.MaxEntries).Select(i=>new AclEntry(100+i,true,"0.0.0.0/0",$"10.0.0.{i}/32"))));
    Bad((_,rt)=>rt.AccessLists!.AddRange(Enumerable.Range(0,RouterAcl.MaxLists).Select(i=>new AccessList{Name=$"X{i}"})));
    Bad((lab,_)=>lab.Links[1].PortA.Network.AclIn="bad name");
    Bad((lab,_)=>lab.Devices.First(d=>d.Kind==DeviceKind.Server).AccessLists=[new(){Name="X"}]);
    Bad((lab,_)=>lab.Devices.First(d=>d.Kind==DeviceKind.Computer).Network.AclOut="GUEST");
    Bad((lab,_)=>{var pc=lab.Devices.First(d=>d.Kind==DeviceKind.Computer);lab.Links.First(k=>k.Has(pc.Id)).At(pc.Id).Network.AclIn="GUEST";});
    Bad((lab,rt)=>rt.StartupConfig=new(rt.Name,[],[],AccessLists:[new(){Name="1x"}]));
    Bad((lab,rt)=>rt.StartupConfig=new(rt.Name,[new(lab.Links[0].Id,true,1,[],new(){AclIn="bad name"})],[]));
}

// --- DHCP snooping (#54) ---
static (LabState l,Device sw,Device legit,Device rogue,Device pc) SnoopLab()
{
    // SRV01 on Gi1/0/1 is the real DHCP server; SRV02 on Gi1/0/2 is a rogue one; PC01 on Gi1/0/3. All VLAN 1.
    var l=new LabState();
    var sw=l.Add(DeviceKind.Switch,0,0);
    var legit=l.Add(DeviceKind.Server,0,0);legit.Network.IPv4="10.54.1.10";l.Connect(legit,sw);
    var rogue=l.Add(DeviceKind.Server,0,0);rogue.Network.IPv4="10.54.1.20";l.Connect(rogue,sw);
    var pc=l.Add(DeviceKind.Computer,0,0);l.Connect(pc,sw);
    var svc=new WindowsServices(l);
    svc.SetScope(legit,"10.54.1.100","10.54.1.110",24,"10.54.1.1","10.54.1.10");
    svc.SetScope(rogue,"10.54.1.200","10.54.1.210",24,"10.54.1.20","10.54.1.20");
    return(l,sw,legit,rogue,pc);
}
static string Bindings(LabState l,Device sw)=>Cli(l,sw,"show ip dhcp snooping binding")[0];
static void DhcpSnoopingBlocksRogueServer()
{
    var(l,sw,legit,rogue,pc)=SnoopLab();
    var svc=new WindowsServices(l);
    // Without snooping both servers answer the broadcast.
    T(Rejected(()=>svc.Renew(pc)).Contains("Multiple DHCP offers"));
    T(Cli(l,sw,"show ip dhcp snooping")[0].StartsWith("Switch DHCP snooping is disabled"));
    // Snooping on VLAN 1 with every port untrusted drops both servers' offers.
    var on=Cli(l,sw,"enable","configure terminal","ip dhcp snooping vlan 1","ip dhcp snooping","end");
    T(on[3].Contains("on for VLAN 1"),on[3]);
    var none=Rejected(()=>svc.Renew(pc));
    T(none.Contains($"dropped the reply from {legit.Name} on untrusted port Gi1/0/1 (VLAN 1)")&&none.Contains("Gi1/0/2"),none);
    Eq("",pc.Network.IPv4);
    // Trusting the real server's port lets only its offer through.
    Cli(l,sw,"enable","configure terminal","interface Gi1/0/1","ip dhcp snooping trust","end");
    var lease=svc.AcquireLease(pc);
    Eq("10.54.1.100",lease.Address);
    T(lease.Trace.Any(t=>t.Contains($"dropped the reply from {rogue.Name} on untrusted port Gi1/0/2")),string.Join("\n",lease.Trace));
    Eq(0,rogue.Server.DhcpScopes.Single().Leases.Count);
    var show=Cli(l,sw,"show ip dhcp snooping")[0];
    T(show.Contains("operational on following VLANs:\n1")&&show.Contains("Gi1/0/1                    yes")&&!show.Contains("Gi1/0/2"),show);
    // The lease is learned as a binding on the client's port, with the adapter MAC.
    var table=Bindings(l,sw);
    T(table.Contains(Mac(pc).Replace('-',':'))&&table.Contains("10.54.1.100")&&table.Contains("infinite")&&
      table.Contains("Gi1/0/3")&&table.Contains("Total number of bindings: 1"),table);
    // The shell reports the drop too, and a second renew keeps one binding.
    T(new LabShell(l).Run(pc,"ipconfig /renew").StartsWith("DHCP lease: 10.54.1.100",StringComparison.Ordinal));
    T(Bindings(l,sw).Contains("Total number of bindings: 1"));
    // A binding the client no longer holds is pruned.
    pc.Network.IPv4="";
    T(Bindings(l,sw).Contains("Total number of bindings: 0"),Bindings(l,sw));
    Eq("10.54.1.100",svc.Renew(pc));
    // So is one whose port no longer carries the VLAN.
    l.Links[2].At(sw.Id).AccessVlan=20;
    T(Bindings(l,sw).Contains("Total number of bindings: 0"),Bindings(l,sw));
    l.Links[2].At(sw.Id).AccessVlan=1;
    Eq("10.54.1.100",svc.Renew(pc));
    T(Bindings(l,sw).Contains("Total number of bindings: 1"));
    // A VLAN that is not listed is not checked.
    Cli(l,sw,"enable","configure terminal","ip dhcp snooping vlan 20","no ip dhcp snooping vlan 1","end");
    T(Bindings(l,sw).Contains("Total number of bindings: 0"));
    T(Rejected(()=>svc.Renew(pc)).Contains("Multiple DHCP offers"));
    Cli(l,sw,"enable","configure terminal","ip dhcp snooping vlan 1","end");
    Eq("10.54.1.100",svc.Renew(pc));
    // Turning snooping off clears the table, keeps VLAN and trust settings, and both servers answer again.
    var off=Cli(l,sw,"enable","configure terminal","no ip dhcp snooping","end");
    T(off[2].Contains("binding table was cleared"),off[2]);
    T(Bindings(l,sw).Contains("Total number of bindings: 0"));
    T(Rejected(()=>svc.Renew(pc)).Contains("Multiple DHCP offers"));
    Eq(true,l.Links[0].At(sw.Id).SnoopingTrust);
    // Untrusting the port blocks the real server again.
    Cli(l,sw,"enable","configure terminal","ip dhcp snooping","interface Gi1/0/1","no ip dhcp snooping trust","end");
    Eq(null,l.Links[0].At(sw.Id).SnoopingTrust);
    T(Rejected(()=>svc.Renew(pc)).Contains("untrusted port Gi1/0/1"));
}
static void DhcpSnoopingRelayPaths()
{
    // PC01 -- SW01 -- R01 (helper) -- SW02 -- SRV01: snooping on either switch checks the port the reply enters by.
    var l=new LabState();
    var pc=l.Add(DeviceKind.Computer,0,0);var sw1=l.Add(DeviceKind.Switch,0,0);var r=l.Add(DeviceKind.Router,0,0);
    var sw2=l.Add(DeviceKind.Switch,0,0);var srv=l.Add(DeviceKind.Server,0,0);
    l.Connect(sw1,r);l.Connect(pc,sw1);l.Connect(r,sw2);l.Connect(sw2,srv);
    var rc=new RouterConsole(l,r);
    foreach(var cmd in new[]{"enable","configure terminal","interface Gi0/0","ip address 10.54.10.1 /24","ip helper-address 10.54.30.10",
        "interface Gi0/1","ip address 10.54.30.1 /24","end"})T(rc.Execute(cmd).Succeeded,cmd);
    srv.Network.IPv4="10.54.30.10";srv.Network.Gateway4="10.54.30.1";
    var svc=new WindowsServices(l);
    svc.SetScope(srv,"10.54.10.100","10.54.10.110",24,"10.54.10.1","");
    // Client side: the relay's reply enters SW01 on the router-facing port Gi1/0/1.
    Cli(l,sw1,"enable","configure terminal","ip dhcp snooping vlan 1","ip dhcp snooping","end");
    var drop=Rejected(()=>svc.Renew(pc));
    T(drop.Contains($"{sw1.Name}: DHCP snooping dropped the reply from {r.Name} on untrusted port Gi1/0/1 (VLAN 1)"),drop);
    Cli(l,sw1,"enable","configure terminal","interface Gi1/0/1","ip dhcp snooping trust","end");
    var lease=svc.AcquireLease(pc);
    T(lease.Relayed);Eq("10.54.10.100",lease.Address);
    T(Bindings(l,sw1).Contains("Gi1/0/2")&&Bindings(l,sw1).Contains("Total number of bindings: 1"),Bindings(l,sw1));
    // Server side: SW02 sees the server's reply on its server port Gi1/0/2 and drops it until trusted.
    Cli(l,sw2,"enable","configure terminal","ip dhcp snooping vlan 1","ip dhcp snooping","end");
    drop=Rejected(()=>svc.Renew(pc));
    T(drop.Contains($"{sw2.Name}: DHCP snooping dropped the reply from {srv.Name} on untrusted port Gi1/0/2 (VLAN 1)"),drop);
    Cli(l,sw2,"enable","configure terminal","interface Gi1/0/2","ip dhcp snooping trust","end");
    Eq("10.54.10.100",svc.Renew(pc));
    // The relayed lease is learned on SW01 only; SW02 never sees the client's frames.
    T(Bindings(l,sw2).Contains("Total number of bindings: 0"),Bindings(l,sw2));
}
static void DhcpSnoopingEtherChannelReply()
{
    // SW01 =(Po1: Gi1/0/1, Gi1/0/2)= SW02. PCs on SW01, the DHCP server on SW02. Each sender's frames pick a bundle member
    // from the last byte of its own MAC, so the server's reply can cross a different member than the client's discover did.
    // MACs hash the device ID. With random IDs, all four PCs shared the server's member 1 time in 16 and this test failed,
    // so the IDs are pinned. Last MAC byte parity: SRV ...01 even; PCs ...02, ...04, ...05, ...07 even; ...03 and ...06 odd.
    static Guid Id(int n)=>Guid.Parse($"00000000-0000-4000-8000-{n:x12}");
    (LabState l,Device s1,Device s2,Device[] pcs,Device srv,Link m1,Link m2) Pinned(params int[] pcIds)
    {
        var l=new LabState();
        var s1=l.Add(DeviceKind.Switch,0,0);var s2=l.Add(DeviceKind.Switch,0,0);
        var m1=l.Connect(s1,s2);var m2=l.Connect(s1,s2);
        Device Host(DeviceKind kind,string name,int id,string ip,Device sw){var d=new Device{Kind=kind,Name=name,Id=Id(id)};d.Network.IPv4=ip;l.Devices.Add(d);l.Connect(d,sw);return d;}
        var pcs=pcIds.Select((n,i)=>Host(DeviceKind.Computer,$"PC{i+1:00}",n,$"10.40.0.{11+i}",s1)).ToArray();
        var srv=Host(DeviceKind.Server,"SRV01",1,"10.40.0.100",s2);
        Bundle(l,s1,"on","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"on","Gi1/0/1","Gi1/0/2");
        return(l,s1,s2,pcs,srv,m1,m2);
    }
    string Parity(Device d)=>(Convert.ToByte(Mac(d)[^2..],16)%2==0)?"even":"odd";
    // The member a frame from `from` uses on the switch `at` on its way to `to`.
    Guid Member(LabState lab,Device from,Device to,Device at)
    {
        var net=new NetworkEngine(lab);
        return net.Neighbors(net.Interfaces(from).Single()).Single(n=>n.Interface.Device==to).Path.Single(p=>p.DeviceId==at.Id).CableId;
    }
    bool Crosses(LabState lab,Device pc,Device srv,Device s1,Device s2)=>Member(lab,pc,srv,s2)!=Member(lab,srv,pc,s1);

    // The failing layout, reproduced: every PC's MAC has the server's parity, so every discover and reply share a member.
    var same=Pinned(2,4,5,7);
    Eq("even",Parity(same.srv));
    T(same.pcs.All(p=>Parity(p)=="even"&&!Crosses(same.l,p,same.srv,same.s1,same.s2)));

    // The pinned layout: PC02 (...03) is odd, so its discover and the server's reply use different members.
    var(l,s1,s2,pcs,srv,m1,m2)=Pinned(2,3,4,6);
    Eq("even,odd,even,odd",string.Join(",",pcs.Select(Parity)));
    Eq("False,True,False,True",string.Join(",",pcs.Select(p=>Crosses(l,p,srv,s1,s2))));
    var svc=new WindowsServices(l);
    svc.SetScope(srv,"10.40.0.150","10.40.0.160",24,"","");
    var pc=pcs[1];
    pc.Network.IPv4="";
    var replyMember=Member(l,srv,pc,s1);
    T(replyMember!=Member(l,pc,srv,s2));
    string Alias(Guid cable)=>cable==m1.Id?"Gi1/0/1":"Gi1/0/2";
    var other=Alias(replyMember==m1.Id?m2.Id:m1.Id);
    // Trusting only the member the discover used is not enough: the reply enters on the other member and is dropped.
    Cli(l,s1,"enable","configure terminal","ip dhcp snooping vlan 1","ip dhcp snooping",$"interface {other}","ip dhcp snooping trust","end");
    var drop=Rejected(()=>svc.Renew(pc));
    T(drop.Contains($"untrusted port {Alias(replyMember)} (VLAN 1)"),drop);
    // Trusting the member the reply uses lets it through; trusting the port-channel trusts every member.
    Cli(l,s1,"enable","configure terminal",$"interface {other}","no ip dhcp snooping trust",$"interface {Alias(replyMember)}","ip dhcp snooping trust","end");
    Eq("10.40.0.150",svc.Renew(pc));
    Cli(l,s1,"enable","configure terminal",$"interface {Alias(replyMember)}","no ip dhcp snooping trust","interface port-channel 1","ip dhcp snooping trust","end");
    Eq(true,m1.At(s1.Id).SnoopingTrust);Eq(true,m2.At(s1.Id).SnoopingTrust);
    Eq("10.40.0.150",svc.Renew(pc));
    T(Bindings(l,s1).Contains("Total number of bindings: 1"));
}
static void DhcpSnoopingUnreachableReply()
{
    // SRV01's port admits only another MAC (violation protect), so PC01's discover reaches SRV01 but the reply cannot leave it.
    var(l,sw,legit,rogue,pc)=SnoopLab();
    rogue.Online=false;
    var svc=new WindowsServices(l);
    Cli(l,sw,"enable","configure terminal","interface Gi1/0/1","switchport port-security","switchport port-security violation protect",
        $"switchport port-security mac-address {PortSecurity.Dotted(Mac(rogue))}","end");
    void Unchanged(string why)
    {
        var error=Rejected(()=>svc.Renew(pc));
        T(error.Contains($"{legit.Name}: the DHCP reply cannot reach {pc.Name} on the local segment."),$"{why}: {error}");
        Eq("",pc.Network.IPv4);
        Eq(0,legit.Server.DhcpScopes.Single().Leases.Count);
        T(Bindings(l,sw).Contains("Total number of bindings: 0"),Bindings(l,sw));
    }
    Unchanged("without snooping");
    // With snooping on and the server's port trusted, the unreachable reply still leases nothing and learns no binding.
    Cli(l,sw,"enable","configure terminal","ip dhcp snooping vlan 1","ip dhcp snooping","interface Gi1/0/1","ip dhcp snooping trust","end");
    Unchanged("with snooping");
    // Admitting the server's MAC restores the lease.
    Cli(l,sw,"enable","configure terminal","interface Gi1/0/1","switchport port-security maximum 2",
        $"switchport port-security mac-address {PortSecurity.Dotted(Mac(legit))}","end");
    Eq("10.54.1.100",svc.Renew(pc));
    T(Bindings(l,sw).Contains("Total number of bindings: 1"));
}
static void DhcpSnoopingConfigAndFiles()
{
    var(l,sw,legit,rogue,pc)=SnoopLab();
    var cli=Cli(l,sw,"enable","configure terminal","ip dhcp snooping vlan 1,10-12","ip dhcp snooping","interface Gi1/0/1","ip dhcp snooping trust","end",
        "show running-config");
    var running=cli[^1];
    T(running.Contains("ip dhcp snooping vlan 1,10-12\nip dhcp snooping\n!")&&running.Contains("interface Gi1/0/1\n")&&
      running.Contains(" ip dhcp snooping trust"),running);
    Eq("10.54.1.100",new WindowsServices(l).Renew(pc));
    // Startup-config saves it; reload restores it and starts with an empty binding table.
    var saved=Cli(l,sw,"enable","copy running-config startup-config","show startup-config")[2];
    T(saved.Contains("ip dhcp snooping vlan 1,10-12")&&saved.Contains("ip dhcp snooping\n")&&saved.Contains(" ip dhcp snooping trust"),saved);
    Cli(l,sw,"enable","configure terminal","no ip dhcp snooping","no ip dhcp snooping vlan 1-12","interface Gi1/0/1","no ip dhcp snooping trust","end");
    T(!Cli(l,sw,"enable","show running-config")[1].Contains("snooping"));
    T(Rejected(()=>new WindowsServices(l).Renew(pc)).Contains("Multiple DHCP offers"));
    T(Cli(l,sw,"enable","reload confirm")[1].Contains("Restored"));
    Eq(true,sw.DhcpSnooping);T(sw.SnoopingVlans!.SequenceEqual([1,10,11,12]));Eq(true,l.Links[0].At(sw.Id).SnoopingTrust);
    T(Bindings(l,sw).Contains("Total number of bindings: 0"));
    Eq("10.54.1.100",new WindowsServices(l).Renew(pc));
    T(Bindings(l,sw).Contains("Total number of bindings: 1"));
    Cli(l,sw,"enable","reload confirm");
    T(Bindings(l,sw).Contains("Total number of bindings: 0"),Bindings(l,sw));
    Eq("10.54.1.100",new WindowsServices(l).Renew(pc));
    // Save and reopen keeps the settings; bindings are runtime state and are not saved.
    var text=Persistence.Encode(l);
    T(text.Contains("\"DhcpSnooping\": true")&&text.Contains("\"SnoopingTrust\": true")&&!text.Contains("SnoopingBindings"),text);
    var copy=Persistence.Decode(text);var csw=copy.Get(sw.Id);
    Eq(true,csw.DhcpSnooping);T(csw.SnoopingVlans!.SequenceEqual([1,10,11,12]));Eq(true,copy.Links[0].At(sw.Id).SnoopingTrust);
    T(Bindings(copy,csw).Contains("Total number of bindings: 0"));
    Eq("10.54.1.100",new WindowsServices(copy).Renew(copy.Get(pc.Id)));
    T(Bindings(copy,csw).Contains("Total number of bindings: 1"));
    // A lab that never used snooping writes none of the new fields.
    var plain=Persistence.Encode(SnoopLab().l);
    T(!plain.Contains("Snooping"),plain);
    // CLI errors.
    var c=new SwitchConsole(l,sw);
    foreach(var line in new[]{"enable","configure terminal"})T(c.Execute(line).Succeeded);
    T(!c.Execute("ip dhcp snooping vlan 0").Succeeded);T(!c.Execute("ip dhcp snooping vlan 4095").Succeeded);
    T(!c.Execute("ip dhcp snooping trust").Succeeded);
    T(c.Execute("no ip dhcp snooping").Succeeded);T(!c.Execute("no ip dhcp snooping").Succeeded);
    T(c.Execute("no ip dhcp snooping vlan 1-12").Succeeded);T(!c.Execute("no ip dhcp snooping vlan 1").Succeeded);
    Eq(null,sw.SnoopingVlans);
    T(c.Execute("ip dhcp snooping").Text.Contains("no VLANs are listed"));
    // Bad lab files are rejected when opened.
    void Bad(Action<LabState,Device> edit)
    {
        var(lab,s,_,_,_)=SnoopLab();
        Cli(lab,s,"enable","configure terminal","ip dhcp snooping vlan 1","ip dhcp snooping","interface Gi1/0/1","ip dhcp snooping trust","end");
        Persistence.Decode(Persistence.Encode(lab));
        edit(lab,s);
        Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    }
    Bad((_,s)=>s.DhcpSnooping=false);
    Bad((_,s)=>s.SnoopingVlans=[]);
    Bad((_,s)=>s.SnoopingVlans=[0]);Bad((_,s)=>s.SnoopingVlans=[4095]);Bad((_,s)=>s.SnoopingVlans=[1,1]);
    Bad((_,s)=>s.SnoopingVlans=Enumerable.Range(1,DhcpSnooping.MaxVlans+1).ToList());
    Bad((lab,s)=>lab.Links[0].At(s.Id).SnoopingTrust=false);
    Bad((lab,_)=>{var srv=lab.Devices.First(d=>d.Kind==DeviceKind.Server);lab.Links.First(k=>k.Has(srv.Id)).At(srv.Id).SnoopingTrust=true;});
    Bad((lab,_)=>{var srv=lab.Devices.First(d=>d.Kind==DeviceKind.Server);srv.DhcpSnooping=true;});
    Bad((lab,_)=>{var srv=lab.Devices.First(d=>d.Kind==DeviceKind.Server);srv.SnoopingVlans=[1];});
    Bad((lab,s)=>s.StartupConfig=new(s.Name,[],[],null,DhcpSnooping:false));
    Bad((lab,s)=>s.StartupConfig=new(s.Name,[],[],null,DhcpSnooping:true,SnoopingVlans:[0]));
    Bad((lab,s)=>s.StartupConfig=new(s.Name,[new(lab.Links[0].Id,true,1,[],new()){SnoopingTrust=false}],[]));
}

static void VrrpGatewayAppliesIngressAcl()
{
    var(l,r1,r2,_,pc,srv,lan1,_)=VrrpOspfLab();
    T(new NetworkEngine(l).Send(pc,srv.Network.IPv4).Success);
    foreach(var r in new[]{r1,r2})
        Rcli(l,r,"enable","configure terminal","ip access-list extended OFFICE","deny ip any host 10.9.0.10",
            "permit ip any any","interface Gi0/0","ip access-group OFFICE in","end");
    var denied=new NetworkEngine(l).Send(pc,srv.Network.IPv4);
    T(!denied.Success&&denied.Message.Contains("OFFICE")&&denied.Message.Contains(r1.Name),denied.Message);
    lan1.Enabled=false;
    var failoverDenied=new NetworkEngine(l).Send(pc,srv.Network.IPv4);
    T(!failoverDenied.Success&&failoverDenied.Message.Contains("OFFICE")&&failoverDenied.Message.Contains(r2.Name),failoverDenied.Message);
}

static void VrrpOspfTakeoverAndRestore()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    string State(LabState l,Device r)=>RShow(l,r,"show vrrp brief").Split('\n')[1];
    string[] Trace(LabState l,Device pc)=>Hops(new Traceroute(l).Run(pc,"10.9.0.10"));
    string Arp(LabState l,Device pc)=>new LabShell(l).Run(pc,"arp -a");
    var(l,r1,r2,r3,pc,srv,lan1,up1)=VrrpOspfLab();

    // Healthy: R01 (priority 110) is master. Hop 1 is R01's own address, not the virtual gateway, as a real router sources time exceeded.
    T(State(l,r1).Contains("Master  10.1.0.2")&&State(l,r2).Contains("Backup  10.1.0.2"),State(l,r1)+"\n"+State(l,r2));
    var healthy=new[]{"  1"+Ok+"10.1.0.2","  2"+Ok+"10.0.13.2","  3"+Ok+"10.9.0.10"};
    T(Trace(l,pc).SequenceEqual(healthy),string.Join("\n",Trace(l,pc)));
    T(new LabShell(l).Run(pc,"ping 10.9.0.10").StartsWith("PASS")&&Arp(l,pc).Contains("10.1.0.1           00-00-5E-00-01-0A"),Arp(l,pc));
    T(RShow(l,r3,"show ip route").Contains("O  10.1.0.0/24 [110/2] via 10.0.13.1, Gi0/0"));

    // Takeover: R01's LAN cable fails. R02 becomes master, OSPF moves the return route to R02, the PC keeps its gateway and virtual MAC.
    lan1.Enabled=false;
    T(State(l,r1).Contains("Init")&&State(l,r2).Contains("Master  10.1.0.3"),State(l,r1)+"\n"+State(l,r2));
    var takeover=new[]{"  1"+Ok+"10.1.0.3","  2"+Ok+"10.0.23.2","  3"+Ok+"10.9.0.10"};
    T(Trace(l,pc).SequenceEqual(takeover),string.Join("\n",Trace(l,pc)));
    var ping=new LabShell(l).Run(pc,"ping 10.9.0.10");
    T(ping.StartsWith("PASS")&&ping.Contains("RTR02 [VRRP 10 master]"),ping);
    T(Arp(l,pc).Contains("10.1.0.1           00-00-5E-00-01-0A"),Arp(l,pc));
    T(RShow(l,r3,"show ip route").Contains("O  10.1.0.0/24 [110/2] via 10.0.23.1, Gi0/1"));

    // Save and reopen during the failover: the reopened lab is still on R02 and traces the same way.
    var back=Persistence.Decode(Persistence.Encode(l));
    Device B(string name)=>back.Devices.Single(d=>d.Name==name);
    T(Persistence.Encode(back)==Persistence.Encode(l));
    T(State(back,B("RTR02")).Contains("Master  10.1.0.3")&&Trace(back,B("PC01")).SequenceEqual(takeover));

    // Restore: R01 preempts (the default) and everything returns to the healthy state, in the original lab and the reopened one.
    lan1.Enabled=true;
    T(State(l,r1).Contains("Master  10.1.0.2")&&State(l,r2).Contains("Backup  10.1.0.2"));
    T(Trace(l,pc).SequenceEqual(healthy)&&RShow(l,r3,"show ip route").Contains("O  10.1.0.0/24 [110/2] via 10.0.13.1, Gi0/0"));
    back.Links.Single(k=>k.Has(B("RTR01").Id)&&k.Has(B("SW01").Id)).Enabled=true;
    T(Trace(back,B("PC01")).SequenceEqual(healthy));
    // Without preemption R02 keeps the role after R01 comes back.
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","no vrrp 10 preempt","end");
    RCli(l,r2,"enable","configure terminal","interface Gi0/0","no vrrp 10 preempt","end");
    lan1.Enabled=false;
    T(State(l,r2).Contains("Master  10.1.0.3"));
    lan1.Enabled=true;
    T(State(l,r2).Contains("Master  10.1.0.3")&&Trace(l,pc).SequenceEqual(takeover),State(l,r2));
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","vrrp 10 preempt","end");
    T(State(l,r1).Contains("Master  10.1.0.2"));

    // No object tracking: losing R01's uplink leaves it master with no route, as the guide says.
    up1.Enabled=false;
    T(State(l,r1).Contains("Master")&&new NetworkEngine(l).Send(pc,"10.9.0.10").Message.Contains("RTR01 has no route to 10.9.0.10"));
    T(Hops(new Traceroute(l).Run(pc,"10.9.0.10")).SequenceEqual(new[]{"  1"+Ok+"10.1.0.2","  2  10.1.0.2  reports: Destination net unreachable."}));
    // The usual design fix: let R01 and R02 peer across the LAN, so the master reroutes through the backup.
    foreach(var r in new[]{r1,r2})RCli(l,r,"enable","configure terminal","router ospf 1","no passive-interface Gi0/0","end");
    T(RShow(l,r1,"show ip ospf neighbor").Contains("2.2.2.2"));
    T(Trace(l,pc).SequenceEqual(new[]{"  1"+Ok+"10.1.0.2","  2"+Ok+"10.1.0.3","  3"+Ok+"10.0.23.2","  4"+Ok+"10.9.0.10"}),string.Join("\n",Trace(l,pc)));
}
static (LabState l,Device r1,Device r2,Device r3,Device pc,Device srv,Link lan1,Link up1) VrrpOspfLab()
{
    // PC01 -- SW01 -- R01 (10.1.0.2, priority 110) / R02 (10.1.0.3) share virtual gateway 10.1.0.1 (VRRP 10).
    // R01 and R02 each have an OSPF uplink to R03, which serves SRV01 on 10.9.0.0/24.
    var l=new LabState();
    var r1=l.Add(DeviceKind.Router,0,0);var r2=l.Add(DeviceKind.Router,0,0);var r3=l.Add(DeviceKind.Router,0,0);
    var sw=l.Add(DeviceKind.Switch,0,0);var pc=l.Add(DeviceKind.Computer,0,0);var srv=l.Add(DeviceKind.Server,0,0);
    var lan1=l.Connect(r1,sw);var up1=l.Connect(r1,r3);l.Connect(r2,sw);l.Connect(r2,r3);l.Connect(r3,srv);l.Connect(pc,sw);
    pc.Network.IPv4="10.1.0.10";pc.Network.Gateway4="10.1.0.1";srv.Network.IPv4="10.9.0.10";srv.Network.Gateway4="10.9.0.1";
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","ip address 10.1.0.2 255.255.255.0","vrrp 10 ip 10.1.0.1","vrrp 10 priority 110",
        "interface Gi0/1","ip address 10.0.13.1 255.255.255.252","exit","router ospf 1","router-id 1.1.1.1","network 10.0.0.0 0.255.255.255 area 0","network 10.1.0.0 0.0.0.255 area 0","passive-interface Gi0/0","end");
    RCli(l,r2,"enable","configure terminal","interface Gi0/0","ip address 10.1.0.3 255.255.255.0","vrrp 10 ip 10.1.0.1",
        "interface Gi0/1","ip address 10.0.23.1 255.255.255.252","exit","router ospf 1","router-id 2.2.2.2","network 10.0.0.0 0.255.255.255 area 0","network 10.1.0.0 0.0.0.255 area 0","passive-interface Gi0/0","end");
    RCli(l,r3,"enable","configure terminal","interface Gi0/0","ip address 10.0.13.2 255.255.255.252","interface Gi0/1","ip address 10.0.23.2 255.255.255.252",
        "interface Gi0/2","ip address 10.9.0.1 255.255.255.0","exit","router ospf 1","router-id 3.3.3.3","network 10.0.0.0 0.255.255.255 area 0","passive-interface Gi0/2","end");
    return(l,r1,r2,r3,pc,srv,lan1,up1);
}
static (LabState l,Device r1,Device r2,Device pc,Device srv) VrrpLab(bool groups=true)
{
    // PC01 -- SW01 -- R01/R02 -- SW02 -- SRV01. Users use 10.50.10.1, the server 10.50.20.1; both are VRRP virtual addresses.
    var l=new LabState();
    var r1=l.Add(DeviceKind.Router,0,0);var r2=l.Add(DeviceKind.Router,0,0);
    var sw1=l.Add(DeviceKind.Switch,0,0);var sw2=l.Add(DeviceKind.Switch,0,0);
    var pc=l.Add(DeviceKind.Computer,0,0);var srv=l.Add(DeviceKind.Server,0,0);
    l.Connect(r1,sw1);l.Connect(r1,sw2);l.Connect(r2,sw1);l.Connect(r2,sw2);l.Connect(pc,sw1);l.Connect(srv,sw2);
    pc.Network.IPv4="10.50.10.10";pc.Network.Gateway4="10.50.10.1";
    srv.Network.IPv4="10.50.20.10";srv.Network.Gateway4="10.50.20.1";
    foreach(var (r,host,pri) in new[]{(r1,2,"110"),(r2,3,"100")})
        Vcli(l,r,new[]{"enable","configure terminal",
            "interface Gi0/0",$"ip address 10.50.10.{host} /24",
            "interface Gi0/1",$"ip address 10.50.20.{host} /24"}
            .Concat(groups?new[]{"interface Gi0/0","vrrp 1 ip 10.50.10.1",$"vrrp 1 priority {pri}","interface Gi0/1","vrrp 2 ip 10.50.20.1",$"vrrp 2 priority {pri}"}:[])
            .Append("end").ToArray());
    return(l,r1,r2,pc,srv);
}
static string Brief(LabState l,Device r)=>Vcli(l,r,"show vrrp brief")[0];
static void VrrpGatewayFailover()
{
    var(l0,_,_,pc0,_)=VrrpLab(groups:false);
    var none=new NetworkEngine(l0).Send(pc0,"10.50.20.10");
    T(!none.Success&&none.Message.Contains("ARP for 10.50.10.1 got no reply.")&&!none.Message.Contains("VRRP"),none.Message);
    var(l,r1,r2,pc,srv)=VrrpLab();
    var net=new NetworkEngine(l);
    // R01 has the higher priority, so it answers for both virtual addresses.
    var first=net.Send(pc,"10.50.20.10",learnArp:true);
    T(first.Success,first.Message);
    T(first.Trace.Any(t=>t.StartsWith("ARP 10.50.10.1: ")&&t.EndsWith($"{r1.Name} [VRRP 1 master]")),string.Join("\n",first.Trace));
    T(Brief(l,r1).Contains("Gi0/0       1    110       Y    Master  10.50.10.2       10.50.10.1"),Brief(l,r1));
    T(Brief(l,r2).Contains("Gi0/0       1    100       Y    Backup  10.50.10.2       10.50.10.1"),Brief(l,r2));
    var arp=net.ArpEntries(pc).Single(a=>a.Address=="10.50.10.1");
    Eq("00-00-5E-00-01-01",arp.PhysicalAddress);
    // The virtual address answers pings, from the master.
    var gw=net.Send(pc,"10.50.10.1");
    T(gw.Success&&gw.ResponderId==r1.Id,gw.Message);
    var routed=net.Send(srv,"10.50.10.1");
    T(routed.Success&&routed.ResponderId==r1.Id,routed.Message);
    // R01 fails: R02 takes over. The PC keeps its gateway and its ARP entry, because the virtual MAC does not change.
    r1.Online=false;
    var failover=net.Send(pc,"10.50.20.10");
    T(failover.Success,failover.Message);
    T(failover.Trace.Any(t=>t.EndsWith($"{r2.Name} [VRRP 1 master]")),string.Join("\n",failover.Trace));
    Eq("10.50.10.1",pc.Network.Gateway4);
    Eq("00-00-5E-00-01-01",net.ArpEntries(pc).Single(a=>a.Address=="10.50.10.1").PhysicalAddress);
    T(Brief(l,r2).Contains("Master  10.50.10.3"),Brief(l,r2));
    T(new LabShell(l).Run(pc,"arp -a").Contains("10.50.10.1         00-00-5E-00-01-01"),new LabShell(l).Run(pc,"arp -a"));
    // R01 returns with preemption on (the default) and takes the role back.
    r1.Online=true;
    T(Brief(l,r1).Contains("Master  10.50.10.2"));
    // Without preemption a recovered higher-priority router waits as backup until the master fails.
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","no vrrp 1 preempt","end");
    r1.Online=false;T(Brief(l,r2).Contains("Gi0/0       1    100       Y    Master"));
    r1.Online=true;
    var brief=Brief(l,r1);
    T(brief.Contains("Gi0/0       1    110            Backup  10.50.10.3       10.50.10.1"),brief);
    T(Vcli(l,r1,"show vrrp")[0].Contains("Preemption disabled")&&Vcli(l,r1,"show vrrp")[0].Contains($"Master Router is 10.50.10.3 ({r2.Name}), priority is 100"));
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","vrrp 1 preempt","end");
    T(Brief(l,r1).Contains("Gi0/0       1    110       Y    Master"));
    // Shutting the master's interface fails over too, and the shut interface shows Init.
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","shutdown","end");
    T(Brief(l,r1).Contains("Init"),Brief(l,r1));
    // R01 is still master for the server side, but has lost its route back to users: tracking is not simulated,
    // so lower R01's server-side priority by hand, as object tracking would.
    var oneWay=net.Send(pc,"10.50.20.10");
    T(!oneWay.Success&&oneWay.Message==$"Reply failed: {r1.Name} has no route to 10.50.10.10.",oneWay.Message);
    Vcli(l,r1,"enable","configure terminal","interface Gi0/1","vrrp 2 priority 90","end");
    T(net.Send(pc,"10.50.20.10").Success);
    // With every router in the group down, the failure says so.
    r2.Online=false;
    var dead=net.Send(pc,"10.50.20.10");
    T(!dead.Success&&dead.Message.Contains("ARP for 10.50.10.1 got no reply. VRRP group 1 (10.50.10.1) has no router available to answer: no router configured for it is up on this LAN."),dead.Message);
    T(net.ArpEntries(pc).All(a=>a.Address!="10.50.10.1"));
    r2.Online=true;
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","no shutdown","interface Gi0/1","vrrp 2 priority 110","end");
    T(net.Send(pc,"10.50.20.10").Success);
    // The address owner counts as priority 255, preempts even with preemption off, and answers with the virtual MAC.
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","vrrp 3 ip 10.50.10.3","vrrp 3 priority 254","end");
    Vcli(l,r2,"enable","configure terminal","interface Gi0/0","vrrp 3 ip 10.50.10.3","no vrrp 3 preempt","end");
    var owner=Vcli(l,r2,"show vrrp")[0];
    T(owner.Contains("Gi0/0 - Group 3\n  State is Master\n  Virtual IP address is 10.50.10.3\n  Virtual MAC address is 00-00-5E-00-01-03\n  Priority is 255 (address owner)\n  Preemption enabled"),owner);
    T(net.Send(pc,"10.50.10.3",learnArp:true).Success);
    Eq("00-00-5E-00-01-03",net.ArpEntries(pc).Single(a=>a.Address=="10.50.10.3").PhysicalAddress);
    r2.Online=false;T(Brief(l,r1).Contains("Gi0/0       3    254       Y    Master"));
    r2.Online=true;T(Brief(l,r2).Contains("Gi0/0       3    255  Y         Master"),Brief(l,r2));
}
static void VrrpSegmentsAndPreemption()
{
    // Two LANs that never meet reuse group 1 and 10.50.10.1. Each elects its own master.
    var l=new LabState();
    var swA=l.Add(DeviceKind.Switch,0,0);var swB=l.Add(DeviceKind.Switch,0,0);
    var rA=l.Add(DeviceKind.Router,0,0);var rB=l.Add(DeviceKind.Router,0,0);
    var pcA=l.Add(DeviceKind.Computer,0,0);var pcB=l.Add(DeviceKind.Computer,0,0);
    l.Connect(rA,swA);l.Connect(rB,swB);l.Connect(pcA,swA);l.Connect(pcB,swB);
    Vcli(l,rA,"enable","configure terminal","interface Gi0/0","ip address 10.50.10.2 /24","vrrp 1 ip 10.50.10.1","vrrp 1 priority 200","end");
    Vcli(l,rB,"enable","configure terminal","interface Gi0/0","ip address 10.50.10.3 /24","vrrp 1 ip 10.50.10.1","end");
    foreach(var host in new[]{pcA,pcB}){host.Network.IPv4=host==pcA?"10.50.10.10":"10.50.10.11";host.Network.Gateway4="10.50.10.1";}
    var net=new NetworkEngine(l);
    var a=net.Send(pcA,"10.50.10.1");var b=net.Send(pcB,"10.50.10.1");
    T(a.Success&&a.ResponderId==rA.Id,a.Message);
    T(b.Success&&b.ResponderId==rB.Id,b.Message);
    T(Brief(l,rA).Contains("Master  10.50.10.2")&&Brief(l,rB).Contains("Master  10.50.10.3"),Brief(l,rB));
    // Losing LAN B's only router fails LAN B alone.
    rB.Online=false;
    var lost=net.Send(pcB,"10.50.10.1");
    T(!lost.Success&&lost.Message.Contains("VRRP group 1 (10.50.10.1) has no router available to answer: no router configured for it is up on this LAN."),lost.Message);
    T(net.Send(pcA,"10.50.10.1").Success);
    // Preemption is decided per backup: a higher backup that may not preempt does not stop a lower one that may.
    var(lab,r1,r2,pc,srv)=VrrpLab();
    var r3=lab.Add(DeviceKind.Router,0,0);
    var sw1=lab.Devices.First(d=>d.Kind==DeviceKind.Switch);
    lab.Connect(r3,sw1);
    Vcli(lab,r1,"enable","configure terminal","interface Gi0/0","vrrp 1 priority 150","no vrrp 1 preempt","end");
    Vcli(lab,r2,"enable","configure terminal","interface Gi0/0","vrrp 1 priority 120","end");
    Vcli(lab,r3,"enable","configure terminal","interface Gi0/0","ip address 10.50.10.4 /24","vrrp 1 ip 10.50.10.1","vrrp 1 priority 100","end");
    // Only R03 is up at first, so it becomes master.
    r1.Online=false;r2.Online=false;
    T(Brief(lab,r3).Contains("Master  10.50.10.4"),Brief(lab,r3));
    r1.Online=true;r2.Online=true;
    T(Brief(lab,r2).Contains("Gi0/0       1    120       Y    Master  10.50.10.3"),Brief(lab,r2));
    T(Brief(lab,r1).Contains("Gi0/0       1    150            Backup  10.50.10.3"),Brief(lab,r1));
}
static void VrrpConfigAndFiles()
{
    var(l,r1,r2,pc,srv)=VrrpLab();
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","no vrrp 1 preempt","end");
    var running=Vcli(l,r1,"enable","show running-config")[1];
    T(running.Contains("interface Gi0/0\n ip address 10.50.10.2/24\n vrrp 1 ip 10.50.10.1\n vrrp 1 priority 110\n no vrrp 1 preempt"),running);
    T(!Vcli(l,r2,"enable","show running-config")[1].Contains("priority 100"));
    // Startup-config saves groups; reload restores them, and running edits do not leak into the saved copy.
    Vcli(l,r1,"enable","copy running-config startup-config");
    Vcli(l,r1,"enable","configure terminal","interface Gi0/0","vrrp 1 priority 50","no vrrp 1","end");
    T(Vcli(l,r1,"enable","show startup-config")[1].Contains(" vrrp 1 priority 110"));
    Eq(null,l.Links[0].At(r1.Id).Network.Vrrp);
    T(Vcli(l,r1,"enable","reload confirm")[1].StartsWith("Reloaded"));
    Eq(110,l.Links[0].At(r1.Id).Network.Vrrp!.Single().Priority);
    // The cable inspector keeps VRRP groups it does not show.
    var link=l.Links[0];
    // The inspector's address editor builds a fresh address from its fields.
    PortEdit Edit(Port p)=>new(p.Enabled,p.AccessVlan,p.TaggedVlans,new Addressing {IPv4=p.Network.IPv4,Prefix4=p.Network.Prefix4});
    CableSettings.Apply(l,link,true,Edit(link.PortA),Edit(link.PortB));
    Eq(110,l.Links[0].At(r1.Id).Network.Vrrp!.Single().Priority);
    // Save and reopen keeps groups; the election starts fresh.
    var text=Persistence.Encode(l);
    T(text.Contains("\"Vrrp\"")&&text.Contains("\"Preempt\": false"),text);
    var copy=Persistence.Decode(text);
    T(new NetworkEngine(copy).Send(copy.Get(pc.Id),"10.50.20.10").Success);
    T(Brief(copy,copy.Get(r1.Id)).Contains("Gi0/0       1    110            Master"),Brief(copy,copy.Get(r1.Id)));
    T(!Persistence.Encode(VrrpLab(groups:false).l).Contains("Vrrp"));
    // A VLAN subinterface can carry a group too.
    var lab=new LabState();
    var r=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);var host=lab.Add(DeviceKind.Computer,0,0);
    lab.Connect(r,sw).At(sw.Id).TaggedVlans=[10];lab.Connect(host,sw).At(sw.Id).AccessVlan=10;
    Vcli(lab,r,"enable","configure terminal","interface Gi0/0.10","encapsulation dot1q 10","ip address 10.50.110.2 /24","vrrp 10 ip 10.50.110.1","end");
    host.Network.IPv4="10.50.110.10";host.Network.Gateway4="10.50.110.1";
    var tagged=new NetworkEngine(lab).Send(host,"10.50.110.1");
    T(tagged.Success&&tagged.Trace.Any(t=>t.Contains("[802.1Q VLAN 10] [VRRP 10 master]")),string.Join("\n",tagged.Trace));
    T(Brief(lab,r).StartsWith("Interface")&&Brief(lab,r).Contains("Gi0/0.10    10   100       Y    Master"),Brief(lab,r));
    // CLI errors.
    var cli=new RouterConsole(l,r2);
    foreach(var line in new[]{"enable","configure terminal","interface Gi0/0"})T(cli.Execute(line).Succeeded);
    T(cli.Execute("vrrp 0 ip 10.50.10.1").Text.StartsWith("Use a VRRP group number"));
    T(cli.Execute("vrrp 256 ip 10.50.10.1").Text.StartsWith("Use a VRRP group number"));
    T(cli.Execute("vrrp 1 priority 255").Text.Contains("1 to 254"));
    T(cli.Execute("vrrp 1 priority 0").Text.Contains("1 to 254"));
    T(cli.Execute("vrrp 9 priority 120").Text.Contains("Configure vrrp 9 ip <address>"));
    T(cli.Execute("vrrp 9 preempt").Text.Contains("Configure vrrp 9 ip"));
    T(!cli.Execute("no vrrp 9").Succeeded);
    T(cli.Execute("vrrp 9 ip 10.50.20.1").Text.Contains("subnet 10.50.10.0/24"));
    T(cli.Execute("vrrp 9 ip 10.50.10.0").Text.Contains("usable unicast"));
    T(cli.Execute("vrrp 9 ip 10.50.10.255").Text.Contains("usable unicast"));
    T(cli.Execute("vrrp 9 ip 10.50.10.1").Text.Contains("group 1 already uses 10.50.10.1"));
    T(!cli.Execute("vrrp 9 ip 10.50.10.300").Succeeded);
    for(var g=10;g<10+Vrrp.MaxGroupsPerInterface-1;g++)T(cli.Execute($"vrrp {g} ip 10.50.10.{g+100}").Succeeded);
    T(cli.Execute("vrrp 99 ip 10.50.10.99").Text.Contains($"up to {Vrrp.MaxGroupsPerInterface}"));
    T(cli.Execute("no vrrp 10").Succeeded&&cli.Execute("vrrp 99 ip 10.50.10.99").Succeeded);
    T(cli.Execute("no ip address").Succeeded);
    var unaddressed=new RouterConsole(lab,r);
    foreach(var line in new[]{"enable","configure terminal","interface Gi0/0"})T(unaddressed.Execute(line).Succeeded);
    T(unaddressed.Execute("vrrp 1 ip 10.50.10.1").Text.Contains("before adding a VRRP group"));
    var plainLab=VrrpLab(groups:false);
    Eq("No VRRP groups are configured on this router.",Vcli(plainLab.l,plainLab.r1,"show vrrp")[0]);
    // Bad lab files are rejected when opened.
    void Bad(Action<LabState,Device,Device> edit)
    {
        var(lab2,a,_,host2,_)=VrrpLab();
        Persistence.Decode(Persistence.Encode(lab2));
        edit(lab2,a,host2);
        Reject(()=>Persistence.Decode(Persistence.Encode(lab2)));
    }
    List<VrrpGroup> G(Device a,LabState x)=>x.Links[0].At(a.Id).Network.Vrrp!;
    Bad((x,a,_)=>x.Links[0].At(a.Id).Network.Vrrp=[]);
    Bad((x,a,_)=>G(a,x)[0]=G(a,x)[0] with {Group=0});
    Bad((x,a,_)=>G(a,x)[0]=G(a,x)[0] with {Group=256});
    Bad((x,a,_)=>G(a,x)[0]=G(a,x)[0] with {Priority=255});
    Bad((x,a,_)=>G(a,x)[0]=G(a,x)[0] with {Priority=0});
    Bad((x,a,_)=>G(a,x)[0]=G(a,x)[0] with {Address="224.0.0.18"});
    Bad((x,a,_)=>G(a,x)[0]=G(a,x)[0] with {Address="2001:db8::1"});
    Bad((x,a,_)=>G(a,x)[0]=G(a,x)[0] with {Address=null!});
    Bad((x,a,_)=>G(a,x).Add(G(a,x)[0] with {Address="10.50.10.9"}));
    Bad((x,a,_)=>G(a,x).Add(G(a,x)[0] with {Group=7}));
    Bad((x,a,_)=>G(a,x).Add(null!));
    Bad((x,a,_)=>G(a,x).AddRange(Enumerable.Range(20,Vrrp.MaxGroupsPerInterface).Select(g=>new VrrpGroup(g,$"10.50.10.{g+100}"))));
    Bad((x,_,h)=>h.Network.Vrrp=[new(1,"10.50.10.1")]);
    Bad((x,_,h)=>x.Links.First(k=>k.Has(h.Id)).At(h.Id).Network.Vrrp=[new(1,"10.50.10.1")]);
    Bad((x,a,_)=>a.StartupConfig=new(a.Name,[new(x.Links[0].Id,true,1,[],new(){Vrrp=[new(1,"10.50.10.1",300)]})],[]));
    Bad((x,a,_)=>{var sw=x.Devices.First(d=>d.Kind==DeviceKind.Switch);sw.StartupConfig=new(sw.Name,[new(x.Links[0].Id,true,1,[],new(){Vrrp=[new(1,"10.50.10.1")]})],[]);});
}
static void VrrpArpAndOneWaySegments()
{
    // The PC learns both the virtual gateway and the master's own address; neither entry hides the other.
    var(l,r1,r2,pc,srv)=VrrpLab();
    var net=new NetworkEngine(l);
    T(net.Send(pc,"10.50.20.10",learnArp:true).Success);
    T(net.Send(pc,"10.50.10.2",learnArp:true).Success);
    var arp=net.ArpEntries(pc);
    var r1Mac=AdapterMac.Of(net.Adapters(r1).First(a=>a.Address.IPv4=="10.50.10.2"&&a.Vrid is null));
    T(arp.Any(a=>a.Address=="10.50.10.1"&&a.PhysicalAddress=="00-00-5E-00-01-01"),string.Join(",",arp.Select(a=>a.Address+" "+a.PhysicalAddress)));
    T(arp.Any(a=>a.Address=="10.50.10.2"&&a.PhysicalAddress==r1Mac),string.Join(",",arp.Select(a=>a.Address+" "+a.PhysicalAddress)));
    var shown=new LabShell(l).Run(pc,"arp -a");
    T(shown.Contains("10.50.10.1         00-00-5E-00-01-01")&&shown.Contains("10.50.10.2         "+r1Mac),shown);
    // One-way layer 2: SW01 drops every frame R02 sends (port security protect with another MAC secured), but R01's frames
    // still reach R02. R01 never hears R02, and R02 does not count as R01's peer either, so both act as master, as real routers
    // that miss each other's advertisements do. They agree on this whichever one is asked first.
    var sw1=l.Devices.First(d=>d.Kind==DeviceKind.Switch);
    var wire=l.Links.First(k=>k.Has(r2.Id)&&k.Has(sw1.Id));
    var port=wire.At(sw1.Id);
    port.SecurePort=true;port.SecureMaximum=1;port.SecureViolation=SecurityViolation.Protect;port.SecureMacs=["02-00-00-00-00-99"];
    Vcli(l,r2,"enable","configure terminal","interface Gi0/0","vrrp 1 priority 120","end");
    T(Brief(l,r1).Contains("Gi0/0       1    110       Y    Master"),Brief(l,r1));
    T(Brief(l,r2).Contains("Gi0/0       1    120       Y    Master"),Brief(l,r2));
    T(Brief(l,r1).Contains("Gi0/0       1    110       Y    Master"),Brief(l,r1));
    // With both directions open again they form one segment, and the higher priority preempts.
    port.SecurePort=null;port.SecureMaximum=null;port.SecureViolation=null;port.SecureMacs=null;
    T(Brief(l,r2).Contains("Gi0/0       1    120       Y    Master"),Brief(l,r2));
    T(Brief(l,r1).Contains("Gi0/0       1    110       Y    Backup"),Brief(l,r1));
}
static (LabState l,Device pc,Device r,Device s,Device srv) TraceLab()
{
    // PC01 -- R01 -- R02 -- SRV01 over 10.10.1.0/24, 10.10.2.0/24 and 10.10.3.0/24.
    var l=new LabState();var pc=l.Add(DeviceKind.Computer,0,0);pc.Network.IPv4="10.10.1.10";pc.Network.Gateway4="10.10.1.1";
    var srv=l.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.10.3.10";srv.Network.Gateway4="10.10.3.1";
    var r=l.Add(DeviceKind.Router,0,0);var s=l.Add(DeviceKind.Router,0,0);
    l.Connect(pc,r).At(r.Id).Network.IPv4="10.10.1.1";
    l.Connect(srv,s).At(s.Id).Network.IPv4="10.10.3.1";
    var inter=l.Connect(r,s);inter.At(r.Id).Network.IPv4="10.10.2.1";inter.At(s.Id).Network.IPv4="10.10.2.2";
    s.Routes.Add(new("10.10.1.0/24","10.10.2.1"));r.Routes.Add(new("10.10.3.0/24","10.10.2.2"));
    return(l,pc,r,s,srv);
}
static string[] Hops(IReadOnlyList<string> lines)=>lines.Where(x=>System.Text.RegularExpressions.Regex.IsMatch(x,@"^ {0,2}\d+  ")).ToArray();
static void TracertHops()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    const string Lost="     *        *        *     Request timed out.";
    var(l,pc,r,s,srv)=TraceLab();
    var t=new Traceroute(l);
    // Success: each router answers with time exceeded from the interface the probe arrived on, then the destination replies.
    var ok=t.Run(pc,srv.Name);
    Eq($"Tracing route to {srv.Name} [10.10.3.10]",ok[0]);Eq("over a maximum of 30 hops:",ok[1]);
    T(Hops(ok).SequenceEqual(new[]{"  1"+Ok+"10.10.1.1","  2"+Ok+"10.10.2.2","  3"+Ok+"10.10.3.10"}),string.Join("\n",ok));
    T(ok.Contains("Trace complete.")&&ok.Any(x=>x.Contains($"Hop 2: {s.Name} received the probe on Gi0/1 (10.10.2.2)"))&&ok.Any(x=>x.Contains("not simulated")),string.Join("\n",ok));
    Eq("Tracing route to 10.10.3.10 over a maximum of 30 hops",t.Run(pc,"10.10.3.10")[0]);
    T(new NetworkEngine(l).ArpEntries(pc).Any(a=>a.Address=="10.10.1.1"));
    // A router without a route reports Destination net unreachable, and the trace ends.
    r.Routes.Clear();
    var net1=t.Run(pc,"10.10.3.10");
    T(Hops(net1).SequenceEqual(new[]{"  1"+Ok+"10.10.1.1","  2  10.10.1.1  reports: Destination net unreachable."}),string.Join("\n",net1));
    r.Routes.Add(new("10.10.3.0/24","10.10.2.2"));
    // The last router gets no ARP reply for an absent host on its LAN: Destination host unreachable from its arriving interface.
    var host=t.Run(pc,"10.10.3.99");
    T(Hops(host).SequenceEqual(new[]{"  1"+Ok+"10.10.1.1","  2"+Ok+"10.10.2.2","  3  10.10.2.2  reports: Destination host unreachable."}),string.Join("\n",host));
    // With the server off, R02's link to it is down and so is the connected route: Destination net unreachable.
    srv.Online=false;
    T(Hops(t.Run(pc,"10.10.3.10")).Last()=="  3  10.10.2.2  reports: Destination net unreachable.");
    srv.Online=true;
    // The PC cannot reach its own gateway: its own stack reports.
    r.Online=false;
    var local=t.Run(pc,"10.10.3.10");
    T(Hops(local).SequenceEqual(new[]{"  1  10.10.1.10  reports: Destination host unreachable."}),string.Join("\n",local));
    r.Online=true;
    // The server cannot answer back without a gateway: later probes time out up to the hop limit.
    srv.Network.Gateway4="";
    var silent=Hops(t.Run(pc,"10.10.3.10"));
    Eq(30,silent.Length);T(silent[1]=="  2"+Ok+"10.10.2.2"&&silent[2]==$"  3{Lost}"&&silent[29]==$" 30{Lost}",string.Join("\n",silent));
    var shell=new LabShell(l).Run(pc,"tracert -d -h 4 10.10.3.10");
    T(shell.Contains("over a maximum of 4 hops")&&shell.Contains($"  4{Lost}")&&!shell.Contains("  5 "),shell);
    srv.Network.Gateway4="10.10.3.1";
    // R02 has no route back to the PC: its time exceeded reply is lost, so hop 2 times out though the probe passed it.
    s.Routes.Clear();
    var noReturn=Hops(t.Run(pc,"10.10.3.10",3));
    T(noReturn.SequenceEqual(new[]{"  1"+Ok+"10.10.1.1",$"  2{Lost}",$"  3{Lost}"}),string.Join("\n",noReturn));
    s.Routes.Add(new("10.10.1.0/24","10.10.2.1"));
    // Tracing reads the saved topology only: a reopened lab traces the same way.
    var reopened=Persistence.Decode(Persistence.Encode(l));
    var again=Hops(new Traceroute(reopened).Run(reopened.Find(pc.Name)!,srv.Name));
    T(again.SequenceEqual(new[]{"  1"+Ok+"10.10.1.1","  2"+Ok+"10.10.2.2","  3"+Ok+"10.10.3.10"}),string.Join("\n",again));
    // Self, unknown names and bad options.
    T(Hops(t.Run(pc,"10.10.1.10")).SequenceEqual(new[]{"  1"+Ok+"10.10.1.10"}));
    Eq("Unable to resolve target system name NOPE.",t.Run(pc,"NOPE")[0]);
    T(new LabShell(l).Run(pc,"tracert -h 0 10.10.3.10").StartsWith("Usage: tracert"));
    T(new LabShell(l).Run(pc,"tracert -x 10.10.3.10").StartsWith("Usage: tracert"));
    T(new LabShell(l).Run(pc,"ping 10.10.3.10").StartsWith("PASS"));
}
static void TracertFirewallAndLoop()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    const string Lost="     *        *        *     Request timed out.";
    var l=new LabState();var a=l.Add(DeviceKind.Computer,0,0);a.Network.IPv4="10.9.1.5";a.Network.Gateway4="10.9.1.1";
    var b=l.Add(DeviceKind.Server,0,0);b.Network.IPv4="10.9.2.5";b.Network.Gateway4="10.9.2.1";
    var f=l.Add(DeviceKind.Firewall,0,0);l.Connect(a,f).At(f.Id).Network.IPv4="10.9.1.1";l.Connect(b,f).At(f.Id).Network.IPv4="10.9.2.1";
    var t=new Traceroute(l);
    // A firewall that denies the probe drops it silently from its own hop on.
    var denied=t.Run(a,"10.9.2.5",3);
    T(Hops(denied).SequenceEqual(new[]{$"  1{Lost}",$"  2{Lost}",$"  3{Lost}"}),string.Join("\n",denied));
    T(denied.Any(x=>x.Contains("Hop 1 to 3: no answer.")&&x.Contains("default deny")),string.Join("\n",denied));
    // Probes allowed out but replies denied back: the firewall itself answers, the server's echo reply does not get through.
    f.Rules.Add(new("10.9.1.0/24","10.9.2.0/24",Traffic.Icmp,true));
    var oneWay=t.Run(a,"10.9.2.5",3);
    T(Hops(oneWay).SequenceEqual(new[]{"  1"+Ok+"10.9.1.1",$"  2{Lost}",$"  3{Lost}"}),string.Join("\n",oneWay));
    f.Rules.Add(new("10.9.2.0/24","10.9.1.0/24",Traffic.Icmp,true));
    T(Hops(t.Run(a,"10.9.2.5")).SequenceEqual(new[]{"  1"+Ok+"10.9.1.1","  2"+Ok+"10.9.2.5"}));
    // A routing loop shows the two routers taking turns until the TTL runs out.
    var lp=new LabState();var pc=lp.Add(DeviceKind.Computer,0,0);pc.Network.IPv4="10.1.1.10";pc.Network.Gateway4="10.1.1.1";
    var r=lp.Add(DeviceKind.Router,0,0);var s=lp.Add(DeviceKind.Router,0,0);lp.Connect(pc,r).At(r.Id).Network.IPv4="10.1.1.1";
    var wire=lp.Connect(r,s);wire.At(r.Id).Network.IPv4="192.0.2.1";wire.At(s.Id).Network.IPv4="192.0.2.2";
    r.Routes.Add(new("0.0.0.0/0","192.0.2.2"));s.Routes.Add(new("0.0.0.0/0","192.0.2.1"));
    var loop=new Traceroute(lp).Run(pc,"203.0.113.9",6);
    T(Hops(loop).SequenceEqual(new[]{"  1"+Ok+"10.1.1.1","  2"+Ok+"192.0.2.2","  3"+Ok+"192.0.2.1","  4"+Ok+"192.0.2.2","  5"+Ok+"192.0.2.1","  6"+Ok+"192.0.2.2"}),string.Join("\n",loop));
    T(loop.Any(x=>x.Contains($"Routing loop: {r.Name} → {s.Name} keep forwarding")),string.Join("\n",loop));
}
/// <summary>PC01 -- R1 -- R2 -- R3 -- R4 -- SRV01 on 10.1.1.0/24, 10.0.12.0/24, 10.0.23.0/24, 10.0.34.0/24 and 10.4.4.0/24, with routes both ways.</summary>
static (LabState l,Device pc,Device r1,Device r2,Device r3,Device r4,Device srv) ChainLab()
{
    var l=new LabState();var pc=l.Add(DeviceKind.Computer,0,0);pc.Network.IPv4="10.1.1.10";pc.Network.Gateway4="10.1.1.1";
    var srv=l.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.4.4.10";srv.Network.Gateway4="10.4.4.1";
    var r1=l.Add(DeviceKind.Router,0,0);var r2=l.Add(DeviceKind.Router,0,0);var r3=l.Add(DeviceKind.Router,0,0);var r4=l.Add(DeviceKind.Router,0,0);
    l.Connect(pc,r1).At(r1.Id).Network.IPv4="10.1.1.1";
    l.Connect(srv,r4).At(r4.Id).Network.IPv4="10.4.4.1";
    void Wire(Device a,Device b,string net,int x,int y){var k=l.Connect(a,b);k.At(a.Id).Network.IPv4=$"{net}.{x}";k.At(b.Id).Network.IPv4=$"{net}.{y}";}
    Wire(r1,r2,"10.0.12",1,2);Wire(r2,r3,"10.0.23",2,3);Wire(r3,r4,"10.0.34",3,4);
    r1.Routes.Add(new("10.4.4.0/24","10.0.12.2"));r2.Routes.Add(new("10.4.4.0/24","10.0.23.3"));r3.Routes.Add(new("10.4.4.0/24","10.0.34.4"));
    r2.Routes.Add(new("10.1.1.0/24","10.0.12.1"));r3.Routes.Add(new("10.1.1.0/24","10.0.23.2"));r4.Routes.Add(new("10.1.1.0/24","10.0.34.3"));
    return(l,pc,r1,r2,r3,r4,srv);
}
static void TracertBoundedLoops()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    const string Lost="     *        *        *     Request timed out.";
    var(l,pc,r1,r2,r3,r4,srv)=ChainLab();
    var t=new Traceroute(l);
    T(Hops(t.Run(pc,srv.Network.IPv4)).SequenceEqual(new[]{"  1"+Ok+"10.1.1.1","  2"+Ok+"10.0.12.2","  3"+Ok+"10.0.23.3","  4"+Ok+"10.0.34.4","  5"+Ok+"10.4.4.10"}),
        string.Join("\n",t.Run(pc,srv.Network.IPv4)));

    // A loop after a tail: R3 and R4 send an unknown network back and forth. The tail is shown once, then the pair repeats.
    r3.Routes.Add(new("0.0.0.0/0","10.0.34.4"));r4.Routes.Add(new("0.0.0.0/0","10.0.34.3"));
    r1.Routes.Add(new("0.0.0.0/0","10.0.12.2"));r2.Routes.Add(new("0.0.0.0/0","10.0.23.3"));
    var loop=t.Run(pc,"203.0.113.9",8);
    T(Hops(loop).SequenceEqual(new[]{"  1"+Ok+"10.1.1.1","  2"+Ok+"10.0.12.2","  3"+Ok+"10.0.23.3","  4"+Ok+"10.0.34.4",
        "  5"+Ok+"10.0.34.3","  6"+Ok+"10.0.34.4","  7"+Ok+"10.0.34.3","  8"+Ok+"10.0.34.4"}),string.Join("\n",loop));
    T(loop.Any(x=>x.Contains($"Routing loop: {r3.Name} → {r4.Name} keep forwarding")),string.Join("\n",loop));
    // At the 255-hop maximum the trace still ends: exactly 255 hop lines, alternating, then Trace complete.
    var longest=t.Run(pc,"203.0.113.9",255);
    var hops=Hops(longest);
    Eq(255,hops.Length);T(hops[^1]=="255"+Ok+"10.0.34.3"||hops[^1]=="255"+Ok+"10.0.34.4",hops[^1]);
    T(hops.Skip(4).Select((x,i)=>x.EndsWith(i%2==0?"10.0.34.3":"10.0.34.4",StringComparison.Ordinal)).All(x=>x));
    T(longest.Contains("Trace complete."));
    T(new LabShell(l).Run(pc,"tracert -h 255 203.0.113.9").Contains("255"+Ok+"10.0.34.3"));
    // Tracing is repeatable: the second run prints the same and leaves the saved lab as the first left it.
    var saved=Persistence.Encode(l);
    Eq(string.Join("\n",loop),string.Join("\n",t.Run(pc,"203.0.113.9",8)));
    Eq(saved,Persistence.Encode(l));

    // A loop on the way back: probes reach the server, but R3 and R4 send replies for the PC's LAN to each other.
    var(b,bpc,b1,b2,b3,b4,bsrv)=ChainLab();
    b3.Routes.RemoveAll(x=>x.Network=="10.1.1.0/24");b3.Routes.Add(new("10.1.1.0/24","10.0.34.4"));
    var back=new Traceroute(b).Run(bpc,bsrv.Network.IPv4,8);
    T(Hops(back).SequenceEqual(new[]{"  1"+Ok+"10.1.1.1","  2"+Ok+"10.0.12.2","  3"+Lost,"  4"+Lost,"  5"+Lost,"  6"+Lost,"  7"+Lost,"  8"+Lost}),string.Join("\n",back));
    T(back.Any(x=>x.Contains($"Hop 3: {b3.Name} received the probe, but its time exceeded reply does not get back: Routing loop at")),string.Join("\n",back));
    T(back.Any(x=>x.Contains($"The probes reach {bsrv.Name}, but its echo reply does not get back: Routing loop at")),string.Join("\n",back));
    // ping reports the same loop on the reply.
    var ping=new NetworkEngine(b).Send(bpc,bsrv.Network.IPv4);
    T(!ping.Success&&ping.Message.Contains("Routing loop at"),ping.Message);
    // Fixing the return route fixes the trace.
    b3.Routes.RemoveAll(x=>x.Network=="10.1.1.0/24");b3.Routes.Add(new("10.1.1.0/24","10.0.23.2"));
    Eq(5,Hops(new Traceroute(b).Run(bpc,bsrv.Network.IPv4,8)).Length);
}
static void TracertThroughNat()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    const string Lost="     *        *        *     Request timed out.";
    var(l,edge,isp,pc1,pc2,srv)=NatLab();
    var t=new Traceroute(l);
    // PC01 is mapped: RTR02 sends time exceeded to 203.0.113.10, which RTR01 translates back, so every hop answers.
    var mapped=t.Run(pc1,srv.Network.IPv4,5);
    T(Hops(mapped).SequenceEqual(new[]{"  1"+Ok+"10.1.0.1","  2"+Ok+"203.0.113.2","  3"+Ok+"198.51.100.10"}),string.Join("\n",mapped));
    // PC02 is not mapped: RTR01 answers, but the ISP has no route to 10.1.0.11, so later answers are lost.
    var unmapped=t.Run(pc2,srv.Network.IPv4,4);
    T(Hops(unmapped).SequenceEqual(new[]{"  1"+Ok+"10.1.0.1","  2"+Lost,"  3"+Lost,"  4"+Lost}),string.Join("\n",unmapped));
    T(unmapped.Any(x=>x.Contains("has no route to 10.1.0.11")),string.Join("\n",unmapped));
    // From outside, tracing the global address ends at PC01 behind the translation.
    var inbound=t.Run(srv,"203.0.113.10",5);
    T(Hops(inbound).SequenceEqual(new[]{"  1"+Ok+"198.51.100.1","  2"+Ok+"203.0.113.1","  3"+Ok+"203.0.113.10"}),string.Join("\n",inbound));
}
static string RepoFile(string relative)
{
    for(var dir=new DirectoryInfo(AppContext.BaseDirectory);dir is not null;dir=dir.Parent)
        if(File.Exists(Path.Combine(dir.FullName,"EITS.sln")))return Path.Combine(dir.FullName,relative);
    throw new FileNotFoundException("EITS.sln not found above the test binary.",relative);
}
static LabState SeedSourceLab()
{
    // A small healthy Lab Builder lab: router-on-a-stick, Staff VLAN 10 with two PCs, server VLAN 20, every goal passing.
    var lab=new LabState{Name="Seed source"};
    Device Add(DeviceKind k,string name,double x){var d=lab.Add(k,x,100);d.Name=name;return d;}
    var rtr=Add(DeviceKind.Router,"RTR01",100);var sw=Add(DeviceKind.Switch,"SW01",300);
    var srv=Add(DeviceKind.Server,"SRV01",500);var pc1=Add(DeviceKind.Computer,"PC01",700);var pc2=Add(DeviceKind.Computer,"PC02",900);
    lab.Connect(rtr,sw);lab.Connect(sw,srv);lab.Connect(sw,pc1);lab.Connect(sw,pc2);
    var sc=new SwitchConsole(lab,sw);
    foreach(var x in new[]{"enable","configure terminal","interface Gi1/0/1","switchport trunk allowed vlan 10,20","interface Gi1/0/2","switchport access vlan 20","interface Gi1/0/3","switchport access vlan 10","interface Gi1/0/4","switchport access vlan 10","end"})T(sc.Execute(x).Succeeded,x);
    RCli(lab,rtr,"enable","configure terminal","interface Gi0/0.10","encapsulation dot1q 10","ip address 10.10.10.1 255.255.255.0","interface Gi0/0.20","encapsulation dot1q 20","ip address 10.10.20.1 255.255.255.0","end");
    srv.Network=new(){IPv4="10.10.20.10",Prefix4=24,Gateway4="10.10.20.1"};
    pc1.Network=new(){IPv4="10.10.10.21",Prefix4=24,Gateway4="10.10.10.1"};
    pc2.Network=new(){IPv4="10.10.10.22",Prefix4=24,Gateway4="10.10.10.1"};
    LabBuilder.Apply(lab,new CustomLab("Seed source","Healthy baseline.",[new(GoalKind.ReachIPv4,pc1.Id,srv.Id),new(GoalKind.ReachIPv4,pc2.Id,srv.Id)],["Author hint that must not leak."]));
    T(LabBuilder.Grade(lab,lab.CustomExercise!).All(g=>g.Pass));
    return Persistence.Decode(Persistence.Encode(lab));
}
static void SeededFaultPreview()
{
    var src=SeedSourceLab();
    var original=Persistence.Encode(src);
    bool AllPass(LabState l)=>LabBuilder.Grade(l,l.CustomExercise!).All(g=>g.Pass);
    string Bare(LabState l){var c=Persistence.Decode(Persistence.Encode(l));c.CustomExercise=null;c.Name="";return Persistence.Encode(c);}

    // Every compatible candidate breaks a goal and is repairable; the order is fixed.
    var candidates=SeededFaults.Candidates(src);
    T(candidates.Count==11,string.Join("\n",candidates.Select(c=>c.Summary)));
    T(new[]{SeededFaults.Cable,SeededFaults.Shutdown,SeededFaults.Gateway,SeededFaults.Vlan}.All(t=>candidates.Any(c=>c.Template==t)));
    T(candidates.SequenceEqual(SeededFaults.Candidates(Persistence.Decode(original))));

    var seen=new HashSet<string>();
    for(int seed=0;seed<64;seed++)
    {
        var a=SeededFaults.Generate(src,seed,true);
        var b=SeededFaults.Generate(Persistence.Decode(original),seed,true);
        // Same source and seed: the same fault, key and learner file.
        T(a.Key==b.Key&&Persistence.Encode(a.Learner)==Persistence.Encode(b.Learner),$"seed {seed}");
        T(a.Key.Seed==seed&&candidates.Contains(a.Key with{Seed=-1}));
        seen.Add(a.Key.Summary);
        // The learner copy has a fault, a valid exercise, no events, and no author hints; the key repairs it, also after reopen.
        var learner=a.Learner;
        T(!AllPass(learner)&&learner.Events.Count==0&&LabBuilder.Valid(learner.CustomExercise)&&learner.CustomExercise!.Hints.Count==2);
        T(!Persistence.Encode(learner).Contains("Author hint")&&!Persistence.Encode(learner).Contains(a.Key.Template)&&!Persistence.Encode(learner).Contains("Seed\""));
        var reopened=Persistence.Decode(Persistence.Encode(learner));
        SeededFaults.Repair(learner,a.Key);SeededFaults.Repair(reopened,a.Key);
        T(AllPass(learner)&&AllPass(reopened),a.Key.Summary);
        // No Hints is the same faulted lab and ticket with no hints at all; neither ticket nor hints give the repair value.
        var plain=SeededFaults.Generate(src,seed,false).Learner;
        T(plain.CustomExercise!.Hints.Count==0&&plain.CustomExercise.Ticket==a.Learner.CustomExercise!.Ticket);
        T(Bare(plain)==Bare(SeededFaults.Generate(src,seed,true).Learner),$"seed {seed}");
        var shown=plain.CustomExercise.Ticket+string.Join(" ",a.Learner.CustomExercise!.Hints);
        T(!shown.Contains(a.Key.Summary)&&!shown.Contains(a.Key.Repair)&&!shown.Contains(SeededFaults.Gateway)&&!shown.Contains("seed",StringComparison.OrdinalIgnoreCase));
        if(a.Key.Template==SeededFaults.Gateway)T(!shown.Contains(a.Key.Original),shown);
    }
    // Seeds spread over the candidates, and the source was only read.
    T(seen.Count>=9,seen.Count.ToString());
    T(Persistence.Encode(src)==original);

    // Pinned seeds: changing the candidate order or the seed mix would silently change published tickets.
    var pinned=Enumerable.Range(0,4).Select(s=>SeededFaults.Generate(src,s,false).Key.Summary).ToArray();
    T(pinned.SequenceEqual(new[]{"SW01 Gi1/0/2 (to SRV01) is in access VLAN 10 instead of VLAN 20.","SW01 Gi1/0/2 (to SRV01) is in access VLAN 10 instead of VLAN 20.","The SW01–PC01 cable is disconnected.","The RTR01–SW01 cable is disconnected."}),string.Join("|",pinned));

    // Refusals: a negative seed, a lab without goals, a lab whose goals do not all pass.
    T(Rejected(()=>SeededFaults.Generate(src,-1,true))=="Enter a seed of 0 or more.");
    var bare=Persistence.Decode(original);bare.CustomExercise=null;
    T(Rejected(()=>SeededFaults.Generate(bare,0,true))=="Open a Lab Builder lab with goals first.");
    var broken=Persistence.Decode(original);broken.Links[0].Enabled=false;
    T(Rejected(()=>SeededFaults.Generate(broken,0,true))=="Generate from a healthy lab: every goal must pass before a fault is added.");

    // Files: never the source, never an existing file; a new file gets exactly the generated copy.
    var dir=Path.Combine(Path.GetTempPath(),$"eits-seed-{Guid.NewGuid():N}");
    Directory.CreateDirectory(dir);
    try
    {
        var source=Path.Combine(dir,"source.eits.json");var saved=Path.Combine(dir,"learner.eits.json");
        Persistence.Write(source,src);File.WriteAllText(saved,"saved learner work");
        var bytes=File.ReadAllBytes(source);
        T(Rejected(()=>SeededFaults.WriteLearnerCopy(source,Path.Combine(dir,".","source.eits.json"),5,true))=="Choose a new file: a generated copy never replaces its source lab.");
        T(Rejected(()=>SeededFaults.WriteLearnerCopy(source,saved,5,true))=="That file already exists. Choose a new name: a generated copy never overwrites a saved lab.");
        T(File.ReadAllText(saved)=="saved learner work");
        var fresh=Path.Combine(dir,"seed5.eits.json");
        var key=SeededFaults.WriteLearnerCopy(source,fresh,5,true);
        T(key==SeededFaults.Generate(src,5,true).Key&&File.ReadAllText(fresh)==Persistence.Encode(SeededFaults.Generate(src,5,true).Learner));
        T(File.ReadAllBytes(source).SequenceEqual(bytes));

        // Race: a competing writer creates the destination after the early check, while the copy is being written. The final
        // rename refuses it, the competitor's file is untouched, and no temporary file is left. Deterministic: the seam runs
        // between writing the temporary file and the rename.
        string[] Temps()=>Directory.GetFiles(dir,"*.tmp");
        var raced=Path.Combine(dir,"raced.eits.json");
        T(Rejected(()=>SeededFaults.WriteLearnerCopy(source,raced,5,true,()=>{T(Temps().Length==1);File.WriteAllText(raced,"competing writer");}))
            =="That file already exists. Choose a new name: a generated copy never overwrites a saved lab.");
        Eq("competing writer",File.ReadAllText(raced));Eq(0,Temps().Length);
        // The same race with a folder created at the destination.
        var folder=Path.Combine(dir,"folder.eits.json");
        T(Rejected(()=>SeededFaults.WriteLearnerCopy(source,folder,5,true,()=>Directory.CreateDirectory(folder)))!=null);
        T(Directory.Exists(folder)&&Directory.GetFileSystemEntries(folder).Length==0);Eq(0,Temps().Length);
        // A failure before the rename (here a crash in the seam) publishes nothing and still cleans up.
        var crashed=Path.Combine(dir,"crashed.eits.json");
        try{SeededFaults.WriteLearnerCopy(source,crashed,5,true,()=>throw new IOException("disk full"));T(false,"expected IOException");}
        catch(IOException e){Eq("disk full",e.Message);}
        T(!File.Exists(crashed));Eq(0,Temps().Length);
        // Persistence.WriteNew directly: refuses an existing file or folder, keeps other files' temporaries, writes a new file.
        var other=Path.Combine(dir,"someone-else.tmp");File.WriteAllText(other,"not ours");
        T(Rejected(()=>Persistence.WriteNew(saved,src))=="That file already exists. Choose a new name.");
        Eq("saved learner work",File.ReadAllText(saved));
        T(Rejected(()=>Persistence.WriteNew(folder,src,"taken"))=="taken");
        var made=Path.Combine(dir,"new.eits.json");Persistence.WriteNew(made,src);
        Eq(original,File.ReadAllText(made));
        T(Temps().SequenceEqual([other])&&File.ReadAllText(other)=="not ours");
        // Plain Save still replaces its own file (the desktop's Save), so only generated copies take the no-overwrite path.
        Persistence.Write(made,src);Eq(original,File.ReadAllText(made));
    }
    finally{Directory.Delete(dir,true);}
}

static void GeneratePracticeCopyFlowAndIncompatibleTopologies()
{
    // Seed parsing: accepts trimmed non-negative integers, rejects blanks, negatives, text and overflow.
    Eq(0,SeededFaults.ParseSeed("0"));
    Eq(42,SeededFaults.ParseSeed("  42 "));
    foreach(var bad in new string?[]{null,"","   ","-1","abc","12.5","999999999999"})
        Eq("Enter a seed of 0 or more.",Rejected(()=>SeededFaults.ParseSeed(bad)));

    // Incompatible case 1: built-in or blank lab without Lab Builder goals.
    var blank=Exercises.Create(FirstStepsLab.Id);
    Eq("Open a Lab Builder lab with goals first.",SeededFaults.CompatibilityProblem(blank));
    Eq("Open a Lab Builder lab with goals first.",Rejected(()=>SeededFaults.GeneratePracticeCopy(blank,"0",false)));

    // Incompatible case 2: Lab Builder lab whose goals do not all pass yet.
    var src=SeedSourceLab();
    var unhealthy=Persistence.Decode(Persistence.Encode(src));
    unhealthy.Links[0].Enabled=false;
    Eq("Generate from a healthy lab: every goal must pass before a fault is added.",SeededFaults.CompatibilityProblem(unhealthy));
    Eq("Generate from a healthy lab: every goal must pass before a fault is added.",Rejected(()=>SeededFaults.GeneratePracticeCopy(unhealthy,"0",false)));

    // Incompatible case 3: healthy Lab Builder lab whose topology/goals match zero fault templates.
    var noTemplate=new LabState{Name="Domain only"};
    var dc=noTemplate.Add(DeviceKind.Server,80,80);dc.Network.IPv4="10.40.0.10";
    var pc=noTemplate.Add(DeviceKind.Computer,260,80);pc.Network.IPv4="10.40.0.20";
    var svc=new WindowsServices(noTemplate);
    svc.CreateDomain(dc,"corp.test");
    dc.Server.Directory!.Computers.Add(new DirectoryComputer(pc.Id,pc.Name,"Computers"));
    pc.Domain="corp.test";
    LabBuilder.Apply(noTemplate,new CustomLab("Domain only","Verify domain membership.",[new(GoalKind.DomainMembership,pc.Id,dc.Id)],[]));
    T(LabBuilder.Grade(noTemplate,noTemplate.CustomExercise!).All(g=>g.Pass));
    var noTemplateBefore=Persistence.Encode(noTemplate);
    Eq("No fault template fits this topology and its goals.",SeededFaults.CompatibilityProblem(noTemplate));
    Eq("No fault template fits this topology and its goals.",Rejected(()=>SeededFaults.GeneratePracticeCopy(noTemplate,"0",false)));
    Eq(noTemplateBefore,Persistence.Encode(noTemplate));

    // Compatible healthy lab saved on disk: GeneratePracticeCopy opens a fresh copy, leaves the source file untouched,
    // produces the same repairable exercise for the same seed, and reveals no fix in No Hints.
    Eq<string?>(null,SeededFaults.CompatibilityProblem(src));
    var dir=Path.Combine(Path.GetTempPath(),$"eits-practice-ui-{Guid.NewGuid():N}");
    Directory.CreateDirectory(dir);
    try
    {
        var sourceFile=Path.Combine(dir,"healthy-author.eits.json");
        Persistence.Write(sourceFile,src);
        var diskBefore=File.ReadAllBytes(sourceFile);
        var loaded=Persistence.Read(sourceFile);
        var memBefore=Persistence.Encode(loaded);

        var run1=SeededFaults.GeneratePracticeCopy(loaded," 7 ",guided:false);
        var run2=SeededFaults.GeneratePracticeCopy(loaded,"7",guided:false);
        Eq(run1.Key,run2.Key);
        Eq(Persistence.Encode(run1.Learner),Persistence.Encode(run2.Learner));
        Eq(memBefore,Persistence.Encode(loaded));
        T(File.ReadAllBytes(sourceFile).SequenceEqual(diskBefore),"Original saved file must remain byte-identical.");

        // Fresh practice copy fails initially, hides all hints and fix details in No Hints, and repairs cleanly.
        var custom=run1.Learner.CustomExercise!;
        Eq(0,custom.Hints.Count);
        T(custom.Ticket.Contains("Generated ticket.",StringComparison.Ordinal),custom.Ticket);
        T(!custom.Ticket.Contains(run1.Key.Summary,StringComparison.Ordinal),custom.Ticket);
        T(!custom.Ticket.Contains(run1.Key.Repair,StringComparison.Ordinal),custom.Ticket);
        T(!custom.Ticket.Contains(run1.Key.Template,StringComparison.Ordinal),custom.Ticket);
        T(!custom.Ticket.Contains("seed",StringComparison.OrdinalIgnoreCase),custom.Ticket);
        T(!Exercises.Grade(run1.Learner).All(g=>g.Pass),"Practice copy should fail at least one goal initially.");

        SeededFaults.Repair(run1.Learner,run1.Key);
        T(Exercises.Grade(run1.Learner).All(g=>g.Pass),"Repairing the seeded fault should pass every goal.");
        var reopened=Persistence.Decode(Persistence.Encode(run1.Learner));
        T(Exercises.Grade(reopened).All(g=>g.Pass),"Repaired practice copy should stay passing after save/reopen.");
    }
    finally{Directory.Delete(dir,true);}
}

static void EnterpriseCapstoneBaseline()
{
    var path=RepoFile(Path.Combine("docs","labs","enterprise-capstone-baseline.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string[] Grades(LabState lab)=>LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>(g.Pass?"PASS ":"TODO ")+g.Label).ToArray();
    var solved=new[]{"PASS HQ-PC01 reaches HQ-SRV01 over IPv4","PASS BR1-PC01 reaches HQ-SRV01 over IPv4","PASS BR2-PC01 reaches HQ-SRV01 over IPv4","PASS BR1-PC01 reaches BR2-PC01 over IPv4"};

    // An authored, healthy baseline: valid goals, all passing, no event history, every cable up.
    var l=Persistence.Read(path);
    T(l.CustomExercise is {Goals.Count:4} c&&LabBuilder.Valid(c)&&l.Events.Count==0&&l.Links.Count==10&&l.Links.All(k=>k.Enabled));
    T(Grades(l).SequenceEqual(solved),string.Join("\n",Grades(l)));
    // Because every goal passes, it is an author file, not a learner copy.
    try{LabBuilder.LearnerCopy(l,l.CustomExercise!,false);T(false,"learner copy of a solved lab");}catch(InvalidOperationException e){T(e.Message.StartsWith("All goals already pass"));}

    // OSPF triangle: each router has two FULL neighbors and learns the other sites by the direct link.
    foreach(var (r,ids) in new[]{("HQ-RTR",new[]{"2.2.2.2","3.3.3.3"}),("BR1-RTR",new[]{"1.1.1.1","3.3.3.3"}),("BR2-RTR",new[]{"1.1.1.1","2.2.2.2"})})
    {
        var nbr=RShow(l,D(l,r),"show ip ospf neighbor");
        T(ids.All(i=>nbr.Contains(i))&&nbr.Split("FULL").Length==3,r+"\n"+nbr);
    }
    var hq=RShow(l,D(l,"HQ-RTR"),"show ip route");
    T(hq.Contains("O  10.20.10.0/24 [110/2] via 10.255.0.2, Gi0/1")&&hq.Contains("O  10.30.10.0/24 [110/2] via 10.255.0.6, Gi0/2"),hq);
    var b1=RShow(l,D(l,"BR1-RTR"),"show ip route");
    T(b1.Contains("O  10.10.20.0/24 [110/2] via 10.255.0.1, Gi0/0")&&b1.Contains("O  10.30.10.0/24 [110/2] via 10.255.0.10, Gi0/1"),b1);
    var b2=RShow(l,D(l,"BR2-RTR"),"show ip route");
    T(b2.Contains("O  10.10.20.0/24 [110/2] via 10.255.0.5, Gi0/0")&&b2.Contains("O  10.20.10.0/24 [110/2] via 10.255.0.9, Gi0/1"),b2);

    // Each site's PC has a lease from its own relayed scope, with its own gateway and HQ DNS, and resolves the intranet name.
    void Site(LabState lab)
    {
        var sh=new LabShell(lab);
        foreach(var (pc,net) in new[]{("HQ-PC01","10.10.10."),("BR1-PC01","10.20.10."),("BR2-PC01","10.30.10.")})
        {
            var n=D(lab,pc).Network;
            var leased=D(lab,"HQ-SRV01").Server.DhcpScopes.Any(x=>x.Leases.TryGetValue(D(lab,pc).Id,out var ip)&&ip==n.IPv4);
            T(leased&&n.IPv4.StartsWith(net)&&n.Gateway4==net+"1"&&n.Dns=="10.10.20.10",pc+" "+n.IPv4+" "+n.Gateway4);
            T(sh.Run(D(lab,pc),"ping 10.10.20.10").StartsWith("PASS"),pc);
            T(sh.Run(D(lab,pc),"nslookup intranet.corp.test").Contains("10.10.20.10"),pc);
        }
        T(sh.Run(D(lab,"BR1-PC01"),"ping "+D(lab,"BR2-PC01").Network.IPv4).StartsWith("PASS"));
        T(sh.Run(D(lab,"BR2-PC01"),"ping "+D(lab,"HQ-PC01").Network.IPv4).StartsWith("PASS"));
        // Branch-to-branch traffic uses the BR1-BR2 link, not a hairpin through HQ.
        var tr=sh.Run(D(lab,"BR1-PC01"),"tracert "+D(lab,"BR2-PC01").Network.IPv4);
        T(tr.Contains("10.20.10.1")&&tr.Contains("10.255.0.10")&&!tr.Contains("10.255.0.1\r")&&!tr.Contains("10.255.0.1\n"),tr);
    }
    Site(l);
    // A renewal still comes from the right relayed scope.
    var renew=new LabShell(l).Run(D(l,"BR2-PC01"),"ipconfig /renew");
    T(D(l,"BR2-PC01").Network.IPv4.StartsWith("10.30.10."),renew);

    // Save and reopen: same grades, routes and services; a second save is byte-stable.
    var tmp=Path.Combine(Path.GetTempPath(),$"eits-capstone-{Guid.NewGuid():N}.json");
    try
    {
        Persistence.Write(tmp,l);
        var once=File.ReadAllText(tmp);
        var back=Persistence.Read(tmp);
        // Reopened and saved again before any command runs, the file is unchanged.
        Persistence.Write(tmp,back);
        T(File.ReadAllText(tmp)==once);
        T(Grades(back).SequenceEqual(solved));
        Site(back);
        T(RShow(back,D(back,"BR1-RTR"),"show ip route")==RShow(l,D(l,"BR1-RTR"),"show ip route"));
    }
    finally{File.Delete(tmp);}
}

static void EnterpriseCapstoneFailover()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    var path=RepoFile(Path.Combine("docs","labs","enterprise-capstone-failover.eits.json"));
    var baseline=Persistence.Read(RepoFile(Path.Combine("docs","labs","enterprise-capstone-baseline.eits.json")));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    bool[] Grades(LabState lab)=>LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass).ToArray();
    Link Carrier(LabState lab)=>lab.Links.Single(k=>k.Has(D(lab,"HQ-RTR").Id)&&k.Has(D(lab,"BR1-RTR").Id));
    string[] Trace(LabState lab,string pc,string to)=>Hops(new LabShell(lab).Run(D(lab,pc),"tracert "+to).Split('\n').Select(x=>x.TrimEnd('\r')).ToArray());
    var start=new[]{true,false,true,false};

    // A guided learner export of the baseline: same devices and goals, one carrier outage, a latent backup-path fault, no events.
    var l=Persistence.Read(path);
    T(l.CustomExercise is {Goals.Count:4,Hints.Count:5} c&&LabBuilder.Valid(c)&&l.Events.Count==0);
    T(l.CustomExercise!.Goals.SequenceEqual(baseline.CustomExercise!.Goals)&&l.Devices.Select(d=>d.Name).SequenceEqual(baseline.Devices.Select(d=>d.Name)));
    T(Grades(l).SequenceEqual(start),string.Join(",",Grades(l)));
    T(!Carrier(l).Enabled&&l.Links.Count(k=>!k.Enabled)==1);
    // No Hints removes the hints, and the ticket itself does not name the fault.
    var plain=LabBuilder.LearnerCopy(l,l.CustomExercise!,false);
    T(plain.CustomExercise!.Hints.Count==0&&!plain.CustomExercise.Ticket.Contains("passive",StringComparison.OrdinalIgnoreCase)&&!plain.CustomExercise.Ticket.Contains("BR2-RTR"));

    // Before: BR1 is isolated. No neighbors, only connected routes, and the trace stops at its own gateway.
    T(RShow(l,D(l,"BR1-RTR"),"show ip ospf neighbor").Trim()=="No OSPF neighbors.");
    var before=RShow(l,D(l,"BR1-RTR"),"show ip route");
    T(!before.Contains("O  ")&&before.Contains("C  10.255.0.8/30 via Gi0/1"),before);
    T(Trace(l,"BR1-PC01","10.10.20.10").SequenceEqual(new[]{"  1"+Ok+"10.20.10.1","  2  10.20.10.1  reports: Destination net unreachable."}));
    T(!RShow(l,D(l,"HQ-RTR"),"show ip route").Contains("10.20.10.0/24"));
    var b2=RShow(l,D(l,"BR2-RTR"),"show ip ospf interface");
    T(b2.Contains("Gi0/1 is up, OSPF state PASSIVE"),b2);
    // The fault is in BR2's startup-config, so a reload does not clear it.
    T(RShow(l,D(l,"BR2-RTR"),"show startup-config").Contains(" passive-interface Gi0/1"));
    RCli(l,D(l,"BR2-RTR"),"enable","reload confirm");
    T(Grades(l).SequenceEqual(start)&&RShow(l,D(l,"BR1-RTR"),"show ip ospf neighbor").Trim()=="No OSPF neighbors.");

    // Grader limit: re-enabling the carrier cable also passes every goal, so the instructor must check the cable by hand.
    var cheat=Persistence.Read(path);
    Carrier(cheat).Enabled=true;
    T(Grades(cheat).All(x=>x));

    // The repair: BR2 forms the backup adjacency, saved to startup-config.
    RCli(l,D(l,"BR2-RTR"),"enable","configure terminal","router ospf 1","no passive-interface Gi0/1","end","copy running-config startup-config");
    void Failover(LabState lab)
    {
        T(!Carrier(lab).Enabled);
        var nbr=RShow(lab,D(lab,"BR1-RTR"),"show ip ospf neighbor");
        T(nbr.Contains("3.3.3.3         FULL     10.255.0.10     Gi0/1")&&!nbr.Contains("1.1.1.1"),nbr);
        var after=RShow(lab,D(lab,"BR1-RTR"),"show ip route");
        // Exactly the routes printed in docs/labs/capstone-failover-ticket.md.
        T(after.Split('\n').Where(x=>x.StartsWith("O ")).Select(x=>x.TrimEnd('\r')).SequenceEqual(new[]{"O  10.10.10.0/24 [110/3] via 10.255.0.10, Gi0/1","O  10.10.20.0/24 [110/3] via 10.255.0.10, Gi0/1","O  10.30.10.0/24 [110/2] via 10.255.0.10, Gi0/1","O  10.255.0.4/30 [110/2] via 10.255.0.10, Gi0/1"}),after);
        T(RShow(lab,D(lab,"HQ-RTR"),"show ip route").Contains("O  10.20.10.0/24 [110/3] via 10.255.0.6, Gi0/2"));
        T(Trace(lab,"BR1-PC01","10.10.20.10").SequenceEqual(new[]{"  1"+Ok+"10.20.10.1","  2"+Ok+"10.255.0.10","  3"+Ok+"10.255.0.5","  4"+Ok+"10.10.20.10"}));
        T(Trace(lab,"BR1-PC01","10.30.10.100").SequenceEqual(new[]{"  1"+Ok+"10.20.10.1","  2"+Ok+"10.255.0.10","  3"+Ok+"10.30.10.100"}));
        T(new LabShell(lab).Run(D(lab,"BR1-PC01"),"ipconfig /renew").Contains("DHCP lease: 10.20.10.100"));
        T(Grades(lab).All(x=>x));
    }
    Failover(l);
    RCli(l,D(l,"BR2-RTR"),"enable","reload confirm");
    Failover(l);

    // Save and reopen keeps the repair.
    var tmp=Path.Combine(Path.GetTempPath(),$"eits-failover-{Guid.NewGuid():N}.json");
    try{Persistence.Write(tmp,l);Failover(Persistence.Read(tmp));}
    finally{File.Delete(tmp);}

    // When the carrier restores the circuit, every router's routes return to the baseline's.
    Carrier(l).Enabled=true;
    foreach(var r in new[]{"HQ-RTR","BR1-RTR","BR2-RTR"})
        T(RShow(l,D(l,r),"show ip route")==RShow(baseline,D(baseline,r),"show ip route"),r);
    T(Trace(l,"BR1-PC01","10.10.20.10").SequenceEqual(new[]{"  1"+Ok+"10.20.10.1","  2"+Ok+"10.255.0.1","  3"+Ok+"10.10.20.10"}));
    T(Grades(l).All(x=>x));
}

static void EnterpriseCapstoneGrading()
{
    // Every row of docs/instructor/capstone-failover-answer-key.md: what Grade shows, and the by-hand evidence that tells the variants apart.
    var path=RepoFile(Path.Combine("docs","labs","enterprise-capstone-failover.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>string.Concat(LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass?"P":"-"));
    bool Carrier(LabState lab)=>lab.Links.Single(k=>k.Has(D(lab,"HQ-RTR").Id)&&k.Has(D(lab,"BR1-RTR").Id)).Enabled;
    string Show(LabState lab,string r,string what)=>RShow(lab,D(lab,r),what);
    string[] Cfg(params string[] lines)=>["enable","configure terminal",..lines,"end"];
    const string Save="copy running-config startup-config";
    void Reload(LabState lab,string r)=>RCli(lab,D(lab,r),"enable","reload confirm");
    bool Backup(LabState lab)=>Show(lab,"BR1-RTR","show ip ospf neighbor").Contains("3.3.3.3         FULL     10.255.0.10     Gi0/1");
    bool OspfRoute(LabState lab)=>Show(lab,"BR1-RTR","show ip route").Contains("O  10.10.20.0/24 [110/3] via 10.255.0.10, Gi0/1");
    bool SavedFault(LabState lab)=>Show(lab,"BR2-RTR","show startup-config").Contains(" passive-interface Gi0/1");
    // Reopen through a file, as a marker would open a learner's submission.
    LabState Submit(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-grading-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }
    LabState Fresh()=>Persistence.Read(path);

    // Unattempted: 2 / 4.
    var none=Fresh();
    T(G(none)=="P-P-"&&!Carrier(none)&&!Backup(none)&&SavedFault(none));

    // Solved: 4 / 4, the carrier still down, the backup adjacency and O route, saved, and the same after reload.
    var solved=Fresh();
    RCli(solved,D(solved,"BR2-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/1"),Save]);
    solved=Submit(solved);
    T(G(solved)=="PPPP"&&!Carrier(solved)&&Backup(solved)&&OspfRoute(solved)&&!SavedFault(solved));
    Reload(solved,"BR2-RTR");
    T(G(solved)=="PPPP"&&Backup(solved));
    T(!Show(solved,"BR2-RTR","show running-config").Contains("passive-interface Gi0/1")&&Show(solved,"BR2-RTR","show running-config").Contains("passive-interface Gi0/2"));

    // Incomplete: fixed but not saved. Grade shows 4 / 4; startup-config still has the fault, and a reload brings it back.
    var unsaved=Fresh();
    RCli(unsaved,D(unsaved,"BR2-RTR"),Cfg("router ospf 1","no passive-interface Gi0/1"));
    unsaved=Submit(unsaved);
    T(G(unsaved)=="PPPP"&&Backup(unsaved)&&SavedFault(unsaved));
    Reload(unsaved,"BR2-RTR");
    T(G(unsaved)=="P-P-"&&!Backup(unsaved));

    // Shortcut: re-enabling the carrier cable. Grade shows 4 / 4, but the backup path is still broken.
    var carrier=Fresh();
    carrier.Links.Single(k=>!k.Enabled).Enabled=true;
    carrier=Submit(carrier);
    T(G(carrier)=="PPPP"&&Carrier(carrier)&&!Backup(carrier)&&SavedFault(carrier));
    T(Show(carrier,"BR2-RTR","show ip ospf interface").Contains("Gi0/1 is up, OSPF state PASSIVE"));
    var cn=Show(carrier,"BR1-RTR","show ip ospf neighbor");
    T(cn.Contains("1.1.1.1")&&!cn.Contains("3.3.3.3"),cn);

    // Shortcut: static routes around the outage on all three routers. Grade shows 4 / 4 with no backup adjacency and S routes, not O.
    var statics=Fresh();
    RCli(statics,D(statics,"BR1-RTR"),[..Cfg("ip route 0.0.0.0 0.0.0.0 10.255.0.10"),Save]);
    RCli(statics,D(statics,"BR2-RTR"),[..Cfg("ip route 10.20.10.0 255.255.255.0 10.255.0.9"),Save]);
    RCli(statics,D(statics,"HQ-RTR"),[..Cfg("ip route 10.20.10.0 255.255.255.0 10.255.0.6"),Save]);
    statics=Submit(statics);
    T(G(statics)=="PPPP"&&!Carrier(statics)&&!Backup(statics)&&!OspfRoute(statics),G(statics));
    T(Show(statics,"BR1-RTR","show ip route").Contains("S  0.0.0.0/0 via 10.255.0.10"),Show(statics,"BR1-RTR","show ip route"));

    // Incomplete: a static default on BR1 alone. Packets leave, but HQ and BR2 have no route back: still 2 / 4.
    var oneway=Fresh();
    RCli(oneway,D(oneway,"BR1-RTR"),[..Cfg("ip route 0.0.0.0 0.0.0.0 10.255.0.10"),Save]);
    T(G(Submit(oneway))=="P-P-");

    // Wrong place: the BR1 end of the link (it was never passive), or BR2's user LAN. Nothing changes; the LAN change also breaks the design.
    var wrongEnd=Fresh();
    RCli(wrongEnd,D(wrongEnd,"BR1-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/1"),Save]);
    T(G(Submit(wrongEnd))=="P-P-");
    var wrongPort=Fresh();
    RCli(wrongPort,D(wrongPort,"BR2-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/2"),Save]);
    wrongPort=Submit(wrongPort);
    T(G(wrongPort)=="P-P-"&&Show(wrongPort,"BR2-RTR","show ip ospf interface").Contains("Gi0/2 is up, OSPF state UP"));

    // Solved, but the user LAN was also made non-passive: 4 / 4, with a design deduction found only by hand.
    var noisy=Fresh();
    RCli(noisy,D(noisy,"BR2-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/1","no passive-interface Gi0/2"),Save]);
    noisy=Submit(noisy);
    T(G(noisy)=="PPPP"&&Backup(noisy)&&!Show(noisy,"BR2-RTR","show startup-config").Contains("passive-interface Gi0/2"));

    // Over-correction: removing OSPF from BR2 loses Branch 2 as well.
    var removed=Fresh();
    RCli(removed,D(removed,"BR2-RTR"),[..Cfg("no router ospf 1"),Save]);
    T(G(Submit(removed))=="P---",G(Submit(removed)));
}

static void DhcpRelayClassroomLab()
{
    var path=RepoFile(Path.Combine("docs","labs","dhcp-relay-two-vlan.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>string.Concat(LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass?"P":"-"));
    string Run(LabState lab,string pc,string cmd)=>new LabShell(lab).Run(D(lab,pc),cmd);
    DhcpScope Scope(LabState lab,string server,string start)=>D(lab,server).Server.DhcpScopes.Single(s=>s.Start==start);
    string Helper(LabState lab)=>RShow(lab,D(lab,"RTR01"),"show running-config");
    string[] Fix(params string[] extra)=>["enable","configure terminal","interface Gi0/0.10","no ip helper-address 10.10.20.20","ip helper-address 10.10.20.10","end",..extra];
    LabState Reopen(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-relay-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }

    // A guided learner export: two VLANs on one router-on-a-stick, one DHCP server with a scope per VLAN, and VLAN 10's helper pointing at the file server.
    var l=Persistence.Read(path);
    T(l.CustomExercise is {Goals.Count:3,Hints.Count:5} c&&LabBuilder.Valid(c)&&l.Events.Count==0&&l.Links.All(k=>k.Enabled));
    T(G(l)=="--P",G(l));
    T(D(l,"STAFF-PC01").Network.IPv4==""&&D(l,"OPS-PC01").Network.IPv4=="10.10.20.100");
    T(Scope(l,"SRV01","10.10.10.100").Leases.Count==0&&Scope(l,"SRV01","10.10.20.100").Leases.Count==1&&!D(l,"FS01").Server.DhcpScopes.Any());
    var plain=LabBuilder.LearnerCopy(l,l.CustomExercise!,false);
    T(plain.CustomExercise!.Hints.Count==0&&!plain.CustomExercise.Ticket.Contains("10.10.20.20")&&!plain.CustomExercise.Ticket.Contains("FS01")&&!plain.CustomExercise.Ticket.Contains("helper"));

    // Symptoms: the relay forwards to FS01, which answers but runs no DHCP service; same-VLAN Operations clients are unaffected.
    var fail=Run(l,"STAFF-PC01","ipconfig /renew");
    T(fail=="ERROR: No DHCP offer: FS01 (10.10.20.20) answered the relay, but it runs no DHCP service: it has no DHCP scopes.",fail);
    T(D(l,"STAFF-PC01").Network.IPv4==""&&Run(l,"STAFF-PC01","ipconfig /all").Contains("IPv4 Address............ : (not set)"));
    T(Helper(l).Contains("ip helper-address 10.10.20.20")&&RShow(l,D(l,"RTR01"),"show startup-config").Contains("ip helper-address 10.10.20.20"));
    T(Run(l,"OPS-PC01","ipconfig /renew").StartsWith("DHCP lease: 10.10.20.100"));

    // Repair, saved: the lease comes from SRV01's VLAN 10 scope with VLAN 10's gateway and the DNS server.
    RCli(l,D(l,"RTR01"),Fix("copy running-config startup-config"));
    var ok=Run(l,"STAFF-PC01","ipconfig /renew");
    T(ok.StartsWith("DHCP lease: 10.10.10.100")&&ok.Contains("RTR01 Gi0/0.10: relay forwards to 10.10.20.10 (giaddr 10.10.10.1).")&&ok.Contains("SRV01: offer → request → ACK 10.10.10.100/24 from scope 10.10.10.100–10.10.10.149."),ok);
    void Healthy(LabState lab)
    {
        var n=D(lab,"STAFF-PC01").Network;
        T(n.IPv4=="10.10.10.100"&&n.Prefix4==24&&n.Gateway4=="10.10.10.1"&&n.Dns=="10.10.20.10",$"{n.IPv4}/{n.Prefix4} {n.Gateway4} {n.Dns}");
        T(Scope(lab,"SRV01","10.10.10.100").Leases.GetValueOrDefault(D(lab,"STAFF-PC01").Id)=="10.10.10.100");
        T(Scope(lab,"SRV01","10.10.20.100").Leases.GetValueOrDefault(D(lab,"OPS-PC01").Id)=="10.10.20.100");
        var all=Run(lab,"STAFF-PC01","ipconfig /all");
        T(all.Contains("IPv4 Address............ : 10.10.10.100")&&all.Contains("IPv4 Default Gateway.... : 10.10.10.1")&&all.Contains("DNS Server.............. : 10.10.20.10"),all);
        T(Run(lab,"STAFF-PC01","ping 10.10.20.10").StartsWith("PASS")&&Run(lab,"STAFF-PC01","nslookup srv01.corp.test").Contains("10.10.20.10"));
        T(G(lab)=="PPP");
    }
    Healthy(l);
    // Reopen: the lease, gateway and helper are kept, and renewing again keeps the same address.
    var back=Reopen(l);
    Healthy(back);
    T(Helper(back).Contains("ip helper-address 10.10.20.10")&&!Helper(back).Contains("10.10.20.20"));
    T(Run(back,"STAFF-PC01","ipconfig /renew").StartsWith("DHCP lease: 10.10.10.100"));
    RCli(back,D(back,"RTR01"),"enable","reload confirm");
    T(Run(back,"STAFF-PC01","ipconfig /renew").StartsWith("DHCP lease: 10.10.10.100"));
    Healthy(back);

    // Not saved: Grade passes because the PC keeps its lease, but startup-config still has the wrong helper and a reload breaks renewals again.
    var unsaved=Persistence.Read(path);
    RCli(unsaved,D(unsaved,"RTR01"),Fix());
    Run(unsaved,"STAFF-PC01","ipconfig /renew");
    unsaved=Reopen(unsaved);
    T(G(unsaved)=="PPP"&&RShow(unsaved,D(unsaved,"RTR01"),"show startup-config").Contains("ip helper-address 10.10.20.20"));
    RCli(unsaved,D(unsaved,"RTR01"),"enable","reload confirm");
    T(Run(unsaved,"STAFF-PC01","ipconfig /renew").Contains("No DHCP offer: FS01"));

    // Wrong fix: a VLAN 10 scope on FS01. Grade passes, but the lease comes from the wrong server and SRV01 has no Staff lease.
    var rogue=Persistence.Read(path);
    new WindowsServices(rogue).AddScope(D(rogue,"FS01"),"10.10.10.100","10.10.10.149",24,"10.10.10.1","10.10.20.10");
    var rogueRenew=Run(rogue,"STAFF-PC01","ipconfig /renew");
    rogue=Reopen(rogue);
    T(G(rogue)=="PPP"&&rogueRenew.Contains("FS01: offer → request → ACK 10.10.10.100/24")&&Scope(rogue,"SRV01","10.10.10.100").Leases.Count==0,rogueRenew);

    // Shortcut: a static address on STAFF-PC01. Grade passes with no lease anywhere.
    var manual=Persistence.Read(path);
    D(manual,"STAFF-PC01").Network=new(){IPv4="10.10.10.50",Prefix4=24,Gateway4="10.10.10.1",Dns="10.10.20.10"};
    manual=Reopen(manual);
    T(G(manual)=="PPP"&&Scope(manual,"SRV01","10.10.10.100").Leases.Count==0);

    // Wrong place: the right helper on Gi0/0.20 leaves Staff without an offer.
    var wrongSub=Persistence.Read(path);
    RCli(wrongSub,D(wrongSub,"RTR01"),"enable","configure terminal","interface Gi0/0.20","ip helper-address 10.10.20.10","end");
    T(Run(wrongSub,"STAFF-PC01","ipconfig /renew").Contains("No DHCP offer: FS01")&&G(wrongSub)=="--P");
    // Removing the helper without adding the right one gives the plain no-offer message.
    var removed=Persistence.Read(path);
    RCli(removed,D(removed,"RTR01"),"enable","configure terminal","interface Gi0/0.10","no ip helper-address 10.10.20.20","end");
    T(Run(removed,"STAFF-PC01","ipconfig /renew").Contains("No DHCP offer on this VLAN. Configure a local scope or a helper on the client-facing router interface."));
}

static void DnsOrConnectivityLab()
{
    var path=RepoFile(Path.Combine("docs","labs","dns-or-connectivity.eits.json"));
    const string Site="http://intranet.corp.test";
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>string.Concat(LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass?"P":"-"));
    string Run(LabState lab,string pc,string cmd)=>new LabShell(lab).Run(D(lab,pc),cmd);
    WebResult Web(LabState lab,string pc,string url)=>new WebSimulation(lab).Open(D(lab,pc),url);
    void FixAcc(LabState lab){T(Run(lab,"ACC-PC01","signin-local administrator "+WorkstationAccounts.PracticePassword).StartsWith("Signed in"));T(Run(lab,"ACC-PC01","dnsclient 10.10.20.10")=="Simulated DNS settings updated.");}
    void FixHr(LabState lab)=>D(lab,"HR-PC01").Network.Gateway4="10.10.30.1";
    LabState Reopen(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-dnslab-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }

    // A guided learner export with two faults behind one symptom; the ticket names neither.
    var l=Persistence.Read(path);
    T(l.CustomExercise is {Goals.Count:3,Hints.Count:5} c&&LabBuilder.Valid(c)&&l.Events.Count==0);
    T(G(l)=="P--",G(l));
    var plain=LabBuilder.LearnerCopy(l,l.CustomExercise!,false).CustomExercise!;
    T(plain.Hints.Count==0&&!plain.Ticket.Contains("10.10.20.11")&&!plain.Ticket.Contains("254")&&!plain.Ticket.Contains("gateway",StringComparison.OrdinalIgnoreCase));
    // Opening and reading the lab with the browser changes nothing.
    var before=Persistence.Encode(l);
    T(Web(l,"ACC-PC01",Site).Outcome==WebOutcome.DnsFailed&&Persistence.Encode(l)==before);

    // Accounting: a name-resolution fault. By name fails at DNS; by address the page loads; the network to DNS01 is fine.
    var accName=Web(l,"ACC-PC01",Site);
    T(accName is {Outcome:WebOutcome.DnsFailed,Detail:"DNS: No unique simulated DNS server at that address."},accName.Detail);
    T(Web(l,"ACC-PC01","http://10.10.20.40") is {Outcome:WebOutcome.Ok,Detail:"HTTP 200 OK • WEB01 (10.10.20.40)"});
    T(Run(l,"ACC-PC01","nslookup intranet.corp.test")=="ERROR: No unique simulated DNS server at that address.");
    T(Run(l,"ACC-PC01","nslookup intranet.corp.test 10.10.20.10")=="intranet.corp.test → 10.10.20.40");
    T(Run(l,"ACC-PC01","ping 10.10.20.10").StartsWith("PASS"));
    var accCfg=Run(l,"ACC-PC01","ipconfig");
    T(accCfg.Contains("GW 10.10.10.1 ")&&accCfg.Contains("DNS 10.10.20.11"),accCfg);
    T(Run(l,"ACC-PC01","ping 10.10.10.1").StartsWith("PASS"));

    // HR: a connectivity fault that shows up as a DNS error. By address fails too, and the off-subnet path dies at the gateway's ARP.
    var hrName=Web(l,"HR-PC01",Site);
    T(hrName is {Outcome:WebOutcome.DnsFailed,Detail:"DNS: The configured DNS server is unreachable."},hrName.Detail);
    var hrIp=Web(l,"HR-PC01","http://10.10.20.40");
    T(hrIp is {Outcome:WebOutcome.NetworkFailed,Detail:"Network: HR-PC01: ARP for 10.10.30.254 got no reply."},hrIp.Detail);
    T(Run(l,"HR-PC01","nslookup intranet.corp.test")=="ERROR: The configured DNS server is unreachable.");
    T(Run(l,"HR-PC01","nslookup intranet.corp.test 10.10.20.10")=="ERROR: DNS server 10.10.20.10 is unreachable.");
    T(Run(l,"HR-PC01","ping 10.10.30.254").StartsWith("FAIL"));
    T(Run(l,"HR-PC01","ping 10.10.30.1").StartsWith("PASS"));
    var hrPing=Run(l,"HR-PC01","ping 10.10.20.10");
    T(hrPing.StartsWith("FAIL")&&hrPing.Contains("ARP for 10.10.30.254 got no reply"),hrPing);
    T(Run(l,"HR-PC01","ipconfig").Contains("GW 10.10.30.254"));

    // Grader limit: fixing HR alone gives 3 / 3 while Accounting still cannot resolve the name.
    var hrOnly=Persistence.Read(path);
    FixHr(hrOnly);
    T(G(hrOnly)=="PPP"&&Web(hrOnly,"ACC-PC01",Site).Outcome==WebOutcome.DnsFailed);
    // Wrong fixes: pointing Accounting's DNS at the web server, or changing HR's DNS server, changes nothing.
    var wrongDns=Persistence.Read(path);
    T(Run(wrongDns,"ACC-PC01","signin-local administrator "+WorkstationAccounts.PracticePassword).StartsWith("Signed in"));
    Run(wrongDns,"ACC-PC01","dnsclient 10.10.20.40");
    T(Web(wrongDns,"ACC-PC01",Site).Detail=="DNS: WEB01 has the DNS server address 10.10.20.40 but is not running DNS.");
    D(wrongDns,"HR-PC01").Network.Dns="10.10.20.40";
    T(Web(wrongDns,"HR-PC01",Site).Detail=="DNS: WEB01 has the DNS server address 10.10.20.40 but is not running DNS."&&G(wrongDns)=="P--");

    // Both repairs: each PC opens the intranet by name, nslookup answers, and Grade is 3 / 3.
    FixAcc(l);FixHr(l);
    void Repaired(LabState lab)
    {
        foreach(var pc in new[]{"ACC-PC01","HR-PC01"})
        {
            var page=Web(lab,pc,Site);
            T(page is {Outcome:WebOutcome.Ok,Detail:"HTTP 200 OK • WEB01 (10.10.20.40)",Page.Title:"Corp intranet"},pc+" "+page.Detail);
            T(Run(lab,pc,"nslookup intranet.corp.test")=="intranet.corp.test → 10.10.20.40",pc);
        }
        T(D(lab,"ACC-PC01").Network is {Dns:"10.10.20.10",Gateway4:"10.10.10.1"}&&D(lab,"HR-PC01").Network is {Dns:"10.10.20.10",Gateway4:"10.10.30.1"});
        T(G(lab)=="PPP");
    }
    Repaired(l);
    Repaired(Reopen(l));
}

static void LacpMemberFailureLab()
{
    var path=RepoFile(Path.Combine("docs","labs","lacp-member-failure.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>string.Concat(LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass?"P":"-"));
    string Ping(LabState lab,string pc)=>new LabShell(lab).Run(D(lab,pc),"ping 10.10.10.10").Split('\n')[0].TrimEnd();
    string Sw(LabState lab,string sw,params string[] lines)
    {
        var console=new SwitchConsole(lab,D(lab,sw));string last="";
        foreach(var line in new[]{"enable","configure terminal"}.Concat(lines).Concat(["end"]))
        {
            var r=console.Execute(line);
            T(r.Succeeded,$"{sw}: {line}: {r.Text}");if(line!="end")last=r.Text;
        }
        return last;
    }
    string Show(LabState lab,string sw,string what)
    {
        var console=new SwitchConsole(lab,D(lab,sw));T(console.Execute("enable").Succeeded);
        var r=console.Execute(what);T(r.Succeeded,what);return r.Text;
    }
    string Summary(LabState lab,string sw)=>Show(lab,sw,"show etherchannel summary").Split('\n')[^1];
    string[] Detail(LabState lab,string sw)=>Show(lab,sw,"show etherchannel detail").Split('\n');
    string[] StpPorts(LabState lab,string sw)=>Show(lab,sw,"show spanning-tree").Split('\n')
        .Where(x=>x.StartsWith("Po1 ")||x.StartsWith("Gi1/0/1 ")||x.StartsWith("Gi1/0/2 ")).Select(x=>x.TrimEnd()).ToArray();
    void Fix(LabState lab)=>Sw(lab,"ACC-SW02","interface Gi1/0/1","no channel-group","interface Gi1/0/2","no channel-group",
        "interface Gi1/0/1","channel-group 1 mode active","interface Gi1/0/2","channel-group 1 mode active");
    LabState Reopen(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-lacplab-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }
    const string Passive="suspended: both ends are LACP passive, so neither starts negotiation";

    var l=Persistence.Read(path);
    T(l.CustomExercise is {Goals.Count:2,Hints.Count:5} c&&LabBuilder.Valid(c)&&l.Events.Count==0);
    Eq(G(l),"--");

    // Before: both ends passive, so the bundle never forms and nothing crosses the uplink.
    foreach(var sw in new[]{"CORE-SW01","ACC-SW02"})
    {
        Eq(Summary(l,sw),"1      Po1(SD)       LACP      0 Gb/s    Gi1/0/1(s) Gi1/0/2(s)");
        Eq(Detail(l,sw)[1],"  Gi1/0/1  "+Passive);Eq(Detail(l,sw)[2],"  Gi1/0/2  "+Passive);
        Eq(string.Join("|",StpPorts(l,sw)),"Gi1/0/1     Disb DIS 20000     128.1    P2p|Gi1/0/2     Disb DIS 20000     128.2    P2p");
    }
    Eq(Detail(l,"ACC-SW02")[0],"Port-channel1  LACP passive  down  partner CORE-SW01 Po1  capacity 0 Gb/s");
    Eq(Ping(l,"PC01"),"FAIL  PC01: ARP for 10.10.10.10 got no reply.");
    Eq(Ping(l,"PC02"),"FAIL  PC02: ARP for 10.10.10.10 got no reply.");
    // Changing one member alone is refused: the group's mode is shared.
    var one=new SwitchConsole(l,D(l,"ACC-SW02"));
    foreach(var x in new[]{"enable","configure terminal","interface Gi1/0/1"})T(one.Execute(x).Succeeded);
    var refused=one.Execute("channel-group 1 mode active");
    T(!refused.Succeeded);Eq(refused.Text,"Port-channel1 uses LACP passive. Every member port needs the same mode.");

    // Fixed: ACC-SW02 active, a 2 Gb/s bundle, one spanning-tree port, traffic over Po1.
    var f=Persistence.Read(path);Fix(f);Eq(G(f),"PP");
    foreach(var sw in new[]{"CORE-SW01","ACC-SW02"})Eq(Summary(f,sw),"1      Po1(SU)       LACP      2 Gb/s    Gi1/0/1(P) Gi1/0/2(P)");
    Eq(Detail(f,"ACC-SW02")[0],"Port-channel1  LACP active  up  partner CORE-SW01 Po1  capacity 2 Gb/s");
    Eq(Detail(f,"CORE-SW01")[0],"Port-channel1  LACP passive  up  partner ACC-SW02 Po1  capacity 2 Gb/s");
    Eq(string.Join("|",StpPorts(f,"ACC-SW02")),"Po1         Root FWD 10000     128.1    P2p");
    T(StpPorts(f,"CORE-SW01") is [var corePo]&&corePo.StartsWith("Po1         Desg FWD "),"CORE-SW01 Po1 is designated, not the graded root port");
    Eq(Ping(f,"PC01"),"PASS  SRV01 replied from 10.10.10.10.");
    T(new LabShell(f).Run(D(f,"PC01"),"ping 10.10.10.10").Contains("CORE-SW01 [VLAN 1, Po1]"));
    var save=new SwitchConsole(f,D(f,"ACC-SW02"));T(save.Execute("enable").Succeeded);T(save.Execute("copy running-config startup-config").Succeeded);

    // During: either member down leaves the bundle up at 1 Gb/s, cost 20000, and both PCs still reach SRV01.
    foreach(var (down,up,flags) in new[]{("Gi1/0/1","Gi1/0/2","Gi1/0/1(D) Gi1/0/2(P)"),("Gi1/0/2","Gi1/0/1","Gi1/0/1(P) Gi1/0/2(D)")})
    {
        Sw(f,"ACC-SW02","interface "+down,"shutdown");
        foreach(var sw in new[]{"CORE-SW01","ACC-SW02"})Eq(Summary(f,sw),"1      Po1(SU)       LACP      1 Gb/s    "+flags);
        T(Detail(f,"ACC-SW02").Contains($"  {down}  down")&&Detail(f,"ACC-SW02").Contains($"  {up}  bundled"));
        T(StpPorts(f,"ACC-SW02").Contains("Po1         Root FWD 20000     128.1    P2p"));
        Eq(G(f),"PP");Eq(Ping(f,"PC01"),"PASS  SRV01 replied from 10.10.10.10.");Eq(Ping(f,"PC02"),"PASS  SRV01 replied from 10.10.10.10.");
        Sw(f,"ACC-SW02","interface "+down,"no shutdown");
    }
    // After: both members back, 2 Gb/s, cost 10000.
    foreach(var sw in new[]{"CORE-SW01","ACC-SW02"})Eq(Summary(f,sw),"1      Po1(SU)       LACP      2 Gb/s    Gi1/0/1(P) Gi1/0/2(P)");
    Eq(string.Join("|",StpPorts(f,"ACC-SW02")),"Po1         Root FWD 10000     128.1    P2p");
    // Both members down at once takes the port-channel down.
    Sw(f,"ACC-SW02","interface Gi1/0/1","shutdown","interface Gi1/0/2","shutdown");
    Eq(Summary(f,"ACC-SW02"),"1      Po1(SD)       LACP      0 Gb/s    Gi1/0/1(D) Gi1/0/2(D)");Eq(G(f),"--");
    Sw(f,"ACC-SW02","interface Gi1/0/1","no shutdown","interface Gi1/0/2","no shutdown");Eq(G(f),"PP");
    // Saved before the drill, so a reload and a reopen keep the bundle.
    var rl=new SwitchConsole(f,D(f,"ACC-SW02"));T(rl.Execute("enable").Succeeded);T(rl.Execute("reload confirm").Succeeded);
    Eq(Summary(f,"ACC-SW02"),"1      Po1(SU)       LACP      2 Gb/s    Gi1/0/1(P) Gi1/0/2(P)");
    f=Reopen(f);Eq(G(f),"PP");Eq(Summary(f,"ACC-SW02"),"1      Po1(SU)       LACP      2 Gb/s    Gi1/0/1(P) Gi1/0/2(P)");

    // Variants the rubric marks.
    var v=Persistence.Read(path);Fix(v);                                  // fixed, not saved: reload brings the fault back
    var r2=new SwitchConsole(v,D(v,"ACC-SW02"));T(r2.Execute("enable").Succeeded);T(r2.Execute("reload confirm").Succeeded);Eq(G(v),"--");
    // Switch not saved, lab file saved and reopened: reopen keeps the running fix, the startup-config is still passive, a reload loses it.
    v=Persistence.Read(path);Fix(v);v=Reopen(v);Eq(G(v),"PP");
    var start=Show(v,"ACC-SW02","show startup-config");T(start.Contains("channel-group 1 mode passive")&&!start.Contains("channel-group 1 mode active"),start);
    var r3=new SwitchConsole(v,D(v,"ACC-SW02"));T(r3.Execute("enable").Succeeded);T(r3.Execute("reload confirm").Succeeded);Eq(G(v),"--");
    // Switch saved: the startup-config carries the fix.
    v=Persistence.Read(path);Fix(v);var s3=new SwitchConsole(v,D(v,"ACC-SW02"));T(s3.Execute("enable").Succeeded);T(s3.Execute("copy running-config startup-config").Succeeded);
    start=Show(Reopen(v),"ACC-SW02","show startup-config");T(start.Contains("channel-group 1 mode active")&&!start.Contains("mode passive"),start);
    v=Persistence.Read(path);Fix(v);Sw(v,"ACC-SW02","interface Gi1/0/2","shutdown");                 // left a member shut
    Eq(G(v),"PP");Eq(Summary(v,"ACC-SW02"),"1      Po1(SU)       LACP      1 Gb/s    Gi1/0/1(P) Gi1/0/2(D)");
    v=Persistence.Read(path);Sw(v,"ACC-SW02","interface Gi1/0/1","no channel-group","interface Gi1/0/2","no channel-group");   // no bundle at all
    Eq(G(v),"--");Eq(Show(v,"ACC-SW02","show etherchannel summary"),"No port-channels. Use channel-group <1-64> mode active|passive|on on ports that connect two switches.");
    Eq(Detail(v,"CORE-SW01")[1],"  Gi1/0/1  suspended: ACC-SW02's port is not in a channel group");   // CORE-SW01 still expects a bundle
    v=Persistence.Read(path);Sw(v,"ACC-SW02","interface Gi1/0/1","no channel-group","interface Gi1/0/2","no channel-group",
        "interface Gi1/0/1","channel-group 1 mode on","interface Gi1/0/2","channel-group 1 mode on");      // static on facing LACP
    Eq(G(v),"--");Eq(Detail(v,"ACC-SW02")[1],"  Gi1/0/1  suspended: mode mismatch: static on here, LACP passive on CORE-SW01");
    v=Persistence.Read(path);Sw(v,"CORE-SW01","interface Gi1/0/1","no channel-group","interface Gi1/0/2","no channel-group",
        "interface Gi1/0/1","channel-group 1 mode active","interface Gi1/0/2","channel-group 1 mode active"); // fixed on the wrong switch
    Eq(G(v),"PP");Eq(Detail(v,"CORE-SW01")[0],"Port-channel1  LACP active  up  partner ACC-SW02 Po1  capacity 2 Gb/s");

    Eq(G(Persistence.Read(path)),"--");
}
static void VlanTrunkLab()
{
    var path=RepoFile(Path.Combine("docs","labs","vlan-trunk-floor-switch.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>string.Concat(LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass?"P":"-"));
    string Ping(LabState lab,string pc,string ip)=>new LabShell(lab).Run(D(lab,pc),"ping "+ip).Split('\n')[0].TrimEnd();
    string Sw(LabState lab,string sw,params string[] lines)
    {
        var console=new SwitchConsole(lab,D(lab,sw));string last="";
        foreach(var line in new[]{"enable"}.Concat(lines)){var r=console.Execute(line);T(r.Succeeded,$"{sw}: {line}: {r.Text}");last=r.Text;}
        return last;
    }
    string Conf(LabState lab,string sw,string port,params string[] lines)=>
        Sw(lab,sw,new[]{"configure terminal","interface "+port}.Concat(lines).Concat(["end"]).ToArray());
    void FixSw01(LabState lab)=>Conf(lab,"SW01","Gi1/0/2","switchport trunk allowed vlan 10,20");
    void FixSw02(LabState lab)=>Conf(lab,"SW02","Gi1/0/1","switchport trunk allowed vlan add 20");
    LabState Reopen(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-trunklab-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }

    var l=Persistence.Read(path);
    T(l.CustomExercise is {Goals.Count:5,Hints.Count:5} c&&LabBuilder.Valid(c)&&l.Events.Count==0);
    Eq(string.Join("|",LabBuilder.Grade(l,l.CustomExercise!).Select(g=>g.Label)),
        "STAFF-PC01 reaches RTR01 over IPv4|STAFF-PC01 reaches STAFF-PC02 over IPv4|STAFF-PC02 reaches RTR01 over IPv4|LAB-PC01 reaches RTR01 over IPv4|STAFF-PC01 reaches LAB-PC01 over IPv4");
    Eq(G(l),"P----");

    // Every learner output the handout and key quote, verified in the simulator.
    Eq(Sw(l,"SW01","show interfaces status"),string.Join("\n",
        "Port      Status         Vlan          Mode    Peer",
        "Gi1/0/1   connected      trunk         trunk   RTR01",
        "Gi1/0/2   connected      10            access  SW02",
        "Gi1/0/3   connected      10            access  STAFF-PC01"));
    Eq(Sw(l,"SW02","show interfaces status"),string.Join("\n",
        "Port      Status         Vlan          Mode    Peer",
        "Gi1/0/1   connected      trunk         trunk   SW01",
        "Gi1/0/2   connected      10            access  STAFF-PC02",
        "Gi1/0/3   connected      20            access  LAB-PC01"));
    Eq(Sw(l,"SW01","show interfaces trunk"),"Port      Status         Allowed VLANs\nGi1/0/1   trunking       10,20");
    Eq(Sw(l,"SW02","show interfaces trunk"),"Port      Status         Allowed VLANs\nGi1/0/1   trunking       10");
    Eq(Sw(l,"SW02","show vlan brief"),string.Join("\n",
        "VLAN  Access ports                      Trunks carrying it",
        "1     -                                 -",
        "10    Gi1/0/2                           Gi1/0/1",
        "20    Gi1/0/3                           -"));
    Eq(Ping(l,"STAFF-PC01","10.10.10.1"),"PASS  RTR01 replied from 10.10.10.1.");
    Eq(Ping(l,"STAFF-PC01","10.10.10.21"),"FAIL  STAFF-PC01: ARP for 10.10.10.21 got no reply.");
    Eq(Ping(l,"STAFF-PC02","10.10.10.1"),"FAIL  STAFF-PC02: ARP for 10.10.10.1 got no reply.");
    Eq(Ping(l,"LAB-PC01","10.10.20.1"),"FAIL  LAB-PC01: ARP for 10.10.20.1 got no reply.");
    Eq(Ping(l,"STAFF-PC01","10.10.20.21"),"FAIL  RTR01: ARP for 10.10.20.21 got no reply.");

    // The second fault hides behind the first: fixing SW01 brings VLAN 10 back but not VLAN 20.
    var a=Persistence.Read(path);FixSw01(a);Eq(G(a),"PPP--");
    Eq(Ping(a,"STAFF-PC02","10.10.10.1"),"PASS  RTR01 replied from 10.10.10.1.");
    Eq(Ping(a,"LAB-PC01","10.10.20.1"),"FAIL  LAB-PC01: ARP for 10.10.20.1 got no reply.");
    Eq(Sw(a,"SW01","show interfaces trunk"),"Port      Status         Allowed VLANs\nGi1/0/1   trunking       10,20\nGi1/0/2   trunking       10,20");
    // Fixing only SW02 changes nothing visible: SW01 still drops every tagged frame on its access port.
    var b=Persistence.Read(path);FixSw02(b);Eq(G(b),"P----");
    FixSw01(b);Eq(G(b),"PPPPP");
    Eq(Ping(b,"LAB-PC01","10.10.20.1"),"PASS  RTR01 replied from 10.10.20.1.");
    Eq(Ping(b,"STAFF-PC01","10.10.20.21"),"PASS  LAB-PC01 replied from 10.10.20.21.");
    Eq(Sw(b,"SW02","show vlan brief"),string.Join("\n",
        "VLAN  Access ports                      Trunks carrying it",
        "1     -                                 -",
        "10    Gi1/0/2                           Gi1/0/1",
        "20    Gi1/0/3                           Gi1/0/1"));

    // Saved: both switches' startup-config holds the fixed uplink, and the fix survives reload and reopen.
    const string Sw01Fixed="interface Gi1/0/2\n switchport mode trunk\n switchport trunk allowed vlan 10,20\n";
    const string Sw02Fixed="interface Gi1/0/1\n switchport mode trunk\n switchport trunk allowed vlan 10,20\n";
    Sw(b,"SW01","copy running-config startup-config");Sw(b,"SW02","copy running-config startup-config");
    T(Sw(b,"SW01","show startup-config").Contains(Sw01Fixed)&&Sw(b,"SW02","show startup-config").Contains(Sw02Fixed));
    Sw(b,"SW01","reload confirm");Sw(b,"SW02","reload confirm");Eq(G(b),"PPPPP");
    b=Reopen(b);Eq(G(b),"PPPPP");
    // Unsaved: reopening the lab file is NOT proof of a save. The file keeps the running config, so it still grades 5 / 5,
    // but both startup-configs hold the faults and a reload brings them back.
    var u=Persistence.Read(path);FixSw01(u);FixSw02(u);Eq(G(u),"PPPPP");
    u=Reopen(u);Eq(G(u),"PPPPP");
    T(!Sw(u,"SW01","show startup-config").Contains(Sw01Fixed)&&Sw(u,"SW01","show startup-config").Contains("interface Gi1/0/2\n switchport mode access\n switchport access vlan 10\n"));
    T(!Sw(u,"SW02","show startup-config").Contains(Sw02Fixed)&&Sw(u,"SW02","show startup-config").Contains("interface Gi1/0/1\n switchport mode trunk\n switchport trunk allowed vlan 10\n"));
    Sw(u,"SW01","reload confirm");Sw(u,"SW02","reload confirm");Eq(G(u),"P----");
    // Saving only one switch is still unsaved: reload loses the other fix.
    var half=Persistence.Read(path);FixSw01(half);FixSw02(half);Sw(half,"SW01","copy running-config startup-config");
    half=Reopen(half);Sw(half,"SW01","reload confirm");Sw(half,"SW02","reload confirm");Eq(G(half),"PPP--");

    // Variants the key marks.
    var v=Persistence.Read(path);Conf(v,"SW02","Gi1/0/1","switchport mode access","switchport access vlan 10");   // both ends access 10
    Eq(G(v),"PPP--");Eq(Sw(v,"SW02","show interfaces trunk"),"No trunk ports. Use switchport trunk allowed vlan <list> on a port to make it a trunk.");
    v=Persistence.Read(path);Conf(v,"SW01","Gi1/0/2","switchport trunk allowed vlan 10");FixSw02(v);                // SW01 trunk too narrow
    Eq(G(v),"PPP--");
    v=Persistence.Read(path);Conf(v,"SW01","Gi1/0/2","switchport trunk allowed vlan 10,20,30");
    Conf(v,"SW02","Gi1/0/1","switchport trunk allowed vlan 10,20,30");Eq(G(v),"PPPPP");                                 // extra VLAN: passes, noted by hand
    v=Persistence.Read(path);FixSw01(v);Conf(v,"SW02","Gi1/0/3","switchport access vlan 10");                           // moved the Lab PC instead
    Eq(G(v),"PPP--");Eq(Ping(v,"LAB-PC01","10.10.20.1"),"FAIL  LAB-PC01: ARP for 10.10.20.1 got no reply.");

    Eq(G(Persistence.Read(path)),"P----");
}
static void Ipv4DuplicateAddressLab()
{
    var path=RepoFile(Path.Combine("docs","labs","ipv4-duplicate-address.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>string.Concat(LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass?"P":"-"));
    string Run(LabState lab,string pc,string cmd)=>new LabShell(lab).Run(D(lab,pc),cmd);
    string First(string text)=>text.Split('\n')[0].TrimEnd();
    IReadOnlyList<string> Warnings(LabState lab)=>AddressPlan.Build(lab).Warnings;
    LabState Reopen(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-duplab-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }
    void FixPc02(LabState lab)=>D(lab,"PC02").Network.IPv4="10.10.10.22";
    void FixPc03(LabState lab)=>D(lab,"PC03").Network.Prefix4=24;

    // A guided learner export: two faults, one healthy PC, nothing in the event log.
    var l=Persistence.Read(path);
    T(l.CustomExercise is {Goals.Count:4,Hints.Count:5} c&&LabBuilder.Valid(c)&&l.Events.Count==0);
    Eq(string.Join("|",LabBuilder.Grade(l,l.CustomExercise!).Select(g=>g.Label)),
        "PC01 reaches SRV01 over IPv4|PC01 reaches PRN01 over IPv4|PC02 reaches SRV01 over IPv4|PC03 reaches SRV01 over IPv4");
    Eq(G(l),"P---");

    // The checked baseline: every line the handout and answer key quote.
    Eq(string.Join("\n",Warnings(l)),string.Join("\n",
        "Duplicate IPv4 10.10.10.50 on one broadcast domain: PC02 Ethernet and PRN01 Ethernet.",
        "PC03 Ethernet: gateway 10.10.10.1 is not a usable address in 10.10.10.16/28.",
        "Overlapping IPv4 definitions: 10.10.10.0/24 and 10.10.10.16/28. Check masks and whether these networks are meant to be separate."));
    Eq(First(Run(l,"PC01","ping 10.10.10.50")),"FAIL  PC01: ARP for 10.10.10.50 found duplicate addresses.");
    Eq(First(Run(l,"PC01","ping 10.10.20.10")),"PASS  SRV01 replied from 10.10.20.10.");
    Eq(First(Run(l,"PC02","ping 10.10.20.10")),"FAIL  Reply failed: RTR01: ARP for 10.10.10.50 found duplicate addresses.");
    Eq(Run(l,"PC02","ipconfig").Trim(),"Interface 1  IPv4 10.10.10.50/24  GW 10.10.10.1 | IPv6 /64  GW  | DNS");
    Eq(Run(l,"PC03","ipconfig").Trim(),"Interface 1  IPv4 10.10.10.23/28  GW 10.10.10.1 | IPv6 /64  GW  | DNS");
    Eq(First(Run(l,"PC03","ping 10.10.20.10")),"FAIL  PC03 has no usable IPv4 address or route.");
    Eq(First(Run(l,"PC03","ping 10.10.10.1")),"FAIL  PC03 has no usable IPv4 address or route.");
    Eq(First(Run(l,"PC03","ping 10.10.10.21")),"PASS  PC01 replied from 10.10.10.21.");   // inside 10.10.10.16/28
    Eq(First(Run(l,"PC03","ping 10.10.10.50")),"FAIL  PC03 has no usable IPv4 address or route.");   // outside it
    T(Warnings(l).Count==3);                          // reading the plan and running commands changed nothing it reports

    // Each fix moves one goal; both together pass, clear every warning and survive save/reopen.
    var a=Persistence.Read(path);FixPc02(a);Eq(G(a),"PPP-");
    Eq(First(Run(a,"PC01","ping 10.10.10.50")),"PASS  PRN01 replied from 10.10.10.50.");
    var b=Persistence.Read(path);FixPc03(b);Eq(G(b),"P--P");
    FixPc02(b);Eq(G(b),"PPPP");Eq(Warnings(b).Count,0);
    b=Reopen(b);Eq(G(b),"PPPP");Eq(Warnings(b).Count,0);
    Eq(D(b,"PC02").Network.IPv4,"10.10.10.22");Eq(D(b,"PC03").Network.Prefix4,24);

    // Variants the answer key marks.
    var v=Persistence.Read(path);D(v,"PC02").Network.IPv4="10.10.10.21";FixPc03(v);     // a new duplicate, with PC01
    Eq(G(v),"---P");T(Warnings(v).Single().StartsWith("Duplicate IPv4 10.10.10.21 on one broadcast domain: PC01 Ethernet and PC02 Ethernet."));
    v=Persistence.Read(path);D(v,"PRN01").Network.IPv4="10.10.10.51";FixPc03(v);           // rule broken: printer moved
    Eq(G(v),"PPPP");Eq(Warnings(v).Count,0);       // Grade cannot see this; the reserved address is checked by hand
    v=Persistence.Read(path);FixPc02(v);D(v,"PC03").Network.Gateway4="10.10.10.17";       // wrong layer: gateway moved into the /28
    Eq(G(v),"PPP-");Eq(First(Run(v,"PC03","ping 10.10.20.10")),"FAIL  PC03: ARP for 10.10.10.17 got no reply.");
    v=Persistence.Read(path);FixPc02(v);D(v,"PC03").Network.Prefix4=16;                   // too wide: SRV01 now looks on-link
    Eq(G(v),"PPP-");Eq(First(Run(v,"PC03","ping 10.10.20.10")),"FAIL  PC03: ARP for 10.10.20.10 got no reply.");T(Warnings(v).Any(w=>w.StartsWith("Overlapping IPv4 definitions: 10.10.0.0/16 and 10.10.10.0/24.")));
    v=Persistence.Read(path);D(v,"PC02").Network.IPv4="10.10.10.15";FixPc03(v);           // outside the PC range in the plan
    Eq(G(v),"PPPP");Eq(Warnings(v).Count,0);       // also hand-marked: .10–.19 is reserved for infrastructure

    // The shipped file is untouched by all of this.
    Eq(G(Persistence.Read(path)),"P---");

    // The handout starts from a working copy (there is no Save As) and says a No Hints export, not the selector, removes hint text.
    var handout=File.ReadAllText(RepoFile(Path.Combine("docs","labs","ipv4-duplicate-address-lab.md")));
    T(handout.Contains("EITS has no **Save As**")&&handout.Contains("open only that copy")&&handout.Contains("**Export without hints**"));
    Eq(5,Persistence.Read(path).CustomExercise!.Hints.Count);
    Eq(0,LabBuilder.LearnerCopy(Persistence.Read(path),Persistence.Read(path).CustomExercise!,false).CustomExercise!.Hints.Count);
}
static void DnsResultGoal()
{
    const string Site="intranet.corp.test";
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>string.Concat(LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>g.Pass?"P":"-"));
    LabState Reopen(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-dnsgoal-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }
    LabGoal Resolve(LabState lab,string pc,string target,string name=Site)=>new(GoalKind.ResolveName,D(lab,pc).Id,D(lab,target).Id,name);
    // The shipped DNS lab, with the two DNS goals the design proposes added in memory. The file on disk is not changed.
    LabState Lab()
    {
        var lab=Persistence.Read(RepoFile(Path.Combine("docs","labs","dns-or-connectivity.eits.json")));
        var c=lab.CustomExercise!;
        lab.CustomExercise=c with{Goals=[..c.Goals,Resolve(lab,"ACC-PC01","WEB01"),Resolve(lab,"HR-PC01","WEB01")]};
        T(LabBuilder.Valid(lab.CustomExercise));LabBuilder.Check(lab,lab.CustomExercise);
        return lab;
    }
    void FixAcc(LabState lab)=>D(lab,"ACC-PC01").Network.Dns="10.10.20.10";
    void FixHr(LabState lab)=>D(lab,"HR-PC01").Network.Gateway4="10.10.30.1";

    // Labels, and the false pass closed: HR-only is 4 / 5, not 3 / 3.
    var l=Lab();
    Eq(LabBuilder.Describe(l,l.CustomExercise!.Goals[3]),"ACC-PC01 resolves intranet.corp.test to WEB01");
    Eq(G(l),"P----");                     // ACC's DNS points at 10.10.20.11; HR cannot reach DNS01 through the wrong gateway
    FixHr(l);Eq(G(l),"PPP-P");                     // HR fixed only: 4 / 5, ACC still cannot resolve
    FixAcc(l);Eq(G(l),"PPPPP");

    // Correct name, wrong IP: a record pointing at another device fails, and so does a mixed answer.
    var dns=D(l,"DNS01").Server.Records;
    dns.RemoveAll(r=>r.Name==Site);dns.Add(new(Site,"10.10.20.10"));
    Eq(G(l),"PPP--");
    dns.Add(new(Site,"10.10.20.40"));
    Eq(G(l),"PPP--");                     // one right, one stale: still TODO
    dns.RemoveAll(r=>r.Name==Site&&r.Address=="10.10.20.10");
    Eq(G(l),"PPPPP");
    dns.RemoveAll(r=>r.Name==Site);       // no record at all (NXDOMAIN equivalent)
    Eq(G(l),"PPP--");
    dns.Add(new("INTRANET.Corp.Test","10.10.20.40"));
    Eq(G(l),"PPPPP");                     // names match without case

    // Unreachable or missing DNS never throws from Grade; each is a TODO line.
    var acc=D(l,"ACC-PC01");
    acc.Network.Dns="";Eq(G(l),"PPP-P");                 // no DNS server configured
    acc.Network.Dns="10.10.20.40";Eq(G(l),"PPP-P");      // WEB01 is not a DNS server
    acc.Network.Dns="10.10.20.10";
    D(l,"DNS01").Online=false;Eq(G(l),"PP---");          // DNS server off: both lookups and HR-to-DNS01 fail
    D(l,"DNS01").Online=true;
    acc.Network.Gateway4="10.10.10.254";Eq(G(l),"-PP-P"); // server unreachable from ACC
    acc.Network.Gateway4="10.10.10.1";Eq(G(l),"PPPPP");
    acc.Online=false;Eq(G(l),"-PP-P");acc.Online=true;  // client off

    // The target need not be online: a DNS answer does not involve it. Its reachability goals still fail.
    D(l,"WEB01").Online=false;Eq(G(l),"--PPP");D(l,"WEB01").Online=true;
    // A deleted target is a TODO with the usual "(missing device)" label.
    var gone=l.CustomExercise!.Goals[3] with{Target=Guid.NewGuid()};
    var only=new CustomLab("t","t",[gone],[]);
    Eq(LabBuilder.Grade(l,only).Single().Label,"ACC-PC01 resolves intranet.corp.test to (missing device)");
    T(!LabBuilder.Grade(l,only).Single().Pass);

    // Save and reopen keeps the name and the grade; so does a learner export.
    var start=Lab();
    var back=Reopen(start);
    Eq(back.CustomExercise!.Goals.Count,5);Eq(back.CustomExercise.Goals[4].Name,Site);
    T(back.CustomExercise.Goals.SequenceEqual(start.CustomExercise!.Goals));
    Eq(G(back),"P----");
    var text=Persistence.Encode(start);
    Eq(3,System.Text.RegularExpressions.Regex.Matches(text,"\"Name\": \"intranet.corp.test\"").Count); // two goals plus the DNS01 record
    T(!text.Contains("\"Name\": null"));
    var learner=Reopen(LabBuilder.LearnerCopy(start,start.CustomExercise!,true));
    T(learner.CustomExercise!.Goals.SequenceEqual(start.CustomExercise.Goals));Eq(G(learner),"P----");
    FixHr(learner);FixAcc(learner);learner=Reopen(learner);Eq(G(learner),"PPPPP");

    // Validation: a DNS goal needs a host name; other kinds must not carry one.
    Guid a=D(start,"ACC-PC01").Id,w=D(start,"WEB01").Id,r=D(start,"RTR01").Id,sw=D(start,"SW01").Id;
    bool Ok(LabGoal g)=>LabBuilder.Valid(new("t","t",[g],[]));
    T(Ok(new(GoalKind.ResolveName,a,w,"intranet")));
    T(Ok(new(GoalKind.ResolveName,a,w,new string('a',63)+"."+new string('b',63)+"."+new string('c',63)+"."+new string('d',61))));
    foreach(var bad in new string?[]{null,"","10.10.20.40","::1","intranet corp","intranet\n.test","http://intranet.corp.test","a_b..test",new string('a',254)})
        T(!Ok(new(GoalKind.ResolveName,a,w,bad)),bad??"(null)");
    T(!Ok(new(GoalKind.ReachIPv4,a,w,Site)));
    T(!Ok(new(GoalKind.ReachIPv4,a,w,"")));
    T(Ok(new(GoalKind.ReachIPv4,a,w)));
    // Two lookups from one PC to one target under different names are distinct; the same name twice is not.
    T(LabBuilder.Valid(new("t","t",[new(GoalKind.ResolveName,a,w,Site),new(GoalKind.ResolveName,a,w,"www.corp.test")],[])));
    T(!LabBuilder.Valid(new("t","t",[new(GoalKind.ResolveName,a,w,Site),new(GoalKind.ResolveName,a,w,Site)],[])));
    // Lookup ignores case, so the same name in different case is a duplicate too (it would score one check twice).
    T(!LabBuilder.Valid(new("t","t",[new(GoalKind.ResolveName,a,w,Site),new(GoalKind.ResolveName,a,w,"INTRANET.Corp.Test")],[])));
    T(LabBuilder.Valid(new("t","t",[new(GoalKind.ResolveName,a,w,Site),new(GoalKind.ResolveName,D(start,"HR-PC01").Id,w,"INTRANET.Corp.Test")],[])));
    T(!LabBuilder.Valid(new("t","t",[new(GoalKind.ReachIPv4,a,w),new(GoalKind.ReachIPv4,a,w)],[])));
    T(LabBuilder.Valid(new("t","t",[new(GoalKind.ReachIPv4,a,w),new(GoalKind.ReachIPv6,a,w)],[])));
    // A saved file with such a pair is refused on open rather than graded twice.
    var dup=Lab();
    dup.CustomExercise=dup.CustomExercise! with{Goals=[..dup.CustomExercise.Goals,dup.CustomExercise.Goals[3] with{Name="INTRANET.Corp.Test"}]};
    T(!LabBuilder.Valid(dup.CustomExercise));T(Refused(Persistence.Encode(dup)));
    // Only a Computer or Server looks names up; a router can own the answer; a switch can be neither.
    string Checked(LabGoal g){try{LabBuilder.Check(start,new("t","t",[g],[]));return "ok";}catch(InvalidOperationException e){return e.Message;}}
    Eq(Checked(new(GoalKind.ResolveName,a,r,Site)),"ok");
    T(Checked(new(GoalKind.ResolveName,r,w,Site))!="ok");
    T(Checked(new(GoalKind.ResolveName,a,sw,Site))!="ok");
    // A file with a name on a reachability goal, or an unknown goal kind (what an older build sees), is refused on open.
    var json=Persistence.Encode(start);
    var named=json.Replace("\"Kind\": \"ReachIPv4\",","\"Kind\": \"ReachIPv4\", \"Name\": \"x.test\",");
    bool Refused(string text){try{Persistence.Decode(text);return false;}catch(Exception e) when(e is InvalidDataException or System.Text.Json.JsonException){return true;}}
    T(named!=json);T(Refused(named));
    var future=json.Replace("\"Kind\": \"ResolveName\"","\"Kind\": \"ResolveMx\"");
    T(future!=json);T(Refused(future));

    // Older labs: a fixture captured with the pre-feature Core (main 6bac7d4), pinned by hash (of the LF text, so a CRLF checkout still matches) so later classroom labs, which may
    // use ResolveName, never become "legacy" input. It has every older goal kind and a learner fault; it loads, grades as it did
    // then, and re-saves byte-identical (no "Name": null is added to its goals).
    var legacyPath=RepoFile(Path.Combine("tests","Eits.Tests","Fixtures","pre-dns-goal","all-older-goal-kinds.eits.json"));
    var original=File.ReadAllText(legacyPath);
    Eq("55b442f38755da542498f141d54e758f4bb2c95a83b0e6e5546b81feffb681a4",
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(original.Replace("\r\n","\n")))).ToLowerInvariant());
    var legacy=Persistence.Decode(original);
    T(legacy.CustomExercise!.Goals.Select(g=>g.Kind).Distinct().Order().SequenceEqual([GoalKind.ReachIPv4,GoalKind.ReachIPv6,GoalKind.DomainMembership]));
    T(legacy.CustomExercise.Goals.All(g=>g.Name is null)&&!original.Contains("\"Name\": null"));
    Eq("P----",G(legacy));
    Eq(original.Replace("\r\n","\n").TrimEnd(),Persistence.Encode(legacy).Replace("\r\n","\n").TrimEnd());
    Eq(original.Replace("\r\n","\n").TrimEnd(),Persistence.Encode(Reopen(legacy)).Replace("\r\n","\n").TrimEnd());
    // The desktop goal-type list maps by index; the existing kinds keep their numbers.
    Eq((int)GoalKind.ReachIPv4,0);Eq((int)GoalKind.ReachIPv6,1);Eq((int)GoalKind.DomainMembership,2);Eq((int)GoalKind.ResolveName,3);
}
static void LabCatalog()
{
    var catalog=RepoFile(Path.Combine("docs","instructor","lab-catalog.md"));
    var dir=Path.GetDirectoryName(catalog)!;
    var text=File.ReadAllText(catalog);
    var link=new System.Text.RegularExpressions.Regex(@"\]\(([^)#\s]+)(#[^)]*)?\)");

    // Every local link on the page resolves to a shipped file.
    var targets=link.Matches(text).Select(m=>m.Groups[1].Value).Where(t=>!t.Contains("://")).Distinct().ToList();
    T(targets.Count>=20,$"{targets.Count} links");
    foreach(var t in targets)T(File.Exists(Path.GetFullPath(Path.Combine(dir,t))),$"missing {t}");

    // The shipped table: each row's lab file opens as a valid export at the listed start grade.
    var shipped=text[text.IndexOf("## Shipped classroom labs")..text.IndexOf("## Author resources")];
    var rows=shipped.Split('\n').Where(r=>r.StartsWith("| ")&&r.Contains(".eits.json")).ToList();
    Eq(rows.Count,7);
    var grade=new System.Text.RegularExpressions.Regex(@"\| (\d+) / (\d+) \| (\d+) / (\d+) \|");
    foreach(var row in rows)
    {
        var file=link.Matches(row).Select(m=>m.Groups[1].Value).Single(t=>t.EndsWith(".eits.json"));
        var g=grade.Match(row);
        T(g.Success,row);
        int start=int.Parse(g.Groups[1].Value),goals=int.Parse(g.Groups[2].Value);
        Eq(int.Parse(g.Groups[3].Value),goals);Eq(int.Parse(g.Groups[4].Value),goals);
        var lab=Persistence.Read(Path.GetFullPath(Path.Combine(dir,file)));
        T(lab.CustomExercise is {} c&&LabBuilder.Valid(c)&&c.Goals.Count==goals,file);
        Eq(LabBuilder.Grade(lab,lab.CustomExercise!).Count(r=>r.Pass),start);
        T(start<goals,$"{file} must open with at least one failing goal");
        // The learner-files column holds no instructor material, and its handouts don't link any.
        var cells=row.Split('|');
        Eq(link.Matches(cells[3]).Count,1);T(cells[3].Contains("answer-key")||cells[3].Contains("rubric"),row);
        foreach(var md in link.Matches(cells[2]).Select(m=>m.Groups[1].Value))
        {
            T(!md.Contains("instructor"),md);
            if(!md.EndsWith(".md"))continue;
            var body=File.ReadAllText(Path.GetFullPath(Path.Combine(dir,md)));
            T(!body.Contains("instructor/")&&!body.Contains("lab-catalog"),$"{md} links instructor material");
        }
    }

    // The author baseline is all-passing and stays out of the learner table.
    var baseline=Persistence.Read(RepoFile(Path.Combine("docs","labs","enterprise-capstone-baseline.eits.json")));
    T(LabBuilder.Grade(baseline,baseline.CustomExercise!).All(r=>r.Pass));
    T(!shipped.Contains("enterprise-capstone-baseline.eits.json"));

    // Pending work is named but never linked.
    var pending=text[text.IndexOf("## Pending")..text.IndexOf("## Keeping this catalog current")];
    T(!link.IsMatch(pending),"pending rows must not link");
}
static void DhcpScopeExhaustionIsolated()
{
    // Custom topology: RTR01 on a stick for VLAN 10 (Staff) and VLAN 20 (Ops), SRV01 behind RTR01 Gi0/1, a relay on each VLAN.
    var lab=new LabState{Name="Scope exhaustion"};
    Device Add(DeviceKind k,string name,double x){var d=lab.Add(k,x,0);d.Name=name;return d;}
    var r=Add(DeviceKind.Router,"RTR01",0);var sw=Add(DeviceKind.Switch,"SW01",100);var srv=Add(DeviceKind.Server,"SRV01",200);
    var a=Add(DeviceKind.Computer,"STAFF-A",300);var b=Add(DeviceKind.Computer,"STAFF-B",400);
    var c=Add(DeviceKind.Computer,"STAFF-C",500);var res=Add(DeviceKind.Computer,"STAFF-R",600);var z=Add(DeviceKind.Computer,"OPS-Z",700);
    lab.Connect(r,sw).At(sw.Id).TaggedVlans=[10,20];
    foreach(var pc in new[]{a,b,c,res,z})lab.Connect(pc,sw).At(sw.Id).AccessVlan=pc==z?20:10;
    lab.Connect(r,srv);
    srv.Network.IPv4="10.6.30.10";srv.Network.Prefix4=24;srv.Network.Gateway4="10.6.30.1";
    RCli(lab,r,"enable","configure terminal","interface Gi0/1","ip address 10.6.30.1 /24",
        "interface Gi0/0.10","encapsulation dot1q 10","ip address 10.6.10.1 /24","ip helper-address 10.6.30.10",
        "interface Gi0/0.20","encapsulation dot1q 20","ip address 10.6.20.1 /24","ip helper-address 10.6.30.10","end");
    var svc=new WindowsServices(lab);
    // Staff: three addresses, one of them reserved. Ops: fifty addresses, plenty free.
    svc.SetScope(srv,"10.6.10.100","10.6.10.102",24,"10.6.10.1","10.6.30.10");
    svc.SetScope(srv,"10.6.20.100","10.6.20.149",24,"10.6.20.1","10.6.30.10");
    svc.ReserveAddress(srv,res,"10.6.10.102");
    // A reservation for a Staff PC in the Ops scope: allowed by the console, but the Staff relay must never use it.
    svc.ReserveAddress(srv,c,"10.6.20.120");
    DhcpScope Scope(LabState l,string start)=>l.Get(srv.Id).Server.DhcpScopes.Single(s=>s.Start==start);
    string Renew(LabState l,Device pc)=>new LabShell(l).Run(l.Get(pc.Id),"ipconfig /renew");
    const string Full="ERROR: SRV01: DHCP pool 10.6.10.100–10.6.10.102 is exhausted.";
    string Leases(LabState l)=>string.Join(" ",l.Get(srv.Id).Server.DhcpScopes.SelectMany(s=>s.Leases.Select(x=>l.Get(x.Key).Name+"="+x.Value)).Order());

    void Check(LabState l)
    {
        // The two unreserved Staff addresses go first; the reserved one is held back.
        T(Renew(l,a).StartsWith("DHCP lease: 10.6.10.100"));T(Renew(l,b).StartsWith("DHCP lease: 10.6.10.101"));
        // STAFF-C: Staff is full. No address from the Ops scope, not even C's own Ops reservation, and nothing is recorded.
        var ops=Scope(l,"10.6.20.100").Leases.Count;
        Eq(Full,Renew(l,c));
        Eq("",l.Get(c.Id).Network.IPv4);
        T(!Scope(l,"10.6.10.100").Leases.ContainsKey(c.Id)&&!Scope(l,"10.6.20.100").Leases.ContainsKey(c.Id));
        Eq(ops,Scope(l,"10.6.20.100").Leases.Count);
        // The reserved address is still there for its owner, and Ops allocates normally.
        T(Renew(l,res).StartsWith("DHCP lease: 10.6.10.102"));
        T(Renew(l,z).StartsWith("DHCP lease: 10.6.20.100"));
        Eq(Full,Renew(l,c));
        Eq("10.6.20.120",Scope(l,"10.6.20.100").Reservations![c.Id]);
    }
    Check(lab);
    Eq("OPS-Z=10.6.20.100 STAFF-A=10.6.10.100 STAFF-B=10.6.10.101 STAFF-R=10.6.10.102",Leases(lab));

    // Save and reopen: leases and reservations are kept, renewals keep their addresses, and C is still refused the same way.
    var tmp=Path.Combine(Path.GetTempPath(),$"eits-exhaust-{Guid.NewGuid():N}.json");
    LabState back;
    try{Persistence.Write(tmp,lab);back=Persistence.Read(tmp);}finally{File.Delete(tmp);}
    Eq(Leases(lab),Leases(back));
    Eq("10.6.10.102",Scope(back,"10.6.10.100").Reservations![res.Id]);
    Check(back);
    Eq(Leases(lab),Leases(back));

    // Moving STAFF-B to Ops gives it an Ops lease but does not free 10.6.10.101: EITS has no lease timers or release
    // (see Limitations), so Staff stays full until an author edits the scope.
    back.Links.Single(k=>k.Has(b.Id)&&k.Has(sw.Id)).At(sw.Id).AccessVlan=20;
    T(Renew(back,b).StartsWith("DHCP lease: 10.6.20.101"),Renew(back,b));
    Eq("10.6.10.101",Scope(back,"10.6.10.100").Leases[b.Id]);
    Eq(Full,Renew(back,c));
}
static void VlsmPlannerCore()
{
    VlsmPlan P(string b,params VlsmRequest[] r)=>VlsmPlanner.Plan(b,r);
    VlsmRequest Lan(string n,int h)=>new(n,h);
    string Fails(string b,params VlsmRequest[] r){try{VlsmPlanner.Plan(b,r);return "no error";}catch(InvalidOperationException e){return e.Message;}}
    static uint U(string a)=>a.Split('.').Aggregate(0u,(x,o)=>(x<<8)|uint.Parse(o));
    static (uint Lo,uint Hi) Range(string cidr){var p=cidr.Split('/');var n=U(p[0]);var size=1L<<(32-int.Parse(p[1]));return (n,(uint)(n+size-1));}
    // Every subnet and unallocated block is aligned, they never overlap, and together they cover the base exactly.
    void Covers(VlsmPlan plan)
    {
        var blocks=plan.Subnets.Select(x=>$"{x.Network}/{x.Prefix}").Concat(plan.Unallocated).Select(Range).OrderBy(r=>r.Lo).ToList();
        var (lo,hi)=Range(plan.Base);
        Eq(lo,blocks[0].Lo);Eq(hi,blocks[^1].Hi);
        for(int i=1;i<blocks.Count;i++)Eq((long)blocks[i-1].Hi+1,(long)blocks[i].Lo);
        foreach(var x in plan.Subnets)Eq(0u,U(x.Network)%(uint)(1L<<(32-x.Prefix)));
    }

    // The worked example from docs/developer/vlsm-planner.md, row by row.
    var ex=P("10.20.0.0/22",Lan("Staff",120),Lan("Servers",20),Lan("Guest",50),new VlsmRequest("RTR1-RTR2",2,VlsmKind.PointToPoint),new VlsmRequest("RTR1-ID",1,VlsmKind.HostRoute));
    Eq("10.20.0.0/22",ex.Base);
    T(ex.Subnets.Select(x=>$"{x.Name} {x.Network}/{x.Prefix} {x.Mask} {x.FirstUsable}-{x.LastUsable} {x.Gateway??"-"} {x.Broadcast??"-"} {x.Usable} {x.Spare} #{x.Index}").SequenceEqual([
        "Staff 10.20.0.0/25 255.255.255.128 10.20.0.1-10.20.0.126 10.20.0.1 10.20.0.127 126 6 #0",
        "Guest 10.20.0.128/26 255.255.255.192 10.20.0.129-10.20.0.190 10.20.0.129 10.20.0.191 62 12 #2",
        "Servers 10.20.0.192/27 255.255.255.224 10.20.0.193-10.20.0.222 10.20.0.193 10.20.0.223 30 10 #1",
        "RTR1-RTR2 10.20.0.224/31 255.255.255.254 10.20.0.224-10.20.0.225 - - 2 0 #3",
        "RTR1-ID 10.20.0.226/32 255.255.255.255 10.20.0.226-10.20.0.226 - - 1 0 #4"]),
        string.Join("\n",ex.Subnets));
    T(ex.Unallocated.SequenceEqual(["10.20.0.227/32","10.20.0.228/30","10.20.0.232/29","10.20.0.240/28","10.20.1.0/24","10.20.2.0/23"]),string.Join(" ",ex.Unallocated));
    Covers(ex);

    // Prefix boundaries for LANs (hosts include gateways): 1-2 → /30 ... 255-510 → /23.
    foreach(var (hosts,prefix) in new[]{(1,30),(2,30),(3,29),(6,29),(7,28),(14,28),(15,27),(30,27),(31,26),(62,26),(63,25),(126,25),(127,24),(254,24),(255,23),(510,23),(511,22)})
        Eq(prefix,P("10.0.0.0/8",Lan("X",hosts)).Subnets.Single().Prefix);
    Eq(8,P("10.0.0.0/8",Lan("X",VlsmPlanner.MaxLanHosts)).Subnets.Single().Prefix);
    // Base edges: a segment exactly the size of the base; a /31 base holds one point-to-point link; /8 is accepted.
    var exact=P("192.168.5.0/24",Lan("All",254));Eq("192.168.5.0",exact.Subnets.Single().Network);Eq(0,exact.Unallocated.Count);
    var p2p=P("172.16.0.0/31",new VlsmRequest("Link",2,VlsmKind.PointToPoint)).Subnets.Single();
    T(p2p is {Prefix:31,FirstUsable:"172.16.0.0",LastUsable:"172.16.0.1",Gateway:null,Broadcast:null,Usable:2,Spare:0});
    var hr=P("172.16.0.0/31",new VlsmRequest("Id",1,VlsmKind.HostRoute));
    Eq(32,hr.Subnets.Single().Prefix);T(hr.Unallocated.SequenceEqual(["172.16.0.1/32"]));

    // Capacity rule, both ways: exactly full succeeds; one block more fails with the first segment that does not fit.
    var four=Enumerable.Range(1,4).Select(i=>Lan($"L{i}",62)).ToArray();     // 4 × /26 = /24
    var full=P("10.1.1.0/24",four);Eq(0,full.Unallocated.Count);Covers(full);
    Eq("The segments need 258 addresses, but 10.1.1.0/24 has 256. The first segment that does not fit is Link (/31).",
        Fails("10.1.1.0/24",[..four,new VlsmRequest("Link",2,VlsmKind.PointToPoint)]));
    // Non-overlap and coverage on a fixed corpus (constant seed, generated here, not at run time of the app).
    var rng=new Random(4646);
    for(int round=0;round<200;round++)
    {
        var reqs=Enumerable.Range(0,rng.Next(1,20)).Select(i=>(i%7) switch{5=>new VlsmRequest($"P{i}",2,VlsmKind.PointToPoint),6=>new VlsmRequest($"H{i}",1,VlsmKind.HostRoute),_=>Lan($"S{i}",rng.Next(1,300))}).ToArray();
        var total=reqs.Sum(r=>r.Kind switch{VlsmKind.PointToPoint=>2L,VlsmKind.HostRoute=>1L,_=>1L<<(32-Enumerable.Range(0,31).Select(p=>30-p).First(p=>(1L<<(32-p))-2>=r.Hosts))});
        var msg=Fails("10.64.0.0/21",reqs);
        if(total<=2048){var plan=P("10.64.0.0/21",reqs);Covers(plan);Eq(reqs.Length,plan.Subnets.Count);T(plan.Subnets.Select(x=>x.Index).Order().SequenceEqual(Enumerable.Range(0,reqs.Length)));}
        else T(msg.StartsWith("The segments need "+total.ToString("N0",System.Globalization.CultureInfo.InvariantCulture)+" addresses"),msg);
    }

    // Stable output: same input, same plan; reordering different sizes keeps addresses; equal sizes swap only themselves.
    var a=P("10.9.0.0/24",Lan("A",100),Lan("B",20),Lan("C",20),Lan("D",5));
    var again=P("10.9.0.0/24",Lan("A",100),Lan("B",20),Lan("C",20),Lan("D",5));
    T(a.Subnets.SequenceEqual(again.Subnets)&&a.Unallocated.SequenceEqual(again.Unallocated));
    var moved=P("10.9.0.0/24",Lan("D",5),Lan("B",20),Lan("A",100),Lan("C",20));
    string At(VlsmPlan p,string n)=>p.Subnets.Single(x=>x.Name==n).Network;
    T(new[]{"A","B","C","D"}.All(n=>At(a,n)==At(moved,n)));
    var swapped=P("10.9.0.0/24",Lan("A",100),Lan("C",20),Lan("B",20),Lan("D",5));
    T(At(a,"B")==At(swapped,"C")&&At(a,"C")==At(swapped,"B")&&At(a,"A")==At(swapped,"A")&&At(a,"D")==At(swapped,"D"));

    // Failures: one per documented case; never a partial plan (Plan throws before returning anything).
    Eq("Use an IPv4 block such as 10.20.0.0/22.",Fails("10.20.0.0",Lan("A",1)));
    foreach(var bad in new[]{"","10.1/16","10.20.0.0/22/1","010.20.0.0/22","10.20.0.256/24","10.20.0.0/x","10.20.0.0/+22","10.20.0.0/022"," /22"})
        Eq("Use an IPv4 block such as 10.20.0.0/22.",Fails(bad,Lan("A",1)));
    Eq("Use a base prefix from /8 to /31.",Fails("10.0.0.0/7",Lan("A",1)));
    Eq("Use a base prefix from /8 to /31.",Fails("10.0.0.0/32",new VlsmRequest("A",1,VlsmKind.HostRoute)));
    Eq("10.20.1.0/22 has host bits set. Use the network address 10.20.0.0/22.",Fails("10.20.1.0/22",Lan("A",1)));
    Eq("Add at least one segment.",Fails("10.0.0.0/24"));
    Eq("Plan at most 64 segments at a time.",Fails("10.0.0.0/8",Enumerable.Range(0,65).Select(i=>Lan($"S{i}",1)).ToArray()));
    Eq("Name every segment.",Fails("10.0.0.0/24",Lan("  ",1)));
    Eq("Segment names are 1–40 characters without control characters.",Fails("10.0.0.0/24",Lan(new string('x',41),1)));
    Eq("Segment names are 1–40 characters without control characters.",Fails("10.0.0.0/24",Lan("a\tb",1)));
    Eq("Two segments are named staff.",Fails("10.0.0.0/24",Lan("Staff",1),Lan(" staff ",1)));
    Eq("Staff needs at least one host.",Fails("10.0.0.0/24",Lan("Staff",0)));
    Eq("Staff can have at most 16,777,214 hosts.",Fails("10.0.0.0/8",Lan("Staff",16_777_215)));
    Eq("A point-to-point link has exactly two hosts.",Fails("10.0.0.0/24",new VlsmRequest("L",3,VlsmKind.PointToPoint)));
    Eq("A host route has exactly one host.",Fails("10.0.0.0/24",new VlsmRequest("H",2,VlsmKind.HostRoute)));
    Eq("X has an unknown segment kind.",Fails("10.0.0.0/24",new VlsmRequest("X",1,(VlsmKind)9)));
    Eq("Staff needs a /23 (510 usable), larger than the base 10.20.0.0/24.",Fails("10.20.0.0/24",Lan("Staff",300)));
    Eq("Tiny needs a /30 (2 usable), larger than the base 10.0.0.0/31.",Fails("10.0.0.0/31",Lan("Tiny",1)));
    // No overflow: 64 maximum-size LANs in a /8 is reported as insufficient space, with exact counts.
    Eq("The segments need 1,073,741,824 addresses, but 10.0.0.0/8 has 16,777,216. The first segment that does not fit is S1 (/8).",
        Fails("10.0.0.0/8",Enumerable.Range(0,64).Select(i=>Lan($"S{i}",VlsmPlanner.MaxLanHosts)).ToArray()));
}
static void LegacyFaultCorpus()
{
    LabState Shipped(string file)=>Persistence.Read(RepoFile(Path.Combine("docs","labs",file)));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string Cli(LabState lab,string name,params string[] lines)
    {
        var d=D(lab,name);string last="";
        if(d.Kind==DeviceKind.Router){var c=new RouterConsole(lab,d);foreach(var x in lines){var r=c.Execute(x);T(r.Succeeded,$"{name}: {x}: {r.Text}");last=r.Text;}}
        else{var c=new SwitchConsole(lab,d);foreach(var x in lines){var r=c.Execute(x);T(r.Succeeded,$"{name}: {x}: {r.Text}");last=r.Text;}}
        return last;
    }
    // Everything a learner or grader can observe without changing the lab: reachability between every pair of
    // endpoints (no ARP learning), Grade, Address Plan, and each router's and switch's running and startup config.
    string Fingerprint(LabState lab)
    {
        var lines=new List<string>();
        var net=new NetworkEngine(lab);
        var ends=lab.Devices.Where(d=>d.Kind is DeviceKind.Computer or DeviceKind.Server&&IpMath.Parse(d.Network.IPv4,out _)).ToArray();
        foreach(var a in ends)foreach(var b in ends.Where(b=>b!=a))
            lines.Add($"{a.Name}->{b.Name}: {(net.Send(a,b.Network.IPv4) is var r&&r.Success?"ok":"fail "+r.Message)}");
        // Name lookups: every name any healthy DNS server knows, from every PC.
        var names=new[]{"intranet.corp.test","hq-srv01.corp.test","dns01.corp.test"};
        foreach(var pc in ends.Where(d=>d.Kind==DeviceKind.Computer))foreach(var n in names)
        {
            string answer;
            try{answer=string.Join(",",new WindowsServices(lab).Resolve(pc,n).Select(x=>x.Address));}catch(InvalidOperationException e){answer=e.Message;}
            lines.Add($"{pc.Name} nslookup {n}: {answer}");
        }
        if(lab.CustomExercise is {} c)lines.AddRange(LabBuilder.Grade(lab,c).Select(g=>$"{(g.Pass?"PASS":"TODO")} {g.Label}"));
        lines.AddRange(AddressPlan.Build(lab).Warnings.Select(w=>"WARN "+w));
        foreach(var d in lab.Devices.Where(d=>d.Kind is DeviceKind.Router or DeviceKind.Switch))
        {
            foreach(var cmd in new[]{"show running-config","show startup-config"})
            {
                (bool Ok,string Text) r;
                if(d.Kind==DeviceKind.Router){var con=new RouterConsole(lab,d);con.Execute("enable");var x=con.Execute(cmd);r=(x.Succeeded,x.Text);}
                else{var con=new SwitchConsole(lab,d);con.Execute("enable");var x=con.Execute(cmd);r=(x.Succeeded,x.Text);}
                lines.Add($"{d.Name} {cmd}: {r.Ok} {r.Text}");
            }
        }
        return string.Join("\n",lines);
    }
    // Remove every property whose absence decodes to exactly the same lab.
    (string Text,int Removed) Legacy(string full)
    {
        var expected=Persistence.Encode(Persistence.Decode(full));
        var root=System.Text.Json.Nodes.JsonNode.Parse(full)!;
        int removed=0;
        void Visit(System.Text.Json.Nodes.JsonNode? node)
        {
            if(node is System.Text.Json.Nodes.JsonArray arr){foreach(var item in arr)Visit(item);return;}
            if(node is not System.Text.Json.Nodes.JsonObject obj)return;
            foreach(var name in obj.Select(p=>p.Key).ToList())
            {
                if(name=="SchemaVersion")continue;
                var value=obj[name];
                obj.Remove(name);
                bool same;
                try{same=Persistence.Encode(Persistence.Decode(root.ToJsonString()))==expected;}
                catch(Exception e) when(e is InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or NullReferenceException or ArgumentException){same=false;}
                if(same)removed++;
                else{obj[name]=value;Visit(value);}
            }
        }
        Visit(root);
        return (root.ToJsonString(),removed);
    }

    var baseline=Shipped("enterprise-capstone-baseline.eits.json");
    var healthy=Fingerprint(baseline);
    var faults=new List<(string Name,LabState Lab,Func<LabState,bool> Present,string Symptom)>
    {
        ("carrier cable down (shipped capstone ticket)",Shipped("enterprise-capstone-failover.eits.json"),
            l=>l.Links.Count(k=>!k.Enabled)==1,"BR1-PC01->HQ-SRV01: fail"),
        ("wrong DHCP helper (shipped relay lab)",Shipped("dhcp-relay-two-vlan.eits.json"),
            l=>Cli(l,"RTR01","enable","show running-config").Contains("ip helper-address 10.10.20.20"),"TODO STAFF-PC01"),
        ("wrong DNS server and wrong gateway (shipped DNS lab)",Shipped("dns-or-connectivity.eits.json"),
            l=>D(l,"ACC-PC01").Network.Dns=="10.10.20.11"&&D(l,"HR-PC01").Network.Gateway4=="10.10.30.254","HR-PC01->WEB01: fail"),
        ("router link fault (shipped Tutorial 12 starter)",Shipped("small-office-routing-starter.eits.json"),
            l=>l.Links.Any(k=>!k.Enabled),"TODO"),
    };
    LabState Mutate(Action<LabState> fault){var l=Shipped("enterprise-capstone-baseline.eits.json");fault(l);return l;}
    faults.Add(("switch access port shut down",Mutate(l=>Cli(l,"HQ-SW","enable","configure terminal","interface Gi1/0/3","shutdown","end","copy running-config startup-config")),
        l=>Cli(l,"HQ-SW","enable","show interfaces status").Contains("disabled"),"HQ-PC01->HQ-SRV01: fail"));
    faults.Add(("unsaved router fault: running differs from startup",Mutate(l=>Cli(l,"BR2-RTR","enable","configure terminal","interface Gi0/2","shutdown","end")),
        l=>Cli(l,"BR2-RTR","enable","show running-config")!=Cli(l,"BR2-RTR","enable","show startup-config"),"BR2-PC01->HQ-SRV01: fail"));
    faults.Add(("saved OSPF passive interface on a WAN link",Mutate(l=>Cli(l,"BR1-RTR","enable","configure terminal","router ospf 1","passive-interface Gi0/0","passive-interface Gi0/1","end","copy running-config startup-config")),
        l=>Cli(l,"BR1-RTR","enable","show running-config").Contains("passive-interface Gi0/0"),"BR1-PC01->HQ-SRV01: fail"));
    faults.Add(("endpoint powered off",Mutate(l=>D(l,"HQ-SRV01").Online=false),l=>!D(l,"HQ-SRV01").Online,"HQ-PC01->HQ-SRV01: fail"));
    faults.Add(("duplicate IPv4 address (the PC took its gateway's address)",Mutate(l=>D(l,"HQ-PC01").Network.IPv4="10.10.10.1"),
        l=>D(l,"HQ-PC01").Network.IPv4=="10.10.10.1","WARN Duplicate IPv4 10.10.10.1"));
    faults.Add(("gateway outside the subnet",Mutate(l=>D(l,"BR1-PC01").Network.Prefix4=28),
        l=>D(l,"BR1-PC01").Network.Prefix4==28,"WARN BR1-PC01"));
    faults.Add(("DNS record deleted",Mutate(l=>D(l,"HQ-SRV01").Server.Records.RemoveAll(r=>r.Name=="intranet.corp.test")),
        l=>!D(l,"HQ-SRV01").Server.Records.Any(r=>r.Name=="intranet.corp.test"),"HQ-PC01 nslookup intranet.corp.test: \n"));
    faults.Add(("trunk missing a VLAN",Mutate(l=>Cli(l,"HQ-SW","enable","configure terminal","interface Gi1/0/1","switchport trunk allowed vlan remove 20","end","copy running-config startup-config")),
        l=>Cli(l,"HQ-SW","enable","show interfaces trunk").Contains("trunking       10\n")||Cli(l,"HQ-SW","enable","show interfaces trunk").EndsWith("trunking       10"),"HQ-PC01->HQ-SRV01: fail"));
    faults.Add(("static route to an unreachable next hop",Mutate(l=>D(l,"BR2-RTR").Routes.Add(new("10.10.20.0/24","10.255.0.99"))),
        l=>D(l,"BR2-RTR").Routes.Any(r=>r.NextHop=="10.255.0.99"),""));
    faults.Add(("router with no startup-config",Mutate(l=>D(l,"BR1-RTR").StartupConfig=null),
        l=>D(l,"BR1-RTR").StartupConfig is null,"BR1-RTR show startup-config: False No startup-config."));

    foreach(var (name,lab,present,symptom) in faults)
    {
        var full=Persistence.Encode(lab);
        var before=Fingerprint(lab);
        // Reading the lab changes nothing.
        Eq(Persistence.Encode(lab),full);Eq(Fingerprint(lab),before);
        T(present(lab),name+": fault missing before save");
        T(before.Contains(symptom),$"{name}: symptom '{symptom}' not observed");
        if(lab!=faults[0].Lab&&!name.Contains("shipped"))T(before!=healthy,name+": no observable difference from the healthy baseline");
        // Load and re-save keep it exactly.
        var loaded=Persistence.Decode(full);
        T(present(loaded),name+": load repaired the fault");
        Eq(Persistence.Encode(loaded),full);Eq(Fingerprint(loaded),before);
        // A legacy copy without default-valued properties loads to the same state.
        var (legacy,removed)=Legacy(full);
        T(removed>0,name+": nothing to strip");T(legacy.Length<full.Length);
        var old=Persistence.Decode(legacy);
        T(present(old),name+": legacy load repaired the fault");
        Eq(Persistence.Encode(old),full);Eq(Fingerprint(old),before);
        // A learner export of a lab with goals keeps the fault.
        if(loaded.CustomExercise is {} c&&LabBuilder.Grade(loaded,c).Any(g=>!g.Pass))
        {
            var learner=Persistence.Decode(Persistence.Encode(LabBuilder.LearnerCopy(loaded,c,false)));
            T(present(learner),name+": learner export repaired the fault");
            Eq(string.Concat(LabBuilder.Grade(learner,c).Select(g=>g.Pass?"P":"-")),string.Concat(LabBuilder.Grade(loaded,c).Select(g=>g.Pass?"P":"-")));
        }
    }

    // Startup-config is never applied on load. An unsaved fault survives save/reopen and only reload undoes it;
    // a router that never saved refuses reload and keeps its running fault.
    var unsaved=Persistence.Decode(Persistence.Encode(faults.Single(f=>f.Name.StartsWith("unsaved")).Lab));
    T(Fingerprint(unsaved).Contains("BR2-PC01->HQ-SRV01: fail"));
    Cli(unsaved,"BR2-RTR","enable","reload confirm");
    T(Fingerprint(unsaved).Contains("BR2-PC01->HQ-SRV01: ok"));
    var nosave=Persistence.Decode(Persistence.Encode(Mutate(l=>{D(l,"BR1-RTR").StartupConfig=null;Cli(l,"BR1-RTR","enable","configure terminal","interface Gi0/2","shutdown","end");})));
    var con=new RouterConsole(nosave,D(nosave,"BR1-RTR"));con.Execute("enable");
    var refused=con.Execute("reload confirm");
    T(!refused.Succeeded);Eq(refused.Text,"No startup-config. Run copy running-config startup-config first.");
    T(Fingerprint(nosave).Contains("BR1-PC01->HQ-SRV01: fail"));
}
static void SharedProductVersion()
{
    // The one source: Directory.Build.props. No project file may set its own version.
    var props=File.ReadAllText(RepoFile("Directory.Build.props"));
    string? Prop(string text,string name)=>System.Text.RegularExpressions.Regex.Matches(text,$"<{name}>\\s*([^<]*?)\\s*</{name}>").LastOrDefault()?.Groups[1].Value;
    var prefix=Prop(props,"VersionPrefix")??throw new Exception("Missing VersionPrefix");
    var suffix=Prop(props,"VersionSuffix")??"";
    var fileVersion=Prop(props,"FileVersion")??throw new Exception("Missing FileVersion");
    var assemblyVersion=Version.Parse(Prop(props,"AssemblyVersion")??throw new Exception("Missing AssemblyVersion"));
    foreach(var project in new[]{"src/Eits.Core/Eits.Core.csproj","src/Eits.Desktop/Eits.Desktop.csproj","tests/Eits.Tests/Eits.Tests.csproj"})
    {
        var text=File.ReadAllText(RepoFile(project));
        foreach(var key in new[]{"Version","VersionPrefix","VersionSuffix","AssemblyVersion","FileVersion","InformationalVersion"})
            T(Prop(text,key) is null,$"{project} sets {key}");
    }
    // The evaluated values, as compiled: Core (shipped in the app) and this test assembly carry the same version.
    var product=prefix+(suffix.Length>0?"-"+suffix:"");
    foreach(var assembly in new[]{typeof(LabState).Assembly,System.Reflection.Assembly.GetExecutingAssembly()})
    {
        Eq(assemblyVersion,assembly.GetName().Version);
        Eq(fileVersion,assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyFileVersionAttribute),false).Cast<System.Reflection.AssemblyFileVersionAttribute>().Single().Version);
        var info=assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion;
        Eq(product,info.Split('+')[0]);                     // the SDK may append +<commit>
        Eq(info,System.Diagnostics.FileVersionInfo.GetVersionInfo(assembly.Location).ProductVersion);
        Eq(fileVersion,System.Diagnostics.FileVersionInfo.GetVersionInfo(assembly.Location).FileVersion);
    }
}
static void QaCleanProfileFixtures()
{
    // docs/qa/clean-profile-fixtures.md: files written by the last .NET 8 main (e8866ee) with tests/qa-fixtures. The target must open
    // them, keep every setting, show the same evidence the baseline showed, and never rewrite them. Pinned by the hash of the LF text.
    var dir=RepoFile(Path.Combine("docs","qa","fixtures","clean-profile"));
    string Lf(string text)=>text.Replace("\r\n","\n");
    string Hash(string path)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Lf(File.ReadAllText(path))))).ToLowerInvariant();
    var expected=new Dictionary<string,string>{
        ["qa-baseline-faulted-goals.eits.json"]="703c031153bc9af957019a83d76e5ba94faf843b928248176789e1804a42c4e9",
        ["qa-baseline-free-build.eits.json"]="78fc39c19d5e89e87871f6ba95e64d8faf6015fffe6174a66b2526b1f587207a",
        ["qa-user-note.eits.json"]="6576109f10296e417336861cff047e397d2911b9f75693b8b223b0ab40567c05",
        ["settings.json"]="667c94a70ad92e3f43a213af8d59f1912c99daa88557985438594e2699ffad35"};
    Eq(string.Join(",",expected.Keys.Order(StringComparer.Ordinal)),string.Join(",",Directory.GetFiles(dir).Select(Path.GetFileName).Order(StringComparer.Ordinal)));
    foreach(var (file,hash) in expected)Eq(hash,Hash(Path.Combine(dir,file)));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string Ping(LabState lab,string pc,string ip)=>Lf(new LabShell(lab).Run(D(lab,pc),$"ping {ip}")).Split('\n')[0];
    LabState Open(string file)
    {
        var path=Path.Combine(dir,file);var original=File.ReadAllText(path);
        var lab=Persistence.Read(path);
        var saved=Persistence.Encode(lab);
        Keeps(System.Text.Json.Nodes.JsonNode.Parse(original),System.Text.Json.Nodes.JsonNode.Parse(saved),"$");
        Eq(Lf(original),Lf(File.ReadAllText(path))); // opening never rewrites the file
        return lab;
    }
    // The saved free build: relayed lease, DNS, both PCs reach the server, helper in RTR01's startup-config.
    var free=Open("qa-baseline-free-build.eits.json");
    T(free.CustomExercise is null&&free.Exercise==""&&free.Devices.Count==5);
    Eq("10.60.10.100",D(free,"PC01").Network.IPv4);
    Eq("PASS  SRV01 replied from 10.60.20.10.",Ping(free,"PC01","10.60.20.10"));
    Eq("PASS  SRV01 replied from 10.60.20.10.",Ping(free,"PC02","10.60.20.10"));
    Eq("srv01.qa.test → 10.60.20.10",new LabShell(free).Run(D(free,"PC01"),"nslookup srv01.qa.test"));
    T(RShow(free,D(free,"RTR01"),"show startup-config").Contains("ip helper-address 10.60.20.10"));
    // The faulted learner copy: 1 / 3, PC02's gateway mistyped, hints kept, grading changes nothing.
    var faulted=Open("qa-baseline-faulted-goals.eits.json");
    var before=Persistence.Encode(faulted);
    Eq("PASS PC01 reaches SRV01 over IPv4|TODO PC02 reaches SRV01 over IPv4|TODO SRV01 reaches PC02 over IPv4",
        string.Join("|",LabBuilder.Grade(faulted,faulted.CustomExercise!).Select(g=>(g.Pass?"PASS ":"TODO ")+g.Label)));
    Eq(before,Persistence.Encode(faulted));
    Eq("FAIL  PC02: ARP for 10.60.10.254 got no reply.",Ping(faulted,"PC02","10.60.20.10"));
    Eq(2,faulted.CustomExercise!.Hints.Count);
    // Fixing the fault reaches 3 / 3, so the fixture is a real exercise and not a broken file.
    D(faulted,"PC02").Network.Gateway4="10.60.10.1";
    T(LabBuilder.Grade(faulted,faulted.CustomExercise!).All(g=>g.Pass));
    // The user's file inside the install folder, and settings with the tour completed.
    var note=Open("qa-user-note.eits.json");
    Eq("PASS  NOTE-PC02 replied from 192.168.50.2.",Ping(note,"NOTE-PC01","192.168.50.2"));
    var settings=AppSettings.Load(Path.Combine(dir,"settings.json"));
    T(settings.TourVersionCompleted==1&&!settings.ShouldShowTour);
    Eq(AppTheme.Dark,settings.Theme);
    // A missing settings file is the failure the checklist looks for: the tour comes back.
    T(AppSettings.Load(Path.Combine(dir,"missing-settings.json")).ShouldShowTour);
}
static void SmallOfficeStarterLab()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    const string Lost="     *        *        *     Request timed out.";
    var path=RepoFile(Path.Combine("docs","labs","small-office-routing-starter.eits.json"));
    LabState Open()=>Persistence.Read(path);
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string[] Grades(LabState lab)=>LabBuilder.Grade(lab,lab.CustomExercise!).Select(g=>(g.Pass?"PASS ":"TODO ")+g.Label).ToArray();
    Link Cable(LabState lab,string a,string b)=>lab.Links.Single(k=>k.Has(D(lab,a).Id)&&k.Has(D(lab,b).Id));
    var start=new[]{"TODO PC01 reaches SRV01 over IPv4","PASS PC02 reaches RTR01 over IPv4"};

    // The file is a Lab Builder learner export: a valid custom exercise with hints, no events.
    var l=Open();
    T(l.CustomExercise is {Goals.Count:2,Hints.Count:5} c&&LabBuilder.Valid(c)&&l.Events.Count==0);
    T(Grades(l).SequenceEqual(start),string.Join("\n",Grades(l)));
    // The fault is in place: RTR01-RTR03 is disconnected and OSPF already reroutes through RTR02.
    T(!Cable(l,"RTR01","RTR03").Enabled&&l.Links.Count(k=>!k.Enabled)==1);
    T(RShow(l,D(l,"RTR03"),"show ip interface brief").Contains("Gi0/0       10.0.13.2/30           down/down               RTR01"));
    var nbr=RShow(l,D(l,"RTR03"),"show ip ospf neighbor");
    T(nbr.Contains("2.2.2.2         FULL     10.0.23.1       Gi0/1")&&!nbr.Contains("1.1.1.1"),nbr);
    T(RShow(l,D(l,"RTR03"),"show ip route").Contains("O  203.0.113.0/24 [110/3] via 10.0.23.1, Gi0/1"));
    var detour=new LabShell(l).Run(D(l,"PC01"),"tracert 203.0.113.1");
    T(Hops(detour.Split('\n').Select(x=>x.TrimEnd('\r')).ToArray()).SequenceEqual(new[]{"  1"+Ok+"10.3.30.1","  2"+Ok+"10.0.23.1","  3"+Ok+"203.0.113.1"}),detour);
    T(!RShow(l,D(l,"RTR01"),"show ip nat translations").Contains("203.0.113.10"));
    T(D(l,"SRV01").Network.Gateway4=="");

    // Saving an untouched copy keeps the file byte for byte; reopening keeps the fault and the grade.
    // (The commands above add event log lines, so the byte comparison uses a fresh copy.)
    var copy=Path.GetTempFileName();
    try
    {
        Persistence.Write(copy,Open());
        T(File.ReadAllText(copy).Replace("\r\n","\n")==File.ReadAllText(path).Replace("\r\n","\n"),"save changed the starter file beyond line endings");
        var reopened=Persistence.Read(copy);
        T(!Cable(reopened,"RTR01","RTR03").Enabled&&Grades(reopened).SequenceEqual(start));
    }
    finally{File.Delete(copy);}

    // Repairing the cable restores the OSPF baseline, but the NAT goal still needs NAT.
    Cable(l,"RTR01","RTR03").Enabled=true;
    T(RShow(l,D(l,"RTR03"),"show ip route").Contains("O  203.0.113.0/24 [110/2] via 10.0.13.1, Gi0/0"));
    T(Grades(l).SequenceEqual(start));
    RCli(l,D(l,"RTR01"),"enable","configure terminal","interface Gi0/0","ip nat inside","exit","interface Gi0/1","ip nat inside","exit",
        "interface Gi0/2","ip nat outside","exit","ip nat inside source static 10.3.30.10 203.0.113.10","end");
    T(Grades(l).All(g=>g.StartsWith("PASS ")),string.Join("\n",Grades(l)));
    var control=new LabShell(l).Run(D(l,"PC02"),"tracert -h 4 203.0.113.50");
    T(Hops(control.Split('\n').Select(x=>x.TrimEnd('\r')).ToArray()).SequenceEqual(new[]{"  1"+Ok+"10.3.30.1","  2"+Ok+"10.0.13.1","  3"+Lost,"  4"+Lost}),control);

    // Grader limits that the tutorial's manual checklist covers: NAT alone passes with the link still down,
    // and a gateway on SRV01 passes the goal without NAT.
    var unrepaired=Open();
    RCli(unrepaired,D(unrepaired,"RTR01"),"enable","configure terminal","interface Gi0/0","ip nat inside","exit","interface Gi0/1","ip nat inside","exit",
        "interface Gi0/2","ip nat outside","exit","ip nat inside source static 10.3.30.10 203.0.113.10","end");
    T(!Cable(unrepaired,"RTR01","RTR03").Enabled&&Grades(unrepaired).All(g=>g.StartsWith("PASS ")));
    var shortcut=Open();
    D(shortcut,"SRV01").Network.Gateway4="203.0.113.1";
    T(Grades(shortcut).All(g=>g.StartsWith("PASS ")));
    // The PC02 goal guards office routing: without OSPF on RTR03 it turns to TODO.
    var noOspf=Open();
    RCli(noOspf,D(noOspf,"RTR03"),"enable","configure terminal","no router ospf 1","end");
    T(Grades(noOspf)[1]=="TODO PC02 reaches RTR01 over IPv4",string.Join("\n",Grades(noOspf)));
}
static void CapstoneGradingGaps()
{
    // docs/developer/capstone-grading-gaps.md: each candidate goal type, prototyped here as a read-only check on public Core state,
    // against every saved capstone variant. The doc's matrix must match this output row for row.
    var path=RepoFile(Path.Combine("docs","labs","enterprise-capstone-failover.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string G(LabState lab)=>$"{LabBuilder.Grade(lab,lab.CustomExercise!).Count(g=>g.Pass)} / 4";
    string[] Cfg(params string[] lines)=>["enable","configure terminal",..lines,"end"];
    const string Save="copy running-config startup-config";
    LabState Submit(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-gaps-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }
    LabState Fresh()=>Persistence.Read(path);
    LabState Do(Action<LabState> change){var l=Fresh();change(l);return Submit(l);}
    // Candidate goals. Each takes two different devices, as LabGoal and LabBuilder.Valid require today.
    bool Adjacent(LabState l,string a,string b)=>new Ospf(l).For(D(l,a)).Neighbors.Any(n=>n.Remote.Router==D(l,b));
    bool In(string ip,string cidr)=>IpMath.Parse(ip,out var a)&&IpMath.Cidr(cidr,out var n,out var bits)&&IpMath.Matches(a,n,bits);
    // Learned by OSPF and not overridden by a static route (distance 1) covering the host.
    bool OspfRoute(LabState l,string r,string host)=>new Ospf(l).For(D(l,r)).Routes.Any(x=>In(D(l,host).Network.IPv4,x.Network))
        &&!D(l,r).Routes.Any(s=>In(D(l,host).Network.IPv4,s.Network));
    bool LinkDown(LabState l,string a,string b)=>!l.Links.Single(k=>k.Has(D(l,a).Id)&&k.Has(D(l,b).Id)).Enabled;
    // Reach after reload: on a copy, every router or switch with a startup-config reloads it, then the IPv4 goal is checked.
    bool ReachAfterReload(LabState l,string pc,string server)
    {
        var copy=Submit(l);
        foreach(var d in copy.Devices.Where(d=>d.StartupConfig is not null))new StartupConfiguration(copy,d).Reload();
        var goal=new LabGoal(GoalKind.ReachIPv4,D(copy,pc).Id,D(copy,server).Id);
        return LabBuilder.Grade(copy,copy.CustomExercise! with {Goals=[goal]}).Single().Pass;
    }
    bool PassiveToward(LabState l,string r,string host){var s=new Ospf(l).For(D(l,r));return s.Configured&&s.Interfaces.Any(i=>i.Passive&&In(D(l,host).Network.IPv4,i.Network));}
    bool Lease(LabState l,string pc)=>new LabShell(l).Run(D(l,pc),"ipconfig /renew").Contains("10.20.10.100");
    string Y(bool b)=>b?"yes":"no";
    string Row(string name,LabState l)=>$"| {name} | {G(l)} | {Y(Adjacent(l,"BR1-RTR","BR2-RTR"))} | {Y(OspfRoute(l,"BR1-RTR","HQ-SRV01"))} | {Y(LinkDown(l,"HQ-RTR","BR1-RTR"))} | {Y(ReachAfterReload(l,"BR1-PC01","HQ-SRV01"))} | {Y(PassiveToward(l,"BR2-RTR","BR2-PC01"))} | {Y(Lease(l,"BR1-PC01"))} |";
    var fix=Cfg("router ospf 1","no passive-interface Gi0/1");
    var rows=new[]
    {
        Row("Unattempted",Fresh()),
        Row("Solved",Do(l=>RCli(l,D(l,"BR2-RTR"),[..fix,Save]))),
        Row("Not saved",Do(l=>RCli(l,D(l,"BR2-RTR"),fix))),
        Row("Carrier cable re-enabled",Do(l=>l.Links.Single(k=>!k.Enabled).Enabled=true)),
        Row("Static routes around the outage",Do(l=>{
            RCli(l,D(l,"BR1-RTR"),[..Cfg("ip route 0.0.0.0 0.0.0.0 10.255.0.10"),Save]);
            RCli(l,D(l,"BR2-RTR"),[..Cfg("ip route 10.20.10.0 255.255.255.0 10.255.0.9"),Save]);
            RCli(l,D(l,"HQ-RTR"),[..Cfg("ip route 10.20.10.0 255.255.255.0 10.255.0.6"),Save]);})),
        Row("Static default on BR1 only",Do(l=>RCli(l,D(l,"BR1-RTR"),[..Cfg("ip route 0.0.0.0 0.0.0.0 10.255.0.10"),Save]))),
        Row("Wrong end of the link",Do(l=>RCli(l,D(l,"BR1-RTR"),[..fix,Save]))),
        Row("Wrong interface",Do(l=>RCli(l,D(l,"BR2-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/2"),Save]))),
        Row("Solved, but noisy",Do(l=>RCli(l,D(l,"BR2-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/1","no passive-interface Gi0/2"),Save]))),
        Row("Over-correction",Do(l=>RCli(l,D(l,"BR2-RTR"),[..Cfg("no router ospf 1"),Save]))),
    };
    var doc=File.ReadAllLines(RepoFile(Path.Combine("docs","developer","capstone-grading-gaps.md")));
    var start=Array.FindIndex(doc,s=>s.StartsWith("| Variant | Grade |"));
    T(start>0,"matrix header missing");
    var table=doc.Skip(start+2).TakeWhile(s=>s.StartsWith('|')).Select(s=>s.Replace("**","")).ToArray();
    T(table.SequenceEqual(rows),"doc matrix differs; expected:\n"+string.Join("\n",rows));
    // Every variant named in the instructor answer key is in the matrix with the same grade.
    var key=File.ReadAllLines(RepoFile(Path.Combine("docs","instructor","capstone-failover-answer-key.md")))
        .SkipWhile(s=>!s.StartsWith("| Variant |")).Skip(2).TakeWhile(s=>s.StartsWith('|'))
        .Select(s=>s.Split('|',StringSplitOptions.TrimEntries)).Select(c=>(Name:c[1].Replace("**",""),Grade:c[3].Split(' ')[0]+" / 4")).ToArray();
    T(key.Length==rows.Length&&key.All(k=>rows.Any(r=>r.StartsWith($"| {k.Name} |")||r.StartsWith($"| {k.Name.Split(' ')[0]} "))),string.Join(",",key.Select(k=>k.Name)));
}

static void CapstoneGoalChecks()
{
    // docs/developer/capstone-goal-checks.md. The three goal kinds against every capstone variant in the answer key;
    // each column must equal the matching prototype column in docs/developer/capstone-grading-gaps.md.
    var path=RepoFile(Path.Combine("docs","labs","enterprise-capstone-failover.eits.json"));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string[] Cfg(params string[] lines)=>["enable","configure terminal",..lines,"end"];
    const string Save="copy running-config startup-config";
    LabState Submit(LabState lab)
    {
        var tmp=Path.Combine(Path.GetTempPath(),$"eits-goalchecks-{Guid.NewGuid():N}.json");
        try{Persistence.Write(tmp,lab);return Persistence.Read(tmp);}finally{File.Delete(tmp);}
    }
    LabState Fresh()=>Persistence.Read(path);
    LabState Do(Action<LabState> change){var l=Fresh();change(l);return Submit(l);}
    LabGoal Goal(LabState l,GoalKind k,string a,string b)=>new(k,D(l,a).Id,D(l,b).Id);
    bool Pass(LabState l,GoalKind k,string a,string b)
    {
        var c=new CustomLab("Checks","Read-only goal checks.",[Goal(l,k,a,b)],[]);
        LabBuilder.Check(l,c);
        var before=Persistence.Encode(l);
        var pass=LabBuilder.Grade(l,c).Single().Pass;
        T(Persistence.Encode(l)==before,$"{k} changed the lab it graded");   // read-only, including after-reload
        return pass;
    }
    string Y(bool b)=>b?"yes":"no";
    string Row(LabState l)=>$"{Y(Pass(l,GoalKind.OspfAdjacency,"BR1-RTR","BR2-RTR"))} {Y(Pass(l,GoalKind.ReachIPv4AfterReload,"BR1-PC01","HQ-SRV01"))} {Y(Pass(l,GoalKind.OspfPassiveToward,"BR2-RTR","BR2-PC01"))}";
    var fix=Cfg("router ospf 1","no passive-interface Gi0/1");
    var variants=new (string Name,LabState Lab,string Expect)[]
    {
        ("Unattempted",Fresh(),"no no yes"),
        ("Solved",Do(l=>RCli(l,D(l,"BR2-RTR"),[..fix,Save])),"yes yes yes"),
        ("Not saved",Do(l=>RCli(l,D(l,"BR2-RTR"),fix)),"yes no yes"),
        ("Carrier cable re-enabled",Do(l=>l.Links.Single(k=>!k.Enabled).Enabled=true),"no yes yes"),
        ("Static routes around the outage",Do(l=>{
            RCli(l,D(l,"BR1-RTR"),[..Cfg("ip route 0.0.0.0 0.0.0.0 10.255.0.10"),Save]);
            RCli(l,D(l,"BR2-RTR"),[..Cfg("ip route 10.20.10.0 255.255.255.0 10.255.0.9"),Save]);
            RCli(l,D(l,"HQ-RTR"),[..Cfg("ip route 10.20.10.0 255.255.255.0 10.255.0.6"),Save]);}),"no yes yes"),
        ("Static default on BR1 only",Do(l=>RCli(l,D(l,"BR1-RTR"),[..Cfg("ip route 0.0.0.0 0.0.0.0 10.255.0.10"),Save])),"no no yes"),
        ("Wrong end of the link",Do(l=>RCli(l,D(l,"BR1-RTR"),[..fix,Save])),"no no yes"),
        ("Wrong interface",Do(l=>RCli(l,D(l,"BR2-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/2"),Save])),"no no no"),
        ("Solved, but noisy",Do(l=>RCli(l,D(l,"BR2-RTR"),[..Cfg("router ospf 1","no passive-interface Gi0/1","no passive-interface Gi0/2"),Save])),"yes yes no"),
        ("Over-correction",Do(l=>RCli(l,D(l,"BR2-RTR"),[..Cfg("no router ospf 1"),Save])),"no no no"),
    };
    foreach(var v in variants)T(Row(v.Lab)==v.Expect,$"{v.Name}: {Row(v.Lab)}, expected {v.Expect}");

    // The same answers as the prototype matrix in the grading-gap inventory (columns Adjacency, After reload, Passive).
    var gaps=File.ReadAllLines(RepoFile(Path.Combine("docs","developer","capstone-grading-gaps.md")))
        .SkipWhile(s=>!s.StartsWith("| Variant | Grade |")).Skip(2).TakeWhile(s=>s.StartsWith('|'))
        .Select(s=>s.Split('|',StringSplitOptions.TrimEntries)).ToDictionary(c=>c[1].Replace("**",""),c=>$"{c[3]} {c[6]} {c[7]}");
    T(gaps.Count==variants.Length,"variant count");
    foreach(var v in variants)T(gaps[v.Name]==v.Expect,$"{v.Name}: inventory says {gaps[v.Name]}");
    // And the same answers in the instructor key's candidate-check table, in variant order.
    var key=File.ReadAllLines(RepoFile(Path.Combine("docs","instructor","capstone-failover-answer-key.md")))
        .SkipWhile(s=>!s.StartsWith("| Variant | Adjacency |")).Skip(2).TakeWhile(s=>s.StartsWith('|'))
        .Select(s=>s.Split('|',StringSplitOptions.TrimEntries)).Select(c=>(c[1].Replace("**",""),$"{c[2]} {c[3]} {c[4]}")).ToArray();
    T(key.SequenceEqual(variants.Select(v=>(v.Name,v.Expect))),string.Join("; ",key));

    // Expected peer, not any neighbor: with the carrier back, BR1 is FULL with HQ-RTR, not BR2-RTR.
    var carrier=variants[3].Lab;
    T(Pass(carrier,GoalKind.OspfAdjacency,"BR1-RTR","HQ-RTR")&&!Pass(carrier,GoalKind.OspfAdjacency,"BR1-RTR","BR2-RTR"));
    // The neighbor table says FULL for the peer the goal credits, from both ends.
    var solved=variants[1].Lab;
    T(RShow(solved,D(solved,"BR1-RTR"),"show ip ospf neighbor").Contains("3.3.3.3         FULL     10.255.0.10     Gi0/1"));
    T(Pass(solved,GoalKind.OspfAdjacency,"BR2-RTR","BR1-RTR"));
    // A powered-off peer is not a neighbor.
    var off=Submit(solved);D(off,"BR2-RTR").Online=false;
    T(!Pass(off,GoalKind.OspfAdjacency,"BR1-RTR","BR2-RTR"));

    // After reload pins the unsaved fix: plain reach passes on the running state, the reload check doesn't,
    // and the open lab still has the running fix afterwards.
    var unsaved=variants[2].Lab;
    T(Pass(unsaved,GoalKind.ReachIPv4,"BR1-PC01","HQ-SRV01")&&!Pass(unsaved,GoalKind.ReachIPv4AfterReload,"BR1-PC01","HQ-SRV01"));
    T(!RShow(unsaved,D(unsaved,"BR2-RTR"),"show running-config").Contains("passive-interface Gi0/1"));
    T(RShow(unsaved,D(unsaved,"BR1-RTR"),"show ip ospf neighbor").Contains("3.3.3.3         FULL"));

    // A reload the simulator refuses is TODO for the after-reload goal, not an error. Solved file, then BR2-RTR is renamed in
    // the Inspector without saving and HQ-PC01 takes its saved hostname: reloading BR2-RTR would collide. Grade and Preview still list every
    // goal, the others grade as before, and the live lab is unchanged.
    var clash=Do(l=>{RCli(l,D(l,"BR2-RTR"),[..fix,Save]);D(l,"BR2-RTR").Name="BR2-NEW";D(l,"HQ-PC01").Name="BR2-RTR";});
    LabGoal G2(LabState l,GoalKind k,string a,string b)=>new(k,D(l,a).Id,D(l,b).Id);
    var mixed=new CustomLab("Checks","Read-only goal checks.",[
        G2(clash,GoalKind.ReachIPv4AfterReload,"BR1-PC01","HQ-SRV01"),
        G2(clash,GoalKind.ReachIPv4,"BR1-PC01","HQ-SRV01"),
        G2(clash,GoalKind.OspfAdjacency,"BR1-RTR","BR2-NEW"),
        G2(clash,GoalKind.OspfPassiveToward,"BR2-NEW","BR2-PC01")],[]);
    LabBuilder.Check(clash,mixed);
    var clashBefore=Persistence.Encode(clash);
    var probe=Persistence.Decode(clashBefore);
    try{new StartupConfiguration(probe,D(probe,"BR2-NEW")).Reload();T(false,"expected a refusal");}
    catch(StartupReloadRefusedException e){T(e.Message.Contains("already in use"),e.Message);}
    T(LabBuilder.Grade(clash,mixed).Select(x=>x.Pass).SequenceEqual(new[]{false,true,true,true}));
    T(LabBuilder.Preview(clash,mixed).Select(x=>x.Pass).SequenceEqual(new[]{false,true,true,true}));
    Eq(clashBefore,Persistence.Encode(clash));
    // A router that is switched off doesn't reload, and doesn't abort the goal either.
    var hostOff=Do(l=>{RCli(l,D(l,"BR2-RTR"),[..fix,Save]);D(l,"HQ-PC01").Online=false;});
    T(Pass(hostOff,GoalKind.ReachIPv4AfterReload,"BR1-PC01","HQ-SRV01"));
    var offRouter=Do(l=>{RCli(l,D(l,"BR2-RTR"),[..fix,Save]);D(l,"BR2-RTR").Online=false;});
    T(!Pass(offRouter,GoalKind.ReachIPv4AfterReload,"BR1-PC01","HQ-SRV01"));

    // Passive separates the noisy fix from the intended one on the same adjacency.
    var noisy=variants[8].Lab;
    T(Pass(noisy,GoalKind.OspfAdjacency,"BR1-RTR","BR2-RTR")&&!Pass(noisy,GoalKind.OspfPassiveToward,"BR2-RTR","BR2-PC01"));
    T(Pass(solved,GoalKind.OspfPassiveToward,"BR2-RTR","BR2-PC01"));
    // A host on no OSPF network gives no credit: there is nothing passive toward it.
    T(!Pass(solved,GoalKind.OspfPassiveToward,"BR1-RTR","BR2-PC01"));

    // Device rules: adjacency is router to router; passive is router to host; switches are never goal ends.
    bool Refused(LabState l,LabGoal g){try{LabBuilder.Check(l,new("T","Ticket.",[g],[]));return false;}catch(InvalidOperationException){return true;}}
    var f=Fresh();
    T(Refused(f,Goal(f,GoalKind.OspfAdjacency,"BR1-PC01","BR2-RTR"))&&Refused(f,Goal(f,GoalKind.OspfAdjacency,"BR1-RTR","HQ-SRV01")));
    T(Refused(f,Goal(f,GoalKind.OspfPassiveToward,"BR2-RTR","BR1-RTR"))&&Refused(f,Goal(f,GoalKind.OspfPassiveToward,"BR2-PC01","BR2-RTR")));
    var sw=f.Devices.First(d=>d.Kind==DeviceKind.Switch);
    T(Refused(f,new(GoalKind.ReachIPv4AfterReload,D(f,"BR1-PC01").Id,sw.Id)));
    T(!Refused(f,Goal(f,GoalKind.ReachIPv4AfterReload,"BR1-PC01","HQ-SRV01")));

    // Descriptions, and the goals survive Apply, save/reopen and a learner copy with the same answers.
    var goals=new List<LabGoal>{Goal(solved,GoalKind.OspfAdjacency,"BR1-RTR","BR2-RTR"),Goal(solved,GoalKind.ReachIPv4AfterReload,"BR1-PC01","HQ-SRV01"),Goal(solved,GoalKind.OspfPassiveToward,"BR2-RTR","BR2-PC01")};
    T(goals.Select(g=>LabBuilder.Describe(solved,g)).SequenceEqual(new[]{
        "BR1-RTR has a FULL OSPF neighbor BR2-RTR",
        "BR1-PC01 reaches HQ-SRV01 over IPv4 after saved configs reload",
        "BR2-RTR keeps OSPF passive toward BR2-PC01"}));
    var authored=Submit(solved);
    LabBuilder.Apply(authored,new("Capstone checks","Keep the backup path, saved, with user LANs passive.",goals,[]));
    var reopened=Submit(authored);
    T(reopened.CustomExercise!.Goals.SequenceEqual(goals)&&LabBuilder.Grade(reopened,reopened.CustomExercise).All(x=>x.Pass));
    T(Persistence.Encode(authored).Contains("\"OspfAdjacency\"")&&!Persistence.Encode(Fresh()).Contains("OspfAdjacency"));
    var start=Fresh();
    LabBuilder.Apply(start,new("Capstone checks","Fix it.",[..goals.Select(g=>g with{})],[]));
    var learner=LabBuilder.LearnerCopy(start,start.CustomExercise!,false);
    T(LabBuilder.Grade(learner,learner.CustomExercise!).Select(x=>x.Pass).SequenceEqual(new[]{false,false,true}));
}

static void CapstoneGoalCompatibility()
{
    // docs/developer/capstone-goal-checks.md#compatibility-matrix. Rows 1-2: every shipped lab and the pre-DNS-goal fixture
    // re-saves byte-identical (LF text) and uses none of the new kind names.
    string Lf(string t)=>t.Replace("\r\n","\n").TrimEnd();
    var files=Directory.GetFiles(RepoFile(Path.Combine("docs","labs")),"*.eits.json").Order()
        .Append(RepoFile(Path.Combine("tests","Eits.Tests","Fixtures","pre-dns-goal","all-older-goal-kinds.eits.json"))).ToList();
    T(files.Count>=9,$"{files.Count} files");
    string[] added=["OspfAdjacency","ReachIPv4AfterReload","OspfPassiveToward"];
    foreach(var f in files)
    {
        var text=File.ReadAllText(f);
        T(added.All(k=>!text.Contains(k)),f);
        Eq(Lf(text),Lf(Persistence.Encode(Persistence.Decode(text))));
    }
    // Row 3: the kinds are appended; existing numbers (the desktop list maps by index) don't move.
    T(Enum.GetNames<GoalKind>().SequenceEqual(["ReachIPv4","ReachIPv6","DomainMembership","ResolveName",..added]),string.Join(",",Enum.GetNames<GoalKind>()));
    // Rows 4-5: a lab using a new kind saves it by name. A kind this build doesn't know, which is what an older build sees in such
    // a file, is refused on open, as is a number in place of the name.
    var lab=Persistence.Read(RepoFile(Path.Combine("docs","labs","enterprise-capstone-failover.eits.json")));
    Guid Id(string n)=>lab.Devices.Single(d=>d.Name==n).Id;
    LabBuilder.Apply(lab,new("Compat","Probe.",[new(GoalKind.ReachIPv4,Id("HQ-PC01"),Id("HQ-SRV01")),new(GoalKind.OspfPassiveToward,Id("BR2-RTR"),Id("BR2-PC01"))],[]));
    var json=Persistence.Encode(lab);
    T(json.Contains("\"Kind\": \"OspfPassiveToward\""));
    bool Refused(string t){try{Persistence.Decode(t);return false;}catch(Exception e) when(e is InvalidDataException or System.Text.Json.JsonException){return true;}}
    foreach(var bad in new[]{"\"OspfPassiveTowardV2\"","6"})
    {
        var edited=json.Replace("\"OspfPassiveToward\"",bad);
        T(edited!=json&&Refused(edited),bad);
    }
    // Row 6: removing the new goal again leaves no trace of it in the saved file.
    LabBuilder.Apply(lab,new("Compat","Probe.",[new(GoalKind.ReachIPv4,Id("HQ-PC01"),Id("HQ-SRV01"))],[]));
    T(!Persistence.Encode(lab).Contains("OspfPassiveToward"));
}

static void TracertTtlLimits()
{
    const string Ok="    <1 ms    <1 ms    <1 ms  ";
    // PC01 -- R01 -- SW01 -- R02 -- SRV01. SW01's port to R01 learns addresses under port security.
    var l=new LabState();var pc=l.Add(DeviceKind.Computer,0,0);pc.Network.IPv4="10.10.1.10";pc.Network.Gateway4="10.10.1.1";
    var srv=l.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.10.3.10";srv.Network.Gateway4="10.10.3.1";
    var r=l.Add(DeviceKind.Router,0,0);var s=l.Add(DeviceKind.Router,0,0);var sw=l.Add(DeviceKind.Switch,0,0);
    l.Connect(pc,r).At(r.Id).Network.IPv4="10.10.1.1";
    l.Connect(srv,s).At(s.Id).Network.IPv4="10.10.3.1";
    var up=l.Connect(r,sw);up.At(r.Id).Network.IPv4="10.10.2.1";
    l.Connect(sw,s).At(s.Id).Network.IPv4="10.10.2.2";
    up.At(sw.Id).SecurePort=true;up.At(sw.Id).SecureMaximum=4;
    s.Routes.Add(new("10.10.1.0/24","10.10.2.1"));r.Routes.Add(new("10.10.3.0/24","10.10.2.2"));
    var net=new NetworkEngine(l);var security=new PortSecurity(l);
    // -h 1: the probe's TTL runs out at R01, so R01 neither ARPs for R02 nor sends a frame into SW01.
    var one=new LabShell(l).Run(pc,"tracert -h 1 10.10.3.10");
    T(one.Contains("  1"+Ok+"10.10.1.1")&&!one.Contains("  2 "),one);
    T(net.ArpEntries(r).All(a=>a.Address!="10.10.2.2"),string.Join(",",net.ArpEntries(r).Select(a=>a.Address)));
    T(net.ArpEntries(s).All(a=>a.Address!="10.10.3.10"));
    T(security.Get(sw,up).Learned.Count==0,string.Join(",",security.Get(sw,up).Learned));
    // A full trace reaches the server, and only then do R01, R02 and SW01 learn from it.
    T(new LabShell(l).Run(pc,"tracert 10.10.3.10").Contains("  3"+Ok+"10.10.3.10"));
    T(net.ArpEntries(r).Any(a=>a.Address=="10.10.2.2")&&net.ArpEntries(s).Any(a=>a.Address=="10.10.3.10"));
    T(security.Get(sw,up).Learned.Count==1);
    // A path longer than ping's 24 routed hops: 27 routers in a row, then the server, inside tracert's 30-hop default.
    var c=new LabState();var host=c.Add(DeviceKind.Computer,0,0);host.Network.IPv4="10.1.0.10";host.Network.Gateway4="10.1.0.1";
    var routers=Enumerable.Range(0,27).Select(_=>c.Add(DeviceKind.Router,0,0)).ToArray();
    var far=c.Add(DeviceKind.Server,0,0);far.Network.IPv4="10.200.0.10";far.Network.Gateway4="10.200.0.1";
    c.Connect(host,routers[0]).At(routers[0].Id).Network.IPv4="10.1.0.1";
    c.Connect(far,routers[26]).At(routers[26].Id).Network.IPv4="10.200.0.1";
    for(int i=0;i<26;i++)
    {
        var w=c.Connect(routers[i],routers[i+1]);w.At(routers[i].Id).Network.IPv4=$"10.100.{i}.1";w.At(routers[i+1].Id).Network.IPv4=$"10.100.{i}.2";
        routers[i].Routes.Add(new("10.200.0.0/24",$"10.100.{i}.2"));routers[i+1].Routes.Add(new("10.1.0.0/24",$"10.100.{i}.1"));
    }
    var longTrace=new Traceroute(c).Run(host,"10.200.0.10");
    var hops=Hops(longTrace);
    Eq(28,hops.Length);
    T(hops[0]=="  1"+Ok+"10.1.0.1"&&hops[26]==" 27"+Ok+"10.100.25.2"&&hops[27]==" 28"+Ok+"10.200.0.10",string.Join("\n",longTrace));
    // With -h 25 the trace stops at router 25 without a timeout or unreachable report.
    var capped=Hops(new Traceroute(c).Run(host,"10.200.0.10",25));
    T(capped.Length==25&&capped[24]==" 25"+Ok+"10.100.23.2",string.Join("\n",capped));
}
static (LabState Lab,Device R1,Device R2,Device R3,FakeTime Time) NtpLab()
{
    var lab=new LabState();var time=new FakeTime();lab.Clock.Timer=time;
    var r1=lab.Add(DeviceKind.Router,100,100);var r2=lab.Add(DeviceKind.Router,300,100);var r3=lab.Add(DeviceKind.Router,500,100);
    lab.Connect(r1,r2);lab.Connect(r2,r3);
    void Run(Device r,params string[] lines){var cli=new RouterConsole(lab,r);foreach(var l in lines)T(cli.Execute(l).Succeeded,$"{r.Name}: {l}: {cli.Execute(l).Text}");}
    Run(r1,"enable","configure terminal","interface Gi0/0","ip address 10.0.12.1 255.255.255.0","end","configure terminal","ip route 10.0.23.0 255.255.255.0 10.0.12.2");
    Run(r2,"enable","configure terminal","interface Gi0/0","ip address 10.0.12.2 255.255.255.0","interface Gi0/1","ip address 10.0.23.2 255.255.255.0");
    Run(r3,"enable","configure terminal","interface Gi0/0","ip address 10.0.23.3 255.255.255.0");
    return (lab,r1,r2,r3,time);
}
static string Ios(LabState lab,Device r,params string[] lines)
{
    var cli=new RouterConsole(lab,r);string last="";
    T(cli.Execute("enable").Succeeded);
    foreach(var l in lines.Where(l=>l!="enable")){var reply=cli.Execute(l);T(reply.Succeeded,$"{r.Name}: {l}: {reply.Text}");last=reply.Text;}
    return last;
}
static void NtpOverOspf()
{
    var (lab,r1,r2,r3,_)=NtpLab();
    const string Unsynced="Clock is unsynchronized, stratum 16, no reference clock";
    Ios(lab,r1,"enable","configure terminal","no ip route 10.0.23.0 255.255.255.0 10.0.12.2");
    Ios(lab,r1,"enable","clock set 08:30:00 1 March 2026","configure terminal","ntp master 3");
    Ios(lab,r3,"enable","configure terminal","ntp server 10.0.12.1");
    // No route between R3 and R1 yet, so NTP cannot reach the master.
    Eq(Unsynced,Ios(lab,r3,"show ntp status"));
    foreach(var(r,id)in new[]{(r1,"1.1.1.1"),(r2,"2.2.2.2"),(r3,"3.3.3.3")})
        Ios(lab,r,"enable","configure terminal","router ospf 1",$"router-id {id}","network 10.0.0.0 0.255.255.255 area 0","end");
    T(Ios(lab,r3,"show ip route").Contains("O  10.0.12.0/24"),Ios(lab,r3,"show ip route"));
    Eq("Clock is synchronized, stratum 4, reference is 10.0.12.1",Ios(lab,r3,"show ntp status"));
    Eq("08:30:00.000 UTC Sun Mar 1 2026",Ios(lab,r3,"show clock"));
    var running=Ios(lab,r3,"show running-config");
    T(running.Contains("router ospf 1")&&running.Contains("ntp server 10.0.12.1"),running);
    // Startup config holds both; removing both and reloading brings both back, and the clock syncs again.
    Ios(lab,r3,"copy running-config startup-config");
    var startup=Ios(lab,r3,"show startup-config");
    T(startup.Contains("router ospf 1")&&startup.Contains("ntp server 10.0.12.1"),startup);
    Ios(lab,r3,"enable","configure terminal","no ntp server 10.0.12.1","no router ospf 1","end");
    Eq(Unsynced,Ios(lab,r3,"show ntp status"));
    Ios(lab,r3,"enable","reload confirm");
    Eq("Clock is synchronized, stratum 4, reference is 10.0.12.1",Ios(lab,r3,"show ntp status"));
    // Losing the OSPF path loses the sync; save and reopen keeps OSPF and NTP settings together.
    var back=Persistence.Decode(Persistence.Encode(lab));
    Eq(Persistence.Encode(lab),Persistence.Encode(back));
    var b3=back.Find(r3.Name)!;
    Eq("Clock is synchronized, stratum 4, reference is 10.0.12.1",Ios(back,b3,"show ntp status"));
    lab.Links.Single(k=>k.Has(r1.Id)).Enabled=false;
    Eq(Unsynced,Ios(lab,r3,"show ntp status"));
}
static void NtpChain()
{
    var (lab,r1,r2,r3,time)=NtpLab();
    Eq("*09:00:00.000 UTC Mon Jan 5 2026",Ios(lab,r1,"show clock"));
    Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(lab,r2,"show ntp status"));
    Eq("No NTP servers are configured.",Ios(lab,r2,"show ntp associations"));
    // R1 serves its own clock; R2 is one stratum below it; R3 is one stratum below R2.
    Ios(lab,r1,"enable","clock set 08:30:00 1 March 2026","configure terminal","ntp master 3");
    Ios(lab,r2,"enable","configure terminal","ntp server 10.0.12.1");
    Ios(lab,r3,"enable","configure terminal","ntp server 10.0.23.2","ntp server 10.0.12.1");
    Eq("Clock is synchronized, stratum 3, reference is 127.127.1.1",Ios(lab,r1,"show ntp status"));
    Eq("Clock is synchronized, stratum 4, reference is 10.0.12.1",Ios(lab,r2,"show ntp status"));
    Eq("08:30:00.000 UTC Sun Mar 1 2026",Ios(lab,r2,"show clock"));
    Eq("Clock is synchronized, stratum 5, reference is 10.0.23.2",Ios(lab,r3,"show ntp status"));
    var assoc=Ios(lab,r3,"show ntp associations");
    T(assoc.Contains("*~10.0.23.2") && assoc.Contains(" ~10.0.12.1") && assoc.Contains(".INIT.") && assoc.Contains("EITS: 10.0.12.1:"),assoc);
    // A route back to R1 gives R3 a lower-stratum server, which it prefers.
    Ios(lab,r3,"configure terminal","ip route 10.0.12.0 255.255.255.0 10.0.23.2");
    Eq("Clock is synchronized, stratum 4, reference is 10.0.12.1",Ios(lab,r3,"show ntp status"));
    T(Ios(lab,r3,"show ntp associations").Contains("*~10.0.12.1         127.127.1.1       3"));
    time.Advance(TimeSpan.FromSeconds(90));
    Eq("08:31:30.000 UTC Sun Mar 1 2026",Ios(lab,r3,"show clock"));
    Eq("*09:01:30.000 UTC Mon Jan 5 2026",new NetworkTime(lab).ShowClock(lab.Add(DeviceKind.Router,700,100)));
    // A synchronized router keeps following NTP after clock set.
    T(Ios(lab,r2,"clock set 23:00:00 1 Jan 2030").Contains("follows 10.0.12.1"));
    Eq("08:31:30.000 UTC Sun Mar 1 2026",Ios(lab,r2,"show clock"));
    // Failure: with R2's link to R1 down, R2 and R3 lose their source and show their own clocks again.
    Ios(lab,r2,"configure terminal","interface Gi0/0","shutdown");
    Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(lab,r2,"show ntp status"));
    Eq("*23:00:00.000 UTC Tue Jan 1 2030",Ios(lab,r2,"show clock"));
    Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(lab,r3,"show ntp status"));
    Eq("*09:01:30.000 UTC Mon Jan 5 2026",Ios(lab,r3,"show clock"));
    // Two clients that only poll each other never synchronize.
    Ios(lab,r2,"configure terminal","ntp server 10.0.23.3");
    Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(lab,r2,"show ntp status"));
    T(Ios(lab,r2,"show ntp associations").Contains("EITS: 10.0.23.3: RTR03 is not synchronized."));
    Ios(lab,r2,"configure terminal","no ntp server 10.0.23.3","interface Gi0/0","no shutdown");
    // A stratum 15 master cannot serve clients, since they would be stratum 16.
    Ios(lab,r1,"configure terminal","ntp master 15");
    Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(lab,r2,"show ntp status"));
    T(Ios(lab,r2,"show ntp associations").Contains("stratum 15"));
    Ios(lab,r1,"configure terminal","ntp master 3");
    // A firewall between a client and its server must allow NTP, not just ping.
    {
        var fl=new LabState();var f1=fl.Add(DeviceKind.Router,100,100);var fw=fl.Add(DeviceKind.Firewall,300,100);var f2=fl.Add(DeviceKind.Router,500,100);
        var left=fl.Connect(f1,fw);var right=fl.Connect(fw,f2);
        left.At(fw.Id).Network=new(){IPv4="10.1.1.254",Prefix4=24};right.At(fw.Id).Network=new(){IPv4="10.2.2.254",Prefix4=24};
        Ios(fl,f1,"configure terminal","interface Gi0/0","ip address 10.1.1.1 255.255.255.0","exit","ip route 10.2.2.0 255.255.255.0 10.1.1.254","ntp master 2");
        Ios(fl,f2,"configure terminal","interface Gi0/0","ip address 10.2.2.2 255.255.255.0","exit","ip route 10.1.1.0 255.255.255.0 10.2.2.254","ntp server 10.1.1.1");
        fw.Rules.Add(new FirewallRule("*","*",Traffic.Icmp,true));
        T(new NetworkEngine(fl).Send(f2,"10.1.1.1").Success);
        Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(fl,f2,"show ntp status"));
        T(Ios(fl,f2,"show ntp associations").Contains("EITS: 10.1.1.1: FW01"),Ios(fl,f2,"show ntp associations"));
        fw.Rules.Add(new FirewallRule("*","*",Traffic.Ntp,true));
        Eq("Clock is synchronized, stratum 3, reference is 10.1.1.1",Ios(fl,f2,"show ntp status"));
    }

    var running=Ios(lab,r1,"show running-config");
    T(running.Contains("ntp master 3"),running);
    Ios(lab,r1,"configure terminal","ntp master");
    T(Ios(lab,r1,"show running-config").Contains("ntp master\n"));
    T(Ios(lab,r3,"show running-config").Contains("ntp server 10.0.23.2\nntp server 10.0.12.1"));
    // Startup-config keeps NTP settings and a reload clears the router's own clock offset.
    Ios(lab,r1,"configure terminal","ntp master 3","end","copy running-config startup-config","configure terminal","no ntp master","end");
    T(r1.Ntp is null);
    Ios(lab,r1,"reload confirm");
    Eq(3,r1.Ntp!.Master);
    Eq("09:01:30.000 UTC Mon Jan 5 2026",Ios(lab,r2,"show clock"));

    // Powering a router off and on, as the Inspector does, also starts its clock from the lab time again.
    Ios(lab,r3,"clock set 14:30:00 1 Jan 2026");
    Ios(lab,r3,"configure terminal","no ntp server 10.0.23.2","no ntp server 10.0.12.1");
    Eq("*14:30:00.000 UTC Thu Jan 1 2026",Ios(lab,r3,"show clock"));
    r3.Online=false;r3.Online=true;
    Eq("*09:01:30.000 UTC Mon Jan 5 2026",Ios(lab,r3,"show clock"));
    // Setting Online again while it is already on is not a power cycle.
    Ios(lab,r3,"clock set 14:30:00 1 Jan 2026");r3.Online=true;
    Eq("*14:30:00.000 UTC Thu Jan 1 2026",Ios(lab,r3,"show clock"));
    // A master's clock set by hand is lost the same way, and its clients follow the lab time again.
    Ios(lab,r1,"clock set 07:00:00 3 Jan 2026");Eq("07:00:00.000 UTC Sat Jan 3 2026",Ios(lab,r2,"show clock"));
    r1.Online=false;r1.Online=true;
    Eq("09:01:30.000 UTC Mon Jan 5 2026",Ios(lab,r2,"show clock"));
    Ios(lab,r3,"configure terminal","ntp server 10.0.23.2","ntp server 10.0.12.1");
    // Save and reopen: settings and the lab time survive; clocks set by hand do not.
    Ios(lab,r1,"enable","clock set 07:00:00 2 Feb 2026");
    time.Advance(TimeSpan.FromMinutes(10));
    var path=Path.Combine(Path.GetTempPath(),$"eits-ntp-{Guid.NewGuid():N}.json");
    try
    {
        Persistence.Write(path,lab);
        var text=File.ReadAllText(path);
        T(text.Contains("\"LabTime\": \"2026-01-05T09:11:30+00:00\""),text[..Math.Min(400,text.Length)]);
        var reopened=Persistence.Read(path);var fresh=new FakeTime();reopened.Clock.Timer=fresh;
        var o1=reopened.Get(r1.Id);var o3=reopened.Get(r3.Id);
        Eq(3,o1.Ntp!.Master);Eq(2,o3.Ntp!.Servers.Count);
        Eq("09:11:30.000 UTC Mon Jan 5 2026",Ios(reopened,o3,"show clock"));
        Eq("Clock is synchronized, stratum 4, reference is 10.0.12.1",Ios(reopened,o3,"show ntp status"));
        fresh.Advance(TimeSpan.FromSeconds(5));
        Eq("09:11:35.000 UTC Mon Jan 5 2026",Ios(reopened,o1,"show clock"));
    }
    finally{File.Delete(path);}
    // A lab with no NTP, Syslog or SNMP setting doesn't write the lab time, so it saves exactly as before the lab clock.
    var plain=new LabState();var plainTimer=new FakeTime();plain.Clock.Timer=plainTimer;plainTimer.Advance(TimeSpan.FromHours(2));
    plain.Devices.Add(new Device{Name="RTR09",Kind=DeviceKind.Router});
    T(!Persistence.Encode(plain).Contains("LabTime"));
    plain.Devices[0].StartupConfig=new DeviceConfig("RTR09",[],[],Ntp:new NtpSettings{Master=8});
    var timed=Path.Combine(Path.GetTempPath(),$"eits-labtime-{Guid.NewGuid():N}.json");
    try{Persistence.Write(timed,plain);T(File.ReadAllText(timed).Contains("\"LabTime\": \"2026-01-05T11:00:00+00:00\""),"a saved NTP setting keeps the lab time");}
    finally{File.Delete(timed);}
    // Labs saved before the lab clock existed start at the fixed lab epoch, not the host time.
    var legacy=System.Text.RegularExpressions.Regex.Replace(Persistence.Encode(new LabState()),@",\s*""LabTime"": ""[^""]*""","");
    T(!legacy.Contains("LabTime"));
    Eq(LabClock.Epoch,Persistence.Decode(legacy).LabTime);
}
static void NtpRejects()
{
    var (lab,r1,r2,_,_)=NtpLab();
    var cli=new RouterConsole(lab,r1);
    T(!cli.Execute("clock set 10:00:00 1 March 2026").Succeeded);
    T(cli.Execute("enable").Succeeded);
    foreach(var bad in new[]{"clock set 24:00:00 1 March 2026","clock set 10:00 1 March 2026","clock set 10:00:00 31 February 2026",
        "clock set 10:00:00 1 March 2036","clock set 10:00:00 1 Ma 2026","clock set 10:00:00 March March 2026","clock set 10:00:00 0 March 2026"})
        T(!cli.Execute(bad).Succeeded,bad);
    T(cli.Execute("clock set 10:00:00 March 1 2026").Succeeded);
    Eq("*10:00:00.000 UTC Sun Mar 1 2026",cli.Execute("show clock").Text);
    T(!cli.Execute("ntp master").Succeeded);
    T(cli.Execute("configure terminal").Succeeded);
    foreach(var bad in new[]{"ntp master 0","ntp master 16","ntp master x","ntp server 224.0.0.1","ntp server 10.0.12.01","ntp server 2001:db8::1","no ntp server 10.0.12.9","no ntp master"})
        T(!cli.Execute(bad).Succeeded,bad);
    foreach(var ok in new[]{"ntp server 10.0.12.2","ntp server 10.0.12.3","ntp server 10.0.12.4","ntp server 10.0.12.5","ntp server 10.0.12.5"})
        T(cli.Execute(ok).Succeeded,ok);
    T(!cli.Execute("ntp server 10.0.12.6").Succeeded);
    Eq(4,r1.Ntp!.Servers.Count);
    foreach(var ip in new[]{"2","3","4","5"})T(cli.Execute($"no ntp server 10.0.12.{ip}").Succeeded);
    T(r1.Ntp is null);
    Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(lab,r1,"show ntp status"));
    // A server address of the router itself never counts as a server.
    Ios(lab,r1,"enable","configure terminal","ntp server 10.0.12.1");
    T(Ios(lab,r1,"show ntp associations").Contains("own address"));
    Eq("Clock is unsynchronized, stratum 16, no reference clock",Ios(lab,r1,"show ntp status"));

    var good=Persistence.Encode(lab);
    void Bad(Action<LabState> change){var copy=Persistence.Decode(good);change(copy);Reject(()=>Persistence.Decode(Persistence.Encode(copy)));}
    Bad(l=>l.Find("RTR01")!.Ntp!.Servers.Add("10.0.12.1"));
    Bad(l=>l.Find("RTR01")!.Ntp!.Servers[0]="10.0.12.01");
    Bad(l=>l.Find("RTR01")!.Ntp!.Servers[0]="255.255.255.255");
    Bad(l=>l.Find("RTR01")!.Ntp!.Servers[0]=null!);
    Bad(l=>l.Find("RTR01")!.Ntp!.Servers=null!);
    Bad(l=>l.Find("RTR01")!.Ntp!.Servers.AddRange(["10.0.0.2","10.0.0.3","10.0.0.4","10.0.0.5"]));
    Bad(l=>l.Find("RTR01")!.Ntp=new());
    Bad(l=>l.Find("RTR01")!.Ntp!.Master=0);
    Bad(l=>l.Find("RTR01")!.Ntp!.Master=16);
    Bad(l=>{var sw=l.Add(DeviceKind.Switch,50,50);sw.Ntp=new(){Master=3};});
    Bad(l=>{var pc=l.Add(DeviceKind.Computer,50,50);pc.Ntp=new(){Servers=["10.0.12.1"]};});
    Bad(l=>{var r=l.Find("RTR01")!;r.StartupConfig=new(r.Name,[],[],null,Ntp:new(){Master=99});});
    Bad(l=>{var r=l.Find("RTR01")!;r.StartupConfig=new(r.Name,[],[],null,Ntp:new(){Servers=["1.1.1.1","1.1.1.1"]});});
    var startup=Persistence.Decode(good);var sr=startup.Find("RTR01")!;sr.StartupConfig=new(sr.Name,[],[],null,Ntp:new(){Master=3});
    Eq(3,Persistence.Decode(Persistence.Encode(startup)).Find("RTR01")!.StartupConfig!.Ntp!.Master);
    foreach(var when in new[]{"1999-12-31T23:59:59+00:00","2100-01-01T00:00:00+00:00"})
        Reject(()=>Persistence.Decode(good.Replace("\"LabTime\": \"2026-01-05T09:00:00+00:00\"",$"\"LabTime\": \"{when}\"")));
    Reject(()=>Persistence.Decode(good.Replace("\"LabTime\": \"2026-01-05T09:00:00+00:00\"","\"LabTime\": \"soon\"")));
    Reject(()=>Persistence.Decode(good.Replace("\"LabTime\": \"2026-01-05T09:00:00+00:00\"","\"LabTime\": null")));
    Eq(new DateTimeOffset(2026,1,5,4,0,0,TimeSpan.Zero),Persistence.Decode(good.Replace("\"LabTime\": \"2026-01-05T09:00:00+00:00\"","\"LabTime\": \"2026-01-05T09:00:00+05:00\"")).LabTime);
}
static (LabState Lab,Device R1,Device R2,Device R3,Device Srv) SyslogLab()
{
    var lab=new LabState();lab.Clock.Timer=new FakeTime();
    var r1=lab.Add(DeviceKind.Router,100,100);var r2=lab.Add(DeviceKind.Router,300,100);var r3=lab.Add(DeviceKind.Router,500,100);
    var srv=lab.Add(DeviceKind.Server,100,300);
    lab.Connect(r1,srv);lab.Connect(r1,r2);lab.Connect(r2,r3);
    // The server has no gateway, so nothing it sends can reach R2: Syslog must still arrive, since it is one way.
    srv.Network=new(){IPv4="10.0.1.10",Prefix4=24};
    Ios(lab,r1,"configure terminal","interface Gi0/0","ip address 10.0.1.1 255.255.255.0","interface Gi0/1","ip address 10.0.12.1 255.255.255.0");
    Ios(lab,r2,"configure terminal","interface Gi0/0","ip address 10.0.12.2 255.255.255.0","interface Gi0/1","ip address 10.0.23.2 255.255.255.0","exit","ip route 10.0.1.0 255.255.255.0 10.0.12.1");
    Ios(lab,r3,"configure terminal","interface Gi0/0","ip address 10.0.23.3 255.255.255.0");
    return (lab,r1,r2,r3,srv);
}
static void SyslogOverOspfAndNat()
{
    var (lab,r1,r2,_,srv)=SyslogLab();var log=new Syslog(lab);
    Ios(lab,r2,"configure terminal","no ip route 10.0.1.0 255.255.255.0 10.0.12.1","logging host 10.0.1.10","end");
    Eq(0,log.Collected(srv).Count); // No route yet: dropped and counted.
    T(Ios(lab,r2,"show logging").Contains("1 message lines dropped"));
    Ios(lab,r1,"configure terminal","router ospf 1","network 10.0.0.0 0.255.255.255 area 0","passive-interface Gi0/0","end");
    // Leaving router ospf mode with end is a console configuration, sent over the route OSPF just learned.
    Ios(lab,r2,"configure terminal","router ospf 1","network 10.0.12.0 0.0.0.255 area 0","end");
    T(Ios(lab,r2,"show ip route").Contains("O  10.0.1.0/24"));
    var seen=log.Collected(srv).Single();
    Eq("10.0.12.2",seen.Address);Eq("%SYS-5-CONFIG_I: Configured from console by console",Syslog.Body(seen));
    // exit from router ospf mode stays in configuration mode, so nothing more is logged until it leaves.
    Ios(lab,r2,"configure terminal","router ospf 1","exit");
    Eq(1,log.Collected(srv).Count);
    // R1 translates R2's address on the way to the collector; the collector records what arrives.
    Ios(lab,r1,"configure terminal","interface Gi0/1","ip nat inside","interface Gi0/0","ip nat outside","exit","ip nat inside source static 10.0.12.2 10.0.1.50","end");
    Ios(lab,r2,"configure terminal","end");
    var translated=log.Collected(srv)[^1];
    Eq(2,log.Collected(srv).Count);Eq("10.0.1.50",translated.Address);Eq("RTR02",translated.Host);
    var back=Persistence.Decode(Persistence.Encode(lab));Eq(Persistence.Encode(lab),Persistence.Encode(back));
    Eq("10.0.1.50",new Syslog(back).Collected(back.Find(srv.Name)!)[^1].Address);
}
static void SyslogDelivery()
{
    var (lab,r1,r2,r3,srv)=SyslogLab();var log=new Syslog(lab);
    Eq(0,log.Collected(srv).Count);
    T(!new NetworkEngine(lab).Send(r2,"10.0.1.10").Success);
    Ios(lab,r2,"configure terminal","logging host 10.0.1.10","end");
    var first=log.Collected(srv).Single();
    Eq("RTR02",first.Host);Eq("10.0.12.2",first.Address);Eq(5,first.Severity);T(!first.Synchronized);
    Eq("*Jan 5 09:00:00.000  RTR02 (10.0.12.2)  %SYS-5-CONFIG_I: Configured from console by console",first.ToString());
    // Trap warnings (4): an administrative shutdown (5) stays in the local buffer; a link coming up (3) is sent.
    Ios(lab,r2,"configure terminal","logging trap warnings","interface Gi0/1","shutdown");
    Eq(1,log.Collected(srv).Count);
    Ios(lab,r2,"configure terminal","interface Gi0/1","no shutdown");
    Eq("%LINK-3-UPDOWN: Interface GigabitEthernet0/1, changed state to up",Syslog.Body(log.Collected(srv)[^1]));
    Eq(2,log.Collected(srv).Count);
    var shown=Ios(lab,r2,"show logging");
    T(shown.Contains("Trap logging: level warnings, 2 message lines logged")&&shown.Contains("%LINK-5-CHANGED: Interface GigabitEthernet0/1, changed state to administratively down"),shown);
    // After NTP synchronizes R2, its messages carry R1's clock without the * mark.
    Ios(lab,r1,"clock set 12:00:00 1 June 2026","configure terminal","ntp master 4");
    Ios(lab,r2,"configure terminal","ntp server 10.0.12.1","logging trap 7","end");
    var synced=log.Collected(srv)[^1];T(synced.Synchronized);
    Eq("Jun 1 12:00:00.000",Syslog.Stamp(synced.Time,synced.Synchronized));
    // Failures: no device at the address, a router that is not a collector, and a lost route are each counted and explained.
    Ios(lab,r2,"configure terminal","logging host 10.0.1.99","logging host 10.0.12.1","no ip route 10.0.1.0 255.255.255.0 10.0.12.1","end");
    shown=Ios(lab,r2,"show logging");
    T(shown.Contains("Logging to 10.0.12.1 (udp port 514), 0 message lines logged, 1 message lines dropped")&&shown.Contains("RTR01 does not run a Syslog collector."),shown);
    T(shown.Contains("Logging to 10.0.1.10 (udp port 514), 3 message lines logged, 1 message lines dropped")&&shown.Contains("EITS: last drop: RTR02 has no usable IPv4 address or route."),shown);
    // The clock set message records the old and new times.
    Ios(lab,r2,"configure terminal","ip route 10.0.1.0 255.255.255.0 10.0.12.1");
    Ios(lab,r3,"configure terminal","ip route 10.0.1.0 255.255.255.0 10.0.23.2","logging host 10.0.1.10","end");
    Ios(lab,r3,"clock set 08:00:00 2 Jan 2026");
    var update=log.Collected(srv)[^1];
    Eq("RTR03 (10.0.23.3)  %SYS-6-CLOCKUPDATE: System clock has been updated from 09:00:00 UTC Mon Jan 5 2026 to 08:00:00 UTC Fri Jan 2 2026, configured from console by console.",
        update.ToString()[(update.ToString().IndexOf("RTR03"))..]);
    // Each message is stamped with its sender's clock: R3's new time, not the lab time.
    Eq("*Jan 2 08:00:00.000",Syslog.Stamp(update.Time,update.Synchronized));
    var before=log.Collected(srv).Count;
    // An offline router sends nothing, and the server console lists what it collected, newest first.
    var r3cli=new RouterConsole(lab,r3);T(r3cli.Execute("enable").Succeeded);T(r3cli.Execute("configure terminal").Succeeded);
    r3.Online=false;T(!r3cli.Execute("end").Succeeded);Eq(before,log.Collected(srv).Count);r3.Online=true;
    var shell=new LabShell(lab);
    var listed=shell.Run(srv,"syslog");
    T(listed.StartsWith("*Jan 2 08:00:00.000  RTR03 (10.0.23.3)  %SYS-6-CLOCKUPDATE")&&listed.Contains("Jun 1 12:00:00.000  RTR02 (10.0.12.2)  %SYS-5-CONFIG_I"),listed);
    T(shell.Run(r1,"syslog").StartsWith("Select a lab server"));
    // Collectors keep at most the newest 300 messages.
    Ios(lab,r2,"configure terminal","no logging host 10.0.1.99","no logging host 10.0.12.1","end");
    var cli=new RouterConsole(lab,r2);cli.Execute("enable");
    for(int i=0;i<310;i++){cli.Execute("configure terminal");cli.Execute("end");}
    Eq(Syslog.MaxCollected,lab.Syslog!.Count);
    // The 300-message limit is shared by the lab: a busy collector pushes out another collector's older messages.
    Eq(0,log.Collected(srv).Count(m=>m.Host=="RTR03"));
    Eq(Syslog.MaxCollected,log.Collected(srv).Count);
    Eq(Syslog.BufferLines,Ios(lab,r2,"show logging").Split('\n').Count(l=>l.Contains("%SYS-5-CONFIG_I")));
}
static void SyslogPersistence()
{
    var (lab,r1,r2,_,srv)=SyslogLab();
    Ios(lab,r2,"configure terminal","logging host 10.0.1.10","logging trap notifications","end");
    var running=Ios(lab,r2,"show running-config");
    T(running.Contains("logging trap notifications\nlogging host 10.0.1.10"),running);
    Ios(lab,r2,"copy running-config startup-config","configure terminal","no logging host 10.0.1.10","no logging trap","end");
    T(r2.Logging is null);
    Ios(lab,r2,"reload confirm");
    Eq(5,r2.Logging!.Trap);
    Eq("%SYS-5-RESTART: System restarted --",Syslog.Body(new Syslog(lab).Collected(srv)[^1]));
    T(Ios(lab,r2,"show logging").EndsWith("Log Buffer (50 lines):\n*Jan 5 09:00:00.000: %SYS-5-RESTART: System restarted --"),Ios(lab,r2,"show logging"));
    // Turning the router off and on empties its buffer too, but not what the collector already has.
    var kept=new Syslog(lab).Collected(srv).Count;
    r2.Online=false;r2.Online=true;
    T(Ios(lab,r2,"show logging").EndsWith("Log Buffer (50 lines):"));
    Eq(kept,new Syslog(lab).Collected(srv).Count);
    var count=new Syslog(lab).Collected(srv).Count;
    var reopened=Persistence.Decode(Persistence.Encode(lab));
    Eq(count,new Syslog(reopened).Collected(reopened.Get(srv.Id)).Count);
    Eq("10.0.1.10",reopened.Get(r2.Id).Logging!.Hosts.Single());
    T(Ios(reopened,reopened.Get(r2.Id),"show logging").EndsWith("Log Buffer (50 lines):"));
    // A deleted collector leaves messages that still open but are never listed.
    var orphan=Persistence.Decode(Persistence.Encode(lab));orphan.Devices.RemoveAll(d=>d.Id==srv.Id);orphan.Links.RemoveAll(l=>l.Has(srv.Id));
    Eq(count,Persistence.Decode(Persistence.Encode(orphan)).Syslog!.Count);

    // A second collector keeps its own messages within the shared limit.
    {
        var (two,t1,t2,_,s1)=SyslogLab();
        var s2=two.Add(DeviceKind.Server,300,300);two.Connect(t1,s2);s2.Network=new(){IPv4="10.0.4.10",Prefix4=24};
        Ios(two,t1,"configure terminal","interface Gi0/2","ip address 10.0.4.1 255.255.255.0");
        Ios(two,t2,"configure terminal","ip route 10.0.4.0 255.255.255.0 10.0.12.1","logging host 10.0.1.10","logging host 10.0.4.10","end");
        var both=new Syslog(two);
        Eq(1,both.Collected(s1).Count);Eq(1,both.Collected(s2).Count);
        Eq(both.Collected(s1)[0] with {Collector=s2.Id},both.Collected(s2)[0]);
        var t2cli=new RouterConsole(two,t2);t2cli.Execute("enable");
        for(int i=0;i<200;i++){t2cli.Execute("configure terminal");t2cli.Execute("end");}
        Eq(Syslog.MaxCollected,two.Syslog!.Count);Eq(150,both.Collected(s1).Count);Eq(150,both.Collected(s2).Count);
        var reopenedTwo=Persistence.Decode(Persistence.Encode(two));
        Eq(150,new Syslog(reopenedTwo).Collected(reopenedTwo.Get(s2.Id)).Count);
    }
    // A legacy router name with a control character opens, logs, saves and reopens; the message shows it as '?'.
    {
        var (legacy,_,l2,_,ls)=SyslogLab();
        var text=Persistence.Encode(legacy).Replace("\"Name\": \"RTR02\"","\"Name\": \"RTR\\u000702\"");
        var opened=Persistence.Decode(text);var o2=opened.Get(l2.Id);
        Eq("RTR\u000702",o2.Name);
        Ios(opened,o2,"configure terminal","logging host 10.0.1.10","end");
        var again=Persistence.Decode(Persistence.Encode(opened));
        Eq("RTR?02",new Syslog(again).Collected(again.Get(ls.Id)).Single().Host);
    }
    var cli=new RouterConsole(lab,r1);cli.Execute("enable");cli.Execute("configure terminal");
    foreach(var bad in new[]{"logging host 224.0.0.5","logging host 10.0.1.010","logging host x","logging trap 8","logging trap loud","no logging host 10.0.1.10"})
        T(!cli.Execute(bad).Succeeded,bad);
    T(cli.Execute("no logging trap").Succeeded);T(r1.Logging is null);
    foreach(var h in new[]{"1","2","3","4"})T(cli.Execute($"logging host 10.0.9.{h}").Succeeded);
    T(!cli.Execute("logging host 10.0.9.5").Succeeded);
    T(cli.Execute("logging trap 0").Succeeded);Eq(0,r1.Logging!.Trap);

    var good=Persistence.Encode(lab);
    void Bad(Action<LabState> change){var copy=Persistence.Decode(good);change(copy);Reject(()=>Persistence.Decode(Persistence.Encode(copy)));}
    Bad(l=>l.Find("RTR01")!.Logging!.Trap=8);
    Bad(l=>l.Find("RTR01")!.Logging!.Hosts.Add("10.0.9.6"));
    Bad(l=>l.Find("RTR01")!.Logging!.Hosts[1]="10.0.9.1");
    Bad(l=>l.Find("RTR01")!.Logging!.Hosts[0]="10.0.9.01");
    Bad(l=>l.Find("RTR01")!.Logging!.Hosts=null!);
    Bad(l=>l.Find("RTR01")!.Logging=new());
    Bad(l=>l.Find("SRV01")!.Logging=new(){Trap=3});
    Bad(l=>{var r=l.Find("RTR01")!;r.StartupConfig=new(r.Name,[],[],null,Ntp:null,Logging:new(){Trap=-1});});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Severity=8});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Text=null!});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Text="a\nb"});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Host=""});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Address="10.0.12.02"});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Mnemonic="CONFIG-I"});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Collector=Guid.Empty});
    Bad(l=>l.Syslog![0]=l.Syslog[0] with {Time=new DateTimeOffset(1990,1,1,0,0,0,TimeSpan.Zero)});
    Bad(l=>l.Syslog![0]=null!);
    Bad(l=>l.Syslog!.AddRange(Enumerable.Repeat(l.Syslog[0],Syslog.MaxCollected)));
}
static (LabState Lab,Device Pc,Device R1,Device R2,Device R3) SnmpLab()
{
    var lab=new LabState();
    var pc=lab.Add(DeviceKind.Computer,100,300);var r1=lab.Add(DeviceKind.Router,100,100);var r2=lab.Add(DeviceKind.Router,300,100);var r3=lab.Add(DeviceKind.Router,500,100);
    lab.Connect(pc,r1);lab.Connect(r1,r2);lab.Connect(r2,r3);
    pc.Network=new(){IPv4="10.0.1.20",Prefix4=24,Gateway4="10.0.1.1"};
    Ios(lab,r1,"configure terminal","interface Gi0/0","ip address 10.0.1.1 255.255.255.0","interface Gi0/1","ip address 10.0.12.1 255.255.255.0");
    Ios(lab,r2,"configure terminal","interface Gi0/0","ip address 10.0.12.2 255.255.255.0","interface Gi0/1","ip address 10.0.23.2 255.255.255.0","exit","ip route 10.0.1.0 255.255.255.0 10.0.12.1");
    return (lab,pc,r1,r2,r3);
}
static void SnmpOverOspfAndNat()
{
    var (lab,pc,r1,r2,r3)=SnmpLab();var shell=new LabShell(lab);
    string Q(string line)=>shell.Run(pc,line);
    const string Get="snmpget -v2c -c Lab-RO 10.0.23.3 sysName.0", Name="SNMPv2-MIB::sysName.0 = STRING: RTR03";
    Ios(lab,r2,"configure terminal","no ip route 10.0.1.0 255.255.255.0 10.0.12.1");
    Ios(lab,r3,"configure terminal","interface Gi0/0","ip address 10.0.23.3 255.255.255.0","exit","snmp-server community Lab-RO ro","end");
    T(Q(Get).StartsWith("Timeout: No Response from 10.0.23.3."),Q(Get));
    // OSPF on every router: the poll and its reply both use learned routes.
    foreach(var r in new[]{r1,r2,r3})Ios(lab,r,"configure terminal","router ospf 1","network 10.0.0.0 0.255.255.255 area 0","end");
    Eq(Name,Q(Get));
    // R1 stops advertising the PC LAN, so R3 has no way back to 10.0.1.20 ...
    Ios(lab,r1,"configure terminal","router ospf 1","no network 10.0.0.0 0.255.255.255 area 0","network 10.0.12.0 0.0.0.255 area 0","end");
    T(Q(Get).StartsWith("Timeout: No Response"),Q(Get));
    // ... until static NAT gives the PC an address on the advertised link, and the reply is translated back.
    Ios(lab,r1,"configure terminal","interface Gi0/0","ip nat inside","interface Gi0/1","ip nat outside","exit","ip nat inside source static 10.0.1.20 10.0.12.50","end");
    Eq(Name,Q(Get));
    T(Ios(lab,r1,"show ip nat translations").Contains("10.0.12.50"));
    // Startup config keeps OSPF and the agent; reload after removing both restores the poll.
    Ios(lab,r3,"copy running-config startup-config");
    Ios(lab,r3,"configure terminal","no snmp-server community Lab-RO","no router ospf 1","end");
    T(Q(Get).StartsWith("Timeout: No Response"),Q(Get));
    Ios(lab,r3,"reload confirm");
    Eq(Name,Q(Get));
    var back=Persistence.Decode(Persistence.Encode(lab));Eq(Persistence.Encode(lab),Persistence.Encode(back));
    Eq(Name,new LabShell(back).Run(back.Find(pc.Name)!,Get));
}
static void SnmpPolling()
{
    var (lab,pc,r1,r2,r3)=SnmpLab();var shell=new LabShell(lab);
    string Q(string line)=>shell.Run(pc,line);
    var none=Q("snmpget -v2c -c Lab-RO 10.0.12.2 sysName.0");
    T(none.StartsWith("Timeout: No Response from 10.0.12.2.")&&none.Contains("RTR02 does not run an SNMP agent."),none);
    Ios(lab,r2,"configure terminal","snmp-server community Lab-RO ro","snmp-server contact Net Ops x100","snmp-server location Rack 4");
    Eq("SNMPv2-MIB::sysName.0 = STRING: RTR02",Q("snmpget -v2c -c Lab-RO 10.0.12.2 sysName.0"));
    Eq("SNMPv2-MIB::sysName.0 = STRING: RTR02",Q("snmpget -v 2c -c Lab-RO 10.0.12.2 .1.3.6.1.2.1.1.5.0"));
    // Community strings are case-sensitive; a wrong one is dropped, so the manager only sees a timeout.
    var wrong=Q("snmpget -v2c -c lab-ro 10.0.12.2 sysName.0");
    T(wrong.StartsWith("Timeout: No Response")&&wrong.Contains("does not accept that community string"),wrong);
    Eq("SNMPv2-MIB::sysDescr.0 = STRING: EITS simulated router\nSNMPv2-MIB::sysContact.0 = STRING: Net Ops x100\nSNMPv2-MIB::sysName.0 = STRING: RTR02\nSNMPv2-MIB::sysLocation.0 = STRING: Rack 4",
        Q("snmpwalk -v2c -c Lab-RO 10.0.12.2 system").Replace("\r\n","\n"));
    // The interface table follows the router's ports: shut Gi0/1 and both statuses go down; Gi0/0 stays up.
    Ios(lab,r2,"configure terminal","interface Gi0/1","shutdown");
    var table=Q("snmpwalk -v2c -c Lab-RO 10.0.12.2 IF-MIB::ifTable").Replace("\r\n","\n");
    T(table.Contains("IF-MIB::ifDescr.2 = STRING: GigabitEthernet0/1")&&table.Contains("IF-MIB::ifAdminStatus.2 = INTEGER: down(2)")&&
      table.Contains("IF-MIB::ifOperStatus.2 = INTEGER: down(2)")&&table.Contains("IF-MIB::ifOperStatus.1 = INTEGER: up(1)"),table);
    T(table.IndexOf("ifIndex.2")<table.IndexOf("ifDescr.1"),table);
    Ios(lab,r2,"configure terminal","interface Gi0/1","no shutdown");r3.Online=false;
    var down=Q("snmpwalk -v2c -c Lab-RO 10.0.12.2 ifOperStatus");
    T(down.Contains("IF-MIB::ifOperStatus.2 = INTEGER: down(2)")&&Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifAdminStatus.2").EndsWith("up(1)"),down);
    Eq("IF-MIB::ifNumber.0 = INTEGER: 2",Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifNumber.0"));
    Eq("1.3.6.1.2.1.1.9.0 = No Such Object available on this agent at this OID",Q("snmpget -v2c -c Lab-RO 10.0.12.2 1.3.6.1.2.1.1.9.0"));
    Eq("1.3.6.1.4 = No more variables left in this MIB View",Q("snmpwalk -v2c -c Lab-RO 10.0.12.2 1.3.6.1.4"));
    T(Q("snmpget -v2c -c Lab-RO 10.0.12.2 sysUptime.0").StartsWith("ERROR: Unknown object identifier"));
    T(Q("snmpget -v2c -c Lab-RO 10.0.12.2 1.3.x").StartsWith("ERROR:"));
    // A full walk: four system objects, ifNumber, and four objects for each of the two ports.
    Eq(13,Q("snmpwalk -v2c -c Lab-RO 10.0.12.2").Split('\n').Length);
    // Interface indexes are stable: adding or removing a subinterface never renumbers another interface.
    var gi01=Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifDescr.2");
    Ios(lab,r2,"configure terminal","interface Gi0/0.10","encapsulation dot1q 10");
    Eq(gi01,Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifDescr.2"));
    Eq("IF-MIB::ifDescr.10010 = STRING: GigabitEthernet0/0.10",Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifDescr.10010"));
    Ios(lab,r2,"configure terminal","interface Gi0/1.20","encapsulation dot1q 20");
    Eq("IF-MIB::ifDescr.20020 = STRING: GigabitEthernet0/1.20",Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifDescr.20020"));
    Ios(lab,r2,"configure terminal","no interface Gi0/0.10");
    Eq(gi01,Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifDescr.2"));
    Eq("IF-MIB::ifDescr.20020 = STRING: GigabitEthernet0/1.20",Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifDescr.20020"));
    T(Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifDescr.10010").EndsWith("No Such Object available on this agent at this OID"));
    var order=Q("snmpwalk -v2c -c Lab-RO 10.0.12.2 ifDescr").Replace("\r\n","\n");
    Eq("IF-MIB::ifDescr.1 = STRING: GigabitEthernet0/0\nIF-MIB::ifDescr.2 = STRING: GigabitEthernet0/1\nIF-MIB::ifDescr.20020 = STRING: GigabitEthernet0/1.20",order);
    Eq("IF-MIB::ifNumber.0 = INTEGER: 3",Q("snmpget -v2c -c Lab-RO 10.0.12.2 ifNumber.0"));
    Ios(lab,r2,"configure terminal","no interface Gi0/1.20");
    // Disconnecting the earlier cable renames Gi0/1 to Gi0/0, but its ifIndex stays 2; a new cable gets a new index.
    {
        var (cl,cpc,c1,c2,c3)=SnmpLab();var csh=new LabShell(cl);
        string C(string l)=>csh.Run(cpc,l);
        Ios(cl,c2,"configure terminal","snmp-server community ro1 ro","interface Gi0/1.30","encapsulation dot1q 30");
        Eq("IF-MIB::ifDescr.20030 = STRING: GigabitEthernet0/1.30",C("snmpget -v2c -c ro1 10.0.12.2 ifDescr.20030"));
        var c4=cl.Add(DeviceKind.Router,300,300);cl.Connect(c2,c4);
        T(C("snmpget -v2c -c ro1 10.0.12.2 ifIndex.3").EndsWith("INTEGER: 3"));
        // Removing R2's first cable cuts the PC off, so read the agent's table directly from here on.
        cl.Links.Remove(cl.Links.First(l=>l.Has(c1.Id)&&l.Has(c2.Id)));
        var api=new Snmp(cl);var objects=api.Objects(c2);
        T(objects.Any(v=>v.Name=="IF-MIB::ifDescr.2"&&v.Value=="GigabitEthernet0/0"),string.Join("; ",objects.Select(v=>v.Name+"="+v.Value)));
        T(objects.Any(v=>v.Name=="IF-MIB::ifDescr.20030"&&v.Value=="GigabitEthernet0/0.30"));
        T(objects.Any(v=>v.Name=="IF-MIB::ifDescr.3"&&v.Value=="GigabitEthernet0/1"));
        T(!objects.Any(v=>v.Name=="IF-MIB::ifDescr.1"));
        // A new cable never reuses a removed index.
        var c5=cl.Add(DeviceKind.Router,500,300);cl.Connect(c2,c5);
        T(api.Objects(c2).Any(v=>v.Name=="IF-MIB::ifDescr.4"&&v.Value=="GigabitEthernet0/2"));
        // A power cycle reinitializes the agent: interfaces are numbered afresh in cable order.
        c2.Online=false;c2.Online=true;
        var renumbered=api.Objects(c2);
        T(renumbered.Any(v=>v.Name=="IF-MIB::ifDescr.1"&&v.Value=="GigabitEthernet0/0")&&renumbered.Any(v=>v.Name=="IF-MIB::ifDescr.3"&&v.Value=="GigabitEthernet0/2"));
    }
    // The response must come back: without R2's route to the PC the request times out.
    Ios(lab,r2,"configure terminal","no ip route 10.0.1.0 255.255.255.0 10.0.12.1");
    var lost=Q("snmpget -v2c -c Lab-RO 10.0.12.2 sysName.0");T(lost.StartsWith("Timeout")&&lost.Contains("Reply failed"),lost);
    // A firewall between the PC and the router must allow Snmp.
    {
        var fl=new LabState();var fpc=fl.Add(DeviceKind.Computer,0,0);var fw=fl.Add(DeviceKind.Firewall,200,0);var fr=fl.Add(DeviceKind.Router,400,0);
        var left=fl.Connect(fpc,fw);var right=fl.Connect(fw,fr);
        fpc.Network=new(){IPv4="10.1.1.20",Prefix4=24,Gateway4="10.1.1.254"};
        left.At(fw.Id).Network=new(){IPv4="10.1.1.254",Prefix4=24};right.At(fw.Id).Network=new(){IPv4="10.2.2.254",Prefix4=24};
        Ios(fl,fr,"configure terminal","interface Gi0/0","ip address 10.2.2.1 255.255.255.0","exit","ip route 10.1.1.0 255.255.255.0 10.2.2.254","snmp-server community public ro");
        fw.Rules.Add(new FirewallRule("*","*",Traffic.Icmp,true));
        var fsh=new LabShell(fl);
        T(fsh.Run(fpc,"snmpget -v2c -c public 10.2.2.1 sysName.0").StartsWith("Timeout"));
        fw.Rules.Add(new FirewallRule("*","*",Traffic.Snmp,true));
        Eq("SNMPv2-MIB::sysName.0 = STRING: RTR01",fsh.Run(fpc,"snmpget -v2c -c public 10.2.2.1 sysName.0"));
    }
    // Usage: SNMPv2c only, a community, a host and (for get) an object; queries come from PCs or servers.
    foreach(var bad in new[]{"snmpget -c Lab-RO 10.0.12.2 sysName.0","snmpget -v1 -c Lab-RO 10.0.12.2 sysName.0","snmpget -v2c 10.0.12.2 sysName.0",
        "snmpget -v2c -c Lab-RO 10.0.12.2","snmpwalk -v2c -c Lab-RO","snmpget -v2c -c Lab-RO 10.0.12.2 a b","snmpwalk -v3 -c x 10.0.12.2","snmpget -v2c -c Lab-RO -x 10.0.12.2 sysName.0"})
        T(Q(bad).StartsWith("Use snmp"),bad+": "+Q(bad));
    Eq("Run SNMP queries from a lab PC or server.",shell.Run(r1,"snmpget -v2c -c Lab-RO 10.0.12.2 sysName.0"));
    // The event log never records the community string.
    T(lab.Events.All(e=>!e.Message.Contains("Lab-RO")));
}
static void SnmpReadsDoNotCommit()
{
    // PC01 - SW01 - RTR01. Dashboard reads (the Snmp API's default) must not change ARP or port-security state;
    // a console query is real traffic and may.
    var lab=new LabState();
    var pc=lab.Add(DeviceKind.Computer,0,200);var sw=lab.Add(DeviceKind.Switch,200,200);var r1=lab.Add(DeviceKind.Router,400,200);
    var access=lab.Connect(pc,sw);lab.Connect(sw,r1);
    pc.Network=new(){IPv4="10.0.1.20",Prefix4=24,Gateway4="10.0.1.1"};
    Ios(lab,r1,"configure terminal","interface Gi0/0","ip address 10.0.1.1 255.255.255.0","exit","snmp-server community public ro");
    var net=new NetworkEngine(lab);var snmp=new Snmp(lab);
    T(snmp.Get(pc,"10.0.1.1","public","sysName.0").Answered);
    T(snmp.Walk(pc,"10.0.1.1","public").Answered);
    Eq(0,net.ArpEntries(pc).Count);Eq(0,net.ArpEntries(r1).Count);
    T(new LabShell(lab).Run(pc,"snmpget -v2c -c public 10.0.1.1 sysName.0").EndsWith("RTR01"));
    T(net.ArpEntries(pc).Count>0);
    // Port security on the PC's switch port admits only another MAC: a dashboard poll must not err-disable it.
    var other=Persistence.Decode(Persistence.Encode(lab));var opc=other.Get(pc.Id);var osw=other.Get(sw.Id);var olink=other.Links.First(l=>l.Has(pc.Id));
    Cli(other,osw,"enable","configure terminal","interface Gi1/0/1","switchport port-security","switchport port-security mac-address 0200.0000.0001","end");
    var security=new PortSecurity(other);var osnmp=new Snmp(other);
    osnmp.Get(opc,"10.0.1.1","public","sysName.0");osnmp.Walk(opc,"10.0.1.1","public","system");
    T(!security.ErrDisabled(osw,olink));
    T(Secure(other,osw).Contains("Gi1/0/1")&&!Secure(other,osw).Contains("Err-disabled"),Secure(other,osw));
    var before=Secure(other,osw);
    osnmp.Get(opc,"10.0.1.1","public","ifNumber.0");Eq(before,Secure(other,osw));
    new LabShell(other).Run(opc,"snmpget -v2c -c public 10.0.1.1 sysName.0");
    T(security.ErrDisabled(osw,olink));
}
static void SnmpPersistence()
{
    var (lab,pc,r1,r2,_)=SnmpLab();
    var cli=new RouterConsole(lab,r2);cli.Execute("enable");cli.Execute("configure terminal");
    foreach(var bad in new[]{"snmp-server community Lab-RW rw","no snmp-server community Missing","snmp-server community has\u0001ctl ro"})
        T(!cli.Execute(bad).Succeeded,bad);
    T(cli.Execute("no snmp-server contact").Succeeded);
    T(r2.Snmp is null);
    foreach(var ok in new[]{"snmp-server community One ro","snmp-server community two RO","snmp-server community Three","snmp-server community FOUR ro","snmp-server community One ro"})
        T(cli.Execute(ok).Succeeded,ok);
    T(!cli.Execute("snmp-server community Five ro").Succeeded);
    Eq("One,two,Three,FOUR",string.Join(",",r2.Snmp!.Communities));
    T(cli.Execute("no snmp-server community two ro").Succeeded&&cli.Execute("no snmp-server community Three").Succeeded&&cli.Execute("no snmp-server community FOUR").Succeeded);
    T(cli.Execute("snmp-server location Building A, Floor 2").Succeeded);
    var running=Ios(lab,r2,"show running-config");
    T(running.Contains("snmp-server community One RO\nsnmp-server location Building A, Floor 2"),running);
    Ios(lab,r2,"copy running-config startup-config","configure terminal","no snmp-server community One","no snmp-server location");
    T(r2.Snmp is null);
    Ios(lab,r2,"reload confirm");
    Eq("One",r2.Snmp!.Communities.Single());Eq("Building A, Floor 2",r2.Snmp.Location);
    var reopened=Persistence.Decode(Persistence.Encode(lab));
    Eq("SNMPv2-MIB::sysLocation.0 = STRING: Building A, Floor 2",new LabShell(reopened).Run(reopened.Get(pc.Id),"snmpget -v2c -c One 10.0.12.2 sysLocation.0"));
    T(new LabShell(reopened).Run(reopened.Get(pc.Id),"snmpget -v2c -c one 10.0.12.2 sysLocation.0").StartsWith("Timeout"));

    var good=Persistence.Encode(lab);
    void Bad(Action<LabState> change){var copy=Persistence.Decode(good);change(copy);Reject(()=>Persistence.Decode(Persistence.Encode(copy)));}
    Bad(l=>l.Find("RTR02")!.Snmp!.Communities.Add("One"));
    Bad(l=>l.Find("RTR02")!.Snmp!.Communities.Add(""));
    Bad(l=>l.Find("RTR02")!.Snmp!.Communities.Add("has space"));
    Bad(l=>l.Find("RTR02")!.Snmp!.Communities.Add(new string('x',33)));
    Bad(l=>l.Find("RTR02")!.Snmp!.Communities.AddRange(["a","b","c","d"]));
    Bad(l=>l.Find("RTR02")!.Snmp!.Communities=null!);
    Bad(l=>l.Find("RTR02")!.Snmp!.Location="tab\there");
    Bad(l=>l.Find("RTR02")!.Snmp!.Contact=new string('x',256));
    Bad(l=>l.Find("RTR02")!.Snmp!.Contact="");
    Bad(l=>l.Find("RTR02")!.Snmp=new());
    Bad(l=>l.Find("PC01")!.Snmp=new(){Communities=["public"]});
    Bad(l=>{var r=l.Find("RTR02")!;r.StartupConfig=new(r.Name,[],[],null,Snmp:new(){Communities=["bad one"]});});
    // Case variants are distinct community strings.
    var cased=Persistence.Decode(good);cased.Find("RTR02")!.Snmp!.Communities.Add("ONE");
    Eq(2,Persistence.Decode(Persistence.Encode(cased)).Find("RTR02")!.Snmp!.Communities.Count);
}
static void CableInspectorKeepsSettings()
{
    var(l,s1,pc1,pc2,srv)=SecureLab();
    var engine=new NetworkEngine(l);
    var uplink=l.Links[0];
    var s2=l.Get(uplink.Other(s1.Id));
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","switchport port-security","spanning-tree cost 7","spanning-tree port-priority 64",
        $"switchport port-security mac-address {PortSecurity.Dotted(Mac(pc1))}","end");
    // Err-disable the port, then apply the inspector unchanged: every setting and the err-disabled state survive.
    T(!engine.Send(pc2,srv.Network.IPv4,learnArp:true).Success);
    T(new PortSecurity(l).ErrDisabled(s1,uplink));
    PortEdit Same(Port p)=>new(p.Enabled,p.AccessVlan,[..p.TaggedVlans],p.Network with {});
    var before=Persistence.Encode(l);
    CableSettings.Apply(l,uplink,uplink.Enabled,Same(uplink.PortA),Same(uplink.PortB));
    Eq(before,Persistence.Encode(l));
    T(new PortSecurity(l).ErrDisabled(s1,uplink),"no-op apply cleared err-disable");
    // A trunk on the secured end is refused, and neither end changes.
    var a=uplink.At(s1.Id);var b=uplink.At(s2.Id);
    void Refuse(PortEdit forS1,PortEdit forS2,string text)
    {
        var (ea,eb)=uplink.A==s1.Id?(forS1,forS2):(forS2,forS1);
        try{CableSettings.Apply(l,uplink,false,ea,eb);T(false,"accepted");}catch(InvalidOperationException e){T(e.Message.Contains(text),e.Message);}
        Eq(before,Persistence.Encode(l));
    }
    Refuse(Same(a) with {TaggedVlans=[1,10]},Same(b) with {AccessVlan=20},"port security, which needs an access port");
    Refuse(Same(a),Same(b) with {AccessVlan=4095},"1 to 4094");
    Refuse(Same(a),Same(b) with {TaggedVlans=[0]},"1 to 4094");
    // Disabling the port in the inspector is a shutdown: it recovers the err-disabled port and keeps the settings.
    var (da,db)=uplink.A==s1.Id?(Same(a) with {Enabled=false},Same(b)):(Same(b),Same(a) with {Enabled=false});
    CableSettings.Apply(l,uplink,true,da,db);
    T(!new PortSecurity(l).ErrDisabled(s1,uplink)&&a.SecurePort==true&&a.StpCost==7&&a.StpPriority==64&&a.SecureMacs!.Count==1);
    (da,db)=uplink.A==s1.Id?(Same(a) with {Enabled=true},Same(b)):(Same(b),Same(a) with {Enabled=true});
    CableSettings.Apply(l,uplink,true,da,db);
    T(engine.Send(pc1,srv.Network.IPv4,learnArp:true).Success);
    // EtherChannel members and router subinterfaces and DHCP relay are kept too.
    var lacp=LacpLab();
    Bundle(lacp.l,lacp.s1,"active","Gi1/0/1","Gi1/0/2");Bundle(lacp.l,lacp.s2,"active","Gi1/0/1","Gi1/0/2");
    var member=lacp.m1;
    T(member.PortA.ChannelGroup is not null);
    var lacpBefore=Persistence.Encode(lacp.l);
    CableSettings.Apply(lacp.l,member,member.Enabled,Same(member.PortA),Same(member.PortB));
    Eq(lacpBefore,Persistence.Encode(lacp.l));
    var lab=new LabState();var router=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);var trunk=lab.Connect(router,sw);
    var rp=trunk.At(router.Id);
    rp.Network.DhcpHelper="10.0.0.5";
    rp.Subinterfaces=[new(){Vlan=10,Network=new(){IPv4="10.10.0.1",Prefix4=24}}];
    var routerBefore=Persistence.Encode(lab);
    CableSettings.Apply(lab,trunk,true,Same(trunk.PortA) with {Network=new()},Same(trunk.PortB));
    T(rp.Network.DhcpHelper=="10.0.0.5"&&rp.Subinterfaces!.Single().Vlan==10);
}
/// <summary>
/// R1, R2 and R3 in a triangle: R1-R2 10.0.12.0/30 and R1-R3 10.0.13.0/30 are direct cables; R2-R3 share 10.0.23.0/24 through
/// switch SWT. PC1 sits on R1's LAN 10.1.0.0/24 and PC3 on R3's LAN 10.3.0.0/24. Router ports: R1 Gi0/0 to R2, Gi0/1 to R3,
/// Gi0/2 LAN; R2 Gi0/0 to R1, Gi0/1 to SWT; R3 Gi0/0 to R1, Gi0/1 to SWT, Gi0/2 LAN.
/// </summary>
static (LabState l,Device r1,Device r2,Device r3,Device swt,Device pc1,Device pc3) OspfLab(bool ospf=true)
{
    var l=new LabState();
    var r1=l.Add(DeviceKind.Router,0,0);var r2=l.Add(DeviceKind.Router,0,0);var r3=l.Add(DeviceKind.Router,0,0);
    var swt=l.Add(DeviceKind.Switch,0,0);var sw1=l.Add(DeviceKind.Switch,0,0);var sw3=l.Add(DeviceKind.Switch,0,0);
    var pc1=l.Add(DeviceKind.Computer,0,0);var pc3=l.Add(DeviceKind.Computer,0,0);
    l.Connect(r1,r2);l.Connect(r1,r3);l.Connect(r1,sw1);
    l.Connect(r2,swt);l.Connect(r3,swt);l.Connect(r3,sw3);
    l.Connect(pc1,sw1);l.Connect(pc3,sw3);
    pc1.Network.IPv4="10.1.0.10";pc1.Network.Gateway4="10.1.0.1";
    pc3.Network.IPv4="10.3.0.10";pc3.Network.Gateway4="10.3.0.1";
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","ip address 10.0.12.1 255.255.255.252","interface Gi0/1","ip address 10.0.13.1 255.255.255.252","interface Gi0/2","ip address 10.1.0.1 255.255.255.0","end");
    RCli(l,r2,"enable","configure terminal","interface Gi0/0","ip address 10.0.12.2 255.255.255.252","interface Gi0/1","ip address 10.0.23.2 255.255.255.0","end");
    RCli(l,r3,"enable","configure terminal","interface Gi0/0","ip address 10.0.13.2 255.255.255.252","interface Gi0/1","ip address 10.0.23.3 255.255.255.0","interface Gi0/2","ip address 10.3.0.1 255.255.255.0","end");
    if(ospf)foreach(var r in new[]{r1,r2,r3})RCli(l,r,"enable","configure terminal","router ospf 1","network 10.0.0.0 0.255.255.255 area 0","end");
    return(l,r1,r2,r3,swt,pc1,pc3);
}
static string[] RCli(LabState l,Device r,params string[] lines)
{
    var cli=new RouterConsole(l,r);
    return lines.Select(line=>{var reply=cli.Execute(line);if(!reply.Succeeded)throw new Exception($"{line}: {reply.Text}");return reply.Text;}).ToArray();
}
static string RShow(LabState l,Device r,string what)=>RCli(l,r,"enable",what)[1];
static void CapstoneEvidenceWorksheet()
{
    var path=RepoFile(Path.Combine("docs","labs","capstone-failover-worksheet.md"));
    var text=File.ReadAllText(path).ReplaceLineEndings("\n");
    LabState Open()=>Persistence.Read(RepoFile(Path.Combine("docs","labs","enterprise-capstone-failover.eits.json")));
    const string Unsupported="Command or arguments not supported.";

    // Every "DEVICE> command" (PC) and "DEVICE# command" (router) line in the worksheet's text blocks runs on the shipped lab.
    var lines=System.Text.RegularExpressions.Regex.Matches(text,"```text\n(.*?)```",System.Text.RegularExpressions.RegexOptions.Singleline)
        .SelectMany(m=>m.Groups[1].Value.Split('\n',StringSplitOptions.RemoveEmptyEntries)).ToList();
    T(lines.Count>=25,lines.Count.ToString());
    var lab=Open();
    var routers=new Dictionary<string,RouterConsole>();
    var checkedDevices=new HashSet<string>();
    foreach(var line in lines)
    {
        var m=System.Text.RegularExpressions.Regex.Match(line,@"^([A-Z0-9-]+)(>|#)\s+(\S.*)$");
        T(m.Success,$"not a command line: {line}");
        var device=lab.Devices.SingleOrDefault(d=>d.Name==m.Groups[1].Value);
        T(device is not null,$"no device {m.Groups[1].Value}");
        checkedDevices.Add(device!.Name);
        var command=m.Groups[3].Value;
        if(m.Groups[2].Value=="#")
        {
            T(device.Kind==DeviceKind.Router,line);
            if(!routers.TryGetValue(device.Name,out var rc)){rc=routers[device.Name]=new RouterConsole(lab,device);T(rc.Execute("enable").Succeeded);}
            var result=rc.Execute(command);
            T(result.Succeeded,$"{line}: {result.Text}");
        }
        else
        {
            T(device.Kind is DeviceKind.Computer or DeviceKind.Server,line);
            var output=new LabShell(lab).Run(device,command);
            T(!output.StartsWith(Unsupported),$"{line}: {output}");
        }
    }
    T(checkedDevices.SetEquals(["BR1-PC01","BR1-RTR","HQ-RTR","HQ-PC01","BR2-PC01","BR2-RTR"]),string.Join(",",checkedDevices));
    // Sections 4 and 6 name commands for "the router you changed" without saying which: they work on every router.
    foreach(var r in lab.Devices.Where(d=>d.Kind==DeviceKind.Router).Select(d=>d.Name))
    {
        var l=Open();var rc=new RouterConsole(l,l.Devices.Single(d=>d.Name==r));
        foreach(var c in new[]{"enable","copy running-config startup-config","show startup-config","reload confirm"})
            T(rc.Execute(c).Succeeded,$"{r}: {c}");
    }

    // Links resolve, and the worksheet is learner-safe: no instructor link, no cause, no fix.
    var dir=Path.GetDirectoryName(path)!;
    var links=System.Text.RegularExpressions.Regex.Matches(text,@"\]\(([^)#\s]+)(#[^)]*)?\)").Select(m=>m.Groups[1].Value).ToList();
    T(links.Contains("capstone-failover-ticket.md")&&links.Contains("enterprise-capstone-failover.eits.json"));
    foreach(var link in links){T(File.Exists(Path.Combine(dir,link)),link);T(!link.Contains("instructor"),link);}
    T(!text.Contains("passive",StringComparison.OrdinalIgnoreCase)&&!text.Contains("router ospf",StringComparison.OrdinalIgnoreCase));
    var key=File.ReadAllText(RepoFile(Path.Combine("docs","instructor","capstone-failover-answer-key.md"))).ReplaceLineEndings("\n");
    var fix=System.Text.RegularExpressions.Regex.Match(key,"The fix on BR2-RTR:\n\n```text\n(.*?)```",System.Text.RegularExpressions.RegexOptions.Singleline).Groups[1].Value
        .Split('\n',StringSplitOptions.RemoveEmptyEntries).Where(f=>f is not ("end" or "copy running-config startup-config" or "configure terminal")).ToList();
    T(fix.Count>=2,string.Join("|",fix));
    foreach(var f in fix)T(!text.Contains(f,StringComparison.OrdinalIgnoreCase),f);
    // The ticket links the worksheet, and the worksheet's ground rule matches the ticket's.
    T(File.ReadAllText(Path.Combine(dir,"capstone-failover-ticket.md")).Contains("](capstone-failover-worksheet.md)"));
}
static void OspfRoutes()
{
    var(plain,p1,_,_,_,ppc1,ppc3)=OspfLab(false);
    T(!new NetworkEngine(plain).Send(ppc1,ppc3.Network.IPv4).Success,"reachable without routing");
    var(l,r1,r2,r3,_,pc1,pc3)=OspfLab();
    var engine=new NetworkEngine(l);
    var before=Persistence.Encode(l);
    // Default router IDs are each router's highest interface address.
    T(RShow(l,r1,"show ip ospf").StartsWith("Routing Process \"ospf 1\" with ID 10.1.0.1 (highest interface address)"),RShow(l,r1,"show ip ospf"));
    var neighbors=RShow(l,r1,"show ip ospf neighbor");
    T(neighbors.Contains("10.0.23.2       FULL     10.0.12.2       Gi0/0")&&neighbors.Contains("10.3.0.1        FULL     10.0.13.2       Gi0/1"),neighbors);
    // R2 and R3 are neighbors through the switch, too.
    T(RShow(l,r2,"show ip ospf neighbor").Contains("10.3.0.1        FULL     10.0.23.3       Gi0/1"),RShow(l,r2,"show ip ospf neighbor"));
    var routes=RShow(l,r1,"show ip route");
    T(routes.Contains("O  10.3.0.0/24 [110/2] via 10.0.13.2, Gi0/1")&&routes.Contains("O  10.0.23.0/24 [110/2] via 10.0.12.2, Gi0/0")&&
        routes.Contains("C  10.1.0.0/24 via Gi0/2")&&!routes.Contains("O  10.1.0.0/24"),routes);
    var direct=engine.Send(pc1,pc3.Network.IPv4);
    T(direct.Success,direct.Message);
    T(!direct.Steps.Any(st=>st.DeviceId==r2.Id),"took R2 although R1-R3 is cheaper");
    // Reading OSPF state and pinging change nothing.
    Eq(before,Persistence.Encode(l));
    // Raising R1's cost toward R3 moves traffic through R2.
    RCli(l,r1,"enable","configure terminal","interface Gi0/1","ip ospf cost 10","end");
    T(RShow(l,r1,"show ip route").Contains("O  10.3.0.0/24 [110/3] via 10.0.12.2, Gi0/0"),RShow(l,r1,"show ip route"));
    var around=engine.Send(pc1,pc3.Network.IPv4);
    T(around.Success&&around.Steps.Any(st=>st.DeviceId==r2.Id),around.Message);
    T(RShow(l,r1,"show ip ospf interface brief").Contains("Gi0/1       0     10.0.13.1/30        10    UP       1"),RShow(l,r1,"show ip ospf interface brief"));
    // Losing R1-R2 fails over to the costly direct link.
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","shutdown","end");
    T(RShow(l,r1,"show ip route").Contains("O  10.3.0.0/24 [110/11] via 10.0.13.2, Gi0/1"),RShow(l,r1,"show ip route"));
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.0.23.2"));
    T(engine.Send(pc1,pc3.Network.IPv4).Success);
    // Losing R2-R3 on the switch side leaves R2 reachable only through R1 once R1-R2 is back.
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","no shutdown","end");
    RCli(l,r3,"enable","configure terminal","interface Gi0/1","shutdown","end");
    T(RShow(l,r3,"show ip route").Contains("O  10.0.12.0/30 [110/2] via 10.0.13.1, Gi0/0"),RShow(l,r3,"show ip route"));
    RCli(l,r3,"enable","configure terminal","interface Gi0/1","no shutdown","end");
    // A static route for the same prefix wins (distance 1 beats 110) and hides the OSPF route.
    RCli(l,r1,"enable","configure terminal","ip route 10.3.0.0 255.255.255.0 10.0.13.2","end");
    routes=RShow(l,r1,"show ip route");
    T(routes.Contains("S  10.3.0.0/24 via 10.0.13.2")&&!routes.Contains("O  10.3.0.0/24"),routes);
    var stat=engine.Send(pc1,pc3.Network.IPv4);
    T(stat.Success&&!stat.Steps.Any(st=>st.DeviceId==r2.Id),stat.Message);
    RCli(l,r1,"enable","configure terminal","no ip route 10.3.0.0 255.255.255.0 10.0.13.2","end");
    // A more specific OSPF route still beats a shorter static default.
    RCli(l,r1,"enable","configure terminal","ip route 0.0.0.0 0.0.0.0 10.0.13.2","end");
    T(engine.Send(pc1,pc3.Network.IPv4).Steps.Any(st=>st.DeviceId==r2.Id));
    RCli(l,r1,"enable","configure terminal","no ip route 0.0.0.0 0.0.0.0 10.0.13.2","end");
    // A passive LAN is still advertised; a passive link loses its neighbor.
    RCli(l,r3,"enable","configure terminal","router ospf 1","passive-interface Gi0/2","end");
    T(RShow(l,r1,"show ip route").Contains("O  10.3.0.0/24 [110/3]"));
    T(RShow(l,r3,"show ip ospf interface brief").Contains("Gi0/2       0     10.3.0.1/24         1     PASSIVE  0"),RShow(l,r3,"show ip ospf interface brief"));
    RCli(l,r1,"enable","configure terminal","router ospf 1","passive-interface Gi0/0","end");
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.0.23.2")&&!RShow(l,r2,"show ip ospf neighbor").Contains("10.1.0.1"));
    T(RShow(l,r1,"show ip route").Contains("O  10.3.0.0/24 [110/11] via 10.0.13.2, Gi0/1"));
    // A configured router ID replaces the highest address.
    RCli(l,r1,"enable","configure terminal","router ospf 1","router-id 1.1.1.1","end");
    T(RShow(l,r1,"show ip ospf").Contains("with ID 1.1.1.1 (configured)"));
    T(RShow(l,r3,"show ip ospf neighbor").Contains("1.1.1.1"));
    // Removing a network statement stops OSPF on those interfaces; removing the process drops every OSPF route.
    RCli(l,r3,"enable","configure terminal","router ospf 1","no network 10.0.0.0 0.255.255.255 area 0","network 10.0.13.0 0.0.0.3 area 0","end");
    T(!RShow(l,r1,"show ip route").Contains("10.3.0.0/24"),RShow(l,r1,"show ip route"));
    RCli(l,r1,"enable","configure terminal","no router ospf 1","end");
    T(!RShow(l,r1,"show ip route").Contains("O  ")&&RShow(l,r1,"show ip ospf")=="OSPF is not configured. Use router ospf <process-id> in global configuration.");
    T(l.Links.All(k=>k.At(r1.Id).Ospf?.Passive is null),"passive-interface outlived the process");
    T(l.Links.Any(k=>k.Has(r1.Id)&&k.At(r1.Id).Ospf?.Cost==10),"interface cost was not kept");
    // Router-on-a-stick subinterfaces run OSPF too.
    var lab=new LabState();
    var a=lab.Add(DeviceKind.Router,0,0);var b=lab.Add(DeviceKind.Router,0,0);var sw=lab.Add(DeviceKind.Switch,0,0);
    lab.Connect(a,sw);lab.Connect(b,sw);
    new SwitchConsole(lab,sw).ConfigurePort("Gi1/0/1",true,1,[30]);new SwitchConsole(lab,sw).ConfigurePort("Gi1/0/2",true,1,[30]);
    RCli(lab,a,"enable","configure terminal","interface Gi0/0.30","encapsulation dot1q 30","ip address 10.30.0.1 255.255.255.0","ip ospf hello-interval 5","router ospf 7","network 10.30.0.0 0.0.0.255 area 0.0.0.0","end");
    RCli(lab,b,"enable","configure terminal","interface Gi0/0.30","encapsulation dot1q 30","ip address 10.30.0.2 255.255.255.0","ip ospf hello-interval 5","router ospf 9","network 10.30.0.2 0.0.0.0 area 0","end");
    T(RShow(lab,a,"show ip ospf neighbor").Contains("10.30.0.2       FULL     10.30.0.2       Gi0/0.30"),RShow(lab,a,"show ip ospf neighbor"));
}
static void OspfWithdrawalAndRecovery()
{
    var(l,r1,r2,r3,swt,pc1,pc3)=OspfLab();
    var engine=new NetworkEngine(l);   // one engine reused across every change below
    var r1Routes=RShow(l,r1,"show ip route");var r2Routes=RShow(l,r2,"show ip route");
    var r1Neighbors=RShow(l,r1,"show ip ospf neighbor");
    T(r1Routes.Contains("O  10.3.0.0/24 [110/2] via 10.0.13.2, Gi0/1"),r1Routes);
    T(engine.Send(pc1,pc3.Network.IPv4).Success);
    var r1r3=l.Links.Single(k=>k.Has(r1.Id)&&k.Has(r3.Id));
    var r3swt=l.Links.Single(k=>k.Has(r3.Id)&&k.Has(swt.Id));

    // A disabled cable fails over: R1 reaches R3's LAN through R2 and the switch.
    r1r3.Enabled=false;
    var routes=RShow(l,r1,"show ip route");
    T(routes.Contains("O  10.3.0.0/24 [110/3] via 10.0.12.2, Gi0/0")&&!routes.Contains("10.0.13.0/30"),routes);
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.0.13.2"));
    var around=engine.Send(pc1,pc3.Network.IPv4);
    T(around.Success&&around.Steps.Any(st=>st.DeviceId==r2.Id),around.Message);

    // With R3's other link down too, R3 is cut off: its routes are withdrawn everywhere, not left stale, and the ping fails.
    r3swt.Enabled=false;
    routes=RShow(l,r1,"show ip route");
    T(!routes.Contains("10.3.0.0/24")&&!routes.Contains("10.0.13.0/30"),routes);
    T(!RShow(l,r2,"show ip route").Contains("10.3.0.0/24"),RShow(l,r2,"show ip route"));
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.3.0.1"));
    var cut=engine.Send(pc1,pc3.Network.IPv4);
    T(!cut.Success,"reached an isolated router");
    T(cut.Steps.Count<=l.Devices.Count*2,"the failed ping looped");

    // Save and reopen mid-failure: the file holds configuration, not learned routes, and the copy is still withdrawn.
    var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".eits.json");
    try
    {
        Persistence.Write(file,l);
        var copy=Persistence.Read(file);
        Eq(Persistence.Encode(l),Persistence.Encode(copy));
        var c1=copy.Get(r1.Id);var c3=copy.Get(r3.Id);
        T(!RShow(copy,c1,"show ip route").Contains("10.3.0.0/24"));
        T(RShow(copy,c3,"show running-config").Contains("router ospf 1\n network 10.0.0.0 0.255.255.255 area 0"),RShow(copy,c3,"show running-config"));
        // Recovery in the reopened lab gives back exactly the original routes and neighbors.
        foreach(var k in copy.Links)k.Enabled=true;
        Eq(r1Routes,RShow(copy,c1,"show ip route"));
        Eq(r1Neighbors,RShow(copy,c1,"show ip ospf neighbor"));
        T(new NetworkEngine(copy).Send(copy.Get(pc1.Id),pc3.Network.IPv4).Success);
    }
    finally{File.Delete(file);}

    // Recovery in place, too.
    r1r3.Enabled=true;r3swt.Enabled=true;
    Eq(r1Routes,RShow(l,r1,"show ip route"));Eq(r2Routes,RShow(l,r2,"show ip route"));Eq(r1Neighbors,RShow(l,r1,"show ip ospf neighbor"));

    // A powered-off router withdraws everything it advertised; powering it on restores it.
    r3.Online=false;
    routes=RShow(l,r1,"show ip route");
    T(!routes.Contains("10.3.0.0/24")&&!routes.Contains("O  10.0.23.0/24 [110/2] via 10.0.13.2"),routes);
    T(routes.Contains("O  10.0.23.0/24 [110/2] via 10.0.12.2, Gi0/0"),routes);
    T(!engine.Send(pc1,pc3.Network.IPv4).Success);
    r3.Online=true;
    Eq(r1Routes,RShow(l,r1,"show ip route"));

    // A powered-off switch takes the R2-R3 segment down: that adjacency drops, 10.0.23.0/24 is withdrawn everywhere,
    // and R2 reaches R3's LAN through R1. R1's path to R3's LAN never used the switch.
    swt.Online=false;
    T(!RShow(l,r2,"show ip ospf neighbor").Contains("10.3.0.1"));
    T(RShow(l,r2,"show ip route").Contains("O  10.3.0.0/24 [110/3] via 10.0.12.1, Gi0/0"),RShow(l,r2,"show ip route"));
    routes=RShow(l,r1,"show ip route");
    T(!routes.Contains("10.0.23.0/24")&&routes.Contains("O  10.3.0.0/24 [110/2] via 10.0.13.2, Gi0/1"),routes);
    T(engine.Send(pc1,pc3.Network.IPv4).Success);
    swt.Online=true;
    Eq(r1Routes,RShow(l,r1,"show ip route"));
    Eq(r2Routes,RShow(l,r2,"show ip route"));

    // A router-side shutdown of both R3 links also withdraws, and no shutdown recovers.
    RCli(l,r3,"enable","configure terminal","interface Gi0/0","shutdown","interface Gi0/1","shutdown","end");
    T(!RShow(l,r1,"show ip route").Contains("10.3.0.0/24"));
    RCli(l,r3,"enable","configure terminal","interface Gi0/0","no shutdown","interface Gi0/1","no shutdown","end");
    Eq(r1Routes,RShow(l,r1,"show ip route"));
    T(engine.Send(pc1,pc3.Network.IPv4).Success);
}
static void OspfAdjacencyProblems()
{
    var(l,r1,r2,r3,swt,pc1,pc3)=OspfLab();
    // Hello and dead intervals must match; the interface view explains why.
    RCli(l,r2,"enable","configure terminal","interface Gi0/0","ip ospf hello-interval 5","end");
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.0.23.2       FULL     10.0.12.2"));
    var detail=RShow(l,r1,"show ip ospf interface");
    T(detail.Contains("No adjacency: RTR02 (10.0.12.2) uses hello 5, dead 20; this interface uses hello 10, dead 40. They must match."),detail);
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","ip ospf hello-interval 5","end");
    T(RShow(l,r1,"show ip ospf neighbor").Contains("10.0.12.2"));
    // Matching hello but different dead still fails; the default dead interval is four hellos.
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","ip ospf dead-interval 40","end");
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.0.12.2"));
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","no ip ospf dead-interval","end");
    RCli(l,r2,"enable","configure terminal","interface Gi0/0","no ip ospf hello-interval","end");
    RCli(l,r1,"enable","configure terminal","interface Gi0/0","no ip ospf hello-interval","end");
    T(RShow(l,r1,"show ip ospf neighbor").Contains("10.0.12.2"));
    T(l.Links.All(k=>k.PortA.Ospf is null&&k.PortB.Ospf is null),"defaults left empty OSPF settings");
    // A mask mismatch on the shared switch segment stops R2-R3.
    RCli(l,r3,"enable","configure terminal","interface Gi0/1","ip address 10.0.23.3 255.255.255.128","end");
    T(!RShow(l,r2,"show ip ospf neighbor").Contains("10.0.23.3"));
    T(RShow(l,r2,"show ip ospf interface").Contains("No adjacency: RTR03 (10.0.23.3/25) is on a different subnet or mask than 10.0.23.2/24."),RShow(l,r2,"show ip ospf interface"));
    RCli(l,r3,"enable","configure terminal","interface Gi0/1","ip address 10.0.23.3 255.255.255.0","end");
    // Duplicate router IDs prevent the adjacency.
    RCli(l,r1,"enable","configure terminal","router ospf 1","router-id 9.9.9.9","end");
    RCli(l,r2,"enable","configure terminal","router ospf 1","router-id 9.9.9.9","end");
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.0.12.2"));
    T(RShow(l,r1,"show ip ospf interface").Contains("has the same router ID, 9.9.9.9"));
    RCli(l,r2,"enable","configure terminal","router ospf 1","no router-id","end");
    T(RShow(l,r1,"show ip ospf neighbor").Contains("10.0.12.2"));
    // Neighbors need working layer 2: a VLAN mismatch on the switch splits R2 from R3 with no OSPF-level reason.
    new SwitchConsole(l,swt).ConfigurePort("Gi1/0/2",true,20,[]);
    T(!RShow(l,r2,"show ip ospf neighbor").Contains("10.0.23.3"));
    T(!RShow(l,r2,"show ip ospf interface").Contains("No adjacency"));
    new SwitchConsole(l,swt).ConfigurePort("Gi1/0/2",true,1,[]);
    T(RShow(l,r2,"show ip ospf neighbor").Contains("10.0.23.3"));
    // A port-security violation that err-disables R3's switch port takes the adjacency down too.
    Cli(l,swt,"enable","configure terminal","interface Gi1/0/2","switchport port-security","switchport port-security mac-address 0201.0000.0001","end");
    T(!new NetworkEngine(l).Send(r3,"10.0.23.2",learnArp:true).Success);
    T(!RShow(l,r2,"show ip ospf neighbor").Contains("10.0.23.3"));
    Cli(l,swt,"enable","configure terminal","interface Gi1/0/2","no switchport port-security","shutdown","no shutdown","end");
    T(RShow(l,r2,"show ip ospf neighbor").Contains("10.0.23.3"));
    // An err-disabled access port withdraws R2's LAN while R1-R2 stays FULL, and recovering the port restores it.
    var sw2=l.Add(DeviceKind.Switch,0,0);var lanLink=l.Connect(r2,sw2);
    RCli(l,r2,"enable","configure terminal","interface Gi0/2","ip address 10.2.0.1 255.255.255.0","router ospf 1","passive-interface Gi0/2","end");
    T(RShow(l,r1,"show ip route").Contains("O  10.2.0.0/24 [110/2] via 10.0.12.2, Gi0/0"),RShow(l,r1,"show ip route"));
    Cli(l,sw2,"enable","configure terminal","interface Gi1/0/1","switchport port-security","switchport port-security mac-address 0201.0000.0001","end");
    T(!new NetworkEngine(l).Send(r2,"10.2.0.50",learnArp:true).Success);
    T(new PortSecurity(l).ErrDisabled(sw2,lanLink));
    T(RShow(l,r1,"show ip ospf neighbor").Contains("10.0.23.2       FULL     10.0.12.2       Gi0/0"),RShow(l,r1,"show ip ospf neighbor"));
    T(!RShow(l,r1,"show ip route").Contains("10.2.0.0/24"),RShow(l,r1,"show ip route"));
    T(RShow(l,r2,"show ip ospf interface brief").Contains("Gi0/2       0     10.2.0.1/24         1     DOWN     0"),RShow(l,r2,"show ip ospf interface brief"));
    T(RShow(l,r2,"show ip interface brief").Contains("Gi0/2       10.2.0.1/24            down/down"),RShow(l,r2,"show ip interface brief"));
    Cli(l,sw2,"enable","configure terminal","interface Gi1/0/1","shutdown","no shutdown","end");
    T(RShow(l,r1,"show ip route").Contains("O  10.2.0.0/24 [110/2] via 10.0.12.2, Gi0/0"),RShow(l,r1,"show ip route"));
    // R1 and R2 share a LAN behind SWL. When only R1's access port is err-disabled, R1 drops its connected route and
    // reaches the LAN through R2 over the transit link (RFC 2328 16.1: a down interface contributes no stub link).
    var swl=l.Add(DeviceKind.Switch,0,0);var host=l.Add(DeviceKind.Computer,0,0);
    var r1Lan=l.Connect(r1,swl);l.Connect(r2,swl);l.Connect(host,swl);
    host.Network.IPv4="10.9.0.50";host.Network.Gateway4="10.9.0.2";
    RCli(l,r1,"enable","configure terminal","interface Gi0/3","ip address 10.9.0.1 255.255.255.0","end");
    RCli(l,r2,"enable","configure terminal","interface Gi0/3","ip address 10.9.0.2 255.255.255.0","end");
    T(RShow(l,r1,"show ip route").Contains("C  10.9.0.0/24 via Gi0/3"));
    Cli(l,swl,"enable","configure terminal","interface Gi1/0/1","switchport port-security","switchport port-security mac-address 0201.0000.0001","end");
    T(!new NetworkEngine(l).Send(r1,"10.9.0.50",learnArp:true).Success);
    T(new PortSecurity(l).ErrDisabled(swl,r1Lan));
    var shared=RShow(l,r1,"show ip route");
    T(!shared.Contains("C  10.9.0.0/24")&&shared.Contains("O  10.9.0.0/24 [110/2] via 10.0.12.2, Gi0/0"),shared);
    var viaR2=new NetworkEngine(l).Send(r1,"10.9.0.50");
    T(viaR2.Success&&viaR2.Steps.Any(st=>st.DeviceId==r2.Id),viaR2.Message);
    Cli(l,swl,"enable","configure terminal","interface Gi1/0/1","no switchport port-security","shutdown","no shutdown","end");
    T(RShow(l,r1,"show ip route").Contains("C  10.9.0.0/24 via Gi0/3"));
    // A router that is off, or whose network statement misses the interface, has no neighbor.
    r2.Online=false;
    T(!RShow(l,r1,"show ip ospf neighbor").Contains("10.0.12.2"));
    r2.Online=true;
    // A subnet mask typed as a wildcard is accepted, with a hint.
    var hint=RCli(l,r1,"enable","configure terminal","router ospf 1","network 10.1.0.0 255.255.255.0 area 0")[3];
    T(hint.Contains("For a /24 subnet, the wildcard is 0.0.0.255."),hint);
    // A router with OSPF but no addresses has no router ID.
    var lab=new LabState();var lone=lab.Add(DeviceKind.Router,0,0);
    RCli(lab,lone,"enable","configure terminal","router ospf 1","end");
    T(RShow(lab,lone,"show ip ospf").Contains("has no router ID"));
    T(RShow(lab,lone,"show ip ospf neighbor")=="No OSPF neighbors.");
    T(RShow(lab,lone,"show ip ospf interface").StartsWith("No interfaces run OSPF"));
}
static void DhcpScopeExclusions()
{
    var path=RepoFile(Path.Combine("docs","labs","dhcp-relay-two-vlan.eits.json"));
    var original=File.ReadAllText(path).ReplaceLineEndings("\n").TrimEnd();
    var lab=Persistence.Decode(original);
    string Encode(LabState l)=>Persistence.Encode(l).ReplaceLineEndings("\n").TrimEnd();
    Eq(original,Encode(lab)); // Old saves do not acquire an empty Exclusions field.
    Device D(string name)=>lab.Devices.Single(d=>d.Name==name);
    var server=D("SRV01");
    var staff=D("STAFF-PC01");
    var ops=D("OPS-PC01");
    var local=server.Server.Scope!;
    var remote=server.Server.DhcpScopes.Single(sc=>sc.Start=="10.10.10.100");
    var svc=new WindowsServices(lab);
    static void Reject(Action a,string error)
    {
        try{a();throw new Exception("The change should have been rejected.");}
        catch(InvalidOperationException ex){T(ex.Message.Contains(error,StringComparison.OrdinalIgnoreCase),ex.Message);}
    }

    // Reject malformed, backwards, out-of-scope and touching (overlapping) ranges without changing state.
    var before=Encode(lab);
    Reject(()=>svc.SetScopeExclusions(server,local,[new("not-an-ip","10.10.20.100")]),"non-overlapping");
    Reject(()=>svc.SetScopeExclusions(server,local,[new("10.10.20.103","10.10.20.101")]),"non-overlapping");
    Reject(()=>svc.SetScopeExclusions(server,local,[new("10.10.10.100","10.10.10.100")]),"within the scope");
    Reject(()=>svc.SetScopeExclusions(server,local,[new("10.10.20.100","10.10.20.101"),new("10.10.20.101","10.10.20.102")]),"non-overlapping");
    Reject(()=>svc.SetScopeExclusions(server,new DhcpScope(),[]),"existing DHCP scope");
    Eq(before,Encode(lab));

    svc.SetScopeExclusions(server,local,[new("10.10.20.100","10.10.20.100")]);
    Eq("10.10.20.100",local.Leases[ops.Id]); // Existing lease stays until the next renew.
    T(remote.Exclusions is null);
    Eq("10.10.20.101",svc.Renew(ops)); // Direct client skips its newly excluded old address.
    svc.SetScopeExclusions(server,remote,[new("10.10.10.100","10.10.10.101")]);
    RCli(lab,D("RTR01"),"enable","configure terminal","interface Gi0/0.10","no ip helper-address 10.10.20.20","ip helper-address 10.10.20.10","end");
    var offered=svc.AcquireLease(staff);
    T(offered.Relayed);Eq("10.10.10.102",offered.Address);
    Eq("10.10.20.101",svc.Renew(ops));

    // An explicit reservation wins over an exclusion, but the exclusion still blocks dynamic offers.
    svc.ReserveAddress(server,staff,"10.10.10.100");
    Eq("10.10.10.100",svc.Renew(staff));
    svc.SetScopeExclusions(server,local,[new(local.Start,local.End)]);
    before=Encode(lab);
    Reject(()=>svc.Renew(ops),"exhausted");
    Eq(before,Encode(lab)); // Exhaustion keeps the existing configuration and reservation unchanged.
    Eq("10.10.10.100",svc.Renew(staff)); // The exhausted local scope is independent.
    svc.SetScopeExclusions(server,local,[]);
    T(local.Exclusions is null);
    Eq("10.10.20.101",svc.Renew(ops));

    Reject(()=>svc.EditScope(server,remote,"10.10.10.101","10.10.10.149",24,remote.Gateway,remote.Dns),"Adjust the exclusions first");
    Eq("10.10.10.100",remote.Start);
    svc.EditScope(server,remote,"10.10.10.100","10.10.10.148",24,remote.Gateway,remote.Dns);
    remote=server.Server.DhcpScopes.Single(sc=>sc.Start=="10.10.10.100");
    Eq("10.10.10.101",remote.Exclusions!.Single().End);
    Eq("10.10.10.100",remote.Reservations![staff.Id]);

    var good=Encode(lab);
    lab=Persistence.Decode(good);
    Eq(good,Encode(lab));
    server=D("SRV01"); staff=D("STAFF-PC01");
    svc=new WindowsServices(lab);
    remote=server.Server.DhcpScopes.Single(sc=>sc.Start=="10.10.10.100");
    Eq("10.10.10.100",svc.Renew(staff));
    Eq("10.10.10.100",remote.Exclusions!.Single().Start);
    remote.Exclusions=[new("10.10.11.100","10.10.11.102")];
    try{Persistence.Decode(Encode(lab));throw new Exception("The loader accepted an invalid exclusion.");}
    catch(InvalidDataException){}
}

static void DhcpRelayDiagnostics()
{
    // Synthetic variants of the shipped DHCP relay lab (the file on disk is only read).
    LabState Open()=>Persistence.Read(RepoFile(Path.Combine("docs","labs","dhcp-relay-two-vlan.eits.json")));
    Device D(LabState lab,string name)=>lab.Devices.Single(d=>d.Name==name);
    string Renew(LabState lab)=>new LabShell(lab).Run(D(lab,"STAFF-PC01"),"ipconfig /renew");
    void Helper(LabState lab,string to)=>RCli(lab,D(lab,"RTR01"),"enable","configure terminal","interface Gi0/0.10","no ip helper-address 10.10.20.20","ip helper-address "+to,"end");
    const string NoService="ERROR: No DHCP offer: FS01 (10.10.20.20) answered the relay, but it runs no DHCP service: it has no DHCP scopes.";

    // 1. The helper reaches FS01, a server with no DHCP role: "no DHCP service", not a missing scope.
    var l=Open();
    Eq(NoService,Renew(l));
    T(!Renew(l).Contains("matching DHCP scope"));Eq("",D(l,"STAFF-PC01").Network.IPv4);

    // 2. FS01 runs DHCP, but only for another subnet: the old "no matching scope" message, unchanged, and not "no service".
    l=Open();
    new WindowsServices(l).SetScope(D(l,"FS01"),"10.10.30.100","10.10.30.149",24,"10.10.30.1","10.10.20.10");
    Eq("ERROR: No DHCP offer: FS01: no matching DHCP scope for 10.10.10.1.",Renew(l));
    Eq("",D(l,"STAFF-PC01").Network.IPv4);
    Eq(0,D(l,"FS01").Server.DhcpScopes.Single().Leases.Count);

    // 3. Unchanged: a helper that reaches a PC (not a server), and a helper nobody answers.
    l=Open();Helper(l,"10.10.20.100");                   // OPS-PC01
    T(Renew(l).Contains("Helper destination is not a simulated DHCP server."),Renew(l));
    l=Open();Helper(l,"10.10.20.99");
    var lost=Renew(l);T(lost.StartsWith("ERROR: No DHCP offer: RTR01 Gi0/0.10 to 10.10.20.99:")&&!lost.Contains("DHCP service"),lost);

    // 4. Success output, lease and log are byte-for-byte what main printed before this change.
    l=Open();Helper(l,"10.10.20.10");
    var expected=string.Join(Environment.NewLine,
        "DHCP lease: 10.10.10.100",
        "STAFF-PC01: DHCPDISCOVER broadcast on the local segment.",
        "SW01 [VLAN 10]",
        "RTR01 [802.1Q VLAN 10]",
        "RTR01 Gi0/0.10: relay forwards to 10.10.20.10 (giaddr 10.10.10.1).",
        "ARP 10.10.20.10: SW01 [VLAN 20] → SRV01",
        "DHCP reply from SRV01 to relay 10.10.10.1.",
        "ARP 10.10.20.1: SW01 [VLAN 20] → RTR01 [802.1Q VLAN 20]",
        "SRV01: offer → request → ACK 10.10.10.100/24 from scope 10.10.10.100–10.10.10.149.");
    Eq(expected,Renew(l));Eq(expected,Renew(l));        // a second renew keeps the same lease
    var pc=D(l,"STAFF-PC01").Network;
    T(pc.IPv4=="10.10.10.100"&&pc.Prefix4==24&&pc.Gateway4=="10.10.10.1"&&pc.Dns=="10.10.20.10");
    var leases=D(l,"SRV01").Server.DhcpScopes.SelectMany(sc=>sc.Leases.Values).Order().ToArray();
    T(leases.SequenceEqual(["10.10.10.100","10.10.20.100"]),string.Join(",",leases));
    Eq("DHCP discover → offer → request → ACK: 10.10.10.100/24 from SRV01.",l.Events.Last().Message);
    // A local (non-relayed) lease is unchanged too.
    T(new LabShell(l).Run(D(l,"OPS-PC01"),"ipconfig /renew")=="DHCP lease: 10.10.20.100");
}
static void OspfPersistence()
{
    // Labs without OSPF keep exactly their old file shape.
    var(plain,_,_,_,_,_,_)=OspfLab(false);
    T(!Persistence.Encode(plain).Contains("Ospf",StringComparison.Ordinal));
    var(l,r1,r2,r3,_,pc1,pc3)=OspfLab();
    // Invalid input is rejected without changing the lab.
    var before=Persistence.Encode(l);
    var cli=new RouterConsole(l,r1);
    foreach(var line in new[]{"enable","configure terminal"})T(cli.Execute(line).Succeeded);
    void No(string line,string text){var r=cli.Execute(line);T(!r.Succeeded&&r.Text.Contains(text),$"{line}: {r.Text}");}
    No("router ospf 0","from 1 to 65535");No("router ospf 65536","from 1 to 65535");No("router ospf x","from 1 to 65535");
    No("router ospf 2","already runs OSPF process 1");No("no router ospf 2","not configured");
    No("network 10.0.0.0 0.0.0.255 area 0","Unsupported command");No("router-id 1.1.1.1","Unsupported command");
    T(cli.Execute("router ospf 1").Succeeded);
    No("network 10.0.0.0 0.0.0.255 area 1","use area 0");No("network 10.0.0 0.0.0.255 area 0","wildcard-mask");No("network 2001:db8:: 0.0.0.255 area 0","wildcard-mask");
    No("no network 10.9.0.0 0.0.0.255 area 0","No matching network");
    No("router-id 0.0.0.0","other than 0.0.0.0");No("router-id 1.1.1","dotted IPv4");
    No("passive-interface Gi0/9","Interface not found");
    T(cli.Execute("interface Gi0/0").Succeeded);
    No("ip ospf cost 0","from 1 to 65535");No("ip ospf cost 65536","from 1 to 65535");No("ip ospf hello-interval -1","from 1 to 65535");
    No("ip ospf dead-interval x","from 1 to 65535");No("no ip ospf priority","Use ip ospf cost");
    T(cli.Execute("interface Gi0/0.40").Succeeded);No("ip ospf cost 5","encapsulation dot1q");
    Eq(before,Persistence.Encode(l));
    // A network statement is stored masked by its wildcard and only once.
    RCli(l,r1,"enable","configure terminal","router ospf 1","network 10.1.0.77 0.0.0.255 area 0","network 10.1.0.0 0.0.0.255 area 0","end");
    T(r1.Ospf!.Networks.Count(n=>n.Address=="10.1.0.0")==1);
    RCli(l,r1,"enable","configure terminal","router ospf 1","no network 10.1.0.5 0.0.0.255 area 0","end");
    // Running-config shows the interface and process settings in IOS order.
    RCli(l,r1,"enable","configure terminal","interface Gi0/1","ip ospf cost 10","ip ospf hello-interval 5","ip ospf dead-interval 15",
        "router ospf 1","router-id 1.1.1.1","passive-interface Gi0/2","end");
    var running=RShow(l,r1,"show running-config");
    T(running.Contains("interface Gi0/1\n ip address 10.0.13.1/30\n ip ospf cost 10\n ip ospf hello-interval 5\n ip ospf dead-interval 15\n no shutdown")&&
        running.Contains("router ospf 1\n router-id 1.1.1.1\n passive-interface Gi0/2\n network 10.0.0.0 0.255.255.255 area 0\n!"),running);
    // Settings survive save and reopen and still route.
    var copy=Persistence.Decode(Persistence.Encode(l));
    Eq(RShow(l,r1,"show ip route"),RShow(copy,copy.Get(r1.Id),"show ip route"));
    T(new NetworkEngine(copy).Send(copy.Get(pc1.Id),pc3.Network.IPv4).Success);
    // Startup-config captures them; reload restores them.
    var saved=RCli(l,r1,"enable","copy running-config startup-config","show startup-config")[2];
    T(saved.Contains("router ospf 1")&&saved.Contains(" ip ospf cost 10")&&saved.Contains(" passive-interface Gi0/2"),saved);
    RCli(l,r1,"enable","configure terminal","no router ospf 1","interface Gi0/1","no ip ospf cost","no ip ospf hello-interval","no ip ospf dead-interval","end");
    T(r1.Ospf is null&&l.Links.All(k=>k.At(r1.Id).Ospf is null||!k.Has(r1.Id)));
    T(RCli(l,r1,"enable","reload confirm")[1].Contains("Restored"));
    Eq(running,RShow(l,r1,"show running-config"));
    // A startup-config saved before OSPF clears it on reload, as it would on a real router.
    var(old,o1,_,_,_,_,_)=OspfLab(false);
    RCli(old,o1,"enable","copy running-config startup-config","configure terminal","router ospf 1","network 10.0.0.0 0.255.255.255 area 0","end");
    RCli(old,o1,"enable","reload confirm");T(o1.Ospf is null);
    // Bad lab files are rejected when opened.
    void Bad(Action<LabState> edit)
    {
        var(lab,_,_,_,_,_,_)=OspfLab();
        Persistence.Decode(Persistence.Encode(lab));
        edit(lab);
        Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    }
    Device R(LabState lab,int n)=>lab.Devices.Where(d=>d.Kind==DeviceKind.Router).ElementAt(n);
    Port P(LabState lab)=>lab.Links[0].At(R(lab,0).Id);
    Bad(lab=>R(lab,0).Ospf!.ProcessId=0);Bad(lab=>R(lab,0).Ospf!.ProcessId=65536);
    Bad(lab=>R(lab,0).Ospf!.RouterId="0.0.0.0");Bad(lab=>R(lab,0).Ospf!.RouterId="1.1.1");Bad(lab=>R(lab,0).Ospf!.RouterId="2001:db8::1");
    Bad(lab=>R(lab,0).Ospf!.Networks=null!);Bad(lab=>R(lab,0).Ospf!.Networks.Add(null!));
    Bad(lab=>R(lab,0).Ospf!.Networks[0]=new("10.1.2.3","0.255.255.255"));
    Bad(lab=>R(lab,0).Ospf!.Networks.Add(new("10.0.0.0","0.255.255.255")));
    Bad(lab=>R(lab,0).Ospf!.Networks[0]=new("10.0.0.0","bad"));
    Bad(lab=>R(lab,0).Ospf!.Networks.AddRange(Enumerable.Range(1,OspfProcess.MaxNetworks).Select(i=>new OspfNetwork($"172.16.{i}.0","0.0.0.255"))));
    Bad(lab=>lab.Devices.First(d=>d.Kind==DeviceKind.Switch).Ospf=new());
    Bad(lab=>lab.Links.First(k=>lab.Get(k.A).Kind==DeviceKind.Switch||lab.Get(k.B).Kind==DeviceKind.Switch).PortB.Ospf=new(){Cost=5});
    Bad(lab=>P(lab).Ospf=new());Bad(lab=>P(lab).Ospf=new(){Cost=0});Bad(lab=>P(lab).Ospf=new(){Hello=65536});
    Bad(lab=>P(lab).Ospf=new(){Dead=-1});Bad(lab=>P(lab).Ospf=new(){Passive=false});
    Bad(lab=>P(lab).Subinterfaces=[new(){Vlan=10,Ospf=new(){Cost=0}}]);
    Bad(lab=>R(lab,0).StartupConfig=new(R(lab,0).Name,[],[],null,new(){ProcessId=0}));
    Bad(lab=>{var sw=lab.Devices.First(d=>d.Kind==DeviceKind.Switch);sw.StartupConfig=new(sw.Name,[],[],null,new());});
    Bad(lab=>R(lab,0).StartupConfig=new(R(lab,0).Name,[new(lab.Links[0].Id,true,1,[],new()){Ospf=new()}],[]));
    // Numeric or misspelled JSON values are rejected by the strict reader.
    var text=Persistence.Encode(l);
    Reject(()=>Persistence.Decode(text.Replace("\"ProcessId\": 1","\"ProcessId\": \"1\"")));
}
/// <summary>
/// PC01 10.1.0.10 and PC02 10.1.0.11 sit behind RTR01 (Gi0/0 10.1.0.1/24 via SWI). RTR01 Gi0/1 203.0.113.1/24 faces the ISP
/// router RTR02 (Gi0/0 203.0.113.2/24), whose Gi0/1 198.51.100.1/24 serves SRV01 198.51.100.10 through SWO. RTR01 has a default
/// route to the ISP; the ISP has no route to the private 10.1.0.0/24.
/// </summary>
static (LabState l,Device edge,Device isp,Device pc1,Device pc2,Device srv) NatLab(bool nat=true)
{
    var l=new LabState();
    var edge=l.Add(DeviceKind.Router,0,0);var isp=l.Add(DeviceKind.Router,0,0);
    var swi=l.Add(DeviceKind.Switch,0,0);var swo=l.Add(DeviceKind.Switch,0,0);
    var pc1=l.Add(DeviceKind.Computer,0,0);var pc2=l.Add(DeviceKind.Computer,0,0);var srv=l.Add(DeviceKind.Server,0,0);
    l.Connect(edge,swi);l.Connect(edge,isp);l.Connect(isp,swo);
    l.Connect(pc1,swi);l.Connect(pc2,swi);l.Connect(srv,swo);
    pc1.Network.IPv4="10.1.0.10";pc1.Network.Gateway4="10.1.0.1";
    pc2.Network.IPv4="10.1.0.11";pc2.Network.Gateway4="10.1.0.1";
    srv.Network.IPv4="198.51.100.10";srv.Network.Gateway4="198.51.100.1";
    RCli(l,edge,"enable","configure terminal","interface Gi0/0","ip address 10.1.0.1 255.255.255.0","interface Gi0/1","ip address 203.0.113.1 255.255.255.0",
        "exit","ip route 0.0.0.0 0.0.0.0 203.0.113.2","end");
    RCli(l,isp,"enable","configure terminal","interface Gi0/0","ip address 203.0.113.2 255.255.255.0","interface Gi0/1","ip address 198.51.100.1 255.255.255.0","end");
    if(nat)RCli(l,edge,"enable","configure terminal","interface Gi0/0","ip nat inside","interface Gi0/1","ip nat outside","exit",
        "ip nat inside source static 10.1.0.10 203.0.113.10","end");
    return(l,edge,isp,pc1,pc2,srv);
}
static void NatTranslates()
{
    // Without NAT the private source has no return route at the ISP.
    var(plain,_,_,ppc1,_,psrv)=NatLab(false);
    var lost=new NetworkEngine(plain).Send(ppc1,psrv.Network.IPv4);
    T(!lost.Success&&lost.Message.Contains("RTR02 has no route to 10.1.0.10"),lost.Message);
    var(l,edge,isp,pc1,pc2,srv)=NatLab();
    var engine=new NetworkEngine(l);
    var before=Persistence.Encode(l);
    // Inside to outside: the source becomes the global address, and the reply is translated back (RFC 3022 §2.1).
    var outbound=engine.Send(pc1,srv.Network.IPv4);
    T(outbound.Success,outbound.Message);
    T(outbound.Trace.Contains("RTR01: NAT inside source 10.1.0.10 → 203.0.113.10")&&outbound.Trace.Contains("RTR01: NAT destination 203.0.113.10 → 10.1.0.10"),string.Join("\n",outbound.Trace));
    T(outbound.Trace.Contains("SRV01  198.51.100.10 → 203.0.113.10  Icmp")||outbound.Trace.Any(t=>t.Contains("ARP 203.0.113.10")),string.Join("\n",outbound.Trace));
    // Outside to inside: the global address reaches PC01, because RTR01 answers ARP for it on the outside subnet.
    var inbound=engine.Send(srv,"203.0.113.10");
    T(inbound.Success&&inbound.ResponderId==pc1.Id&&inbound.Message=="PC01 replied from 203.0.113.10.",inbound.Message);
    // The inside local address stays unreachable from outside, and PC02 has no mapping.
    T(!engine.Send(srv,"10.1.0.10").Success);
    var unmapped=engine.Send(pc2,srv.Network.IPv4);
    T(!unmapped.Success&&unmapped.Message.Contains("RTR02 has no route to 10.1.0.11"),unmapped.Message);
    // Inside-to-inside traffic is not translated.
    var local=engine.Send(pc1,pc2.Network.IPv4);
    T(local.Success&&!local.Trace.Any(t=>t.Contains("NAT")),string.Join("\n",local.Trace));
    // Pings and checks never change the lab.
    Eq(before,Persistence.Encode(l));
    // Translation needs both roles: no outside interface, or swapped roles, break it.
    RCli(l,edge,"enable","configure terminal","interface Gi0/1","no ip nat outside","end");
    T(!engine.Send(pc1,srv.Network.IPv4).Success&&!engine.Send(srv,"203.0.113.10").Success);
    RCli(l,edge,"enable","configure terminal","interface Gi0/1","ip nat inside","interface Gi0/0","ip nat outside","end");
    T(!engine.Send(pc1,srv.Network.IPv4).Success);
    RCli(l,edge,"enable","configure terminal","interface Gi0/0","ip nat inside","interface Gi0/1","ip nat outside","end");
    T(engine.Send(pc1,srv.Network.IPv4).Success);
    // A global address outside the outside subnet needs a route to the NAT router; no ARP is answered for it.
    RCli(l,edge,"enable","configure terminal","no ip nat inside source static 10.1.0.10 203.0.113.10","ip nat inside source static 10.1.0.10 192.0.2.10","end");
    T(!engine.Send(pc1,srv.Network.IPv4).Success);
    RCli(l,isp,"enable","configure terminal","ip route 192.0.2.0 255.255.255.0 203.0.113.1","end");
    var routed=engine.Send(pc1,srv.Network.IPv4);
    T(routed.Success&&routed.Trace.Contains("RTR01: NAT inside source 10.1.0.10 → 192.0.2.10"),routed.Message);
    T(engine.Send(srv,"192.0.2.10").ResponderId==pc1.Id);
    // A console ping learns the translated neighbor in ARP without storing any NAT state.
    RCli(l,edge,"enable","configure terminal","no ip nat inside source static 10.1.0.10 192.0.2.10","ip nat inside source static 10.1.0.10 203.0.113.10","end");
    T(engine.Send(srv,"203.0.113.10",learnArp:true).Success);
    var arp=new NetworkEngine(l).ArpEntries(isp);
    T(arp.Any(a=>a.Address=="203.0.113.10"),string.Join(",",arp.Select(a=>a.Address)));
    // A second mapping works for PC02, and OSPF-learned or static routing is unaffected.
    RCli(l,edge,"enable","configure terminal","ip nat inside source static 10.1.0.11 203.0.113.11","end");
    T(engine.Send(pc2,srv.Network.IPv4).Success&&engine.Send(srv,"203.0.113.11").ResponderId==pc2.Id);
    var table=RShow(l,edge,"show ip nat translations");
    T(table.Contains("---  203.0.113.10      10.1.0.10         ---               ---")&&table.Contains("Inside interfaces: Gi0/0")&&table.Contains("Outside interfaces: Gi0/1"),table);
    // Router-on-a-stick: a subinterface can be the inside interface.
    RCli(l,edge,"enable","configure terminal","interface Gi0/0","no ip nat inside","interface Gi0/0.5","encapsulation dot1q 5","ip nat inside","end");
    T(RShow(l,edge,"show ip nat translations").Contains("Inside interfaces: Gi0/0.5"));
    T(!engine.Send(pc1,srv.Network.IPv4).Success,"untagged LAN translated without an inside role");
}
static void NatConflictsOspfAndReopen()
{
    // A global that is one of the router's own addresses is refused, inside or outside.
    var(l,edge,isp,pc1,pc2,srv)=NatLab();
    var cli=new RouterConsole(l,edge);cli.Execute("enable");cli.Execute("configure terminal");
    var own=cli.Execute("ip nat inside source static 10.1.0.11 203.0.113.1");
    T(!own.Succeeded&&own.Text.Contains("this router's own address on Gi0/1"),own.Text);
    own=cli.Execute("ip nat inside source static 10.1.0.11 10.1.0.1");
    T(!own.Succeeded&&own.Text.Contains("own address on Gi0/0"),own.Text);
    T(edge.NatStatics!.Count==1);
    // If the outside interface is later readdressed onto the global, the router keeps its own address.
    RCli(l,edge,"enable","configure terminal","interface Gi0/1","ip address 203.0.113.10 255.255.255.0","end");
    var engine=new NetworkEngine(l);
    var hit=engine.Send(isp,"203.0.113.10");
    T(hit.Success&&hit.ResponderId==edge.Id,hit.Message);
    RCli(l,edge,"enable","configure terminal","interface Gi0/1","ip address 203.0.113.1 255.255.255.0","end");
    T(engine.Send(isp,"203.0.113.10").ResponderId==pc1.Id);
    // A global that another device already uses (here the ISP's own address) is accepted, as IOS would, but the failure says where the reply went.
    RCli(l,edge,"enable","configure terminal","ip nat inside source static 10.1.0.11 203.0.113.2","end");
    var clash=engine.Send(pc2,srv.Network.IPv4);
    T(!clash.Success&&clash.Message=="Reply failed: the reply to 203.0.113.2 reached RTR02 instead of PC02",clash.Message);
    T(engine.Send(pc1,srv.Network.IPv4).Success,"one bad mapping broke another");
    RCli(l,edge,"enable","configure terminal","no ip nat inside source static 10.1.0.11 203.0.113.2","end");

    // NAT over OSPF: the edge learns the server LAN from the ISP; the private LAN is not advertised, so only mapped hosts get replies.
    var(o,oedge,oisp,opc1,opc2,osrv)=NatLab();
    RCli(o,oedge,"enable","configure terminal","no ip route 0.0.0.0 0.0.0.0 203.0.113.2","router ospf 1","network 203.0.113.0 0.0.0.255 area 0","end");
    RCli(o,oisp,"enable","configure terminal","router ospf 1","network 0.0.0.0 255.255.255.255 area 0","end");
    T(RShow(o,oedge,"show ip route").Contains("O  198.51.100.0/24 [110/2] via 203.0.113.2, Gi0/1"),RShow(o,oedge,"show ip route"));
    T(!RShow(o,oisp,"show ip route").Contains("10.1.0.0"),RShow(o,oisp,"show ip route"));
    var oengine=new NetworkEngine(o);
    var through=oengine.Send(opc1,osrv.Network.IPv4);
    T(through.Success&&through.Trace.Contains("RTR01: NAT inside source 10.1.0.10 → 203.0.113.10"),through.Message);
    T(oengine.Send(osrv,"203.0.113.10").ResponderId==opc1.Id);
    T(oengine.Send(opc2,osrv.Network.IPv4).Message.Contains("RTR02 has no route to 10.1.0.11"));
    // The outside link fails: the OSPF route is withdrawn and translation can't help; recovery restores both directions.
    var outside=o.Links.Single(k=>k.Has(oedge.Id)&&k.Has(oisp.Id));
    outside.Enabled=false;
    var down=oengine.Send(opc1,osrv.Network.IPv4);
    T(!down.Success&&down.Message.Contains("RTR01 has no route to 198.51.100.10"),down.Message);
    T(!oengine.Send(osrv,"203.0.113.10").Success);
    outside.Enabled=true;
    T(oengine.Send(opc1,osrv.Network.IPv4).Success&&oengine.Send(osrv,"203.0.113.10").ResponderId==opc1.Id);

    // Save and reopen from a file: mappings, roles and OSPF come back, and both directions translate again.
    var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".eits.json");
    try
    {
        Persistence.Write(file,o);
        var copy=Persistence.Read(file);
        Eq(Persistence.Encode(o),Persistence.Encode(copy));
        var c=new NetworkEngine(copy);
        T(c.Send(copy.Get(opc1.Id),osrv.Network.IPv4).Success);
        T(c.Send(copy.Get(osrv.Id),"203.0.113.10").ResponderId==opc1.Id);
        Eq(RShow(o,oedge,"show ip nat translations"),RShow(copy,copy.Get(oedge.Id),"show ip nat translations"));
        Eq(RShow(o,oedge,"show ip route"),RShow(copy,copy.Get(oedge.Id),"show ip route"));
        T(!File.ReadAllText(file).Contains("Translation",StringComparison.Ordinal),"a translation table was saved");
    }
    finally{File.Delete(file);}
}
static void NatPersistence()
{
    var(plain,_,_,_,_,_)=NatLab(false);
    T(!Persistence.Encode(plain).Contains("Nat",StringComparison.Ordinal));
    var(l,edge,isp,pc1,pc2,srv)=NatLab();
    var before=Persistence.Encode(l);
    var cli=new RouterConsole(l,edge);
    foreach(var line in new[]{"enable","configure terminal"})T(cli.Execute(line).Succeeded);
    void No(string line,string text){var r=cli.Execute(line);T(!r.Succeeded&&r.Text.Contains(text),$"{line}: {r.Text}");}
    No("ip nat inside source static 10.1.0.10 203.0.113.99","already translated to 203.0.113.10");
    No("ip nat inside source static 10.1.0.99 203.0.113.10","already used for 10.1.0.10");
    No("ip nat inside source static 10.1.0.20 10.1.0.20","must differ");
    No("ip nat inside source static 203.0.113.10 203.0.113.20","both an inside local and an inside global");
    No("ip nat inside source static 10.1.0.20 224.0.0.5","unicast IPv4");No("ip nat inside source static 0.0.0.0 203.0.113.20","unicast IPv4");
    No("ip nat inside source static 10.1.0 203.0.113.20","dotted IPv4");No("ip nat inside source static 2001:db8::1 203.0.113.20","dotted IPv4");
    No("no ip nat inside source static 10.1.0.20 203.0.113.20","No matching static NAT");
    No("ip nat inside","Unsupported command");
    T(cli.Execute("interface Gi0/0").Succeeded);
    No("ip nat sideways","Use ip nat inside or ip nat outside");No("no ip nat outside","not a NAT outside interface");
    T(cli.Execute("interface Gi0/0.7").Succeeded);No("ip nat inside","encapsulation dot1q");
    Eq(before,Persistence.Encode(l));
    // Running-config shows interface roles and the static entries.
    var running=RShow(l,edge,"show running-config");
    T(running.Contains("interface Gi0/0\n ip address 10.1.0.1/24\n ip nat inside\n no shutdown")&&running.Contains(" ip nat outside\n")&&
        running.Contains("ip nat inside source static 10.1.0.10 203.0.113.10\nip route 0.0.0.0/0 203.0.113.2"),running);
    // Save and reopen keep translating.
    var copy=Persistence.Decode(Persistence.Encode(l));
    T(new NetworkEngine(copy).Send(copy.Get(srv.Id),"203.0.113.10").ResponderId==pc1.Id);
    // Startup-config captures NAT; reload restores it after it is removed.
    RCli(l,edge,"enable","copy running-config startup-config");
    RCli(l,edge,"enable","configure terminal","no ip nat inside source static 10.1.0.10 203.0.113.10","interface Gi0/0","no ip nat inside","interface Gi0/1","no ip nat outside","end");
    T(edge.NatStatics is null&&l.Links.All(k=>!k.Has(edge.Id)||k.At(edge.Id).Nat is null));
    RCli(l,edge,"enable","reload confirm");
    Eq(running,RShow(l,edge,"show running-config"));
    T(new NetworkEngine(l).Send(pc1,srv.Network.IPv4).Success);
    // Bad lab files are rejected.
    void Bad(Action<LabState> edit)
    {
        var(lab,_,_,_,_,_)=NatLab();
        Persistence.Decode(Persistence.Encode(lab));
        edit(lab);
        Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    }
    Device E(LabState lab)=>lab.Devices.First(d=>d.Kind==DeviceKind.Router);
    Bad(lab=>E(lab).NatStatics=[]);Bad(lab=>E(lab).NatStatics!.Add(null!));
    Bad(lab=>E(lab).NatStatics!.Add(new("10.1.0.10","203.0.113.50")));Bad(lab=>E(lab).NatStatics!.Add(new("10.1.0.50","203.0.113.10")));
    Bad(lab=>E(lab).NatStatics!.Add(new("10.1.0.50","10.1.0.50")));Bad(lab=>E(lab).NatStatics!.Add(new("203.0.113.10","203.0.113.60")));
    Bad(lab=>E(lab).NatStatics!.Add(new("10.1.0.050","203.0.113.60")));Bad(lab=>E(lab).NatStatics!.Add(new("10.1.0.60","255.255.255.255")));
    Bad(lab=>E(lab).NatStatics!.Add(new("127.0.0.1","203.0.113.60")));Bad(lab=>E(lab).NatStatics!.Add(new(null!,"203.0.113.60")));
    Bad(lab=>E(lab).NatStatics!.AddRange(Enumerable.Range(1,Nat.MaxStatics).Select(i=>new NatStatic($"10.2.{i/250}.{i%250+1}",$"198.18.{i/250}.{i%250+1}"))));
    Bad(lab=>lab.Devices.First(d=>d.Kind==DeviceKind.Switch).NatStatics=[new("10.1.0.20","203.0.113.20")]);
    Bad(lab=>lab.Links.First(k=>lab.Get(k.B).Kind==DeviceKind.Switch&&lab.Get(k.A).Kind==DeviceKind.Router).PortB.Nat=NatRole.Inside);
    Bad(lab=>lab.Links.First(k=>lab.Get(k.A).Kind==DeviceKind.Computer||lab.Get(k.B).Kind==DeviceKind.Computer).PortA.Nat=NatRole.Outside);
    Bad(lab=>E(lab).StartupConfig=new(E(lab).Name,[],[],null,null,[]));
    Bad(lab=>{var sw=lab.Devices.First(d=>d.Kind==DeviceKind.Switch);sw.StartupConfig=new(sw.Name,[],[],null,null,[new("10.1.0.20","203.0.113.20")]);});
    Bad(lab=>{var sw=lab.Devices.First(d=>d.Kind==DeviceKind.Switch);sw.StartupConfig=new(sw.Name,[new(lab.Links.First(k=>k.Has(sw.Id)).Id,true,1,[],new()){Nat=NatRole.Inside}],[]);});
    var text=Persistence.Encode(l);
    T(text.Contains("\"Nat\": \"Inside\""));
    Reject(()=>Persistence.Decode(text.Replace("\"Nat\": \"Inside\"","\"Nat\": \"0\"")));
    Reject(()=>Persistence.Decode(text.Replace("\"Nat\": \"Inside\"","\"Nat\": \"Inside, Outside\"")));
}
static void LacpPersistence()
{
    // Labs without port-channels keep exactly their old file shape.
    var(plain,_,_,_,_,_,_)=LacpLab();
    T(!Persistence.Encode(plain).Contains("Channel",StringComparison.Ordinal));
    var(l,s1,s2,pcs,srv,m1,m2)=LacpLab();
    Bundle(l,s1,"active","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"passive","Gi1/0/1","Gi1/0/2");
    var text=Persistence.Encode(l);
    T(text.Contains("\"ChannelMode\": \"Passive\""),text);
    var copy=Persistence.Decode(text);var c1=copy.Get(s1.Id);
    Eq(Summary(l,s1),Summary(copy,c1));
    T(new NetworkEngine(copy).Send(copy.Get(pcs[3].Id),srv.Network.IPv4).Success);
    // Startup-config keeps channel groups; reload restores them by cable identity.
    var saved=Cli(l,s1,"enable","copy running-config startup-config","show startup-config");
    T(saved[2].Contains(" channel-group 1 mode active"),saved[2]);
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/1","no channel-group","interface Gi1/0/2","no channel-group","end");
    T(Summary(l,s1).StartsWith("No port-channels"));
    var reopened=Persistence.Decode(Persistence.Encode(l));var r1=reopened.Get(s1.Id);
    T(Cli(reopened,r1,"enable","reload confirm")[1].Contains("Restored"));
    T(Summary(reopened,r1).Contains("Gi1/0/1(P) Gi1/0/2(P)"),Summary(reopened,r1));
    // A reload whose saved groups would clash with a newer port's mode changes nothing.
    var r2=reopened.Get(s2.Id);var extra=reopened.Links.Single(x=>x.Id==m1.Id);
    Cli(reopened,r1,"enable","configure terminal","interface Gi1/0/1","no channel-group","interface Gi1/0/2","no channel-group","end");
    var newer=reopened.Connect(r1,r2);
    Cli(reopened,r1,"enable","configure terminal","interface Gi1/0/7","channel-group 1 mode on","end");
    var clash=new SwitchConsole(reopened,r1);T(clash.Execute("enable").Succeeded);
    var refused=clash.Execute("reload confirm");T(!refused.Succeeded&&refused.Text.Contains("conflict"),refused.Text);
    T(extra.At(r1.Id).ChannelGroup is null&&newer.At(r1.Id).ChannelMode==ChannelMode.On);
    // Bad lab files are rejected when opened.
    void Bad(Action<LabState> edit)
    {
        var(lab,a,b,_,_,x,y)=LacpLab();
        Bundle(lab,a,"active","Gi1/0/1","Gi1/0/2");Bundle(lab,b,"active","Gi1/0/1","Gi1/0/2");
        Persistence.Decode(Persistence.Encode(lab));
        edit(lab);
        Reject(()=>Persistence.Decode(Persistence.Encode(lab)));
    }
    Bad(lab=>lab.Links[0].PortA.ChannelGroup=0);
    Bad(lab=>lab.Links[0].PortA.ChannelGroup=EtherChannel.MaxGroup+1);
    Bad(lab=>lab.Links[0].PortA.ChannelMode=null);
    Bad(lab=>{lab.Links[0].PortA.ChannelGroup=null;});
    Bad(lab=>lab.Links[1].PortA.ChannelMode=ChannelMode.Passive);
    Bad(lab=>lab.Links[2].At(lab.Links[2].A).ChannelGroup=1);
    Bad(lab=>{var p=lab.Links[2].At(lab.Links[2].A);p.ChannelGroup=3;p.ChannelMode=ChannelMode.On;});
    Bad(lab=>{var pc=lab.Devices.First(d=>d.Kind==DeviceKind.Computer);var sw=lab.Devices.First(d=>d.Kind==DeviceKind.Switch);lab.Links.Add(new Link{A=pc.Id,B=sw.Id});});
    Bad(lab=>{var a=lab.Devices[0];var b=lab.Devices[1];for(var i=0;i<7;i++)lab.Links.Add(new Link{A=a.Id,B=b.Id});});
    Bad(lab=>{var r=lab.Add(DeviceKind.Router,0,0);var sw=lab.Devices[0];var k=lab.Connect(r,sw);k.At(r.Id).ChannelGroup=1;k.At(r.Id).ChannelMode=ChannelMode.On;});
    Bad(lab=>{var sw=lab.Devices[0];var ports=lab.Links.Where(k=>k.Has(sw.Id)).Select(k=>k.Id).ToList();
        sw.StartupConfig=new(sw.Name,[new(ports[0],true,1,[],new()){ChannelGroup=1,ChannelMode=ChannelMode.On},new(ports[1],true,1,[],new()){ChannelGroup=1,ChannelMode=ChannelMode.Active}],[]);});
    Bad(lab=>{var sw=lab.Devices[0];sw.StartupConfig=new(sw.Name,[new(lab.Links[0].Id,true,1,[],new()){ChannelGroup=1}],[]);});
    Bad(lab=>{var r=lab.Add(DeviceKind.Router,0,0);var k=lab.Connect(r,lab.Devices[0]);r.StartupConfig=new(r.Name,[new(k.Id,true,1,[],new()){ChannelGroup=1,ChannelMode=ChannelMode.On}],[]);});
    // Enum values must be one declared name, not a number.
    var numeric=Persistence.Encode(l).Replace("\"ChannelMode\": \"Passive\"","\"ChannelMode\": \"1\"");
    T(numeric!=Persistence.Encode(l));Reject(()=>Persistence.Decode(numeric));
    Reject(()=>Persistence.Decode(Persistence.Encode(l).Replace("\"ChannelMode\": \"Passive\"","\"ChannelMode\": 1")));
}
static void LacpSpanningTree()
{
    // SW01 is root. SW01-SW02 has two parallel cables; SW01-SW03 and SW02-SW03 one each. PC01 on SW02, SRV01 on SW01.
    var l=new LabState();
    var s1=l.Add(DeviceKind.Switch,0,0);var s2=l.Add(DeviceKind.Switch,0,0);var s3=l.Add(DeviceKind.Switch,0,0);
    s1.BridgePriority=4096;
    var m1=l.Connect(s1,s2);var m2=l.Connect(s1,s2);var l13=l.Connect(s1,s3);var l23=l.Connect(s2,s3);
    var pc=l.Add(DeviceKind.Computer,0,0);pc.Network.IPv4="10.40.1.10";l.Connect(pc,s2);
    var srv=l.Add(DeviceKind.Server,0,0);srv.Network.IPv4="10.40.1.100";l.Connect(srv,s1);
    var engine=new NetworkEngine(l);
    // Unbundled, the second parallel cable is a redundant link: SW02 keeps one as root port and blocks the other.
    var stp=new SpanningTree(l);
    T(stp.Forwards(s2,m1)&&!stp.Forwards(s2,m2)&&stp.Forwards(s1,m2));
    Eq(StpRole.Alternate,stp.Bridge(s2)!.Ports.Single(p=>p.Cable==m2).Role);
    // Bundled, both cables are one port-channel: one root port at half the cost, and both members forward.
    Bundle(l,s1,"active","Gi1/0/1","Gi1/0/2");Bundle(l,s2,"active","Gi1/0/1","Gi1/0/2");
    stp=new SpanningTree(l);var b2=stp.Bridge(s2)!;
    Eq("Po1",b2.RootPort!.Alias);Eq(10000L,b2.RootCost);Eq(10000,b2.RootPort.Cost);
    T(stp.Forwards(s2,m1)&&stp.Forwards(s2,m2)&&stp.Forwards(s1,m1)&&stp.Forwards(s1,m2));
    T(!b2.Ports.Any(p=>p.Alias is "Gi1/0/1" or "Gi1/0/2"));
    var shown=Cli(l,s2,"show spanning-tree")[0];
    T(shown.Contains("Port        Po1")&&shown.Contains("Po1         Root FWD 10000"),shown);
    // SW02 now has the cheaper path, so SW03's end of SW02-SW03 is the one that blocks.
    T(stp.Forwards(s2,l23)&&!stp.Forwards(s3,l23));
    var r=engine.Send(pc,srv.Network.IPv4);T(r.Success,r.Message);T(r.Steps.All(x=>x.DeviceId!=s3.Id));
    // Losing one member raises the bundle cost to a single link's; losing both moves SW02's root port to SW03.
    m1.Enabled=false;stp=new SpanningTree(l);
    Eq(20000L,stp.Bridge(s2)!.RootCost);Eq("Po1",stp.Bridge(s2)!.RootPort!.Alias);
    Eq(StpRole.Disabled,stp.Bridge(s2)!.Ports.Single(p=>p.Cable==m1).Role);
    m2.Enabled=false;stp=new SpanningTree(l);
    Eq(l23,stp.Bridge(s2)!.RootPort!.Cable);Eq(40000L,stp.Bridge(s2)!.RootCost);
    r=engine.Send(pc,srv.Network.IPv4);T(r.Success,r.Message);T(r.Steps.Any(x=>x.DeviceId==s3.Id));
    m1.Enabled=m2.Enabled=true;
    // A spanning-tree cost set on the port-channel applies to every member and can push the bundle to alternate.
    Cli(l,s2,"enable","configure terminal","interface port-channel 1","spanning-tree cost 50000","end");
    T(m1.At(s2.Id).StpCost==50000&&m2.At(s2.Id).StpCost==50000);
    stp=new SpanningTree(l);b2=stp.Bridge(s2)!;
    Eq(l23,b2.RootPort!.Cable);Eq(StpRole.Alternate,b2.Ports.Single(p=>p.Alias=="Po1").Role);
    T(!stp.Forwards(s2,m1)&&!stp.Forwards(s2,m2));
    r=engine.Send(pc,srv.Network.IPv4);T(r.Success,r.Message);T(r.Steps.Any(x=>x.DeviceId==s3.Id));
    Cli(l,s2,"enable","configure terminal","interface Po1","no spanning-tree cost","end");
    // Po1 keeps a stable spanning-tree identity: its port ID comes from its first member even while that member is down.
    Eq(new SpanningTree.PortId(128,1),new SpanningTree(l).Bridge(s2)!.Ports.Single(p=>p.Alias=="Po1").Id);
    m1.Enabled=false;Eq(new SpanningTree.PortId(128,1),new SpanningTree(l).Bridge(s2)!.Ports.Single(p=>p.Alias=="Po1").Id);m1.Enabled=true;
    // A member whose spanning-tree cost or port-priority differs from the first member's suspends, so a member failure
    // cannot swap in different settings: with Gi1/0/1 down, Po1 is down rather than coming back at Gi1/0/2's cost.
    Cli(l,s2,"enable","configure terminal","interface Gi1/0/1","spanning-tree cost 50000","end");
    T(Detail(l,s2).Contains("Gi1/0/2  suspended: spanning-tree settings differ from Gi1/0/1"),Detail(l,s2));
    T(Detail(l,s1).Contains($"suspended: {s2.Name}'s spanning-tree settings differ from its other members"),Detail(l,s1));
    stp=new SpanningTree(l);b2=stp.Bridge(s2)!;
    Eq(l23,b2.RootPort!.Cable);Eq(50000,b2.Ports.Single(p=>p.Alias=="Po1").Cost);Eq(StpRole.Alternate,b2.Ports.Single(p=>p.Alias=="Po1").Role);
    m1.Enabled=false;stp=new SpanningTree(l);b2=stp.Bridge(s2)!;
    Eq(l23,b2.RootPort!.Cable);Eq(40000L,b2.RootCost);T(!b2.Ports.Any(p=>p.Alias=="Po1"&&p.Role!=StpRole.Disabled));
    m1.Enabled=true;
    Cli(l,s2,"enable","configure terminal","interface Gi1/0/1","no spanning-tree cost","interface Gi1/0/2","spanning-tree port-priority 64","end");
    T(Detail(l,s2).Contains("Gi1/0/2  suspended: spanning-tree settings differ from Gi1/0/1"),Detail(l,s2));
    Cli(l,s2,"enable","configure terminal","interface Gi1/0/2","no spanning-tree port-priority","end");
    Eq("Po1",new SpanningTree(l).Bridge(s2)!.RootPort!.Alias);
    // A member that cannot bundle is disabled for spanning tree rather than counted as a loop.
    Cli(l,s1,"enable","configure terminal","interface Gi1/0/2","switchport access vlan 30","end");
    stp=new SpanningTree(l);b2=stp.Bridge(s2)!;
    Eq(StpRole.Disabled,b2.Ports.Single(p=>p.Cable==m2).Role);Eq("Po1",b2.RootPort!.Alias);Eq(20000L,b2.RootCost);
    T(Cli(l,s2,"show spanning-tree")[0].Contains("Gi1/0/2     Disb DIS"));
    // Everything still saves and reopens.
    var copy=Persistence.Decode(Persistence.Encode(l));
    Eq("Po1",new SpanningTree(copy).Bridge(copy.Get(s2.Id))!.RootPort!.Alias);
}

static void WorkspaceThemeContrast()
{
    var theme=ThemeBrushes("Themes/Dark.xaml");
    // Text, Muted (captions) and Accent (CLI prompt) on the dark surfaces those windows actually use.
    foreach(var fg in new[]{"Text","Muted","Accent"})
        foreach(var bg in new[]{"WorkspaceBlue","Bg","Panel"})
            T(ColorContrast.Ratio(theme[fg],theme[bg])>=ColorContrast.MinimumText,$"{fg} on {bg}: {ColorContrast.Ratio(theme[fg],theme[bg]):0.00}");
    // The old bug: the same light text on the default white window.
    T(ColorContrast.Ratio(theme["Text"],"#FFFFFF")<1.5);
    T(ColorContrast.Ratio(theme["Muted"],"#FFFFFF")<ColorContrast.MinimumText);
    foreach(var window in new[]{"SwitchWindow","RouterWindow","FirewallWindow"})
        AssertWindowChrome(window,theme,"dark");
    // The Add Roles wizard is pinned to the dark simulated colors.
    var (wizardBg,wizardFg)=WindowChrome("AddRolesWizardWindow",theme);
    Eq(theme["WorkspaceBlue"],wizardBg);
    Eq(theme["Text"],wizardFg);
    Eq(21.0,Math.Round(ColorContrast.Ratio("#000000","#FFFFFF"),2));
    Eq(1.0,ColorContrast.Ratio("#123456","#123456"));
    try{ColorContrast.Ratio("white","#000000");T(false,"Expected a format error.");}catch(FormatException){}
}

static void LightAndDarkThemeContrast()
{
    var dark=ThemeBrushes("Themes/Dark.xaml");
    var light=ThemeBrushes("Themes/Light.xaml");
    var darkKeys=dark.Keys.Order(StringComparer.Ordinal).ToArray();
    var lightKeys=light.Keys.Order(StringComparer.Ordinal).ToArray();
    T(darkKeys.SequenceEqual(lightKeys,StringComparer.Ordinal));
    T(darkKeys.SequenceEqual(AppTheme.BrushKeys.Order(StringComparer.Ordinal),StringComparer.Ordinal));
    T(AppTheme.HighContrastRoles.Keys.Order(StringComparer.Ordinal).SequenceEqual(darkKeys,StringComparer.Ordinal));
    foreach(var role in AppTheme.HighContrastRoles.Values.Distinct(StringComparer.Ordinal))
        T(role is "Window" or "WindowText" or "Control" or "ControlText" or "Highlight" or "HighlightText",role);
    AssertReadable(dark,"dark");
    AssertReadable(light,"light");
    // Light text has to stay readable on white; dark text was the old unreadable pair.
    T(ColorContrast.Ratio(light["Text"],"#FFFFFF")>=ColorContrast.MinimumText);
    T(ColorContrast.Ratio(light["Muted"],"#FFFFFF")>=ColorContrast.MinimumText);
    T(ColorContrast.Ratio(dark["Text"],"#FFFFFF")<1.5);
    foreach(var window in new[]{"SwitchWindow","RouterWindow","FirewallWindow"})
        AssertWindowChrome(window,light,"light");
    Eq("#E6EFFA",dark["Text"]);
    Eq("#0C111B",dark["Bg"]);
    T(light["Text"]!=dark["Text"]&&light["Bg"]!=dark["Bg"]);
}

static void LightThemeFocusAndHighContrastAudit()
{
    var light=ThemeBrushes("Themes/Light.xaml");
    var dark=ThemeBrushes("Themes/Dark.xaml");

    // In Light mode, PrimaryFill equals Accent; the Primary button focus ring must use a brush (Text) that contrasts with adjacent surfaces.
    T(ColorContrast.Ratio(light["Text"],light["Bg"])>=ColorContrast.MinimumText);
    T(ColorContrast.Ratio(light["Text"],light["Panel"])>=ColorContrast.MinimumText);
    T(ColorContrast.Ratio(dark["Text"],dark["PrimaryFill"])>=ColorContrast.MinimumText);

    // Every App.xaml interactive control type must define explicit keyboard focus styling, and ListBoxItem hover must pair with SelectedText for High Contrast.
    var appXaml=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","App.xaml")));
    T(appXaml.Contains("x:Name=\"FocusRing\"",StringComparison.Ordinal),"Button focus ring missing in App.xaml.");
    T(appXaml.Contains("BorderBrush=\"{DynamicResource Text}\" BorderThickness=\"2\"",StringComparison.Ordinal),"Primary button distinct focus ring missing in App.xaml.");
    T(appXaml.Contains("Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"ListRow\" Property=\"Background\" Value=\"{DynamicResource ControlHover}\"/><Setter Property=\"Foreground\" Value=\"{DynamicResource SelectedText}\"/>",StringComparison.Ordinal),
        "ListBoxItem hover must set SelectedText for High Contrast.");
    foreach(var target in new[]{"TargetType=\"TextBox\"","TargetType=\"PasswordBox\"","TargetType=\"CheckBox\"","TargetType=\"TabItem\""})
    {
        var idx=appXaml.IndexOf(target,StringComparison.Ordinal);
        T(idx>=0,$"{target} style missing in App.xaml.");
        var end=appXaml.IndexOf("</Style>",idx,StringComparison.Ordinal);
        var block=appXaml[idx..end];
        T(block.Contains("IsKeyboardFocused",StringComparison.Ordinal),$"{target} is missing IsKeyboardFocused trigger in App.xaml.");
    }

    // High-contrast hover/selection pairings across workspace windows must set SelectedText when using Highlight-backed surfaces.
    var fwXaml=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","FirewallWindow.xaml")));
    T(fwXaml.Contains("Property=\"Foreground\" Value=\"{DynamicResource SelectedText}\"",StringComparison.Ordinal),"FirewallWindow TraceComboOption missing SelectedText.");
    var ticketXaml=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","TicketWindow.xaml")));
    T(ticketXaml.Contains("Property=\"Foreground\" Value=\"{DynamicResource SelectedText}\"",StringComparison.Ordinal),"TicketWindow TicketPriorityOption missing SelectedText.");
    var dirXaml=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","DirectoryWindow.xaml")));
    T(dirXaml.Contains("TargetName=\"DirectoryLabel\" Property=\"Foreground\" Value=\"{DynamicResource SelectedText}\"",StringComparison.Ordinal),"DirectoryWindow tree hover missing SelectedText.");
    var builderXaml=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","LabBuilderWindow.xaml")));
    T(builderXaml.Contains("TargetName=\"Row\" Property=\"Background\" Value=\"{DynamicResource ControlHover}\"/><Setter Property=\"Foreground\" Value=\"{DynamicResource SelectedText}\"/>",StringComparison.Ordinal),"LabBuilderWindow StepLink hover missing SelectedText.");
    var guideXaml=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","UserGuideWindow.xaml")));
    T(guideXaml.Contains("Property=\"Background\" Value=\"{DynamicResource ControlSelected}\"",StringComparison.Ordinal) &&
      guideXaml.Contains("Property=\"Foreground\" Value=\"{DynamicResource SelectedText}\"",StringComparison.Ordinal),
      "UserGuideWindow Hyperlink focus must pair ControlSelected with SelectedText.");

    // High Contrast host must also synchronize WPF SystemColors selection brush keys, and TourOverlay must not hardcode dark-theme teal glow.
    var themeHost=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","AppThemeHost.cs")));
    T(themeHost.Contains("SystemColors.HighlightBrushKey",StringComparison.Ordinal) &&
      themeHost.Contains("SystemColors.HighlightTextBrushKey",StringComparison.Ordinal),
      "AppThemeHost.HighContrast must map SystemColors highlight brush keys.");
    var tour=File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop","TourOverlay.cs")));
    T(!tour.Contains("0x73,0xDD,0xCF",StringComparison.Ordinal) && tour.Contains("SystemParameters.HighContrast",StringComparison.Ordinal),
      "TourOverlay must adapt spotlight glow/borders to theme and High Contrast.");

    // Simulated Windows screens keep their pinned Dark.xaml styling untouched.
    foreach(var win in new[]{"PcWindow.xaml","ServerWindow.xaml","AddRolesWizardWindow.xaml"})
        T(File.ReadAllText(RepoFile(Path.Combine("src","Eits.Desktop",win))).Contains("Themes/Dark.xaml",StringComparison.Ordinal),
          $"{win} must remain pinned to Themes/Dark.xaml.");

    // User guide documents Appearance keyboard switching and High Contrast.
    var mainGuide=File.ReadAllText(RepoFile(Path.Combine("docs","user-guide","main-window.md")));
    T(mainGuide.Contains("Alt+A",StringComparison.Ordinal) && mainGuide.Contains("high contrast",StringComparison.OrdinalIgnoreCase),
      "User guide must document Light/Dark keyboard shortcut and High Contrast.");
}

static void AssertReadable(IReadOnlyDictionary<string,string> theme,string name)
{
    foreach(var fg in new[]{"Text","Muted","Accent","SelectedText"})
        foreach(var bg in new[]{"WorkspaceBlue","Bg","Panel","Raised","ControlHover","ControlSelected","CanvasFill"})
            T(ColorContrast.Ratio(theme[fg],theme[bg])>=ColorContrast.MinimumText,$"{name} {fg} on {bg}: {ColorContrast.Ratio(theme[fg],theme[bg]):0.00}");
    T(ColorContrast.Ratio(theme["PrimaryText"],theme["PrimaryFill"])>=ColorContrast.MinimumText,$"{name} primary");
    T(ColorContrast.Ratio(theme["Accent"],theme["LogoFill"])>=ColorContrast.MinimumText,$"{name} logo");
    foreach(var fg in new[]{"Danger","DeviceRouter","DeviceSwitch","DeviceFirewall","DeviceServer","DeviceComputer","DevicePrinter"})
        T(ColorContrast.Ratio(theme[fg],theme["Raised"])>=ColorContrast.MinimumText,$"{name} {fg}");
    foreach(var (fg,bg) in new[]{("TicketComboText","TicketComboSurface"),("TicketComboText","TicketComboSelected"),("TicketComboDisabled","TicketComboSurface"),("TicketComboDisabled","TicketComboSelected"),("TraceComboText","TraceComboSurface"),("TraceComboText","TraceComboSelected"),("TraceComboPrompt","TraceComboSurface")})
        T(ColorContrast.Ratio(theme[fg],theme[bg])>=ColorContrast.MinimumText,$"{name} {fg} on {bg}");
    foreach(var (fg,bg) in new[]{("Accent","Bg"),("Accent","Raised"),("LinkUp","CanvasFill"),("LinkDown","CanvasFill"),("PacketFail","CanvasFill")})
        T(ColorContrast.Ratio(theme[fg],theme[bg])>=3,$"{name} {fg} on {bg}: {ColorContrast.Ratio(theme[fg],theme[bg]):0.00}");
    // Light borders have to stay visible on pale surfaces. Dark keeps its existing low-contrast strokes.
    if(name=="light")
        foreach(var bg in new[]{"Bg","Raised","Panel"})
            T(ColorContrast.Ratio(theme["Stroke"],theme[bg])>=3,$"{name} Stroke on {bg}: {ColorContrast.Ratio(theme["Stroke"],theme[bg]):0.00}");
}

static void AssertWindowChrome(string window,IReadOnlyDictionary<string,string> theme,string name)
{
    var (background,foreground)=WindowChrome(window,theme);
    Eq(theme["WorkspaceBlue"],background);
    Eq(theme["Text"],foreground);
    T(ColorContrast.Ratio(foreground,background)>=ColorContrast.MinimumText,$"{name} {window} heading");
    T(ColorContrast.Ratio(theme["Muted"],background)>=ColorContrast.MinimumText,$"{name} {window} caption");
}

static void ThemePreferenceRoundTrip()
{
    Eq(AppTheme.Dark,AppTheme.Normalize(null));
    Eq(AppTheme.Dark,AppTheme.Normalize("  "));
    Eq(AppTheme.Dark,AppTheme.Normalize("neon"));
    Eq(AppTheme.Light,AppTheme.Normalize(" light "));
    Eq(AppTheme.Light,AppTheme.Normalize("LIGHT"));
    var folder=Path.Combine(Path.GetTempPath(),"eits-theme-"+Guid.NewGuid().ToString("N"));
    try
    {
        var file=Path.Combine(folder,"settings.json");
        Eq(AppTheme.Dark,AppSettings.Load(file).Theme);
        T(AppSettings.Load(file).ShouldShowTour);
        new AppSettings{Theme="LIGHT",TourVersionCompleted=0}.Save(file);
        var saved=AppSettings.Load(file);
        Eq(AppTheme.Light,saved.Theme);
        T(saved.ShouldShowTour);
        T(File.ReadAllText(file).Contains("\"Theme\": \"Light\"",StringComparison.Ordinal));
        saved.TourVersionCompleted=FirstRunTour.Version;
        saved.Save(file);
        var kept=AppSettings.Load(file);
        Eq(AppTheme.Light,kept.Theme);
        T(!kept.ShouldShowTour);
        File.WriteAllText(file,"{\"TourVersionCompleted\":1}");
        var old=AppSettings.Load(file);
        Eq(AppTheme.Dark,old.Theme);
        T(!old.ShouldShowTour);
        File.WriteAllText(file,"{\"TourVersionCompleted\":0,\"Theme\":\"neon\"}");
        Eq(AppTheme.Dark,AppSettings.Load(file).Theme);
        File.WriteAllText(file,"{\"TourVersionCompleted\":0,\"Theme\":null}");
        Eq(AppTheme.Dark,AppSettings.Load(file).Theme);
    }
    finally { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
}

static Dictionary<string,string> ThemeBrushes(string relative)
{
    XNamespace xaml="http://schemas.microsoft.com/winfx/2006/xaml";
    var brushes=new Dictionary<string,string>(StringComparer.Ordinal);
    foreach(var brush in XDocument.Load(Path.Combine(DesktopDir(),relative.Replace('/',Path.DirectorySeparatorChar))).Descendants())
    {
        if(brush.Name.LocalName!="SolidColorBrush")continue;
        var key=(string?)brush.Attribute(xaml+"Key");
        var color=(string?)brush.Attribute("Color");
        if(key is not {Length:>0} || key.StartsWith("{",StringComparison.Ordinal) || color is not {Length:>0})continue;
        brushes[key]=color;
    }
    if(brushes.Count==0)throw new InvalidOperationException(relative+" has no brushes.");
    return brushes;
}

static (string Background,string Foreground) WindowChrome(string window,IReadOnlyDictionary<string,string> theme)
{
    var root=XDocument.Load(Path.Combine(DesktopDir(),window+".xaml")).Root
        ?? throw new InvalidOperationException(window+" has no root element.");
    if(root.Name.LocalName!="Window")throw new InvalidOperationException(window+" root is not a Window.");
    var background=(string?)root.Attribute("Background")
        ?? throw new InvalidOperationException(window+" declares no Background.");
    var foreground=(string?)root.Attribute("Foreground")
        ?? throw new InvalidOperationException(window+" declares no Foreground.");
    return (ResolveBrush(window,"Background",background,theme),ResolveBrush(window,"Foreground",foreground,theme));
}

static string ResolveBrush(string window,string property,string declared,IReadOnlyDictionary<string,string> theme)
{
    foreach(var mark in new[]{"{StaticResource ","{DynamicResource "})
    {
        if(!declared.StartsWith(mark,StringComparison.Ordinal)||!declared.EndsWith('}'))continue;
        var key=declared[mark.Length..^1].Trim();
        if(!theme.TryGetValue(key,out var color))
            throw new InvalidOperationException($"{window} {property} uses unknown brush {key}.");
        return color;
    }
    if(declared.StartsWith('#'))return declared;
    throw new InvalidOperationException($"{window} {property} is '{declared}'.");
}

static string DesktopDir()
{
    foreach(var start in new[]{AppContext.BaseDirectory,Directory.GetCurrentDirectory()})
    {
        for(var dir=new DirectoryInfo(start);dir is not null;dir=dir.Parent)
        {
            var desktop=Path.Combine(dir.FullName,"src","Eits.Desktop");
            if(File.Exists(Path.Combine(desktop,"App.xaml")))return desktop;
        }
    }
    throw new InvalidOperationException("Desktop XAML was not found above the test output directory.");
}

static void FirstSteps()
{
    var lab=Exercises.Create(FirstStepsLab.Id);
    Eq(FirstStepsLab.Id,lab.Exercise);Eq(2,lab.Devices.Count);Eq(1,lab.Links.Count);
    T(Exercises.Brief(FirstStepsLab.Id).StartsWith("FIRST STEPS 01",StringComparison.Ordinal));
    var start=Exercises.Grade(lab);
    Eq(4,start.Count);Eq(0,start.Count(x=>x.Pass));
    // Walk the beginner steps through the real engine and console.
    var pc2=lab.Add(DeviceKind.Computer,525,142);Eq("PC02",pc2.Name);
    Eq(1,Exercises.Grade(lab).Count(x=>x.Pass));
    lab.Connect(pc2,lab.Find("SW01")!);
    Eq(2,Exercises.Grade(lab).Count(x=>x.Pass));
    pc2.Network.IPv4=FirstStepsLab.Pc2Ip;pc2.Network.Prefix4=24;
    Eq(3,Exercises.Grade(lab).Count(x=>x.Pass));
    var output=new LabShell(lab).Run(lab.Find("PC01")!,"ping "+FirstStepsLab.Pc2Ip);
    T(output.StartsWith("PASS",StringComparison.Ordinal),output);
    var done=Exercises.Grade(lab);
    Eq(4,done.Count(x=>x.Pass));
    var solved=Exercises.Create(FirstStepsLab.Id,solved:true);
    Eq(4,Exercises.Grade(solved).Count(x=>x.Pass));
}

static void TextSizeSettings()
{
    Eq(AppTextSize.Standard,AppTextSize.Normalize(null));Eq(AppTextSize.Standard,AppTextSize.Normalize("huge"));
    Eq(AppTextSize.ExtraLarge,AppTextSize.Normalize("extralarge"));Eq(AppTextSize.Large,AppTextSize.Normalize(" LARGE "));
    T(AppTextSize.Body(AppTextSize.Standard)>AppTextSize.DesignBody,"Standard must be larger than the old 12 DIP body");
    T(AppTextSize.Body(AppTextSize.Standard)<AppTextSize.Body(AppTextSize.Large)&&AppTextSize.Body(AppTextSize.Large)<AppTextSize.Body(AppTextSize.ExtraLarge));
    Eq(14.0,AppTextSize.Size(12,AppTextSize.Standard));Eq(18.0,AppTextSize.Size(12,AppTextSize.ExtraLarge));
    // Surfaces designed for Standard (the User Guide) keep their sizes at Standard.
    Eq(14.0,AppTextSize.FromStandard(14,AppTextSize.Standard));Eq(18.0,AppTextSize.FromStandard(14,AppTextSize.ExtraLarge));
    var path=AppSettings.IsolatedSmokePath();
    try
    {
        var fresh=AppSettings.Load(path);Eq(AppTextSize.Standard,fresh.TextSize);Eq(AppTheme.Dark,fresh.Theme);
        fresh.TextSize=AppTextSize.ExtraLarge;fresh.Theme=AppTheme.Light;fresh.Save(path);
        var back=AppSettings.Load(path);Eq(AppTextSize.ExtraLarge,back.TextSize);Eq(AppTheme.Light,back.Theme);
        back.Theme=AppTheme.Dark;back.Save(path);Eq(AppTextSize.ExtraLarge,AppSettings.Load(path).TextSize);
        File.WriteAllText(path,"{\"TextSize\":\"Gigantic\",\"Theme\":\"Light\"}");
        var bad=AppSettings.Load(path);Eq(AppTextSize.Standard,bad.TextSize);Eq(AppTheme.Light,bad.Theme);
    }
    finally{Directory.Delete(Path.GetDirectoryName(path)!,true);}
}

static void DesktopTextSizeResources()
{
    var desktop=DesktopDir();
    var keys=AppTextSize.DesignSizes.Select(n=>$"Font{n}").Append("FontBase").ToHashSet();
    var used=0;
    foreach(var file in Directory.GetFiles(desktop,"*.xaml",SearchOption.AllDirectories))
    {
        var text=File.ReadAllText(file);
        foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text,"FontSize=\"([^\"]*)\""))
        {
            var value=m.Groups[1].Value;
            var key=System.Text.RegularExpressions.Regex.Match(value,"^\\{DynamicResource (\\w+)\\}$");
            T(key.Success&&keys.Contains(key.Groups[1].Value),$"{Path.GetFileName(file)} sets FontSize=\"{value}\" instead of a Text Size resource");
            used++;
        }
    }
    T(used>50,"expected the desktop to use Text Size resources");
    foreach(var file in Directory.GetFiles(desktop,"*.cs"))
        T(!System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(file),"FontSize\\s*=\\s*\\d"),Path.GetFileName(file)+" sets a fixed font size in code");
    var main=System.Xml.Linq.XDocument.Load(Path.Combine(desktop,"MainWindow.xaml"));
    System.Xml.Linq.XNamespace wpf="http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    System.Xml.Linq.XNamespace xaml="http://schemas.microsoft.com/winfx/2006/xaml";
    var appearance=main.Descendants(wpf+"MenuItem").Single(i=>(string?)i.Attribute(xaml+"Name")=="AppearanceMenu");
    foreach(var name in new[]{"TextStandardItem","TextLargeItem","TextExtraLargeItem"})
    {
        var item=appearance.Elements(wpf+"MenuItem").SingleOrDefault(i=>(string?)i.Attribute(xaml+"Name")==name);
        T(item!=null&&!(item.HasElements)&&(string?)item.Attribute("Click")=="TextSizeClick",
          $"{name} must be selectable directly in Appearance; the menu style does not render nested popups");
    }
    var app=File.ReadAllText(Path.Combine(desktop,"App.xaml"));
    T(app.Contains("x:Key=\"FontBase\"",StringComparison.Ordinal),"App.xaml has no FontBase default");
}

static void CommandDisplay()
{
    Eq("PING 10.77.1.20",StudyText.DisplayCommand("ping 10.77.1.20"));
    Eq("SIGNIN student Practice123!",StudyText.DisplayCommand("signin student Practice123!"));
    Eq("IPCONFIG /all",StudyText.DisplayCommand("ipconfig /all"));
    Eq("GET-ADUSER",StudyText.DisplayCommand("Get-ADUser"));
    Eq(@"\\SRV01\Sales",StudyText.DisplayCommand(@"\\SRV01\Sales"));
    var spans=StudyText.Spans("Run `ping 10.77.1.20` now");
    Eq(3,spans.Count);T(spans[1].IsCommand);Eq("ping 10.77.1.20",spans[1].Text);
    Eq(1,StudyText.Spans("a ` b").Count);
    T(StudyText.IsStep("5. Click PC01."));T(!StudyText.IsStep("10.77.1.20 replied"));T(StudyText.IsExpected("   Expected: PASS"));
    // The capitalised First Steps command still runs and still earns the ping objective.
    var lab=Exercises.Create(FirstStepsLab.Id);
    var pc2=lab.Add(DeviceKind.Computer,525,142);lab.Connect(pc2,lab.Find("SW01")!);pc2.Network.IPv4=FirstStepsLab.Pc2Ip;pc2.Network.Prefix4=24;
    var shell=new LabShell(lab);
    var output=shell.Run(lab.Find("PC01")!,StudyText.DisplayCommand("ping "+FirstStepsLab.Pc2Ip));
    T(output.StartsWith("PASS",StringComparison.Ordinal),output);
    Eq(4,Exercises.Grade(lab).Count(x=>x.Pass));
    T(shell.Run(lab.Find("PC01")!,"IPCONFIG").Contains(FirstStepsLab.Pc1Ip,StringComparison.Ordinal));
}

static void TutorialInlineCommands()
{
    var steps=StudyCatalog.Search(StudySection.Tutorials,"").SelectMany(t=>StudyText.Lines(t.Body))
        .Where(l=>l.Kind==StudyLineKind.Text&&StudyText.IsStep(l.Text)).Select(l=>l.Text).ToArray();
    T(steps.Length>50,"expected tutorial steps");
    // A step that says "run" or "Run" names its command in backticks right after it.
    foreach(var step in steps)
        foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(step,"\\b[Rr]un ([^`\\s][^ ]*)"))
            T(m.Groups[1].Value is "the" or "it","unmarked command after run: "+step);
    var commands=steps.SelectMany(StudyText.Spans).Where(s=>s.IsCommand).Select(s=>s.Text).ToArray();
    T(commands.Contains("ipconfig /renew")&&commands.Contains("show ip interface brief")&&commands.Contains("gpresult /r"),string.Join(" | ",commands));
    // Capitalised command words still run in the PC console.
    var lab=Exercises.Create(FirstStepsLab.Id);
    var output=new LabShell(lab).Run(lab.Find("PC01")!,StudyText.DisplayCommand("ipconfig /all"));
    T(!output.Contains("Unknown",StringComparison.OrdinalIgnoreCase),output);
}

static void BriefCommands()
{
    var first=StudyText.Lines(Exercises.Brief(FirstStepsLab.Id));
    var ping=first.ToList().FindIndex(l=>l.Kind==StudyLineKind.Command&&l.Text=="ping "+FirstStepsLab.Pc2Ip);
    T(ping>0,"First Steps brief has no standalone ping command");
    T(first.Skip(ping).Any(l=>l.Kind==StudyLineKind.Output&&l.Text.StartsWith("PASS",StringComparison.Ordinal)),"First Steps brief has no separate expected output");
    T(first.All(l=>l.Kind!=StudyLineKind.Text||!l.Text.Contains("ping 10.77",StringComparison.Ordinal)),"a ping is still inside brief prose");
    foreach(var id in new[]{Exercises.Office,Exercises.Routing,Exercises.ClientConnectivity,Exercises.ServiceDesk,BranchOutage.Id})
        T(StudyText.Lines(Exercises.Brief(id)).Any(l=>l.Kind==StudyLineKind.Command),id+" brief has no standalone command");
    var shown=StudyText.Plain(Exercises.Brief(Exercises.Office));
    T(shown.Contains("net use \\\\SRV01\\Sales",StringComparison.Ordinal)&&!shown.Contains('`'),shown);
    var desktop=DesktopDir();
    T(File.ReadAllText(Path.Combine(desktop,"MainWindow.xaml")).Contains("<RichTextBox x:Name=\"Brief\" IsReadOnly=\"True\"",StringComparison.Ordinal),"Brief is not a read-only rich text box");
}

static void ReadingLineHeight()
{
    Eq(21.0,AppTextSize.ReadingLineHeight(AppTextSize.Standard));Eq(27.0,AppTextSize.ReadingLineHeight(AppTextSize.ExtraLarge));
    var desktop=DesktopDir();
    T(File.ReadAllText(Path.Combine(desktop,"MainWindow.xaml.cs")).Contains("StudyDocument.Build(BriefText,\"LineReading\")",StringComparison.Ordinal),"Brief has no reading line height");
    T(File.ReadAllText(Path.Combine(desktop,"App.xaml")).Contains("x:Key=\"LineReading\"",StringComparison.Ordinal),"App.xaml has no LineReading default");
    T(File.ReadAllText(Path.Combine(desktop,"AppTextHost.cs")).Contains("\"LineReading\"",StringComparison.Ordinal),"AppTextHost does not update LineReading");
}

static void ConsoleHelpReadable()
{
    var lines=LabShell.Help.Replace("\r\n","\n").Split('\n');
    foreach(var heading in new[]{"NETWORK (CMD)","SIGN IN","SERVER ADMIN (selected server)","CLIENT ADMIN","FILES","OTHER"})
        T(lines.Contains(heading),"help heading missing: "+heading);
    T(lines.All(l=>l.Length<=96),"a help line is too long to read");
    foreach(var command in new[]{"ipconfig /renew","signin-local <user> <password>","dhcp reserve <IPv4> <client>","snmpwalk -v2c","subnet <IPv4> <mask>","Get-WinEvent"})
        T(LabShell.Help.Contains(command,StringComparison.Ordinal),"help lost: "+command);
    T(LabShell.Help.Contains("passwords must be typed exactly",StringComparison.Ordinal));
}

static void FirstStepsCommandStandsApart()
{
    // In-app tutorial: the command and the expected output each sit on their own marked line, unchanged.
    var topic=StudyCatalog.Search(StudySection.Tutorials,"beginner").Single();
    var lines=StudyText.Lines(topic.Body);
    var command=lines.Single(l=>l.Kind==StudyLineKind.Command);
    Eq("ping 10.77.1.20",command.Text);
    Eq("PASS  PC02 replied from 10.77.1.20.",lines.Single(l=>l.Kind==StudyLineKind.Output).Text);
    T(lines.All(l=>l.Kind!=StudyLineKind.Text||!l.Text.Contains("ping 10.77.1.20",StringComparison.Ordinal)),"the ping command still runs into the step text");
    T(StudyText.Plain(topic.Body).Contains("ping 10.77.1.20\nExpected:",StringComparison.Ordinal));
    Eq(StudyLineKind.Text,StudyText.Lines("a `b` c")[0].Kind);
    Eq(StudyLineKind.Text,StudyText.Lines("``")[0].Kind);
    // Tutorial 11: the command is bold code on its own line, and the reply is a separate code block.
    var tutorial=File.ReadAllText(RepoFile(Path.Combine("docs","tutorials","11-first-steps-lab.md"))).Replace("\r\n","\n");
    T(tutorial.Contains("\n   **`ping 10.77.1.20`**\n",StringComparison.Ordinal),"Tutorial 11 step 6 command is not on its own line");
    T(tutorial.Contains("   ```text\n   PASS  PC02 replied from 10.77.1.20.\n   ```\n",StringComparison.Ordinal),"Tutorial 11 step 6 output is not a separate block");
}

static void FirstStepsMatchesTutorialText()
{
    // Tutorial 11 and the uncoached observer scorecard quote these exact strings; keep them true on main.
    var tutorial=File.ReadAllText(RepoFile(Path.Combine("docs","tutorials","11-first-steps-lab.md")));
    var observer=File.ReadAllText(RepoFile(Path.Combine("docs","qa","uncoached-classroom-acceptance.md")));
    const string reply="PASS  PC02 replied from 10.77.1.20.";
    foreach(var text in new[]{"Not passed yet","0 / 4 objectives met","4 / 4 objectives met","`10.77.1.10`","PASS  PC02 replied from 10.77.1.20"})
        T(tutorial.Contains(text,StringComparison.Ordinal),"Tutorial 11 no longer says: "+text);
    foreach(var text in new[]{"0 / 4 objectives met","4 / 4 objectives met","*Not passed yet*","*Passed*",reply})
        T(observer.Contains(text,StringComparison.Ordinal),"uncoached acceptance no longer says: "+text);

    // Starter: PC01 at 10.77.1.10/24 cabled to SW01, nothing else.
    var lab=Exercises.Create(FirstStepsLab.Id);
    var pc1=lab.Find("PC01")!;var sw=lab.Find("SW01")!;
    Eq(2,lab.Devices.Count);Eq(1,lab.Links.Count);T(lab.Links[0].Has(pc1.Id)&&lab.Links[0].Has(sw.Id));
    Eq("10.77.1.10",pc1.Network.IPv4);Eq(24,pc1.Network.Prefix4);
    var start=GradeReport.Of(lab);
    Eq("Not passed yet",start.Headline);Eq("0/4",start.Score);
    var lines=start.PaneText.Split('\n');
    Eq("0 / 4 objectives met",lines[0]);Eq(4,lines.Skip(1).Count(x=>x.StartsWith("TODO  ",StringComparison.Ordinal)));

    // Steps 3-7 through the engine, then the exact reply and final card.
    var pc2=lab.Add(DeviceKind.Computer,525,142);Eq("PC02",pc2.Name);
    lab.Connect(pc2,sw);pc2.Network.IPv4=FirstStepsLab.Pc2Ip;pc2.Network.Prefix4=24;
    var output=new LabShell(lab).Run(pc1,"ping 10.77.1.20");
    T(output.StartsWith(reply,StringComparison.Ordinal),output);
    var done=GradeReport.Of(lab);
    Eq("Passed",done.Headline);Eq("4/4",done.Score);T(done.PaneText.StartsWith("4 / 4 objectives met\n",StringComparison.Ordinal));

    // Save, reopen: three devices, two cables, PC02's address and 4/4 survive.
    var file=Path.Combine(Path.GetTempPath(),$"eits-firststeps-{Guid.NewGuid():N}.eits.json");
    try{
        Persistence.Write(file,lab);var copy=Persistence.Read(file);
        Eq(3,copy.Devices.Count);Eq(2,copy.Links.Count);
        Eq("10.77.1.20",copy.Find("PC02")!.Network.IPv4);Eq(24,copy.Find("PC02")!.Network.Prefix4);
        Eq("4/4",GradeReport.Of(copy).Score);
    }finally{File.Delete(file);}
}

static void FirstStepsGrading()
{
    var lab=Exercises.Create(FirstStepsLab.Id);
    var sw=lab.Find("SW01")!;var pc1=lab.Find("PC01")!;
    var pc2=lab.Add(DeviceKind.Computer,525,142);var link=lab.Connect(pc2,sw);
    pc2.Network.IPv4="10.77.1.21";
    Eq(2,Exercises.Grade(lab).Count(x=>x.Pass));                 // wrong address: no address or ping credit
    pc2.Network.IPv4=FirstStepsLab.Pc2Ip;pc2.Network.Prefix4=16;
    T(!Exercises.Grade(lab)[2].Pass);                            // wrong prefix
    pc2.Network.Prefix4=24;
    // Reachability without a ping run does not complete the lab.
    Eq(3,Exercises.Grade(lab).Count(x=>x.Pass));
    new LabShell(lab).Run(pc1,"ping 10.77.1.99");                  // FAIL is not evidence
    new LabShell(lab).Run(pc1,"ping "+FirstStepsLab.Pc1Ip);        // local destination is not evidence
    Eq(3,Exercises.Grade(lab).Count(x=>x.Pass));
    link.Enabled=false;
    T(!Exercises.Grade(lab)[1].Pass);
    link.Enabled=true;
    new LabShell(lab).Run(pc1,"ping "+FirstStepsLab.Pc2Ip);
    Eq(4,Exercises.Grade(lab).Count(x=>x.Pass));
    var reopened=Persistence.Decode(Persistence.Encode(lab));
    Eq(FirstStepsLab.Id,reopened.Exercise);
    Eq(4,Exercises.Grade(reopened).Count(x=>x.Pass));
    // A gateway-free /24 is all that is needed; a cabled but powered-off PC02 is not enough.
    pc2.Online=false;
    T(!Exercises.Grade(lab)[3].Pass);
}

static void FirstStepsRejectsWrongPing()
{
    var lab=Exercises.Create(FirstStepsLab.Id);
    var sw=lab.Find("SW01")!;var pc1=lab.Find("PC01")!;
    var pc2=lab.Add(DeviceKind.Computer,525,142);
    lab.Connect(pc2,sw);
    pc2.Network.IPv4=FirstStepsLab.Pc2Ip;pc2.Network.Prefix4=24;
    Eq(3,Exercises.Grade(lab).Count(x=>x.Pass));
    var pc3=lab.Add(DeviceKind.Computer,700,142);
    lab.Connect(pc3,sw);
    pc3.Network.IPv4="10.77.1.30";pc3.Network.Prefix4=24;
    var toPc3=new LabShell(lab).Run(pc1,"ping 10.77.1.30");
    T(toPc3.StartsWith("PASS",StringComparison.Ordinal),toPc3);
    Eq(3,Exercises.Grade(lab).Count(x=>x.Pass));
    T(!Exercises.Grade(lab)[3].Pass);
    new LabShell(lab).Run(pc1,"ping "+FirstStepsLab.Pc2Ip);
    Eq(4,Exercises.Grade(lab).Count(x=>x.Pass));
}

static void FirstStepsRejectsPrefixMatch()
{
    // Dot's regression: "replied from 10.77.1.20" is a prefix of "replied from 10.77.1.200".
    var lab=Exercises.Create(FirstStepsLab.Id);
    var sw=lab.Find("SW01")!;var pc1=lab.Find("PC01")!;
    var pc2=lab.Add(DeviceKind.Computer,525,142);
    lab.Connect(pc2,sw);
    pc2.Network.IPv4=FirstStepsLab.Pc2Ip;pc2.Network.Prefix4=24;
    var pc3=lab.Add(DeviceKind.Computer,700,142);
    lab.Connect(pc3,sw);
    pc3.Network.IPv4="10.77.1.200";pc3.Network.Prefix4=24;
    var toPc3=new LabShell(lab).Run(pc1,"ping 10.77.1.200");
    T(toPc3.StartsWith("PASS",StringComparison.Ordinal),toPc3);
    T(toPc3.Contains("replied from 10.77.1.200.",StringComparison.Ordinal),toPc3);
    Eq(3,Exercises.Grade(lab).Count(x=>x.Pass));
    T(!Exercises.Grade(lab)[3].Pass);
    new LabShell(lab).Run(pc1,"ping "+FirstStepsLab.Pc2Ip);
    Eq(4,Exercises.Grade(lab).Count(x=>x.Pass));
}

static void StartHereEntry()
{
    Eq(FirstStepsLab.Id,StartHere.LabId);
    Eq(FirstRunTour.LaunchLabId,StartHere.LabId);
    var fresh=StartHere.Open();
    Eq("First Steps",fresh.Name);
    Eq(StartHere.LabId,fresh.Exercise);
    Eq(2,fresh.Devices.Count);
    Eq(0,Exercises.Grade(fresh).Count(x=>x.Pass));
    T(StartHere.AllowReplace(hasUnsavedChanges:false,userConfirmedDiscard:false));
    T(StartHere.AllowReplace(hasUnsavedChanges:false,userConfirmedDiscard:true));
    T(!StartHere.AllowReplace(hasUnsavedChanges:true,userConfirmedDiscard:false));
    T(StartHere.AllowReplace(hasUnsavedChanges:true,userConfirmedDiscard:true));
    T(StartHere.AfterTourClosed.Contains("Start Here",StringComparison.Ordinal));
    T(StartHere.AfterTourClosed.Contains("Show tour again",StringComparison.Ordinal));
    T(StartHere.ReturningStatus.Contains("Start Here",StringComparison.Ordinal));
    T(StartHere.FirstRunStatus.Contains("Start Here",StringComparison.Ordinal));
    Eq("Start",StartHere.CollapsedLabel);
    T(StartHere.CollapsedLabel.All(char.IsLetter));
    T(FirstRunTour.Steps.Single(x=>x.Id=="help").Body.Contains("Start Here",StringComparison.Ordinal));
}

static void FirstLaunchLab()
{
    Eq(FirstStepsLab.Id,Exercises.StartupLab);
    Eq(Exercises.Routing,Exercises.NextAfterFirstSteps);
    Eq("First Steps",Exercises.Create(Exercises.StartupLab).Name);
    Eq(FirstStepsLab.Id,Exercises.OpenAtLaunch(true).Exercise);
    Eq("",Exercises.OpenAtLaunch(false).Exercise);
    Eq(0,Exercises.OpenAtLaunch(false).Devices.Count);
    T(Exercises.Create(Exercises.Office).Devices.Count==3&&Exercises.Brief(Exercises.Office).StartsWith("OFFICE 01",StringComparison.Ordinal));
    T(Exercises.Brief(FirstStepsLab.Id).Contains("Routing lab",StringComparison.Ordinal));
}

static void WorkspaceMinimizeStatus()
{
    var lab=Exercises.Create(FirstStepsLab.Id);
    var pc=lab.Find("PC01")!;var sw=lab.Find("SW01")!;
    var running=WorkspaceMinimize.Status(pc);
    T(running.StartsWith("PC01 minimized.",StringComparison.Ordinal),running);
    T(running.Contains("Double-click PC01",StringComparison.Ordinal)&&running.Contains("where you left it",StringComparison.Ordinal),running);
    var device=WorkspaceMinimize.Status(sw);
    T(device.StartsWith("SW01 minimized.",StringComparison.Ordinal)&&device.Contains("settings are kept",StringComparison.Ordinal),device);
    T(!device.Contains("where you left it",StringComparison.Ordinal),device);
    pc.Online=false;
    T(!WorkspaceMinimize.Status(pc).Contains("where you left it",StringComparison.Ordinal));
}

static void UserGuideCoverage()
{
    var folder=RepoFile(Path.Combine("docs","user-guide"));
    var onDisk=Directory.GetFiles(folder,"*.md").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
    T(onDisk.Length>=15,$"Expected the guide chapters on disk; found {onDisk.Length}.");
    Eq(string.Join(",",onDisk),string.Join(",",UserGuide.EmbeddedFiles()));
    var chapters=UserGuide.Chapters;
    Eq(UserGuide.IndexFile,chapters[0].File);
    Eq(onDisk.Length,chapters.Count);
    // Every chapter is reachable from the contents page, in the order it lists them.
    var listed=chapters[0].Blocks.SelectMany(GuideMarkdown.Links).Select(l=>UserGuide.Resolve(UserGuide.IndexFile,l))
        .Where(l=>l.Kind==GuideLinkKind.Chapter&&l.File!=UserGuide.IndexFile).Select(l=>l.File).Distinct().ToArray();
    Eq(string.Join(",",listed),string.Join(",",chapters.Skip(1).Select(c=>c.File)));
    foreach(var chapter in chapters)
    {
        T(chapter.Title.Length>0&&!chapter.Title.Contains('#'),$"{chapter.File} needs a title.");
        Eq(File.ReadAllText(Path.Combine(folder,chapter.File)).Replace("\r\n","\n").Length>0,true);
    }
    // The embedded text is the file on disk, not a copy.
    var main=GuideMarkdown.Parse("x.md",File.ReadAllText(Path.Combine(folder,"main-window.md")));
    Eq(main.Blocks.Count,UserGuide.Find("main-window.md")!.Blocks.Count);
}
static void UserGuideLinks()
{
    int chapterLinks=0,external=0,outside=0;
    foreach(var chapter in UserGuide.Chapters)
    foreach(var target in chapter.Blocks.SelectMany(GuideMarkdown.Links))
    {
        var link=UserGuide.Resolve(chapter.File,target);
        switch(link.Kind)
        {
            case GuideLinkKind.Chapter:
                var to=UserGuide.Find(link.File);
                T(to is not null,$"{chapter.File}: {target} names a page that is not bundled.");
                T(to!.HasAnchor(link.Anchor),$"{chapter.File}: {target} names a heading that does not exist.");
                chapterLinks++;break;
            case GuideLinkKind.External:
                T(link.Address.StartsWith("https://",StringComparison.Ordinal),$"{chapter.File}: {target} is not https.");
                external++;break;
            case GuideLinkKind.OutsideGuide:
                T(File.Exists(RepoFile(link.Address.Replace('/',Path.DirectorySeparatorChar))),$"{chapter.File}: {target} leads to a missing file {link.Address}.");
                T(UserGuide.OutsideMessage(link).Contains(link.Address,StringComparison.Ordinal));
                outside++;break;
            default: throw new Exception($"{chapter.File}: {target} cannot be followed.");
        }
    }
    T(chapterLinks>20&&external>0&&outside>0,$"Expected every link kind; got {chapterLinks}/{external}/{outside}.");
    // Same-page, cross-page with anchor, outside and unsafe links.
    var same=UserGuide.Resolve("routers.md","#ospf");Eq(GuideLinkKind.Chapter,same.Kind);Eq("routers.md",same.File);Eq("ospf",same.Anchor);
    var cross=UserGuide.Resolve("glossary.md","routers.md#static-nat");Eq("routers.md",cross.File);Eq("static-nat",cross.Anchor);
    var tutorial=UserGuide.Resolve("limitations.md","../tutorials/00-getting-started.md");
    Eq(GuideLinkKind.OutsideGuide,tutorial.Kind);Eq("docs/tutorials/00-getting-started.md",tutorial.Address);
    T(UserGuide.OutsideMessage(tutorial).Contains("Help → Tutorials"));
    Eq(GuideLinkKind.OutsideGuide,UserGuide.Resolve("limitations.md","../PROGRESS.md").Kind);
    foreach(var unsafeLink in new[]{"http://example.com","file:///C:/Windows","javascript:alert(1)","mailto:a@b.c","//host/share",""})
        T(UserGuide.Resolve("routers.md",unsafeLink).Kind is GuideLinkKind.Broken or GuideLinkKind.OutsideGuide&&UserGuide.Resolve("routers.md",unsafeLink).Kind!=GuideLinkKind.External,$"{unsafeLink} must not open.");
    // Duplicate headings get GitHub's -1 suffix.
    var dup=GuideMarkdown.Parse("d.md","# T\n## Notes\n## Notes\n");
    Eq("notes-1",dup.Blocks.OfType<GuideHeading>().Last().Anchor);
}
static void UserGuideRendering()
{
    var all=UserGuide.Chapters.SelectMany(c=>c.Blocks).ToList();
    var fences=Directory.GetFiles(RepoFile(Path.Combine("docs","user-guide")),"*.md").SelectMany(File.ReadLines).Count(l=>l.TrimStart().StartsWith("```",StringComparison.Ordinal));
    T(fences>0);Eq(fences/2,all.OfType<GuideCode>().Count());
    T(all.OfType<GuideTable>().Any(),"Expected tables.");
    T(all.OfType<GuideQuote>().Any(),"Expected block quotes.");
    T(all.OfType<GuideList>().Any(l=>l.Ordered)&&all.OfType<GuideList>().Any(l=>l.Items.Any(i=>i.Depth>0)),"Expected numbered and nested lists.");
    // An escaped pipe stays inside its cell, as text.
    var table=GuideMarkdown.Parse("t.md","| A | B |\n|---|---|\n| `x \\| y` | one \\| two |\n").Blocks.OfType<GuideTable>().Single();
    Eq(2,table.Rows[0].Count);Eq("x | y",GuideMarkdown.Plain(table.Rows[0][0]));Eq("one | two",GuideMarkdown.Plain(table.Rows[0][1]));
    // No raw Markdown markers survive outside code.
    foreach(var chapter in UserGuide.Chapters)
    foreach(var block in chapter.Blocks)
    {
        IEnumerable<IReadOnlyList<GuideInline>> texts=block switch{
            GuideHeading h=>[h.Text],GuideParagraph p=>[p.Text],GuideQuote q=>[q.Text],
            GuideList l=>l.Items.Select(i=>i.Text),GuideTable t=>t.Header.Concat(t.Rows.SelectMany(r=>r)),_=>[]};
        foreach(var run in texts.SelectMany(x=>x).Where(r=>r.Style!=GuideStyle.Code))
            T(!run.Text.Contains("**")&&!run.Text.Contains("](")&&!run.Text.Contains('`'),$"{chapter.File}: raw Markdown in \"{run.Text}\".");
    }
    var inline=GuideMarkdown.Inline("Use **bold `code`**, *italic*, snake_case and [a link](routers.md#ospf).");
    T(inline.Any(r=>r.Style==GuideStyle.Bold&&r.Text=="bold "));T(inline.Any(r=>r.Style==GuideStyle.Code&&r.Text=="code"));
    T(inline.Any(r=>r.Style==GuideStyle.Italic&&r.Text=="italic"));T(inline.Any(r=>r.Text.Contains("snake_case")));
    T(inline.Any(r=>r.Link=="routers.md#ospf"&&r.Text=="a link"));
    Reject(()=>GuideMarkdown.Parse("bad.md","# T\n```\nopen fence\n"));
}

sealed class FakeTime : TimeProvider
{
    long ticks;
    public override long GetTimestamp() => ticks;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public void Advance(TimeSpan by) => ticks += by.Ticks;
}

