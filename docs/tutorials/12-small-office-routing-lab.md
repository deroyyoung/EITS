# Tutorial 12: Small-office routing lab — failed link, OSPF recovery and static NAT

**Open it:** click **New** (free build) and start at Part A, or open the [starter lab](#starter-lab-skip-the-build) to start at Part C with the fault already in place. Use the [grading checklist](#grading-checklist) at the end. **Grade** scores only part of it.
**In the app:** See **Help → Tutorials → Small-office routing: repair a link and verify static NAT** for the offline free-build walkthrough.

**Time:** 45 minutes. **Before this:** [Tutorial 01](01-routing-lab.md) (gateways and router CLI) and [free build A–C](08-free-build.md). Reference: [Routers → OSPF](../user-guide/routers.md#ospf), [Routers → Static NAT](../user-guide/routers.md#static-nat) and [tracert](../user-guide/troubleshooting-tools.md#tracert).

You build a small office with three routers in a triangle running OSPF, plus an internet handoff on the edge router.
1. Break one router link and diagnose it from the PC and from the routers.
2. Repair the link and prove OSPF went back to the original path.
3. Add static NAT on the edge router and use `tracert` to prove the translation is what lets replies come back.

Every **Expected** block below was captured from EITS on main as of #122. If you build the network exactly as described, compare your output against the example, especially the neighbors, route cost, next hop and destination.

## The network

```text
                     SRV01 203.0.113.50   (provider test server, no gateway)
                        |
                   Gi0/2 203.0.113.1   NAT outside
                     RTR01  (edge, router ID 1.1.1.1)
        Gi0/0 10.0.12.1 /     \ Gi0/1 10.0.13.1     NAT inside on both
                       /       \
  Gi0/0 10.0.12.2  RTR02 ----- RTR03  Gi0/0 10.0.13.2
     (2.2.2.2)  Gi0/1 10.0.23.1   Gi0/1 10.0.23.2   (3.3.3.3)
                                    | Gi0/2 10.3.30.1
                                   SW01
                                  /    \
                 PC01 10.3.30.10        PC02 10.3.30.11
```

| Device | Role | Addresses |
| --- | --- | --- |
| RTR01 | Edge router: OSPF and NAT | `Gi0/0` `10.0.12.1/30` to RTR02, `Gi0/1` `10.0.13.1/30` to RTR03, `Gi0/2` `203.0.113.1/24` to SRV01 |
| RTR02 | Backup path | `Gi0/0` `10.0.12.2/30` to RTR01, `Gi0/1` `10.0.23.1/30` to RTR03 |
| RTR03 | Office router | `Gi0/0` `10.0.13.2/30` to RTR01, `Gi0/1` `10.0.23.2/30` to RTR02, `Gi0/2` `10.3.30.1/24` to SW01 |
| SW01 | Office switch | layer 2, all ports VLAN 1 |
| PC01 | Staff PC with a public mapping | `10.3.30.10/24`, gateway `10.3.30.1`, global `203.0.113.10` |
| PC02 | Staff PC without a mapping | `10.3.30.11/24`, gateway `10.3.30.1` |
| SRV01 | Stands in for a server on the internet | `203.0.113.50/24`, **no gateway** |

This lab uses RFC 1918 private addresses and the RFC 5737 documentation range `203.0.113.0/24`. SRV01 deliberately has no gateway and no route back to the office subnet. It can answer only an address on its own subnet, so PC01 reaches it only once NAT gives PC01 the address `203.0.113.10`.

---

## Starter lab: skip the build

[`docs/labs/small-office-routing-starter.eits.json`](../labs/small-office-routing-starter.eits.json) is this network built exactly as in Part A. It already has the fault from Part C: the RTR01–RTR03 cable is disconnected. NAT is not configured yet. It is a [Lab Builder](09-lab-builder.md) learner file with ticket INC-1212 and five hints.

1. Click **Open** and choose the file. **Expected:** the **Practice lab** tab shows the ticket, and the RTR01–RTR03 cable is dashed.
2. Click **Grade**. **Expected:** `1 / 2 objectives met`, with `TODO  PC01 reaches SRV01 over IPv4` and `PASS  PC02 reaches RTR01 over IPv4`.
3. Skip Parts A and B. The healthy outputs in Part B are your baseline. Start at Part C step 1. You don't need to disconnect the cable yourself.
4. When Part E is done, **Grade** shows `2 / 2 objectives met`.

**What Grade can and cannot score.** The two goals cover only the reachability results. Mark the rest of the [grading checklist](#grading-checklist) by hand:

| Checklist item | Scored by Grade? | Why |
| --- | --- | --- |
| 1–3 Build and baseline | No | Already done in the starter file. Award the points, or ask the learner to explain the Part B outputs. |
| 4–5 Diagnosis | No | It is written work. |
| 6 OSPF recovery | **No** | OSPF reroutes through RTR02, so every reachability goal passes with the cable still disconnected. Check RTR03's neighbors and the `[110/2]` route yourself. |
| 7–8 Static NAT and the mapped trace | Partly | `PC01 reaches SRV01` passes once NAT works. It also passes if someone gives SRV01 a gateway, so check that SRV01 still has none. |
| 9 Control host | No | Goals can only require that something works, not that PC02 fails. |
| 10 Inbound mapping | No | Reachability goals ping the target's own address (`10.3.30.10`), not the global `203.0.113.10`. |
| 11 Optional | No | Check the trace. |
| — | `PC02 reaches RTR01` | A guard that passes from the start. It turns to `TODO` if office routing is broken, for example by removing `router ospf 1` from RTR03. |

The file is only in this repository. The installed app doesn't include it yet.

## Part A. Build the office (15 minutes)

1. Click **New**. Add three **Router**s, one **Windows Server**, one **Switch** and two **Computer**s. **Expected:** they are named `RTR01`, `RTR02`, `RTR03`, `SRV01`, `SW01`, `PC01`, `PC02`.
2. Connect cables **in this order**, because router ports are numbered in cable order ([Routers → Port names](../user-guide/routers.md#port-names)):
   1. RTR01–RTR02
   2. RTR01–RTR03
   3. RTR02–RTR03
   4. RTR01–SRV01
   5. RTR03–SW01
   6. PC01–SW01
   7. PC02–SW01
3. Address the end devices with **Configure** → **Apply device configuration**:
   - **PC01:** `10.3.30.10`, prefix `24`, gateway `10.3.30.1`.
   - **PC02:** `10.3.30.11`, prefix `24`, gateway `10.3.30.1`.
   - **SRV01:** `203.0.113.50`, prefix `24`, gateway empty.
4. Double-click **RTR01** → **CLI**:
   ```text
   enable
   configure terminal
   interface Gi0/0
   ip address 10.0.12.1 255.255.255.252
   exit
   interface Gi0/1
   ip address 10.0.13.1 255.255.255.252
   exit
   interface Gi0/2
   ip address 203.0.113.1 255.255.255.0
   exit
   router ospf 1
   router-id 1.1.1.1
   network 10.0.0.0 0.255.255.255 area 0
   network 203.0.113.0 0.0.0.255 area 0
   passive-interface Gi0/2
   end
   ```
   `passive-interface Gi0/2` advertises the handoff subnet to the office but forms no neighbor toward the provider.
5. **RTR02** → **CLI**:
   ```text
   enable
   configure terminal
   interface Gi0/0
   ip address 10.0.12.2 255.255.255.252
   exit
   interface Gi0/1
   ip address 10.0.23.1 255.255.255.252
   exit
   router ospf 1
   router-id 2.2.2.2
   network 10.0.0.0 0.255.255.255 area 0
   end
   ```
6. **RTR03** → **CLI**:
   ```text
   enable
   configure terminal
   interface Gi0/0
   ip address 10.0.13.2 255.255.255.252
   exit
   interface Gi0/1
   ip address 10.0.23.2 255.255.255.252
   exit
   interface Gi0/2
   ip address 10.3.30.1 255.255.255.0
   exit
   router ospf 1
   router-id 3.3.3.3
   network 10.0.0.0 0.255.255.255 area 0
   passive-interface Gi0/2
   end
   ```
7. Check the cabling on RTR03: `show ip interface brief`. **Expected** (the **Peer** column proves the cable order):
   ```text
   Interface   IPv4 address           Status                  Peer
   Gi0/0       10.0.13.2/30           up/up                   RTR01
   Gi0/1       10.0.23.2/30           up/up                   RTR02
   Gi0/2       10.3.30.1/24           up/up                   SW01
   ```
   If the peers are in a different order, your cables went in a different order. Change the addresses to match the peers, not the other way round.

## Part B. Record the healthy baseline (5 minutes)

Save the lab now (**Save**), so you can return to this point.

1. On **RTR03**, run `show ip ospf neighbor`. **Expected:**
   ```text
   Neighbor ID     State    Address         Interface
   1.1.1.1         FULL     10.0.13.1       Gi0/0
   2.2.2.2         FULL     10.0.23.1       Gi0/1
   ```
2. On **RTR03**, run `show ip route`. **Expected:**
   ```text
   IPv4 routes (C = connected, S = static, G = gateway, O = OSPF)
   C  10.0.13.0/30 via Gi0/0
   C  10.0.23.0/30 via Gi0/1
   C  10.3.30.0/24 via Gi0/2
   O  10.0.12.0/30 [110/2] via 10.0.13.1, Gi0/0
   O  203.0.113.0/24 [110/2] via 10.0.13.1, Gi0/0
   ```
   `[110/2]` means administrative distance 110 (OSPF) and cost 2: RTR03's Gi0/0 (1) plus RTR01's Gi0/2 (1).
3. Select **PC01**, then in **Console** run `tracert 203.0.113.1`. **Expected:**
   ```text
   Tracing route to 203.0.113.1 over a maximum of 30 hops

     1    <1 ms    <1 ms    <1 ms  10.3.30.1
     2    <1 ms    <1 ms    <1 ms  203.0.113.1

   Trace complete.
   ```
4. Still on PC01, run `ping 203.0.113.50`. **Expected:** the first line is `FAIL  Reply failed: SRV01 has no route to 10.3.30.10.` The request arrives, but the server cannot answer a private address. Write this down: Part E fixes it.

## Part C. Diagnose a failed link (10 minutes)

**The ticket:** *"Since this morning the internet path from the office looks different and the monitoring shows an extra hop. The edge router still responds."*

To create the fault, click the RTR01–RTR03 cable, untick **Cable connected** and click **Apply cable & ports**. (An instructor can do this before handing over the lab. Ask a partner to do it without telling you which cable.)

Diagnose from the user's side first, then work toward the routers.

1. **PC01** → `ping 203.0.113.1`. **Expected:** `PASS  RTR01 replied from 203.0.113.1.` The edge router is still reachable: OSPF already found another path. The ARP lines in the trace now name `RTR02`.
2. **PC01** → `tracert 203.0.113.1`. **Expected:**
   ```text
   Tracing route to 203.0.113.1 over a maximum of 30 hops

     1    <1 ms    <1 ms    <1 ms  10.3.30.1
     2    <1 ms    <1 ms    <1 ms  10.0.23.1
     3    <1 ms    <1 ms    <1 ms  203.0.113.1

   Trace complete.
   ```
   That is the extra hop: hop 2 is `10.0.23.1`, RTR02. The **EITS notes** under the trace say `Hop 2: RTR02 received the probe on Gi0/1 (10.0.23.1)`.
3. **RTR03** → `show ip interface brief`. **Expected:**
   ```text
   Interface   IPv4 address           Status                  Peer
   Gi0/0       10.0.13.2/30           down/down               RTR01
   Gi0/1       10.0.23.2/30           up/up                   RTR02
   Gi0/2       10.3.30.1/24           up/up                   SW01
   ```
   `down/down` on the port to RTR01 means the link itself has failed. If someone had typed `shutdown` on that port instead, it would show `administratively down`, and `show running-config` would list `shutdown`.
4. **RTR03** → `show ip ospf neighbor`. **Expected:** only one neighbor is left.
   ```text
   Neighbor ID     State    Address         Interface
   2.2.2.2         FULL     10.0.23.1       Gi0/1
   ```
5. **RTR03** → `show ip ospf interface brief`. **Expected:**
   ```text
   Interface   Area  IP Address/Mask     Cost  State    Nbrs
   Gi0/0       0     10.0.13.2/30        1     DOWN     0
   Gi0/1       0     10.0.23.2/30        1     UP       1
   Gi0/2       0     10.3.30.1/24        1     PASSIVE  0
   ```
6. **RTR03** → `show ip route`. **Expected:**
   ```text
   IPv4 routes (C = connected, S = static, G = gateway, O = OSPF)
   C  10.0.23.0/30 via Gi0/1
   C  10.3.30.0/24 via Gi0/2
   O  10.0.12.0/30 [110/2] via 10.0.23.1, Gi0/1
   O  203.0.113.0/24 [110/3] via 10.0.23.1, Gi0/1
   ```
   The connected route `10.0.13.0/30` is gone, and the route to the handoff now goes through RTR02 at cost 3.
7. Confirm from the other end: **RTR01** → `show ip interface brief` shows `Gi0/1       10.0.13.1/30           down/down               RTR03`. `show ip route` shows `O  10.3.30.0/24 [110/3] via 10.0.12.2, Gi0/0`.
8. Write a one-line diagnosis in your own words. **Model answer:** *The RTR01–RTR03 link (RTR01 Gi0/1 – RTR03 Gi0/0, 10.0.13.0/30) is physically down. OSPF lost the 1.1.1.1–3.3.3.3 adjacency and rerouted office traffic through RTR02, cost 2 → 3, so service continues with one extra hop.*

## Part D. Repair the link and verify OSPF recovery (5 minutes)

1. Click the RTR01–RTR03 cable, tick **Cable connected**, and click **Apply cable & ports**.
2. **RTR03** → `show ip ospf neighbor`. **Expected:** both neighbors are `FULL` again, exactly as in Part B step 1.
3. **RTR03** → `show ip route`. **Expected:** the same five lines as Part B step 2, including `O  203.0.113.0/24 [110/2] via 10.0.13.1, Gi0/0`.
4. **PC01** → `tracert 203.0.113.1`. **Expected:** two hops, as in Part B step 3. RTR02 is no longer in the path.
5. **RTR01** → `show ip route`. **Expected:**
   ```text
   IPv4 routes (C = connected, S = static, G = gateway, O = OSPF)
   C  10.0.12.0/30 via Gi0/0
   C  10.0.13.0/30 via Gi0/1
   C  203.0.113.0/24 via Gi0/2
   O  10.0.23.0/30 [110/2] via 10.0.12.2, Gi0/0
   O  10.3.30.0/24 [110/2] via 10.0.13.2, Gi0/1
   ```

Recovery is proved by three things matching the baseline: the neighbor table, the route costs, and the hop list.

## Part E. Static NAT, confirmed with tracert (10 minutes)

1. **RTR01** → **CLI**:
   ```text
   enable
   configure terminal
   interface Gi0/0
   ip nat inside
   exit
   interface Gi0/1
   ip nat inside
   exit
   interface Gi0/2
   ip nat outside
   exit
   ip nat inside source static 10.3.30.10 203.0.113.10
   end
   show ip nat translations
   ```
   Both office-facing links are `inside`, so the translation still works when traffic arrives through RTR02. **Expected:**
   ```text
   Pro  Inside global     Inside local      Outside local     Outside global
   ---  203.0.113.10      10.3.30.10        ---               ---
   Inside interfaces: Gi0/0, Gi0/1
   Outside interfaces: Gi0/2
   ```
2. **PC01** → `ping 203.0.113.50`. **Expected:** `PASS  SRV01 replied from 203.0.113.50.` The trace below it includes:
   ```text
   RTR01: NAT inside source 10.3.30.10 → 203.0.113.10
   ARP 203.0.113.50: SRV01
   Reply
   ARP 203.0.113.10: RTR01
   RTR01: NAT destination 203.0.113.10 → 10.3.30.10
   ```
   SRV01 answered `203.0.113.10`. RTR01 answers ARP for that address on the outside subnet and translates the reply back to PC01.
3. **PC01** → `tracert 203.0.113.50`. **Expected:**
   ```text
   Tracing route to 203.0.113.50 over a maximum of 30 hops

     1    <1 ms    <1 ms    <1 ms  10.3.30.1
     2    <1 ms    <1 ms    <1 ms  10.0.13.1
     3    <1 ms    <1 ms    <1 ms  203.0.113.50

   Trace complete.
   ```
   Every hop answers, including SRV01, which sees only `203.0.113.10`.
4. Now the control test from **PC02**, which has no mapping: `tracert -h 4 203.0.113.50`. **Expected:**
   ```text
   Tracing route to 203.0.113.50 over a maximum of 4 hops

     1    <1 ms    <1 ms    <1 ms  10.3.30.1
     2    <1 ms    <1 ms    <1 ms  10.0.13.1
     3     *        *        *     Request timed out.
     4     *        *        *     Request timed out.

   Trace complete.
   ```
   The EITS note says why: `Hop 3 to 4: no answer. The probes reach SRV01, but its echo reply does not get back: SRV01 has no route to 10.3.30.11.` Same path, same server: the only difference is the NAT entry. That is the proof that static NAT carries PC01's replies.
5. From outside in: select **SRV01** and run `tracert 203.0.113.10`. **Expected:**
   ```text
   Tracing route to 203.0.113.10 over a maximum of 30 hops

     1    <1 ms    <1 ms    <1 ms  203.0.113.1
     2    <1 ms    <1 ms    <1 ms  10.0.13.2
     3    <1 ms    <1 ms    <1 ms  203.0.113.10

   Trace complete.
   ```
   The note for hop 3 is `PC01 is the destination and answered with an echo reply.` The global address leads to PC01.
6. **Optional, NAT and OSPF together:** disconnect the RTR01–RTR03 cable again and repeat step 3 on PC01. **Expected:** four hops, `10.3.30.1`, `10.0.23.1`, `10.0.12.1`, `203.0.113.50`, and still `Trace complete.` The translated traffic now enters RTR01 on Gi0/0, which is also `ip nat inside`. Reconnect the cable afterwards.
7. **Save**, close the lab, and open it again. **Expected:** `tracert 203.0.113.50` from PC01 gives the same three hops. NAT and OSPF settings are saved; OSPF routes are recalculated when the lab opens.

## If it does not work

- **Neighbor missing on a link that is up:** both ends need an address that a `network` statement matches, and the same mask (`/30` on both). `show ip ospf interface` on that port explains mismatches it can see.
- **`O  203.0.113.0/24` missing on RTR03:** RTR01 needs `network 203.0.113.0 0.0.0.255 area 0`. `passive-interface` alone does not advertise anything.
- **PC01 still gets `SRV01 has no route to 10.3.30.10` after Part E:** check `show ip nat translations`. The local address must be `10.3.30.10`, and both RTR01 links to the office must be listed under **Inside interfaces**.
- **`… is this router's own address on Gi0/x`:** you typed RTR01's address as the global. Use an unused address in `203.0.113.0/24`, such as `203.0.113.10`.
- **PC02 works too:** check that SRV01 has **no** gateway. With gateway `203.0.113.1`, SRV01 would send replies to RTR01, which can route to `10.3.30.0/24` without NAT.
- **Port names differ from this page:** the cables were made in another order. Read the **Peer** column of `show ip interface brief` and adapt the commands.

## Grading checklist

A free build has no automatic objectives, and the starter lab's **Grade** covers only part of this list (see [what Grade can and cannot score](#starter-lab-skip-the-build)). An instructor or the learner marks each line using the evidence named. 20 points; 16 is a pass, and items 4, 6, 9 and 10 are required to pass.

| # | Check | Evidence | Points |
| --- | --- | --- | --- |
| 1 | Cables, addresses and router IDs as in [The network](#the-network) | `show ip interface brief` on all three routers: every port `up/up`, peers as in the table | 2 |
| 2 | Three OSPF adjacencies, LAN and handoff passive | `show ip ospf neighbor` on each router lists the other two as `FULL`. `show ip ospf interface brief` shows `PASSIVE` on RTR01 Gi0/2 and RTR03 Gi0/2 | 2 |
| 3 | Baseline recorded | Part B outputs: RTR03 route `[110/2] via 10.0.13.1`, two-hop trace | 1 |
| 4 | Failed link found and identified correctly | The written diagnosis names RTR01 Gi0/1 – RTR03 Gi0/0 (10.0.13.0/30) as physically down (`down/down`), not a shutdown or an OSPF setting | 3 |
| 5 | Diagnosis uses evidence from both sides | Diagnosis cites at least: the PC trace with `10.0.23.1` as hop 2, RTR03's single neighbor, and the `[110/3]` route | 2 |
| 6 | OSPF recovery verified | After the repair: two `FULL` neighbors on RTR03, `O 203.0.113.0/24 [110/2] via 10.0.13.1`, and a two-hop trace | 3 |
| 7 | Static NAT configured correctly | `show ip nat translations` shows `203.0.113.10  10.3.30.10`, inside `Gi0/0, Gi0/1`, outside `Gi0/2`. SRV01 still has no gateway | 2 |
| 8 | Mapped host traced | PC01 `tracert 203.0.113.50` ends `Trace complete.` with SRV01 at hop 3 | 1 |
| 9 | NAT proved with the control host | PC02 trace times out from hop 3, and the learner explains that SRV01 has no route to `10.3.30.11` while PC01's replies go to `203.0.113.10` | 2 |
| 10 | Inbound mapping confirmed | SRV01 `tracert 203.0.113.10` reaches PC01 in three hops | 1 |
| 11 | Optional part E6 or E7 completed | Four-hop trace through RTR02 with NAT, or the restored three-hop trace after reopening the lab | 1 |

**Common deductions:** "fixed" by adding a gateway to SRV01 (removes the reason for NAT; items 7–9 score 0); a static route on RTR03 that hides the OSPF failover (item 6 scores 0); the global address set to `203.0.113.1`, which EITS refuses.

## What EITS simplifies here

- **Failure detection is instant.** EITS withdraws routes as soon as the cable is disconnected. A real router notices its *own* port going down at once, but a failure behind a switch is only noticed when the dead interval expires (40 seconds by default, RFC 2328 §10.3). Expect a short outage on real equipment.
- **No default route.** EITS OSPF does not originate a default route (`default-information originate`), so SRV01 sits on the handoff subnet instead of somewhere beyond a provider router. In a real office, RTR01 would have `ip route 0.0.0.0 0.0.0.0 <provider>` and advertise it into OSPF.
- **Static NAT only.** A real office would usually also run PAT (`ip nat inside source list … overload`) so PC02 could reach the internet too. EITS simulates static one-to-one NAT only.
- **Traces** show `<1 ms` for every hop and one result per hop. There is no packet loss, rate limiting or load sharing.

## How this works on real Windows

- **tracert:** the same command on Windows 11 or Windows Server 2022: `tracert 203.0.113.50`, `tracert -d -h 4 203.0.113.50`. PowerShell: `Test-NetConnection 203.0.113.50 -TraceRoute`. Real traces show three round-trip times per hop and may resolve names unless you use `-d`.
- **ping and routes on the PC:** `ping 203.0.113.50`, `route print` or `Get-NetRoute -DestinationPrefix 0.0.0.0/0` to confirm the gateway, `Get-NetIPConfiguration` for the address.
- **Router side (Cisco IOS):** the commands in this lab are IOS syntax. On real IOS, `show ip ospf neighbor` also shows DR/BDR roles and a dead-timer countdown, and `show ip nat translations` lists active translations with port numbers alongside the static entry.
- **Seeing the failure on real Windows:** a client sees nothing more than the extra `tracert` hop. Monitoring tools and router logs (`%OSPF-5-ADJCHG … from FULL to DOWN`) are where a real help desk learns about it.
