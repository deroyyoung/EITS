# Firewalls

A firewall is a routed device: each cable end gets an interface address (set by selecting the cable), and it can hold static routes. Its rules decide what it forwards.

## How rules work
- Rules are checked **top to bottom**; the **first match wins**.
- Anything that matches no rule is **denied** (default deny).
- Rules are **stateless**: a request and its reply are checked separately, so each needs a rule.
- A rule has a **Source** and **Destination** (IPv4 or IPv6 CIDR prefix, or `*` for any), a **Protocol** and an **Action** (Allow or Deny).
- Protocols: `Icmp` (ping), `Dns`, `Dhcp`, `Directory` (domain sign-in), `Smb` (file shares), `Http`, `Smtp`, `Pop3`, `Ntp` (router time sync), `Syslog` (router logs to a server), `Snmp` (router monitoring queries), or Any.
- Rules also apply to traffic addressed to the firewall itself.

## Firewall workspace
Double-click the firewall, or **Configure → Open firewall workspace**.
- **Rules:** the ordered list. **Move up**, **Move down**, **Remove selected**. The rule editor has **Source**, **Protocol**, **Destination**, **Action**, then **Append rule** or **Update selected**.
- **Interfaces:** attached cables, addresses and link state (edit them by selecting the cable on the canvas).
- **Trace:** choose **Source device**, **Destination device** and **Protocol**, then **Run simulation** to see where a packet is allowed or blocked. Read-only.

The same rules can be added in **Configure** under *FIREWALL • FIRST MATCH, DEFAULT DENY* (**Source CIDR or \***, **Destination CIDR or \***, **Protocol** typed as a name such as `Dns` or `*`, **Allow matching packets**, then **Append rule**).

## Good practice in the labs
Allow only what is needed, scoped to the right subnets or hosts (`/32` for one IPv4 host), in both directions. The Services, DNS outage and Branch outage labs check that unneeded traffic (usually ping) stays blocked.

## Not simulated
Stateful inspection, NAT, ports and port ranges, application inspection and logging.
