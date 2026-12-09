# Tutorial 06: DNS outage — portal unavailable by name (two variants)

**Open it:** in the **Practice lab** tab, click **Start / replay DNS variant**. Each click opens a fresh copy of the incident, alternating between two variants with different faults. The incident text, grading and starting score are the same, so you cannot tell from the ticket which fault you have.
**Objectives graded:** 4. **Time:** 10–15 minutes per variant.

> **Save first.** Starting a variant replaces the current lab, and the new copy has no file name, so it never overwrites an earlier save. If EITS asks about unsaved changes, save your work first, or choose **No** to stay in your lab.

## The network
```text
PC01 10.44.10.10 ── FW01 ── SRV01 10.44.20.10 (DNS + portal.example.test web page)
              gw .10.1   .20.1
```
**Ticket INC-1058:** PC01 cannot open `portal.example.test`, but `http://10.44.20.10/` works.

## Diagnose (do this every time)
1. Click **Grade**. **Expected:** `2 / 4` (direct web access and ICMP blocking already pass).
2. Select **PC01**, in **Console** run `ipconfig /all`. Note the **DNS Server** line.
3. Run `nslookup portal.example.test` and read the error carefully:
   - `ERROR: No unique simulated DNS server at that address.` means the client points at the **wrong DNS address**.
   - `ERROR: The configured DNS server is unreachable.` means the address is right but something **blocks DNS traffic** on the way.
4. Double-click **FW01** → **Rules** and compare the rules with what PC01 needs. The **Trace** tab can test `Dns` from PC01 to SRV01.

<details>
<summary>Fix for variant A (wrong DNS server on the client)</summary>

PC01's DNS server is `10.44.20.99`. Set it to `10.44.20.10`:
- Inspector: select **PC01** → **Configure** → **DNS server (optional)** `10.44.20.10` → **Apply device configuration**; or
- PC desktop: sign in as `administrator` / `Practice123!` → **Start → Control Panel → Ethernet0 → Properties** → **Preferred DNS server** → **OK**; or in its Terminal `dnsclient 10.44.20.10`. A `student` account cannot save through **OK**. For the simulated approval workflow, choose **Request administrator approval…** and have the lab’s local administrator confirm that one edit.
</details>

<details>
<summary>Fix for variant B (firewall does not allow DNS)</summary>

FW01 allows only HTTP between PC01 and SRV01. Add DNS in both directions, scoped to the two hosts:
- `10.44.10.10/32` → `10.44.20.10/32`, **Protocol** `Dns`, Allow
- `10.44.20.10/32` → `10.44.10.10/32`, **Protocol** `Dns`, Allow

Do not allow ICMP or Any; one objective checks that ping is still blocked.
</details>

5. Re-run `nslookup portal.example.test`. **Expected:** `portal.example.test → 10.44.20.10`.
6. On the PC desktop **Browser**, open `http://portal.example.test/`. **Expected:** the *Staff portal* page.
7. Click **Grade**. **Expected:** `4 / 4 objectives met`.
8. Click **Start / replay DNS variant** again to practise the other variant.

## How this works on real Windows
- **Client DNS:** **Settings → Network & internet → Ethernet → DNS server assignment → Edit**, or `ncpa.cpl` → IPv4 properties → **Preferred DNS server**. PowerShell: `Set-DnsClientServerAddress -InterfaceAlias Ethernet -ServerAddresses 10.44.20.10`. Needs local administrator rights.
- **Testing:** `nslookup portal.example.test 10.44.20.10` queries a specific server; `Resolve-DnsName`; `Test-NetConnection 10.44.20.10 -Port 53` checks TCP 53 reachability.
