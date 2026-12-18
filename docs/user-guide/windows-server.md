# Simulated Windows Server 2022

A server is a single-port device with simulated Windows roles. You can manage it in three places, which all change the same lab state:

1. **Server desktop** — double-click the server or **Configure → Open server workspace**. Closest to real Windows.
2. **Inspector → Server / PC** tab — quick forms.
3. **Console** with the server selected — commands such as `dhcp scope …` (see [Command reference](command-reference.md)).

Configure the server's IP address (inspector **Configure**) before adding roles.

## Server desktop
- The window opens locked, even if the server already has a session. **Send Ctrl+Alt+Del** is a button in the simulated window. It does not send that shortcut to your computer. Choose **Administrator** or **Other user**. The **Sign in to** line follows the name you type. The same `signin` and `signin-local` commands work in the server console. The server desktop, Start menu, taskbar, and Server Manager keep their simulated Windows colors. **Appearance** does not change those screens yet.

  | Server | Name to type | Checked by |
  | --- | --- | --- |
  | Any server | `.\Administrator` (or `SRV01\Administrator`) with `Practice123!` | The server itself. This is the only local account. |
  | Domain controller | `CORP\user`, `user@corp.test`, or just `user` | The server's own directory. No network traffic. |
  | Member server joined to the domain | `CORP\user`, `user@corp.test`, or just `user` | The domain controller, over the simulated network. The server's DNS server must be the controller. If the controller can't be reached, the message says so instead of a password error. |

  A wrong user name or password shows "The user name or password is incorrect.", clears the password box and leaves the screen locked. The existing session, local or domain, stays exactly as it was. A successful sign-in replaces the current session; real Windows Server would keep the first user signed in as a separate session.
- A refused DNS, directory, share, or DHCP change opens **Access is denied**. The text is the same sentence the server console returns, and the lab is unchanged. Close it with **OK**.
- An administrator sign-in offers Server Manager immediately. **No** on that prompt leaves the desktop up. **Yes** opens the dashboard of simulated roles. A standard sign-in does not open it.
- Opening Server Manager or another management tool shows a simulated User Account Control prompt. An administrator chooses Yes or No. Anyone else types an administrator name and password: `.\Administrator`, or a Domain Admins member. On a joined member server the domain controller checks domain credentials, so they fail while it can't be reached. **No** closes the prompt and changes nothing. The prompt does not sign that administrator in, and it does not change your real computer. An approval lasts until someone signs out or signs in again; the next session is asked again.
- **Active Directory Users and Computers** is the directory console: the domain, organizational units, users, groups, and deleted objects. A standard user who creates an object gets **Access is denied**, and the directory stays as it was. This directory window, and Group Policy Management, follow **Appearance → Light / Dark**.
- **DHCP** shows **Address leases** for the selected scope, sorted by address. Choosing another scope switches the list. Each row names the lab client, or `unknown client` if it was removed from the lab. A reservation is listed once: **reservation (active)** when its client holds that address, **reservation (inactive)** until it renews, as the Windows DHCP console marks them. Real Windows also shows lease expiry; EITS leases do not expire. An empty scope says there are no leases.
- **Start** menu: **Server Manager**, **DNS Manager**, **DHCP Manager**, **File Shares**, **Drive Policy**, **Server Console**, **Event Viewer**, plus **Active Directory** and **Group Policy Management** once the server is a domain controller.
- Taskbar: Start, **Server Manager** and **Desktop**.
- Power state is the device's **Power on** setting; it affects only this simulated server.

> **Screenshot placeholder (to be captured after the UI redesign):** server desktop with Start menu open.

## Server Manager tabs
| Tab | Use it to |
| --- | --- |
| **Dashboard** | Light Server Manager page: **Server Manager ▸ Dashboard**, **Manage / Tools / View / Help**, and **Dashboard**, **Local Server**, **All Servers** plus each installed role. **Welcome** lists Quick Start tasks 1–5. **1** opens local server properties and **2** opens Add Roles and Features. Tasks **3–5**, What's New and Learn More are not simulated and do not open a website. Role tiles show a real Events count only when this server logged that role; otherwise the row says **Not simulated**. |
| **DNS** | Shows this server's IPv4 address, **Enable DNS**, the record list, and **New Host**. Enter a DNS name and choose **A** for IPv4 or **AAAA** for IPv6. **Cancel** discards the draft. Local administrators, **Domain Admins**, and **Dns Admins** can add records; refused or invalid changes leave the list unchanged. The simulated server console still supports `dns add` with either address family. |
| **DHCP** | List scopes; select one to edit or click **New scope**. Fields: **First IPv4**, **Last IPv4**, **IPv4 prefix or mask**, **Default gateway (optional)**, **DNS server (optional)**; **Apply scope**. |
| **File Shares** | **New share…** creates a share with empty permission lists. In **Permissions…**, choose an existing share and set Read allow/deny for a user or group separately with **Set Share permission** and **Set NTFS permission**. |
| **Drive Policy** | Save an OU-linked mapped drive: **Policy name**, **Target organizational unit (OU)**, **Drive letter**, **Simulated share path** → **Save drive policy**. |
| **Console** | Simulated PowerShell-style and CMD commands for this server. |
| **Events** | This lab's event log. |

## Active Directory Domain Services
- **Promote:** Dashboard → **Add Roles and Features** → **Server Roles** → **Active Directory Domain Services** → **AD DS** page: root domain name such as `corp.test` → **Install**, or inspector **Promote to domain controller**, or `domain new corp.test`. Promotion also enables DNS and creates records for the domain and `<server>.<domain>`. Each server hosts at most one domain; domain names must be unique in the lab. New domains start with OUs `Computers` and `Users`. The unsigned server console acts as the local administrator, which is how a lab is built. After someone signs in on that server, directory changes, shares, share ACLs and DHCP scopes need **Domain Admins**. DNS record changes need **Domain Admins** or **Dns Admins**. A refused change leaves the lab as it was. The unsigned console can still do all of these.
- **Start → Active Directory** (domain controllers only) opens **Active Directory Users and Computers**, after the UAC prompt: **New organizational unit**, **New user**, **New group**, **Add to group…**, **Reset password…**, **Move to Deleted Objects…**, **Restore** / **Restore to…**, and a user profile (**Display name**, **Description**, **Office**, **Email**, **Save profile**). OUs are flat (no nesting).
- Lab passwords must be 6–128 characters. They are stored hashed. Use invented passwords only.
- Clients join with **Server / PC → Join simulated domain**, the console `join <domain> [ou]`, or the PC terminal. Joining needs the client's DNS server to be the domain controller.

## DNS
A/AAAA records only. Clients use the DNS server in their own settings (static or from DHCP). `nslookup` and `Resolve-DnsName` query it, or a named server (`nslookup <name> <server address>`). A name the server has no record for gives `Non-existent domain`; see [Reading nslookup](troubleshooting-tools.md#reading-nslookup) for every result. DNS traffic must be routed and allowed by any firewall.

## DHCP
- One IPv4 scope per subnet; several scopes per server are allowed. Editing a scope replaces it and clears only that scope's leases, so renew the clients.
- Reservations: `dhcp reserve <IPv4> <client>` (inside the pool). Remove a scope: `dhcp remove <first IPv4>`. List: `get-dhcpserverv4scope`.
- Remote subnets need a router `ip helper-address`; see [Routers](routers.md#dhcp-relay).
- Not modelled: lease expiry and renewal timing, option 82, failover, authorization.


### IPv4 scope exclusions

In DHCP Manager, select an existing scope. Under **IPv4 exclusions**, enter a single address (for example, `10.10.20.105`) or an inclusive range (`10.10.20.110 - 10.10.20.115`) on each line, then click **Save exclusions**. Clear the box and save to remove them. Ranges must not overlap and must stay inside the selected scope’s pool. If editing a pool would strand a range, adjust the exclusions first.

Exclusions prevent dynamic offers for direct and relayed clients in that scope. They do not revoke an existing lease on save; on the next renew the client needs a new available address. An explicit reservation may still use an excluded address. If no dynamic address is available, the pool reports exhaustion without taking away the client’s current address. Exclusions are saved with the lab. Older EITS builds do not recognize the exclusion setting and refuse to open a lab that has it. To share a compatible copy of a lab that only needs this feature removed, clear exclusions on every scope and save a separate copy.

## File shares and permissions
A share has two lists, **Share** and **NTFS**. A refused change opens **Access is denied** and leaves both lists unchanged. These are lab-only shares, not folders on your computer. Access needs an Allow on both and is blocked by a Deny on either (deny wins). Rights are Read and Write. Principals are users, groups or `Everyone`. Test from a client with `net use \\SRV01\Sales [read|write]`, the inspector **Check file share access**, or the PC's File Explorer mapped drives.

## Group Policy
Two kinds exist in 0.1.0:
1. **Key/value policies** — inspector **Create and link Group Policy** or `gpo link <name> <ou> <key> <value>`. Sales onboarding accepts `DriveMap` = `S`.
2. **Mapped-drive policies** — **Drive Policy** tab or **Start → Group Policy Management** (**New drive mapping**, **Edit selected mapping**, **Link to OU**, **Save linked mapping**, and **Effective results** for a selected joined computer). Used by the Drive lab and by PC File Explorer. Sales onboarding also accepts a `SalesDrive` policy on the Sales OU whose mapped letter is `S`.

The Drive lab still reads only mapped-drive policies, because a `DriveMap` value of `S` does not name a share path.

Policies apply by the OU of the signed-in user or the computer. `gpresult /r` on the client lists them. A mapped drive still needs Share and NTFS permissions to open.

## Add Roles and Features Wizard
Server Manager **Dashboard → Manage: Add Roles and Features** opens a separate wizard window, as in Windows Server. Its pages are **Before You Begin**, **Installation Type**, **Server Selection**, **Server Roles**, **Features**, a page for each role you select (**DNS Server**, **DHCP Server**, **AD DS**), **Confirmation** and **Results**. Use **< Previous** and **Next >**, or click an earlier page in the list on the left.

- **Server Roles:** only the simulated roles can be selected: **Active Directory Domain Services**, **DHCP Server** and **DNS Server**. Roles that are already on the server show **(Installed)** and cannot be cleared. **File and Storage Services** is always installed. The other Windows Server roles are shown greyed for realism.
- **Features:** read-only; EITS does not simulate optional features.
- **DHCP Server** asks for the first IPv4 scope (**First IPv4**, **Last IPv4**, **IPv4 prefix or mask**, optional gateway and DNS server), the same fields as the DHCP tab.
- **AD DS** asks for the root domain name. Unlike Windows Server, where you promote the server after installing the role, EITS promotes it during **Install**.
- **Install** (on **Confirmation**) is the only step that changes the lab. It uses the same checks as the DNS and DHCP tabs and the console. If a role is refused or invalid, the **Results** page says why and the roles after it are not installed; a refusal also shows **Access is denied** in Server Manager.
- **Cancel** or **Esc** on any page closes the wizard and leaves the lab as it was. **Enter** moves to the next page, or installs on **Confirmation**. In a narrow window, the page list folds into a *Step n of m* line under the heading.
- DNS records are still added in the **DNS** tab (**New Host**), and further DHCP scopes in the **DHCP** tab.

## Web and mail roles
See [Network services](network-services.md).

## Compared with real Windows Server 2022
| EITS | Real Windows Server 2022 |
| --- | --- |
| Server Manager → Add Roles and Features → AD DS page → Install (promotes in one step) | Server Manager → **Add Roles and Features** (AD DS), then the notification flag → **Promote this server to a domain controller** |
| Active Directory window | **Active Directory Users and Computers** (`dsa.msc`), **Active Directory Administrative Center** |
| DNS tab / DNS Manager | **DNS Manager** (`dnsmgmt.msc`) |
| DHCP tab / DHCP Manager | **DHCP** console (`dhcpmgmt.msc`), with authorization in AD |
| File Shares tab | Server Manager → **File and Storage Services → Shares**, folder **Properties → Sharing / Security** |
| Drive Policy / Group Policy Management | **Group Policy Management** (`gpmc.msc`) → GPO → **User Configuration → Preferences → Windows Settings → Drive Maps** |
| Server Console | Windows PowerShell / Command Prompt (only the listed commands work) |
| Events tab | **Event Viewer** (`eventvwr.msc`) |
