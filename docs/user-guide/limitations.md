# Limitations: what EITS does not simulate

EITS is an offline teaching simulator, not an emulator. This guide distinguishes stable 1.0.0 from features available in 1.1.0-preview.1.

**Networking:** one common Rapid Spanning Tree and single-area IPv4 OSPF only (no per-VLAN STP, BGP, RIP, multi-area OSPF or OSPFv3). There is no general-purpose switch MAC forwarding table or `show mac address-table` command. Switch port security does learn secure MAC addresses, and endpoints have a separate IPv4 ARP cache. Native VLANs, DHCPv6, SLAAC, wireless, dedicated WAN link models and real packet capture are not implemented. A simulated router can represent an ISP, but cannot reach the real Internet.

**Transport, filtering and NAT:** 1.0 has stateless firewall rules and static one-to-one IPv4 NAT. The 1.1 preview adds TCP/UDP reachability probes, port-aware ACL and firewall matching, optional return-flow state and IPv4 PAT overload. Firewall and PAT state exist only within one probe; there are no durable sessions, expiry timers, dynamic address pools, port forwarding, or application payload inspection. Layer 5 and Layer 6 are not independently simulated. A successful Layer 7 listener check does not send an HTTP request or DNS query. See [Routers](routers.md#static-nat) and [Firewalls](firewalls.md).

**Operations:** the 1.1 preview adds contextual CLI help and read-only config comparison, not a rollback preview. Learner-facing pre/post operational snapshot controls, configurable link delay, jitter, loss, and scheduled traffic are not in the released builds.
**Cisco:** the router and switch CLIs accept a subset of IOS-style commands. The 1.1 preview can list keywords for an incomplete command with `?`; it does not execute general IOS abbreviations.
**Windows Server:** no AD forests, trusts, replication, sites or nested OUs; no real Group Policy engine (only the documented policy types); A/AAAA records only; no DHCP lease timers, exclusions, failover or option 82; no real SMB/NTFS files or inheritance; no Hyper-V. Unsupported roles and policy categories are not emulated.
**Windows PC:** one network adapter; a limited command set; no real browser, HTTPS or scripts; no attachments in email.
**Devices:** printers are network endpoints only (no drivers or queues). Endpoints have one network interface.
**Limits:** 128 devices, 512 cables, 300 events per lab.

If you need any of these, check [the development tracker](../PROGRESS.md) for plans.
