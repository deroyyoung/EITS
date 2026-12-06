# Tutorial 04: Sales onboarding — build a small Windows domain

**Open it:** click **Sales lab**. This is the lab EITS opens on first launch; it is called *Sales onboarding*.
**Objectives graded:** 6. **Time:** 25–35 minutes. Do [Tutorial 02](02-dns-dhcp-lab.md) and [Tutorial 03](03-drive-lab.md) first if Active Directory is new to you.

## Starting point
**PC01**, a switch and **SRV01** (`10.77.10.10`). SRV01 has no roles. PC01 has no address.

## The goal
Onboard a new Sales employee: a domain, an account, an address for the PC, a sign-in, a policy and access to a share.

## Steps
You can do most steps in three places: the **server desktop** (closest to real Windows), the **inspector → Server / PC** tab, or the **Console** with SRV01 or PC01 selected. Console commands are given for each step because they are the quickest to check.

1. Click **Grade**. **Expected:** `0 / 6`.
2. **Promote SRV01.** Double-click **SRV01** → Server Manager → **Dashboard** → expand **Add roles** → under *Add Active Directory Domain Services (new lab domain)* type `corp.test` → **Promote server**.
   Console alternative: select SRV01, run `domain new corp.test`. **Expected:** `Domain corp.test ready.` Promotion also turns on DNS and adds records for `corp.test` and `SRV01.corp.test`.
3. **Create the OU, user and group.** **Start → Active Directory** (shown after promotion) → **New organizational unit** `Sales`; **New user** `sales1` in OU `Sales` with an invented password of 6–128 characters; **New group** `SalesStaff`; select sales1 → **Add to group…** `SalesStaff`.
   Console: `ou add Sales`, `user add sales1 Sales <password>`, `group add SalesStaff`, `group member SalesStaff sales1`. The console hides the password line in its transcript.
4. **Create the DHCP scope.** Server Manager → **DHCP** → **New scope**: first `10.77.10.100`, last `10.77.10.119`, prefix `24`, gateway empty, DNS `10.77.10.10` → **Apply scope**.
   Console: `dhcp scope 10.77.10.100 10.77.10.119 24 - 10.77.10.10`. **Expected:** `DHCP scope enabled.`
5. **Give PC01 an address.** Select **PC01**, run `ipconfig /renew`. **Expected:** `DHCP lease: 10.77.10.100`.
6. **Join the domain and sign in.** Run `join corp.test` (**Expected:** `Joined corp.test.`), then `signin sales1 <password>` (**Expected:** `Signed in as sales1.`). You can also use **Server / PC → Join simulated domain** and **Sign in with lab account**, or the PC desktop's **Domain account** sign-in.
7. **Link the policy.** This lab checks for a policy named `SalesDrive` on OU `Sales` with key `DriveMap` and value `S`. Select **SRV01** and run `gpo link SalesDrive Sales DriveMap S`, or use **Server / PC → Create and link Group Policy** with those four values.
   > The **Drive Policy** tab and **Group Policy Management** window create a different kind of policy (a full drive mapping, used by the Drive lab). They do not satisfy this objective.
   > **Known issue (under review):** a drive mapping made in **Drive Policy** or **Group Policy Management** does not satisfy this objective yet, even though it maps the same drive. Use the command or the key/value form above.
8. **Verify the policy.** Select **PC01**, run `gpresult /r`. **Expected:** `SalesDrive  Sales  DriveMap=S`.
9. **Create the share and permissions.** Select **SRV01** and run `share add Sales`, `acl Sales share SalesStaff read allow`, `acl Sales ntfs SalesStaff read allow`. (Or Server Manager → **File Shares**, as in Tutorial 03.)
10. **Test from the PC.** Select **PC01**, run `net use \\SRV01\Sales`. **Expected:** `Access granted.`
11. Click **Grade**. **Expected:** `6 / 6 objectives met`.

> **Screenshot placeholder (to be captured after the UI redesign):** simulated Active Directory window with Sales OU and sales1.

## How this works on real Windows Server 2022
- **Promote a DC:** **Server Manager → Manage → Add Roles and Features → Active Directory Domain Services**, then the notification flag → **Promote this server to a domain controller → Add a new forest** → root domain `corp.test`, DSRM password, reboot. PowerShell: `Install-WindowsFeature AD-Domain-Services -IncludeManagementTools`; `Install-ADDSForest -DomainName corp.test`.
- **Users, groups, OUs:** **Active Directory Users and Computers** (`dsa.msc`), or `New-ADOrganizationalUnit Sales`, `New-ADUser sales1 -Path 'OU=Sales,DC=corp,DC=test'`, `New-ADGroup SalesStaff -GroupScope Global`, `Add-ADGroupMember SalesStaff sales1`.
- **DHCP:** add the DHCP Server role, **authorize** it in AD, then **DHCP** console → **IPv4 → New Scope…** wizard (range, exclusions, lease duration, options 003 Router / 006 DNS). PowerShell: `Add-DhcpServerv4Scope`, `Set-DhcpServerv4OptionValue`.
- **Join:** **Settings → System → About → Domain or workgroup** (or `sysdm.cpl` → **Change…**), or `Add-Computer -DomainName corp.test -Restart`.
- **Group Policy:** **Group Policy Management** (`gpmc.msc`) → create and link a GPO on the OU. Real GPOs have no "DriveMap=S" key; drive maps are a Group Policy Preference (see Tutorial 03).
- **Share and test:** `New-SmbShare`, `icacls`, then `net use S: \\SRV01\Sales` on the client.
