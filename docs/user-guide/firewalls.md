# Firewalls

A firewall is a routed device: each cable end gets an interface address (set by selecting the cable), and it can hold static routes. Its rules decide what it forwards.

## How rules work
- Rules are checked **top to bottom**; the **first match wins**.
- Anything that matches no rule is **denied** (default deny).
- By default rules are **stateless**: a request and reply are checked separately, so each needs a rule. The 1.1 preview also supports optional return-flow matching for a TCP/UDP probe, described below.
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

## Transport probes and optional state (1.1 preview)

The simulation supports rules matching TCP or UDP and, optionally, a single port on either end of the probe. This is different from a router ACL's destination-only `eq`. The regular desktop rule editor still edits the legacy traffic-category rules above; it does not expose protocol/port or stateful controls. The built-in **Transport & OSI** lab comes preconfigured with a stateful firewall. Use the Console's [transport probes](command-reference.md#transport-and-osi-11-preview) there; the standard Firewall **Trace** tab still uses traffic categories.

With state enabled, an allowed TCP/UDP probe can receive its matching reply through the same firewall without a broad reverse rule. Matching uses protocol and both address/port pairs within that probe. It does not open a path for unrelated inbound traffic, persist across probes, or model a timed session table. A blocked or missing return path can still time out.

## Not simulated
Firewall NAT, port ranges, application payload inspection, durable firewall sessions and firewall traffic logging.
