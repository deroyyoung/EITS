# Tutorial 08: Free-build tutorials

Free build means an empty lab with no objectives. Click **New** to start one. If EITS asks about unsaved changes, save your work first, or choose **No** to stay in your lab. **Grade** says `Free build has no grade. Open a practice lab.`

Adding devices: on the **DEVICES** rail, click a device to drop it into the visible part of the canvas, or drag it onto the canvas. Devices are named automatically: `PC01`, `PC02`, `SW01`, `RTR01`, `FW01`, `SRV01`, `PRN01` and so on. A lab can hold up to 128 devices and 512 cables. PCs, servers and printers have **one** network port each, so connect several of them through a switch.

---

## A. Build and ping two PCs (5 minutes)
1. **New**. Add two **Computer**s.
2. Select **PC01** → **Configure**: **IPv4 address** `10.50.8.10`, **IPv4 prefix or mask** `24`, gateway empty → **Apply device configuration**.
3. Select **PC02** and set `10.50.8.20` / `24`.
4. Click **Connect cable**, click **PC01**, then **PC02**. **Expected:** `Cable connected.` and the button returns to **Connect cable**.
5. Select **PC01**, **Console**: `ping 10.50.8.20`. **Expected:** `PASS  PC02 replied from 10.50.8.20.`

## B. Access VLANs on a switch (10 minutes)
1. **New**. Add two computers and a **Switch**. Address the PCs as in A.
2. Cable **PC01–SW01** and **PC02–SW01**.
3. Double-click **SW01** → **Ports**. Select the port to PC01, choose **Access**, **Access VLAN** `10`, **Apply port**. Repeat for PC02's port.
   - Or click each cable and set the **SW01 PORT → Access VLAN** in the inspector.
4. Ping PC02 from PC01. **Expected:** `PASS`.
5. Change only PC02's port to VLAN `20` and ping again. **Expected:** `FAIL  PC01: ARP for 10.50.8.20 got no reply.` Different VLANs are separate networks.

## C. Router-on-a-stick: routing between VLANs (15 minutes)
1. **New**. Add two computers, a switch and a **Router**. Cable PC01–SW01, PC02–SW01, then SW01–RTR01.
2. Put PC01's switch port in access VLAN 10 and PC02's in VLAN 20.
3. Make the switch uplink a trunk. Double-click **SW01** → **CLI**:
   ```text
   enable
   configure terminal
   interface Gi1/0/3
   switchport trunk allowed vlan 10,20
   end
   show interfaces trunk
   ```
   **Expected:** `Gi1/0/3   trunking   10,20`. (Switch ports are numbered in cable order; check with `show interfaces status`.)
4. Double-click **RTR01** → **CLI**:
   ```text
   enable
   configure terminal
   interface Gi0/0.10
   encapsulation dot1q 10
   ip address 10.10.10.1 255.255.255.0
   no shutdown
   exit
   interface Gi0/0.20
   encapsulation dot1q 20
   ip address 10.10.20.1 255.255.255.0
   no shutdown
   end
   show ip interface brief
   ```
   **Expected:** `Gi0/0.10 10.10.10.1/24 up/up` and `Gi0/0.20 10.10.20.1/24 up/up`. In EITS the subinterface number must match the VLAN tag.
5. Address PC01 `10.10.10.10/24` gateway `10.10.10.1`, PC02 `10.10.20.10/24` gateway `10.10.20.1`.
6. Ping PC02 from PC01. **Expected:** `PASS`, with `RTR01 [802.1Q VLAN 10]` and `[802.1Q VLAN 20]` in the trace.

## D. DHCP relay across VLANs (15 minutes)
Continue from C.
1. Add a **Windows Server**, cable it to SW01, and put its port in access VLAN 20. Give it `10.10.20.10/24`, gateway `10.10.20.1` (it needs a route back to the client subnet).
2. Clear PC01's IPv4 address and gateway and apply.
3. Select the server → **Server / PC** → **Configure IPv4 DHCP scope**: start `10.10.10.100`, end `10.10.10.150`, prefix `24`, gateway `10.10.10.1` → **Apply**.
4. On **RTR01** CLI: `enable`, `configure terminal`, `interface Gi0/0.10`, `ip helper-address 10.10.20.10`, `end`.
5. Select **PC01**, run `ipconfig /renew`. **Expected:** `DHCP lease: 10.10.10.100` followed by the relay trace, including `relay forwards to 10.10.20.10 (giaddr 10.10.10.1)`.

## E. Save and reopen
**Save** writes an `.eits.json` file; **Open** reads it back. See [Saving and lab files](../user-guide/saving-and-files.md) for what is and is not saved.

## How this works on real equipment
- Cisco IOS uses the same `switchport trunk allowed vlan`, `interface Gi0/0.10`, `encapsulation dot1q 10` and `ip helper-address` commands. Real switches also need `switchport mode trunk`, and real routers do not require the subinterface number to match the tag.
- On Windows Server, a DHCP scope for a remote subnet works the same way: the relay's address (giaddr) picks the scope, and option 003 (Router) gives the client its gateway.
