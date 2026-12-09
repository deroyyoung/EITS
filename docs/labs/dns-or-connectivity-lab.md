# Classroom lab: DNS or connectivity?

**Lab file:** [dns-or-connectivity.eits.json](dns-or-connectivity.eits.json). Open it, then choose **No Hints** or **Guided** in Lab Builder. Background reading: [Windows PC](../user-guide/windows-pc.md) (browser, terminal and DNS settings) and [Troubleshooting tools](../user-guide/troubleshooting-tools.md).

Two users report the same symptom, but the causes are different. Your job is to prove which layer failed for each PC before you change anything.

## The network

| Device | VLAN | Address | Gateway |
| --- | --- | --- | --- |
| RTR01 Gi0/0.10 / .20 / .30 | 10 / 20 / 30 | 10.10.10.1 / 10.10.20.1 / 10.10.30.1 | — |
| DNS01 (DNS server) | 20 | 10.10.20.10 | 10.10.20.1 |
| WEB01 (intranet web server) | 20 | 10.10.20.40 | 10.10.20.1 |
| ACC-PC01 (Accounting) | 10 | 10.10.10.21/24, static | as configured |
| HR-PC01 (HR) | 30 | 10.10.30.21/24, static | as configured |

DNS01 has `intranet.corp.test → 10.10.20.40`. The browser, ping and DNS are all simulated inside EITS. Nothing reaches your real network.

## The tickets

> **TKT-4120 and TKT-4121.** Two users report the same thing: `http://intranet.corp.test` will not open in the browser. One is in Accounting (ACC-PC01, VLAN 10) and one in HR (HR-PC01, VLAN 30). The intranet server and DNS server are on the server VLAN. For each PC, decide whether the cause is name resolution or network connectivity, prove it, fix it on that PC, and show the intranet opening by name.

**Rules:**
- Fix each problem on the PC that has it.
- Don't change DNS01, WEB01, RTR01 or SW01.

## 1. Collect evidence on each PC

Open each PC's desktop. Use its browser and **Start → Terminal**, and record the output of:

| Test | Why |
| --- | --- |
| Browser: `http://intranet.corp.test` | The user's symptom |
| Browser: `http://10.10.20.40` | The same server **without** DNS |
| `nslookup intranet.corp.test` | Name resolution alone |
| `nslookup intranet.corp.test 10.10.20.10` | Can the listed DNS server answer when queried directly? This does not change the PC’s settings. |
| `ipconfig` | This PC's gateway and DNS server |
| Ping the configured gateway, then the correct VLAN gateway in the table | Can the PC reach the first hop it is actually using? |
| `ping 10.10.20.10` | Can the PC reach the DNS server at all? |

Both PCs show a browser error that starts with `DNS:`. Copy each one exactly; the wording differs.

## 2. Decide: DNS or connectivity?

Fill in this table for each PC before you fix anything:

| Question | ACC-PC01 | HR-PC01 |
| --- | --- | --- |
| Does the page open by IP address? | | |
| Does `ping 10.10.20.10` succeed? | | |
| What does `nslookup` say? | | |
| **So the failing layer is…** | | |
| **And the setting at fault is…** | | |

The rule of thumb: if the page opens by address and the DNS server answers pings, the network is fine and the problem is name resolution. If the page fails by address too, fix connectivity first. A DNS error can just be the first thing to notice that the network is broken.

## 3. Fix each PC

- **DNS client settings:** **Start → Control Panel → Ethernet0 → Properties → Preferred DNS server**, or `dnsclient <address>` in the Terminal. Either needs the local `administrator` (password `Practice123!`).
- **Address, mask and default gateway:** select the PC on the topology and edit it there. The PC's own IPv4 dialog shows these read-only.

## 4. Verify

After both fixes, on **each** PC you should see:

```text
Browser:  HTTP 200 OK • WEB01 (10.10.20.40)   page title "Corp intranet"
> nslookup intranet.corp.test
intranet.corp.test → 10.10.20.40
```

The Lab Builder grade is 3 / 3. Then save the lab, reopen it, and check that both PCs still open the intranet by name.

**Note:** the grade only checks reachability by IP address. It can reach 3 / 3 while one PC still can't resolve names, so your browser and `nslookup` evidence is part of the mark.

## What to hand in

- Your completed table from step 2.
- The exact browser errors from step 1.
- What you changed on each PC.
- Each PC's browser result and `nslookup` output after reopening the lab.
