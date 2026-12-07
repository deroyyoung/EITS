# Tutorial 01: Routing lab — repair the branch link

**Open it:** choose **Labs → Routing**. The lab is called *Branch routing*.
**Objectives graded:** 3. **Time:** 10 minutes. New to EITS? Do [Tutorial 11](11-first-steps-lab.md) first, then [Tutorial 00](00-getting-started.md); Tutorial 00 walks through this lab in more detail.

## The network

| Device | Role | Addresses |
| --- | --- | --- |
| PC01 | Staff workstation, VLAN 10 on SW01 | `10.77.10.10/24`, `2001:db8:10::10/64` |
| SW01 | Staff switch | layer 2 |
| RTR01 | Router | `Gi0/0` `10.77.10.1/24`, `2001:db8:10::1`; `Gi0/1` `10.77.20.1/24`, `2001:db8:20::1` |
| SW02 | Server switch, VLAN 20 | layer 2 |
| SRV01 | Server | `10.77.20.10/24`, `2001:db8:20::10/64` |

The cable RTR01–SW02 starts disconnected, and neither PC01 nor SRV01 has a default gateway.

## Steps

1. Click **Grade**. **Expected:** `0 / 3 objectives met`.
2. Double-click **RTR01**, open **CLI**, run `show ip interface brief`. **Expected:** `Gi0/1 … down/down … SW02`. Close the window.
3. Click the dashed red RTR01–SW02 cable. In the inspector tick **Cable connected** and click **Apply cable & ports**. **Expected:** the cable is solid; Grade shows `1 / 3`.
4. Select **PC01**. In **Configure** set **IPv4 gateway (optional)** `10.77.10.1` and **IPv6 gateway (optional)** `2001:db8:10::1`. Click **Apply device configuration**.
5. Select **SRV01** and set **IPv4 gateway** `10.77.20.1` and **IPv6 gateway** `2001:db8:20::1`. Apply.
6. Select **PC01**. In **Console** run `ping 10.77.20.10` and `ping 2001:db8:20::10`. **Expected:** both start with `PASS  SRV01 replied from …`.
7. Optional: in **Packet trace**, send a ping to `SRV01` and step through it with **Next ›**.
8. Click **Grade**. **Expected:** `3 / 3 objectives met`.

> **Screenshot placeholder (to be captured after the UI redesign):** Routing lab solved, grade 3/3.

## If it does not work
- `FAIL  PC01 has no usable IPv4 address or route.`: PC01 has no gateway, or the gateway is not in its subnet.
- `FAIL  Reply failed: SRV01 has no route to 10.77.10.10.`: the request arrived but SRV01 has no gateway for the reply.
- Cable still dashed: check that both port **Port enabled** boxes are ticked as well as **Cable connected**.

## How this works on real Windows
- **Set a static gateway (Windows Server 2022 or Windows 11):** `ncpa.cpl` → right-click the adapter → **Properties** → **Internet Protocol Version 4 (TCP/IPv4)** → **Properties** → **Use the following IP address** → **Default gateway**. Repeat on **Internet Protocol Version 6 (TCP/IPv6)**. PowerShell: `New-NetRoute -InterfaceAlias Ethernet -DestinationPrefix 0.0.0.0/0 -NextHop 10.77.10.1` (or `New-NetIPAddress … -DefaultGateway`).
- **Test:** `ping`, `tracert`, `Test-NetConnection 10.77.20.10` and `Get-NetRoute`.
- **Router:** on real Cisco IOS, `interface GigabitEthernet0/1` and `no shutdown` would bring up a shut interface; a physically unplugged cable has to be reconnected.
