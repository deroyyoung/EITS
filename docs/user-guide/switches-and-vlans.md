# Switches and VLANs

Open a switch by double-clicking it or with **Configure → Open switch workspace**.

## Port names
`Gi1/0/1`, `Gi1/0/2`, … in the order the switch's cables appear in the lab. Removing a cable can renumber later ports.

## Access ports and trunks
- An **access port** carries one untagged VLAN (default VLAN 1).
- A port with a list of **trunk VLANs** is a trunk that carries those VLANs tagged (802.1Q). There is no "allow all" trunk: list the VLANs. Up to 128 VLANs per trunk. No native VLAN is simulated.

## Ports tab
Shows each port's peer, link and administrative state and VLANs. Select a port, choose **Access** (with **Access VLAN (1–4094)**) or **Trunk** (with **Trunk VLANs, such as 10,20 or 10-12**), set **Administratively enabled**, and click **Apply port**. The Ports tab, the CLI and the cable inspector all edit the same setting.

## VLANs tab
Each VLAN in use, its access ports and the trunks carrying it.

## CLI tab
| Mode | Commands |
| --- | --- |
| `SW01>` | `enable`, `show interfaces status`, `show vlan brief`, `show interfaces trunk` |
| `SW01#` | `configure terminal`, `disable`, the `show` commands, `show running-config`, `show startup-config`, `copy running-config startup-config`, `reload`, `reload confirm` |
| `SW01(config)#` | `interface Gi1/0/n`, `exit`, `end` |
| `SW01(config-if)#` | `switchport mode access`, `switchport access vlan <1-4094>`, `switchport trunk allowed vlan <list>`, `switchport trunk allowed vlan add <list>`, `switchport trunk allowed vlan remove <list>`, `shutdown`, `no shutdown`, `exit`, `end` |

```text
enable
show interfaces status
configure terminal
interface Gi1/0/1
switchport access vlan 10
interface Gi1/0/3
switchport trunk allowed vlan 10,20
switchport trunk allowed vlan add 30-31
end
show interfaces trunk
```
`switchport mode access` turns a trunk back into an access port. `remove` keeps at least one VLAN on a trunk. Startup configuration works as for [routers](routers.md#startup-configuration).

## Not simulated
No MAC address table, STP, port security, EtherChannel or voice VLANs. The CLI never touches a real switch.
