# Classroom lab: DHCP relay across two VLANs

**Lab file:** [dhcp-relay-two-vlan.eits.json](dhcp-relay-two-vlan.eits.json). Open it, then choose **No Hints** or **Guided** in Lab Builder. Background reading: [Routers → DHCP relay](../user-guide/routers.md#dhcp-relay) and [free build D](../tutorials/08-free-build.md#d-dhcp-relay-across-vlans-15-minutes).

## The network

| Device | Port | VLAN | Address |
| --- | --- | --- | --- |
| RTR01 | Gi0/0 (trunk to SW01) | 10: Gi0/0.10 | 10.10.10.1/24 (Staff gateway) |
| | | 20: Gi0/0.20 | 10.10.20.1/24 (Servers and Operations gateway) |
| SRV01 | SW01 Gi1/0/2 | 20 | 10.10.20.10. DNS and DHCP server. |
| FS01 | SW01 Gi1/0/3 | 20 | 10.10.20.20. File server. |
| STAFF-PC01 | SW01 Gi1/0/4 | 10 | DHCP |
| OPS-PC01 | SW01 Gi1/0/5 | 20 | DHCP (10.10.20.100) |

SRV01 is the only DHCP server. It has one scope per VLAN:

| Scope | Gateway | DNS |
| --- | --- | --- |
| 10.10.10.100–10.10.10.149 /24 | 10.10.10.1 | 10.10.20.10 |
| 10.10.20.100–10.10.20.149 /24 | 10.10.20.1 | 10.10.20.10 |

All traffic stays inside EITS. No real DHCP packets are sent.

## The ticket

> **TKT-3310.** A new Staff PC (STAFF-PC01, VLAN 10) gets no IP address, so the user cannot reach anything. Operations PCs on VLAN 20 are fine. The DHCP server is SRV01 (10.10.20.10), which also serves VLAN 10 through RTR01. Find out why Staff gets no offer, fix it, and confirm STAFF-PC01's address, gateway and DNS server.

**Rules:**
- SRV01 stays the only DHCP server.
- Don't give STAFF-PC01 a static address.
- Save any router you change with `copy running-config startup-config`.

## 1. Record the symptoms

```text
STAFF-PC01> ipconfig /renew
STAFF-PC01> ipconfig /all
OPS-PC01>   ipconfig /renew
```

STAFF-PC01's renew fails with a `No DHCP offer:` message, and `ipconfig /all` shows `(not set)` for every address. OPS-PC01 renews 10.10.20.100 straight from SRV01 on its own VLAN. Copy the whole STAFF-PC01 error into your notes. The grade starts at 1 / 3.

## 2. Diagnose

A Staff PC's DHCP broadcast can't leave VLAN 10 by itself. Work out where it goes and why nothing there offers a lease. In one sentence, write which device and setting are wrong and what they should be.

## 3. Verify the repair

After your change, run `ipconfig /renew` and then `ipconfig /all` on STAFF-PC01. You should see:

```text
DHCP lease: 10.10.10.100
...
RTR01 Gi0/0.10: relay forwards to 10.10.20.10 (giaddr 10.10.10.1).
...
SRV01: offer → request → ACK 10.10.10.100/24 from scope 10.10.10.100–10.10.10.149.
```

```text
   IPv4 Address............ : 10.10.10.100
   IPv4 Default Gateway.... : 10.10.10.1
   DNS Server.............. : 10.10.20.10
```

Check all three:
- **The address is from the VLAN 10 scope.** The relay's address (giaddr 10.10.10.1) chooses the scope.
- **The lease is on SRV01:** select SRV01 and check the VLAN 10 scope's lease count.
- **The gateway is 10.10.10.1**, not the VLAN 20 gateway.

Then:
1. Run `ping 10.10.20.10` and `nslookup srv01.corp.test` on STAFF-PC01. The grade should be 3 / 3.
2. Save the lab, close it and reopen it. STAFF-PC01 keeps 10.10.10.100 and the same gateway, and another `ipconfig /renew` returns the same address.
3. On RTR01, run `reload confirm` and renew once more. It should still work.

## What to hand in

- The STAFF-PC01 error from step 1, and your one-sentence diagnosis.
- The commands you entered, and on which device.
- STAFF-PC01's `ipconfig /all` after reopening the lab, and the renew trace line that names the scope.
