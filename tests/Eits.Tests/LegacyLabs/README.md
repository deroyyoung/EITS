# Legacy lab fixtures

Lab files written by earlier EITS builds, used by the `LegacyLabFixtures` test. Each one was produced by that build's own `Persistence.Encode`, run offline against its `Eits.Core`. Do not edit them by hand. The test checks that saving keeps every setting each file holds, with the same value. A later build may add new settings with default values, so the saved file can be longer, never lossy.

| Prefix | Build (main) | What it covers |
|---|---|---|
| `2026-11-30-mvp-` | a591c6f, the MVP | Office (AD, DNS, DHCP, GPO, shares) and routing labs, solved |
| `2026-11-30-web-` | 5db62c7 | Client connectivity lab, unsolved |
| `2026-12-01-` | b70196b | Services lab (web, mail, firewall), solved |
| `2026-12-05-` | c6a12cd | Services lab, unsolved |
| `2026-12-08-pre-routing-` | c2ee142, the last main before OSPF and NAT (#122) | First Steps, branch outage, DNS outage variant A, Sales drive (solved), and a built switching lab: EtherChannel, STP priority and cost, port security, 802.1Q trunks, router subinterfaces with a DHCP helper, saved startup-configs, a DHCP lease and DNS record |

The expected grades in the test are the grades each build gave its own file. Some "solved" builders of the time solved less than today's do, so they do not reach full marks.
