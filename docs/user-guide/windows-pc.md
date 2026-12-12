# Simulated Windows PC

Double-click a computer (with **Connect cable** off) or use **Configure → Open PC desktop**. The window is the PC's own screen; nothing in it touches your real PC.

While the PC window is open, the topology waits for it. Minimizing the PC window (the window's own **–** button, not an app's) puts it away and returns you to the topology; the status bar says so. Double-click the PC again to bring its desktop back where you left it: the open app, Terminal output and command history are kept until you sign out. Router, switch, firewall and server workspaces minimize the same way, and their settings are kept in the lab.

## Sign in
The window opens on user tiles. Tab moves between tiles; Enter or Space chooses one. In the form, Enter in the username moves to the password, Enter in the password signs in, and Esc returns to the tiles.
- **Student** (standard user) and **Administrator** (local administrator) are local accounts. Choosing one fills in the username. Practice password for both: `Practice123!`. Terminal: `signin-local student Practice123!`.
- **Other user** (only on a joined PC): an account from the lab's domain, as `user`, `user@domain` or `DOMAIN\user`, or `signin <user> <password>` in the terminal. A failed domain sign-in leaves the current session alone. Signing in locally afterwards ends the domain session. Domain membership does not by itself grant administrator rights. **Domain Admins** can change this PC's DNS and the directory. **Dns Admins** can change the DNS server, not this PC's adapter, and cannot change the directory.
- A powered-off PC shows *Power on this PC from the topology first.*
- **Start → Sign out / Switch user** returns to sign-in.

## Desktop
Start menu and taskbar: **Browser**, **Terminal**, **Email**, **File Explorer**; Start also has **Control Panel** and **Sign out / Switch user**. Each app has its own minimise and close buttons. The simulated desktop, taskbar, and sign-in keep their own colors and do not follow **Appearance** yet.

> **Screenshot placeholder (to be captured after the UI redesign):** PC desktop with Start menu.

## Terminal
A command prompt for this PC. The prompt shows the current folder, starting at `C:\>`; the simulated drive starts with `C:\Desktop` and `C:\Documents` (real Windows keeps these under `C:\Users\<name>`). Commands:
`hostname`, `ipconfig`, `ipconfig /all`, `ipconfig /renew`, `getmac`, `arp -a`, `ping <IP|device>`, `tracert <IP|device>`, `nslookup <name> [server]`, `whoami`, `join <domain> [OU]`, `signin <user> <password>`, `signout`, `gpresult /r`, `net use \\SERVER\SHARE`, `pwd`, `ls`, `cd`, `mkdir`, `touch`, `cp`, `cat`, `dnsclient <address|->` (local administrator or Domain Admins; not Dns Admins), `cls`/`clear`, **Help**.
- ↑/↓ recall history; Ctrl+C / Ctrl+V copy and paste; Ctrl+L clears.
- History skips credential commands. Terminal output is not saved in the lab file.
- Closing and reopening a PC while the same lab is loaded restores its open app, transcript, history and drafts (not passwords).

## File Explorer
The PC's simulated `C:` drive. Browse folders (**Up**, **Go**), select a text file to read or edit, **New folder**, **New file**, **Copy**, **Paste**, **Open**. Files are shared with the Terminal (`cd Documents`, `ls`, `cat`) and are saved with the lab.
**Mapped network drives** lists drives from mapped-drive policies for the signed-in domain user; select one and click **Open selected drive** to run a simulated SMB read check (for example `S:  Read access granted to \\SRV01\Sales.`).

## Browser
Enter a lab IP or DNS name (`http://10.77.30.10/`, `http://portal.corp.test/`) and click **Go**. It uses the PC's DNS, routes and firewall rules. Results distinguish DNS failure, network failure, stopped service and `HTTP 404`. No internet access, no HTTPS, no scripts. See [Network services](network-services.md).

## Email
Enter the mail server (IP or lab DNS name), **To**, **Subject**, **Message**, then **Send lab mail**; **Refresh inbox** shows newest first. A server administrator must assign this PC a mailbox first.

## Control Panel
**Start → Control Panel** opens **Network Connections**. Select **Ethernet0 → Properties** to see **Internet Protocol Version 4 (TCP/IPv4) Properties**. The address, subnet mask, and default gateway are read-only: change them on the topology or renew the DHCP lease. **OK** saves **Preferred DNS server** only for a local `administrator` or **Domain Admins** member. For standard accounts and **Dns Admins**, ordinary **OK** stays disabled. **Request administrator approval…** opens a simulated User Account Control prompt for just that DNS edit. The local lab administrator can enter `administrator`, `.\administrator`, or `<PC>\administrator` and the lab password, then choose **Yes**. It saves only the displayed DNS edit, keeps the original account signed in, and grants no additional permissions. **No**, **Esc**, or rejected credentials save nothing. These controls never change the real computer. **Cancel** or **Esc** in the IPv4 dialog discards edits that were not saved.

## Compared with real Windows 11
| EITS | Real Windows 11 |
| --- | --- |
| Terminal | **Windows Terminal** / Command Prompt (only listed commands) |
| Ethernet0 → IPv4 Properties → Preferred DNS server | **Settings → Network & internet → Ethernet → DNS server assignment → Edit**, or `ncpa.cpl` → IPv4 properties |
| `join corp.test` | **Settings → System → About → Domain or workgroup**, `Add-Computer -DomainName corp.test` |
| Mapped network drives | File Explorer → **This PC**, drives from Group Policy Preferences, `net use` |
| Sign-in tiles → **Other user** | Sign-in screen → **Other user** → `CORP\user` |
