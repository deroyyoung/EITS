# Lab files

Ready-made lab files you can load with **Open** in EITS. They are only in this repository; the installer does not include them.

| File | Tutorial | Starts at | Grade |
| --- | --- | --- | --- |
| [small-office-routing-starter.eits.json](small-office-routing-starter.eits.json) | [12: Small-office routing](../tutorials/12-small-office-routing-lab.md#starter-lab-skip-the-build) | Part C, with the RTR01–RTR03 cable disconnected and no NAT yet | 2 Lab Builder goals: 1 / 2 at the start, 2 / 2 when solved. The rest of the checklist is marked by hand. |
| [enterprise-capstone-baseline.eits.json](enterprise-capstone-baseline.eits.json) | Enterprise capstone (no tutorial yet) | A healthy HQ and two branches. Nothing is broken. | 4 Lab Builder goals, all passing. This is an author file, not a learner export. |
| [enterprise-capstone-failover.eits.json](enterprise-capstone-failover.eits.json) | [Capstone ticket: WAN outage failover](capstone-failover-ticket.md), [evidence worksheet](capstone-failover-worksheet.md) | The baseline, with the HQ–BR1 carrier circuit down and Branch 1 cut off | 4 Lab Builder goals: 2 / 4 at the start, 4 / 4 when solved. The carrier cable must stay down; that is checked by hand. |
| [dhcp-relay-two-vlan.eits.json](dhcp-relay-two-vlan.eits.json) | [Classroom lab: DHCP relay across two VLANs](dhcp-relay-lab.md) | Staff VLAN 10 gets no DHCP offer; Operations VLAN 20 works | 3 Lab Builder goals: 1 / 3 at the start, 3 / 3 when solved. Scope, lease source and saved config are checked by hand. |
| [dns-or-connectivity.eits.json](dns-or-connectivity.eits.json) | [Classroom lab: DNS or connectivity?](dns-or-connectivity-lab.md) | Two PCs cannot open the intranet by name: one DNS client fault, one gateway fault | 3 Lab Builder goals: 1 / 3 at the start, 3 / 3 when solved. Name resolution is not a goal type, so the DNS repair is checked by hand. |
| [lacp-member-failure.eits.json](lacp-member-failure.eits.json) | [Classroom lab: LACP member failure and recovery](lacp-member-failure-lab.md) | Both ends of the two-cable uplink are LACP passive, so Port-channel 1 never forms | 2 Lab Builder goals: 0 / 2 at the start, 2 / 2 when solved, and still 2 / 2 with one member down. The bundle state, failover drill and save are checked by hand. |
| [vlan-trunk-floor-switch.eits.json](vlan-trunk-floor-switch.eits.json) | [Classroom lab: VLAN trunks and the new floor switch](vlan-trunk-lab.md) | SW01's uplink to the new SW02 is an access port, and SW02's trunk allows only VLAN 10 | 5 Lab Builder goals: 1 / 5 at the start, 3 / 5 after the first fix, 5 / 5 when solved. Saving, extra VLANs and the written native VLAN question are checked by hand. |
| [ipv4-duplicate-address.eits.json](ipv4-duplicate-address.eits.json) | [Classroom lab: IPv4 addressing and a duplicate address](ipv4-duplicate-address-lab.md) | A new PC has the printer's address, and a re-imaged PC has a /28 mask | 4 Lab Builder goals: 1 / 4 at the start, 4 / 4 when solved. The address plan (printer kept at .50, PCs in their range, /24) is checked by hand. |

The learner files were exported with **Lab Builder → Export with hints**. The capstone baseline is an author file, not a learner export. Learners choose **No Hints** or **Guided**. The test `Tutorial 12 starter lab opens with the link fault, survives save/reopen and grades the NAT goal` loads the file and checks the fault, save and reopen, the grade before and after the fix, and the grader's limits.

## Enterprise capstone baseline

The capstone baseline is the known-good network that later capstone tickets start from. It uses only features already in EITS, and every goal passes when it opens. Lab Builder will not export a learner copy until an author introduces a fault.

| Site | Devices | Networks |
| --- | --- | --- |
| HQ | HQ-RTR, HQ-SW, HQ-SRV01, HQ-PC01 | Users VLAN 10: 10.10.10.0/24 (gateway .1). Servers VLAN 20: 10.10.20.0/24. HQ-RTR routes both on Gi0/0 subinterfaces. |
| Branch 1 | BR1-RTR, BR1-SW, BR1-PC01 | 10.20.10.0/24 (gateway .1) |
| Branch 2 | BR2-RTR, BR2-SW, BR2-PC01 | 10.30.10.0/24 (gateway .1) |
| WAN | OSPF area 0 triangle | HQ–BR1 10.255.0.0/30, HQ–BR2 10.255.0.4/30, BR1–BR2 10.255.0.8/30. Router IDs 1.1.1.1, 2.2.2.2 and 3.3.3.3. LAN interfaces are passive. |

HQ-SRV01 (10.10.20.10) is the DNS and DHCP server for all three sites. It has one scope per site (.100–.149), and each LAN gateway has `ip helper-address 10.10.20.10`. DNS has `hq-srv01.corp.test` and `intranet.corp.test`. Each PC has a DHCP lease from its own site's scope.

Record a baseline before you change anything:

```text
HQ-PC01>  ipconfig /all
BR1-PC01> ping 10.10.20.10
BR1-PC01> nslookup intranet.corp.test
BR1-PC01> tracert <BR2-PC01 address>
HQ-RTR#   show ip ospf neighbor
HQ-RTR#   show ip route
```

Each router should show two FULL neighbors, and each site should reach the other two directly over its own WAN link. Branch-to-branch traffic does not pass through HQ. Later capstone tickets start from this file. The first is [WAN outage failover](capstone-failover-ticket.md).

The test `enterprise capstone baseline: HQ and two branches reach HQ services over OSPF, with relayed DHCP and DNS, and survive save/reopen` checks all of this, including save and reopen.

If you edit a file, re-export it from Lab Builder rather than hand-editing the JSON, and run the tests. To check companion files, duplicate names and local links, run `python3 scripts/audit-classroom-labs.py --author-only enterprise-capstone-baseline.eits.json` ([details](../../tests/lab-audit/README.md)).

**Instructors:** See the [Tutorial 12 answer key](../instructor/12-small-office-routing-answer-key.md), the [capstone failover answer key](../instructor/capstone-failover-answer-key.md), the [DHCP relay answer key](../instructor/dhcp-relay-answer-key.md), the [DNS or connectivity answer key](../instructor/dns-or-connectivity-answer-key.md), the [IPv4 duplicate-address answer key](../instructor/ipv4-duplicate-address-answer-key.md), the [VLAN trunk rubric](../instructor/vlan-trunk-rubric.md), and the [LACP member failure rubric](../instructor/lacp-member-failure-rubric.md) for marking and reset instructions.
