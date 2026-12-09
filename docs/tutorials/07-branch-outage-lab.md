# Tutorial 07: Branch outage — incident INC-1042

**Open it:** choose **Labs → Branch outage**. The lab is called *Branch outage after switch cutover*.
**Objectives graded:** 6. **Time:** 30–45 minutes. This is the most realistic lab: there are two separate root causes.

## The story
After the access switch was replaced, **Sales (PC01)** cannot open the internal support portal. **Operations (PC02)** still can. **PC03** is a guest and must stay blocked from the portal. Read the incident and change record CHG-204 in the **Practice lab** tab before touching anything.

## The network
| Device | Role | Notes |
| --- | --- | --- |
| PC01 | Sales, VLAN 10 on SW01 | DHCP client (no address at start) |
| PC03 | Guest, VLAN 30 on SW01 | `10.66.30.21`, gateway `10.66.30.1` (FW01) |
| SW01 | Replaced access switch | trunk to SW02 |
| SW02 | Distribution switch | PC02 and SRV01 in VLAN 10; uplinks to RTR01 (VLAN 10) and FW01 (VLAN 30) |
| PC02 | Operations, VLAN 10 | `10.66.10.15`, works |
| SRV01 | DHCP server, VLAN 10 | `10.66.10.5`, approved pool `10.66.10.100–119 /24`, gateway `10.66.10.1` |
| RTR01 | Router | `10.66.10.1` users; `172.20.10.1/30` transit to FW01; static route to `10.66.20.0/24` |
| FW01 | Firewall | `10.66.30.1` guest, `172.20.10.2/30` transit, `10.66.20.1` HQ. Allows DNS and HTTP from `10.66.10.0/24` to the portal only |
| SRV02 | HQ DNS + portal | `10.66.20.10`, `support.corp.test` |

## Investigate (capture evidence first)
1. **Grade.** **Expected:** `2 / 6` (Operations works, guest isolation holds).
2. Compare the working and broken PCs. Select **PC02**, run `ipconfig /all` and `nslookup support.corp.test` (**Expected:** `support.corp.test → 10.66.20.10`). Select **PC01**, run `ipconfig /all` and `ipconfig /renew`. **Expected:** `ERROR: No DHCP offer on this VLAN. …`
3. PC01 cannot even reach the DHCP server, which is on another switch. Check layer 2: double-click **SW01** and **SW02**, compare their trunk ports (**Ports** tab, or CLI `show interfaces trunk`). The change record says VLANs 10 and 30 must both cross the trunk.

<details>
<summary>Root cause 1 and fix</summary>

SW01's trunk to SW02 carries only VLAN 30. Add VLAN 10: in SW01's **Ports** tab select the trunk port, set **Trunk VLANs** to `10,30`, **Apply port**. CLI: `enable`, `configure terminal`, `interface Gi1/0/3`, `switchport trunk allowed vlan add 10`, `end`. (Check the port name with `show interfaces status`.)

After this, `ipconfig /renew` on PC01 gives `DHCP lease: 10.66.10.100`, and Grade shows `4 / 6`.
</details>

4. With a lease, compare access by IP and by name from PC01: browse to `http://10.66.20.10/` on the PC desktop, then `nslookup support.corp.test`.

<details>
<summary>Root cause 2 and fix</summary>

`nslookup` fails with `No unique simulated DNS server at that address.` `ipconfig /all` shows DNS `10.66.20.99`, which came from the DHCP scope. The change record says DNS is `10.66.20.10`. Fix the scope on **SRV01** (server desktop **DHCP** tab after signing in as `.\Administrator` / `Practice123!`, or Console `dhcp scope 10.66.10.100 10.66.10.119 24 10.66.10.1 10.66.20.10`), then renew PC01.
</details>

5. Retest: PC01 resolves and opens `http://support.corp.test/`; PC02 still works; PC03 still cannot reach the portal (`FW01 blocked Http`). Do not change firewall rules or static routes.
6. **Grade.** **Expected:** `6 / 6 objectives met`.
7. **Handoff.** Open **Tickets**, create a ticket (or use your own notes) recording the impact, both root causes, what you changed, and before/after checks. **Save** a separate copy of the repaired lab with a new file name.

> **Screenshot placeholder (to be captured after the UI redesign):** SW01 Ports tab with the trunk VLAN list.

## How this works on real equipment
- **Cisco switch trunk:** `show interfaces trunk`, `switchport trunk allowed vlan add 10`. A missing VLAN on one end of a trunk is a classic cutover mistake.
- **Windows DHCP:** scope option 006 (DNS Servers) is set per scope or per server in the **DHCP** console; clients only get the change after renewing.
- **Incident handoff:** record impact, root cause, change made, verification and follow-up, as in an ITIL incident record.
