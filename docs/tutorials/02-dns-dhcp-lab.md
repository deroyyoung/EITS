# Tutorial 02: DNS/DHCP lab — restore IP addressing and DNS

**Open it:** choose **Labs → DNS/DHCP**. The lab is called *DNS and DHCP troubleshooting*.
**Objectives graded:** 3 (lease, IP reachability, DNS). **Time:** 15 minutes.

## The network
All devices are on one switch (**SW01**), with no router and no default gateway.

| Device | Role | Address |
| --- | --- | --- |
| PC01 | Client | none yet; gets one from DHCP |
| SRV01 | DHCP and DNS server | `10.77.30.10` |
| PRN01 | Printer | `10.77.30.20`, DNS name `print.corp.test` |

The DHCP scope on SRV01 hands out `10.77.30.100–10.77.30.119 /24`, but it advertises the wrong DNS server.

## Steps
1. Click **Grade**. **Expected:** `0 / 3`.
2. Select **PC01**. In **Console** run `ipconfig /all`. **Expected:** every value is `(not set)`.
3. Run `ipconfig /renew`. **Expected:** `DHCP lease: 10.77.30.100`. Grade now shows `2 / 3` (lease and IP reachability pass).
4. Run `ping 10.77.30.20`. **Expected:** `PASS  PRN01 replied from 10.77.30.20.` IP works.
5. Run `nslookup print.corp.test`. **Expected:** `ERROR: No unique simulated DNS server at that address.` Names do not work.
6. Run `ipconfig /all` again and read **DNS Server**. It is not SRV01's address (`10.77.30.10`).
7. Fix the scope. Choose one way:
   - **Server desktop (closest to real Windows):** double-click **SRV01**, sign in as `.\Administrator` / `Practice123!` (**Send Ctrl+Alt+Del** → **Administrator**) → **Start → DHCP Manager** (or Server Manager → **DHCP** tab). Select the existing scope, set **DNS server (optional)** to `10.77.30.10`, keep the pool, prefix `24` and an empty gateway, and click **Apply scope**.
   - **Console:** select **SRV01** and run `dhcp scope 10.77.30.100 10.77.30.119 24 - 10.77.30.10`. **Expected:** `DHCP scope enabled.` (`-` means "no gateway".)
   - **Inspector:** select **SRV01** → **Server / PC** → **Configure IPv4 DHCP scope**.
8. Editing a scope clears its leases, so select **PC01** and run `ipconfig /renew` again. **Expected:** `DHCP lease: 10.77.30.100`.
9. Run `nslookup print.corp.test`. **Expected:** `print.corp.test → 10.77.30.20`.
10. Click **Grade**. **Expected:** `3 / 3 objectives met`.

> **Screenshot placeholder (to be captured after the UI redesign):** DHCP scope editor on the simulated server.

## What you learned
A working lease and a working ping do not prove DNS works. Test IP and names separately, and remember that DHCP also hands out the DNS server address.

## How this works on real Windows
- **Client:** `ipconfig /all`, `ipconfig /release` then `ipconfig /renew`, `nslookup print.corp.test`, `Resolve-DnsName print.corp.test`, `ipconfig /flushdns`.
- **Server (Windows Server 2022):** **Server Manager → Tools → DHCP** → expand the server → **IPv4** → the scope → **Scope Options** → **006 DNS Servers**. PowerShell: `Get-DhcpServerv4Scope`, `Set-DhcpServerv4OptionValue -ScopeId 10.77.30.0 -DnsServer 10.77.30.10`.
- Real DHCP clients keep the old options until renewal, just like in EITS. Unlike EITS, changing an option on a real server does not clear existing leases.
