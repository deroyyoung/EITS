# Simulated Windows PC

Double-click a computer (with **Connect cable** off) or use **Configure → Open PC desktop**. The window is the PC's own screen; nothing in it touches your real PC.

## Sign in
The window opens on user tiles.
- **Student** and **Administrator** are local accounts. Practice password for both: `Practice123!`. Terminal: `signin-local student Practice123!`.
- **Other user** appears only on a joined PC. Sign in with a lab domain account as `user`, `user@domain` or `DOMAIN\user`, or `signin <user> <password>` in the terminal. A failed domain sign-in leaves the current session alone. Signing in locally afterwards ends the domain session. Domain membership does not by itself grant administrator rights. **Domain Admins** can change this PC's DNS and the directory. **Dns Admins** can change the DNS server, not this PC's adapter, and cannot change the directory.
- A powered-off PC shows *Power on this PC from the topology first.*
- **Start → Sign out / Switch user** returns to sign-in.

## Desktop
Start menu and taskbar: **Browser**, **Terminal**, **Email**, **File Explorer**; Start also has **Control Panel** and **Sign out / Switch user**. Each app has its own minimise and close buttons.

> **Screenshot placeholder (to be captured after the UI redesign):** PC desktop with Start menu.

## Terminal
A command prompt for this PC. The prompt shows the current folder, starting at `C:\>`; the simulated drive starts with `C:\Desktop` and `C:\Documents` (real Windows keeps these under `C:\Users\<name>`). Commands:
`hostname`, `ipconfig`, `ipconfig /all`, `ipconfig /renew`, `getmac`, `arp -a`, `ping <IP|device>`, `tracert <IP|device>`, `nslookup <name>`, `whoami`, `join <domain> [OU]`, `signin <user> <password>`, `signout`, `gpresult /r`, `net use \\SERVER\SHARE`, `pwd`, `ls`, `cd`, `mkdir`, `touch`, `cp`, `cat`, `dnsclient <address|->` (local administrator or Domain Admins; not Dns Admins), `cls`/`clear`, **Help**.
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
**Control Panel** opens **Network Connections**. **Ethernet0 → Properties → Internet Protocol Version 4** shows the IPv4 address, mask, and gateway as read-only (they come from DHCP or the topology). **Preferred DNS server** is the field this PC can change. **OK** from a local `administrator` or a **Domain Admins** member saves the DNS server. **Dns Admins** manage the DNS server, not this PC's adapter, so that sign-in is refused and the address stays as it was. A standard account gets a simulated User Account Control prompt instead. Type the local administrator password (`administrator`, `.\administrator` or `<PC>\administrator`; a domain account such as `CORP\administrator` is not accepted here) and choose **Yes** to save the DNS server. You stay signed in as the same account. **No** or a wrong password saves nothing. The prompt does not change your real computer. **Cancel** on the IPv4 dialog also saves nothing.

## Compared with real Windows 11
| EITS | Real Windows 11 |
| --- | --- |
| Terminal | **Windows Terminal** / Command Prompt (only listed commands) |
| Control Panel → Ethernet0 → IPv4 → Preferred DNS server | `ncpa.cpl` → Ethernet → IPv4 properties → Preferred DNS server |
| `join corp.test` | **Settings → System → About → Domain or workgroup**, `Add-Computer -DomainName corp.test` |
| Mapped network drives | File Explorer → **This PC**, drives from Group Policy Preferences, `net use` |
| Sign in with Domain account | Sign-in screen → **Other user** → `CORP\user` |
