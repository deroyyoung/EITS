# Simulated Windows Server 2022

A server is a single-port device with simulated Windows roles. You can manage it in three places, which all change the same lab state:

1. **Server desktop** — double-click the server or **Configure → Open server workspace**. Closest to real Windows.
2. **Inspector → Server / PC** tab — quick forms.
3. **Console** with the server selected — commands such as `dhcp scope …` (see [Command reference](command-reference.md)).

Configure the server's IP address (inspector **Configure**) before adding roles.

## Server desktop
- The window opens locked. **Send Ctrl+Alt+Del** is a button in the simulated window. It does not send that shortcut to your computer. Sign in as `.\Administrator` with the practice password, or as `CORP\user` / `user@corp.test` after the server has a directory. The **Sign in to** line follows the name you type. A wrong password shows "The user name or password is incorrect." and leaves the current session as it was. The same `signin` and `signin-local` commands work in the server console. MMC consoles on this desktop use the app's dark-blue colours for now; whether they should be light is still open.
- A refused DNS, directory, share, or DHCP change opens **Access is denied**. The text is the same sentence the server console returns, and the lab is unchanged. Close it with **OK**.
- An administrator sign-in offers Server Manager immediately. **No** on that prompt leaves the desktop up. **Yes** opens the dashboard of simulated roles. A standard sign-in does not open it.
- Opening Server Manager or another management tool shows a simulated User Account Control prompt. An administrator chooses Yes or No. Anyone else types an administrator password. **No** closes the prompt and changes nothing. The prompt does not sign that administrator in, and it does not change your real computer.
- **DNS Manager → New Host** adds an A record for an IPv4 address or an AAAA record for an IPv6 address. Cancel, or a mismatched address, adds nothing. The server console `dns add` still accepts either address.
- **DHCP** shows **Address leases** for the selected scope. A lease names the lab client that holds it. A reservation is marked separately. An empty scope says there are no leases.
- **File Shares → New share** creates the share. **Permissions** sets the Share list and the NTFS list separately. A client can open the share only when both lists allow it. A refused change opens **Access is denied** and the lists stay as they were.
- **Active Directory Users and Computers** is the directory console: the domain, organizational units, users, groups, and deleted objects. A standard user who creates an object gets **Access is denied**, and the directory stays as it was. The console uses the app's dark blue; whether it should be light is still open.
- **Start** menu: **Server Manager**, **DNS Manager**, **DHCP Manager**, **File Shares**, **Drive Policy**, **Server Console**, **Event Viewer**, plus **Active Directory** and **Group Policy Management** once the server is a domain controller.
- Taskbar: Start, **Server Manager** and **Desktop**.
- Power state is the device's **Power on** setting; it affects only this simulated server.

> **Screenshot placeholder (to be captured after the UI redesign):** server desktop with Start menu open.

## Server Manager tabs
| Tab | Use it to |
| --- | --- |
| **Dashboard** | See the local server's network settings and role tiles (**Active Directory**, **DNS Server**, **DHCP Server**, **File and Storage Services**). **Add roles** opens DNS or DHCP configuration, or promotes the server to a new lab domain (**Promote server**). |
| **DNS** | Shows this server's IPv4 address, **Enable DNS**, the record list, and **Add record** (A or AAAA). The unsigned console can edit DNS. After a sign-in, only **Domain Admins** and **Dns Admins** can, and a refusal leaves the records unchanged. |
| **DHCP** | List scopes; select one to edit or click **New scope**. Fields: **First IPv4**, **Last IPv4**, **IPv4 prefix or mask**, **Default gateway (optional)**, **DNS server (optional)**; **Apply scope**. |
| **File Shares** | **Create share**; set Read allow/deny for a user or group on the **Share** and **NTFS** lists (**Set Share permission**, **Set NTFS permission**). |
| **Drive Policy** | Save an OU-linked mapped drive: **Policy name**, **Target organizational unit (OU)**, **Drive letter**, **Simulated share path** → **Save drive policy**. |
| **Console** | Simulated PowerShell-style and CMD commands for this server. |
| **Events** | This lab's event log. |

## Active Directory Domain Services
- **Promote:** Dashboard → **Add roles** → domain name such as `corp.test` → **Promote server**, or inspector **Promote to domain controller**, or `domain new corp.test`. Promotion also enables DNS and creates records for the domain and `<server>.<domain>`. Each server hosts at most one domain; domain names must be unique in the lab. New domains start with OUs `Computers` and `Users`. The unsigned server console acts as the local administrator, which is how a lab is built. After someone signs in on that server, directory changes, shares, share ACLs and DHCP scopes need **Domain Admins**. DNS record changes need **Domain Admins** or **Dns Admins**. A refused change leaves the lab as it was. The unsigned console can still do all of these.
- **Start → Active Directory** (domain controllers only): **New organizational unit**, **New user**, **New group**, **Add to group…**, **Reset password…**, **Move to Deleted Objects…**, **Restore** / **Restore to…**, and a user profile (**Display name**, **Description**, **Office**, **Email**, **Save profile**). OUs are flat (no nesting).
- Lab passwords must be 6–128 characters. They are stored hashed. Use invented passwords only.
- Clients join with **Server / PC → Join simulated domain**, the console `join <domain> [ou]`, or the PC terminal. Joining needs the client's DNS server to be the domain controller.

## DNS
A/AAAA records only. Clients use the DNS server in their own settings (static or from DHCP). `nslookup` and `Resolve-DnsName` query it. DNS traffic must be routed and allowed by any firewall.

## DHCP
- One IPv4 scope per subnet; several scopes per server are allowed. Editing a scope replaces it and clears only that scope's leases, so renew the clients.
- Reservations: `dhcp reserve <IPv4> <client>` (inside the pool). Remove a scope: `dhcp remove <first IPv4>`. List: `get-dhcpserverv4scope`.
- Remote subnets need a router `ip helper-address`; see [Routers](routers.md#dhcp-relay).
- Not modelled: lease expiry and renewal timing, exclusions, option 82, failover, authorization.

## File shares and permissions
A share has two lists, **Share** and **NTFS**. Access needs an Allow on both and is blocked by a Deny on either (deny wins). Rights are Read and Write. Principals are users, groups or `Everyone`. Test from a client with `net use \\SRV01\Sales [read|write]`, the inspector **Check file share access**, or the PC's File Explorer mapped drives.

## Group Policy
Two kinds exist in 0.1.0:
1. **Key/value policies** — inspector **Create and link Group Policy** or `gpo link <name> <ou> <key> <value>`. Used by the Sales onboarding lab (`DriveMap` = `S`).
2. **Mapped-drive policies** — **Drive Policy** tab or **Start → Group Policy Management** (**New drive mapping**, **Edit selected mapping**, **Link to OU**, **Save linked mapping**, and **Effective results** for a selected joined computer). Used by the Drive lab and by PC File Explorer.

> **Known issue (under review, likely a bug):** the two kinds do not count for each other. A drive mapping made in **Drive Policy** or **Group Policy Management** (`MappedDrive`) does **not** satisfy the Sales onboarding lab, which checks for `DriveMap` = `S`. Use the key/value policy for that lab until this is fixed.

Policies apply by the OU of the signed-in user or the computer. `gpresult /r` on the client lists them. A mapped drive still needs Share and NTFS permissions to open.

## Web and mail roles
See [Network services](network-services.md).

## Compared with real Windows Server 2022
| EITS | Real Windows Server 2022 |
| --- | --- |
| Server Manager → Add roles → Promote server | Server Manager → **Add Roles and Features** (AD DS) → **Promote this server to a domain controller** |
| Active Directory window | **Active Directory Users and Computers** (`dsa.msc`), **Active Directory Administrative Center** |
| DNS tab / DNS Manager | **DNS Manager** (`dnsmgmt.msc`) |
| DHCP tab / DHCP Manager | **DHCP** console (`dhcpmgmt.msc`), with authorization in AD |
| File Shares tab | Server Manager → **File and Storage Services → Shares**, folder **Properties → Sharing / Security** |
| Drive Policy / Group Policy Management | **Group Policy Management** (`gpmc.msc`) → GPO → **User Configuration → Preferences → Windows Settings → Drive Maps** |
| Server Console | Windows PowerShell / Command Prompt (only the listed commands work) |
| Events tab | **Event Viewer** (`eventvwr.msc`) |
