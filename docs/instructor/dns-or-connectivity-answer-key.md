# Instructor answer key: DNS or connectivity?

**Instructor material.** This page is in the public repository; don't hand it out or link to it from learner material. The learner material is the [lab page](../labs/dns-or-connectivity-lab.md) and the [lab file](../labs/dns-or-connectivity.eits.json). Neither contains this key.

Every output quoted here was produced by EITS from the lab file, using only behavior on `main`. The test `DNS or connectivity lab: same browser symptom, …` checks each quoted output, both repairs, the reopen and the variants below.

## The two faults

| PC | Failing layer | Fault | Fix |
| --- | --- | --- | --- |
| ACC-PC01 | **Name resolution** | Preferred DNS server is `10.10.20.11`, a mistyped address with nothing behind it | DNS server `10.10.20.10`: Control Panel → Ethernet0 → Properties, or `signin-local administrator Practice123!` then `dnsclient 10.10.20.10` |
| HR-PC01 | **Connectivity** | Default gateway is `10.10.30.254`; RTR01's VLAN 30 address is `10.10.30.1` | Gateway `10.10.30.1`, set on the topology |

## Model evidence

| Test | ACC-PC01 (before) | HR-PC01 (before) |
| --- | --- | --- |
| Browser by name | `DNS: No unique simulated DNS server at that address.` | `DNS: The configured DNS server is unreachable.` |
| Browser `http://10.10.20.40` | `HTTP 200 OK • WEB01 (10.10.20.40)` | `Network: HR-PC01: ARP for 10.10.30.254 got no reply.` |
| `nslookup intranet.corp.test` | `ERROR: No unique simulated DNS server at that address.` | `ERROR: The configured DNS server is unreachable.` |
| `nslookup intranet.corp.test 10.10.20.10` | `intranet.corp.test → 10.10.20.40` | `ERROR: DNS server 10.10.20.10 is unreachable.` |
| `ipconfig` | `… GW 10.10.10.1 … DNS 10.10.20.11` | `… GW 10.10.30.254 … DNS 10.10.20.10` |
| `ping <gateway>` | `ping 10.10.10.1` passes | `ping 10.10.30.254` fails, but `ping 10.10.30.1` passes: the real gateway is on-link, but the PC isn't using it |
| `ping 10.10.20.10` | `PASS` | `FAIL …` with `ARP for 10.10.30.254 got no reply` |
| **Conclusion** | Network fine, so DNS client setting | Network broken at the first hop, so the gateway. The DNS error is a symptom. |

Both browser errors start with `DNS:`. The teaching point is that the HR one isn't a DNS fault. The second sentence differs ("no … server at that address" vs "unreachable"), and the by-address test separates them.

After both fixes, each PC shows `HTTP 200 OK • WEB01 (10.10.20.40)` with title "Corp intranet", and `nslookup` shows `intranet.corp.test → 10.10.20.40`. Grade is `3 / 3`, and all of this survives save and reopen.

## What Grade checks, and what it cannot

| Grade line | At start | Solved | Proves | Does **not** prove |
| --- | --- | --- | --- | --- |
| `ACC-PC01 reaches WEB01 over IPv4` | `PASS` | `PASS` | Accounting's network path works | **Anything about DNS.** It passes with the DNS fault still in place. |
| `HR-PC01 reaches WEB01 over IPv4` | `TODO` | `PASS` | HR's gateway fault is fixed | Name resolution |
| `HR-PC01 reaches DNS01 over IPv4` | `TODO` | `PASS` | HR can reach the DNS server | That a lookup succeeds |

Lab Builder goals only test IP reachability. There is no DNS goal. **Fixing HR alone gives `3 / 3` while ACC-PC01 still can't resolve names.** The DNS repair is manual evidence.

## Rubric (10 points)

| # | Pts | Objective | Evidence | Grade covers it? |
| --- | --- | --- | --- | --- |
| 1 | 3 | Correct layer for each PC, with proof | The step 2 table: ACC is DNS (page opens by IP, DNS server pings); HR is connectivity (fails by IP, can't reach 10.10.20.10). Needs the by-IP browser test or the ping to 10.10.20.10. | **No — manual evidence** |
| 2 | 1 | Exact errors quoted | The two `DNS:` lines above | **No — manual evidence** |
| 3 | 2 | ACC-PC01 repaired | Browser by name loads "Corp intranet"; `nslookup` → `10.10.20.40`; DNS server `10.10.20.10` | **No — manual evidence** |
| 4 | 2 | HR-PC01 repaired | `3 / 3`; gateway `10.10.30.1` | **Yes** for reachability; check the gateway value by hand |
| 5 | 1 | Nothing else changed | DNS01, WEB01, RTR01 and SW01 unchanged; PC addresses unchanged | **No — manual evidence** |
| 6 | 1 | Survives reopen | Both PCs still load by name after reopening the submitted file | **No — manual evidence** |

## Variants

| Variant | Grade | Telling evidence | Mark |
| --- | --- | --- | --- |
| **Both fixed** | 3 / 3 | Both browsers load by name | 10 |
| HR fixed only | 3 / 3 | ACC-PC01 still `DNS: No unique simulated DNS server at that address.` | Lose item 3; item 1 depends on the table |
| ACC's DNS pointed at WEB01 (10.10.20.40) | unchanged | `DNS: WEB01 has the DNS server address 10.10.20.40 but is not running DNS.` | Item 3 scores 0 |
| HR's DNS server changed instead of the gateway | 1 / 3 | Wrong layer; with DNS `10.10.20.40` the error becomes `DNS: WEB01 has the DNS server address 10.10.20.40 but is not running DNS.` | Items 1 and 4 score 0 |

## Resetting

Give each learner their own copy, and keep a master they can't write to. A clean copy opens at `1 / 3 objectives met`, with ACC-PC01's DNS `10.10.20.11` and HR-PC01's gateway `10.10.30.254`. Opening pages and running lookups doesn't change the file; only the learner's fixes and saves do. Check the master's SHA-256 against the repository file at the commit you took it from.
