# Tutorial 05: Services lab — bring a help desk online

**Open it:** choose **Labs → Services**. The lab is called *Help desk services*.
**Objectives graded:** 6. **Time:** 20–30 minutes.

## The network
```text
PC01 (Alice) 10.77.41.10 ─┐
                          SW01 ── FW01 ── SRV01 10.77.42.10
PC02 (Bob)   10.77.41.11 ─┘   .41.1   .42.1   DNS + mail, helpdesk.corp.test
```
Addresses, gateways, DNS settings and both mailboxes (alice → PC01, bob → PC02) are already configured. **FW01 has no rules**, so it blocks everything (default deny). SRV01 has no web page yet.

## Rules of the game
- Firewall rules are **first match, default deny** and **stateless**: each protocol needs one rule from the clients to the server **and** one back.
- Do not add an allow-all rule. Client pings to the server must stay blocked; one objective checks that.

## Steps
1. Click **Grade**. **Expected:** `1 / 6` (only "FW01 blocks client pings" passes).
2. **Diagnose DNS.** Double-click **PC01**, sign in as `student` / `Practice123!`, open **Terminal**, run `nslookup helpdesk.corp.test`. **Expected:** `ERROR: The configured DNS server is unreachable.`
3. **Allow DNS.** Close the PC. Double-click **FW01** → **Rules**. In the rule editor set **Source** `10.77.41.0/24`, **Protocol** `Dns`, **Destination** `10.77.42.10/32`, **Action** Allow → **Append rule**. Add the reverse: **Source** `10.77.42.10/32`, **Destination** `10.77.41.0/24`, `Dns`, Allow → **Append rule**.
   - Inspector alternative: select FW01 → **Configure** → *FIREWALL • FIRST MATCH, DEFAULT DENY* fields → **Append rule**.
4. Retry `nslookup helpdesk.corp.test` on PC01. **Expected:** `helpdesk.corp.test → 10.77.42.10`. Grade: `2 / 6`.
5. **Publish the web page.** Select **SRV01** → inspector **Server / PC** → expand **Publish HTTP home page** → enter a title and text → **Apply**.
6. On PC01 open **Browser**, go to `http://helpdesk.corp.test/`. **Expected:** it fails with a network error, because HTTP is not allowed yet.
7. **Allow HTTP** in both directions on FW01 (same pattern as step 3 with **Protocol** `Http`). Reload the page. **Expected:** `HTTP 200` and your page.
8. **Allow SMTP** in both directions. On PC01 open **Email**, set the mail server to `helpdesk.corp.test`, send to `bob@corp.test` with subject exactly `Lab check-in`, click **Send lab mail**. **Expected:** `Delivered to bob@corp.test inside this lab.`
9. **Allow POP3** in both directions. Open **PC02**, sign in, open **Email**, use the same server and click **Refresh inbox**. **Expected:** Alice's message is in the inbox.
10. On PC01 Terminal, `ping 10.77.42.10`. **Expected:** `FAIL  FW01 blocked Icmp (default deny).` That is correct.
11. Click **Grade**. **Expected:** `6 / 6 objectives met`. FW01 now has eight rules (four protocols × two directions).

> **Screenshot placeholder (to be captured after the UI redesign):** firewall workspace Rules tab with the eight rules.

## How this works on real Windows and firewalls
- Real enterprise firewalls are usually **stateful**: one rule for the request automatically allows the reply. EITS is stateless to make you think about both directions.
- **Windows Defender Firewall with Advanced Security** (`wf.msc`) on the server is where a Windows admin would open ports: inbound rules for DNS (UDP/TCP 53), HTTP (TCP 80), SMTP (TCP 25), POP3 (TCP 110). PowerShell: `New-NetFirewallRule -DisplayName 'DNS in' -Direction Inbound -Protocol UDP -LocalPort 53 -RemoteAddress 10.77.41.0/24 -Action Allow`.
- Windows Server 2022 includes DNS and IIS (web) roles. It does not include an SMTP/POP3 mail server for users; real mail would be Exchange or another product.
