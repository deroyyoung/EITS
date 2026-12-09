# Classroom lab: IPv4 addressing and a duplicate address

**Lab file:** [ipv4-duplicate-address.eits.json](ipv4-duplicate-address.eits.json).

**Before you start, make a working copy.** EITS has no **Save As**: **Save** overwrites the file you opened. In File Explorer, copy the lab file to a new name, for example `ipv4-duplicate-address-yourname.eits.json`, and open only that copy. Keep the original untouched so you can start again.

Then choose **No Hints** or **Guided** in the hint selector. Both grade the same way. **No Hints** only hides the hints: this file contains five, and **Guided** reveals them one at a time. If your instructor wants a lab with no hint text at all, they hand out a separate file exported with **Export without hints**, which leaves the hints out of the file. Background reading: [Address Plan](../user-guide/troubleshooting-tools.md#address-plan), [free build A](../tutorials/08-free-build.md) and [Tutorial 01](../tutorials/01-routing-lab.md) (gateways).

**Time:** about 30 minutes. Everything is simulated inside EITS. No packets reach your real network.

## The office address plan

| Network | Purpose | Gateway |
| --- | --- | --- |
| 10.10.10.0/24 (mask 255.255.255.0) | Office LAN on SW01 | 10.10.10.1 (RTR01 Gi0/0) |
| 10.10.20.0/24 | Server LAN | 10.10.20.1 (RTR01 Gi0/1) |

| Office LAN range | Use |
| --- | --- |
| 10.10.10.1 | RTR01, the default gateway |
| 10.10.10.2–10.10.10.19 | Reserved for network equipment. Don't assign. |
| 10.10.10.20–10.10.10.49 | PCs, statically assigned: PC01 .21, PC02 .22, PC03 .23 |
| 10.10.10.50 | PRN01, the office printer. **Reserved:** it is printed on every user's setup sheet. |
| 10.10.10.51–10.10.10.254 | Free |

SRV01, the file server, is 10.10.20.10/24.

## The ticket

> **TKT-5310.** Since PC02 was set up this morning, nobody can print to PRN01, and PC02 can't reach the file server SRV01. PC03 was re-imaged yesterday and also can't reach SRV01. PC01 works normally.

**Your job:** find each addressing fault, prove it with evidence, and fix it on the PC that has it.

**Rules:**
- Don't change PRN01, SRV01, RTR01 or SW01.
- Use the address plan. A fix that works but breaks the plan is not a fix.

## 1. Record a healthy reference

PC01 is known to work. From PC01:

```text
PC01> ipconfig
PC01> ping 10.10.20.10
```

Expected: PC01 is `10.10.10.21/24` with gateway `10.10.10.1`, and the ping to SRV01 passes. Use PC01 as the reference when you compare the other PCs.

## 2. Collect evidence before you change anything

1. Click **Address Plan** above the canvas. Copy every warning exactly.
2. From PC01, `ping 10.10.10.50` (the printer). Copy the error.
3. On PC02 and PC03, run `ipconfig` and compare each line with the address plan.
4. From PC02, `ping 10.10.20.10`. From PC03, `ping 10.10.20.10`, `ping 10.10.10.1` and `ping 10.10.10.21`.

Fill in this table:

| PC | Address / prefix | Gateway | Matches the plan? | Which pings fail, and the exact error |
| --- | --- | --- | --- | --- |
| PC02 | | | | |
| PC03 | | | | |

## 3. Explain each fault

Answer in one or two sentences each:

1. Why does PC01's ping to the printer fail, even though PC01 itself is configured correctly?
2. Why does PC02's ping to SRV01 leave PC02 but fail on the **reply**? Which device reports the problem?
3. Work out PC03's subnet from its prefix: its network address, broadcast address and usable range. Why can PC03 reach some office PCs but not its own gateway?

## 4. Fix and verify

1. Fix each PC according to the address plan. Change only the PC that has the fault.
2. Rerun **Address Plan**. It should show no warnings.
3. Rerun every ping from step 2. Each should pass.
4. Click **Grade**, then **Save** your working copy, close it and reopen it. The fixes should still be there.

## Hand in

- Your table from step 2 and your answers from step 3.
- The **Address Plan** warnings before your fix, and the empty list after it.
- Your saved working copy, not the original lab file.

## How this works on real Windows

- Windows detects a duplicate address with ARP when the address is assigned. It disables the address and shows *"Windows has detected an IP address conflict"*. In `ipconfig /all`, the address is listed as `(Duplicate)`. EITS doesn't model that probe. Instead, every device that ARPs for the address sees two answers and refuses to pick one.
- `arp -a` on a real PC that cached the wrong MAC would show the other device's physical address. Compare it with `getmac` on each suspect.
- Set static addresses in **Settings → Network & internet → Ethernet → IP assignment → Edit**, or with `New-NetIPAddress` and `Set-NetIPInterface` in PowerShell. The prefix length is the mask.
- In a real office, DHCP reservations for printers, and an IP address management (IPAM) record, stop this ticket from happening.
