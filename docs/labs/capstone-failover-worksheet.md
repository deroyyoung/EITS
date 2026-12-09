# Capstone evidence worksheet: WAN outage failover

Use this blank record with the [capstone ticket](capstone-failover-ticket.md) and its lab file, [enterprise-capstone-failover.eits.json](enterprise-capstone-failover.eits.json). Fill it in as you work. It doesn't tell you the cause or the fix: those are for you to find and write down.

Paste output into each box, or summarize it in your own words where the box asks for a summary. **Matches the ticket?** means: does it agree with what the ticket's *Record the symptoms* or *Expected evidence after the repair* section says you should see? Answer Yes or No. If No, write what differs.

| | |
| --- | --- |
| Name | |
| Date | |
| Lab Builder mode | No Hints / Guided |
| File you saved | |

**Ground rule:** the HQ-RTR to BR1-RTR cable is the carrier's circuit. Leave it disconnected until section 8.

## 1. Grade record

| When | Grade shown (for example 2 / 4) |
| --- | --- |
| On opening the file, before any change | |
| After your repair | |
| After `reload confirm` on each router you changed | |
| After saving, closing and reopening the lab | |

## 2. Symptoms, before you change anything

Run these first:

```text
BR1-PC01> ping 10.10.20.10
BR1-PC01> tracert 10.10.20.10
BR1-PC01> ipconfig /all
BR1-RTR#  show ip ospf neighbor
BR1-RTR#  show ip route
HQ-RTR#   show ip route
HQ-PC01>  ping 10.10.20.10
BR2-PC01> ping 10.10.20.10
```

| Device and command | What you saw | Matches the ticket? |
| --- | --- | --- |
| BR1-PC01 `ping 10.10.20.10` | | |
| BR1-PC01 `tracert 10.10.20.10`: last hop that answers, and the message after it | | |
| BR1-PC01 `ipconfig /all`: IPv4 address and default gateway | | |
| BR1-RTR `show ip ospf neighbor`: how many neighbors, and on which interfaces | | |
| BR1-RTR `show ip route`: are there any `O` routes? | | |
| HQ-RTR `show ip route`: is there a route to 10.20.10.0/24? | | |
| HQ-PC01 and BR2-PC01 `ping 10.10.20.10` | | |

## 3. Investigation: the backup link (10.255.0.8/30)

Run these on **both ends** of the BR1–BR2 link:

```text
BR1-RTR#  show ip ospf neighbor
BR1-RTR#  show ip ospf interface
BR1-RTR#  show running-config
BR2-RTR#  show ip ospf neighbor
BR2-RTR#  show ip ospf interface
BR2-RTR#  show running-config
```

| Question | Your notes |
| --- | --- |
| Which interface on each router faces the other branch, and what are its address and mask? | BR1-RTR: <br> BR2-RTR: |
| What does `show ip ospf interface` report for that interface on each end? | BR1-RTR: <br> BR2-RTR: |
| What in `show running-config` differs between the two ends, for that link? | |

**Cause, in one sentence, written before you change anything:**

> &nbsp;

## 4. Changes you made

List every command you typed in configuration mode, in order. Include `end` and the save. Add rows as needed.

| # | Router | Command | Why |
| --- | --- | --- | --- |
| 1 | | | |
| 2 | | | |
| 3 | | | |
| 4 | | | |
| 5 | | | |

| Router you changed | Saved with `copy running-config startup-config`? | `show startup-config` contains your change? |
| --- | --- | --- |
| | | |

## 5. Evidence after the repair (carrier circuit still down)

```text
BR1-RTR#  show ip ospf neighbor
BR1-RTR#  show ip route
HQ-RTR#   show ip route
BR1-PC01> tracert 10.10.20.10
BR1-PC01> ipconfig /renew
BR1-PC01> ipconfig /all
BR1-PC01> ping 10.30.10.100
```

**Neighbors.** BR1-RTR `show ip ospf neighbor`:

| Neighbor ID | State | Address | Interface | Matches the ticket? |
| --- | --- | --- | --- | --- |
| | | | | |

**Routes.** BR1-RTR `show ip route`, for the HQ and Branch 2 networks:

| Network | `[distance/cost]` | Next hop | Interface | Matches the ticket? |
| --- | --- | --- | --- | --- |
| 10.10.10.0/24 | | | | |
| 10.10.20.0/24 | | | | |
| 10.30.10.0/24 | | | | |
| 10.255.0.4/30 | | | | |

HQ-RTR's route to 10.20.10.0/24: `______________________________`. Matches the ticket? ____

**Trace.** BR1-PC01 `tracert 10.10.20.10`:

| Hop | Address that answered | Which router or server is it? |
| --- | --- | --- |
| 1 | | |
| 2 | | |
| 3 | | |
| 4 | | |

Matches the ticket? ____

**DHCP.** BR1-PC01 `ipconfig /renew`, then `ipconfig /all`:

| Field | Value | Matches the ticket? |
| --- | --- | --- |
| Lease line from `ipconfig /renew` | | |
| IPv4 address | | |
| Default gateway | | |
| DNS server | | |
| Which server answered, and through which router does the relayed request cross? | | |

**Branch to branch.** BR1-PC01 `ping 10.30.10.100` (BR2-PC01): ____

## 6. Reload check

On **each router you changed**, run `copy running-config startup-config` and then `reload confirm`. Then check BR1-RTR again:

```text
BR1-RTR#  show ip ospf neighbor
BR1-RTR#  show ip route
```

| Router reloaded | Neighbors on BR1-RTR afterwards | BR1-RTR routes the same as in section 5? | Grade afterwards |
| --- | --- | --- | --- |
| | | | |

## 7. Save and reopen check

Save the lab, close it, and open the saved file again. Then repeat:

```text
BR1-RTR#  show ip ospf neighbor
BR1-PC01> tracert 10.10.20.10
BR1-PC01> ipconfig /renew
```

| Check | Same as section 5? |
| --- | --- |
| BR1-RTR neighbors | |
| BR1-PC01 trace | |
| BR1-PC01 DHCP lease | |
| Grade | |

## 8. When the carrier restores the circuit (only if your instructor asks)

| Check | What you saw | Matches the ticket's section 4? |
| --- | --- | --- |
| BR1-RTR `show ip ospf neighbor`: neighbors and interfaces | | |
| BR1-RTR route to 10.10.20.0/24 | | |
| BR1-PC01 `tracert 10.10.20.10`: number of hops | | |

## Before you hand in

- [ ] Sections 1, 2 and 5 are complete, with the carrier circuit down in section 5.
- [ ] The cause in section 3 is one sentence, written before the change.
- [ ] Section 4 lists every configuration command, on the router where you typed it.
- [ ] Every router you changed is saved, and section 6 shows it survives `reload confirm`.
- [ ] Section 7 shows the saved file reopens with the same evidence.
