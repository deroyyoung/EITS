# Instructor answer key: DHCP relay classroom lab

**Instructor material.** This page is in the public repository; don't hand it out or link to it from learner material. The learner material is the [lab page](../labs/dhcp-relay-lab.md) and the [lab file](../labs/dhcp-relay-two-vlan.eits.json). Neither contains this key.

Every output quoted here was produced by EITS from the lab file. The test `DHCP relay classroom lab: a wrong VLAN 10 helper, …` checks the symptoms, the repair, reopen and reload, and every variant below.

## The fault and the fix

RTR01's Staff subinterface has the wrong helper. Gi0/0.10 has `ip helper-address 10.10.20.20`, which is FS01, the file server, not SRV01. The relay forwards Staff's DISCOVER to FS01. FS01 answers, but it runs no DHCP service because it has no scopes, so the PC sees:

```text
ERROR: No DHCP offer: FS01 (10.10.20.20) answered the relay, but it runs no DHCP service: it has no DHCP scopes.
```

The fix on RTR01:

```text
configure terminal
interface Gi0/0.10
no ip helper-address 10.10.20.20
ip helper-address 10.10.20.10
end
copy running-config startup-config
```

EITS keeps one helper per interface, so `ip helper-address 10.10.20.10` on its own also replaces the wrong one. Then `ipconfig /renew` on STAFF-PC01 gives 10.10.10.100/24, gateway 10.10.10.1 and DNS 10.10.20.10, from SRV01's 10.10.10.100–149 scope.

## What Grade checks, and what it cannot

| Grade line | At start | Solved | Proves | Does **not** prove |
| --- | --- | --- | --- | --- |
| `STAFF-PC01 reaches SRV01 over IPv4` | `TODO` | `PASS` | Staff has a working address and gateway | That it came from DHCP, or from SRV01 |
| `STAFF-PC01 reaches OPS-PC01 over IPv4` | `TODO` | `PASS` | Routing between the VLANs works | Same as above |
| `OPS-PC01 reaches SRV01 over IPv4` | `PASS` | `PASS` | VLAN 20 still works (a guard) | Anything about the fault |

`3 / 3` is necessary but not sufficient. These answers also pass:
- a static address on the PC;
- a rogue scope on FS01;
- the right helper left unsaved, because the PC keeps its lease.

## Rubric (10 points)

| # | Pts | Objective | Evidence | Grade covers it? |
| --- | --- | --- | --- | --- |
| 1 | 2 | Symptoms and diagnosis | Quotes the `FS01 (10.10.20.20) answered the relay, but it runs no DHCP service` error. Names RTR01 Gi0/0.10's helper 10.10.20.20 as FS01, not SRV01. | **No — manual evidence** |
| 2 | 2 | Reachability | `3 / 3 objectives met` | **Yes** |
| 3 | 2 | Correct scope and lease | The lease is in SRV01's 10.10.10.100–149 scope (select SRV01; the scope shows 1 lease). The renew trace ends `SRV01: offer → request → ACK 10.10.10.100/24 from scope 10.10.10.100–10.10.10.149.` | **No — manual evidence** |
| 4 | 1 | Correct gateway and DNS | `ipconfig /all`: gateway 10.10.10.1, DNS 10.10.20.10 | Partly (reachability needs a working gateway) |
| 5 | 2 | Saved and survives reopen and reload | RTR01 `show startup-config` has `ip helper-address 10.10.20.10` under Gi0/0.10. After `reload confirm`, `ipconfig /renew` still returns 10.10.10.100. | **No — manual evidence** |
| 6 | 1 | Nothing else changed | FS01 has no DHCP scope. Gi0/0.20 has no helper. STAFF-PC01 is still DHCP-assigned, not static. | **No — manual evidence** |

## Variants

| Variant | Grade | Telling evidence | Mark |
| --- | --- | --- | --- |
| **Solved** | 3 / 3 | Items 3–5 as quoted | 10 |
| Fixed, not saved | 3 / 3 | `show startup-config` still has `10.10.20.20`. After `reload confirm`, renew fails again with `No DHCP offer: FS01 …` | Lose item 5 |
| Added a VLAN 10 scope on FS01 | 3 / 3 | The renew trace says `FS01: offer → request → ACK …`. SRV01's VLAN 10 scope has no lease. | Lose items 3 and 6 |
| Static address on STAFF-PC01 | 3 / 3 | No lease in any scope. The address may be outside the pool (for example .50). | Lose items 3, 5 and 6 |
| Right helper on Gi0/0.20 instead | 1 / 3 | Staff still fails with `No DHCP offer: FS01 …` | Items 1 and 6 at most |
| Wrong helper removed, no new one | 1 / 3 | `No DHCP offer on this VLAN. Configure a local scope or a helper on the client-facing router interface.` | Item 1 at most |

## Resetting

Give each learner their own copy, and keep a master they can't write to. A clean copy opens at `1 / 3 objectives met`, with STAFF-PC01 unaddressed, OPS-PC01 at 10.10.20.100, and no lease in SRV01's VLAN 10 scope. If any of these differ, it isn't clean. Check the master's SHA-256 against the repository file at the commit you took it from.
