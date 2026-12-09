# Limitations: what EITS does not simulate

EITS 0.1.0 is a teaching simulator, not an emulator.

**Networking:** no dynamic routing beyond single-area OSPFv2 (no BGP, RIP, multi-area OSPF or OSPFv3; see [routers](routers.md#ospf)), per-VLAN or multiple spanning tree (one common Rapid Spanning Tree is simulated), dynamic NAT and PAT (only static one-to-one NAT on routers is simulated), stateful firewalling, port numbers in rules, MAC address tables, native VLANs, IPv6 DHCP or SLAAC, wireless, WAN/ISP links or real packet capture. Packet traces are deterministic explanations.
**Cisco:** the router and switch CLIs accept only the documented commands, without abbreviations. They are not IOS.
**Windows Server:** no AD forests, trusts, replication, sites or nested OUs; no real Group Policy engine (only the documented policy types); A/AAAA records only; no DHCP lease timers, exclusions, failover or option 82; no real SMB/NTFS files or inheritance; no Hyper-V. Unsupported roles and policy categories are not emulated.
**Windows PC:** one network adapter; a limited command set; no real browser, HTTPS or scripts; no attachments in email.
**Devices:** printers are network endpoints only (no drivers or queues). Endpoints have one network interface.
**Limits:** 128 devices, 512 cables, 300 events per lab.

If you need any of these, check [the development tracker](../PROGRESS.md) for plans.
