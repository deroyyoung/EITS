# Tutorial 04: Sales onboarding — build a small Windows domain

**Open it:** choose **Labs → Sales onboarding**. The lab is called *Sales onboarding*.
**Objectives graded:** 6. **Time:** 25–35 minutes. Do [Tutorial 02](02-dns-dhcp-lab.md) and [Tutorial 03](03-drive-lab.md) first if Active Directory is new to you.

## Starting point
**PC01**, a switch and **SRV01** (`10.77.10.10`). SRV01 has no roles. PC01 has no address.

## The goal
Onboard a new Sales employee: a domain, an account, an address for the PC, a sign-in, a policy and access to a share.

## Steps
You can do most steps in three places: the **server desktop** (closest to real Windows), the **inspector → Server / PC** tab, or the **Console** with SRV01 or PC01 selected. Console commands are given for each step because they are the quickest to check.

1. Click **Grade**. **Expected:** `0 / 6`.
2. **Promote SRV01.** Double-click **SRV01**, sign in as `.\Administrator` / `Practice123!` (**Send Ctrl+Alt+Del** → **Administrator**) → **Yes** on the simulated User Account Control prompt for Server Manager → **Dashboard** → **Add Roles and Features** → **Next** to **Server Roles** → check **Active Directory Domain Services** → **Next** to the **AD DS** page → type `corp.test` → **Next** → **Install** → **Close**.
   Console alternative: select SRV01, run `domain new corp.test`. **Expected:** `Domain corp.test ready.` Promotion also turns on DNS and adds records for `corp.test` and `SRV01.corp.test`.
3. **Create the OU, user and group.** **Start → Active Directory** (shown after promotion) opens **Active Directory Users and Computers**. Your **Yes** in step 2 covers this sign-in, so it does not ask again. → **New organizational unit** `Sales`; **New user** `sales1` in OU `Sales` with an invented password of 6–128 characters; **New group** `SalesStaff`; select sales1 → **Add to group…** `SalesStaff`.
   Console: `ou add Sales`, `user add sales1 Sales <password>`, `group add SalesStaff`, `group member SalesStaff sales1`. The console hides the password line in its transcript.
   Only the local administrator or a **Domain Admins** member can make these changes. Signed in as a standard domain user (such as `CORP\sales1` later in this lab), the same buttons open **Access is denied**, and the directory stays exactly as it was.
4. **Create the DHCP scope.** Server Manager → **DHCP** → **New scope**: first `10.77.10.100`, last `10.77.10.119`, prefix `24`, gateway empty, DNS `10.77.10.10` → **Apply scope**.
   Console: `dhcp scope 10.77.10.100 10.77.10.119 24 - 10.77.10.10`. **Expected:** `DHCP scope enabled.`
5. **Give PC01 an address.** Select **PC01**, run `ipconfig /renew`. **Expected:** `DHCP lease: 10.77.10.100`.
6. **Join the domain and sign in.** Run `join corp.test` (**Expected:** `Joined corp.test.`), then `signin sales1 <password>` (**Expected:** `Signed in as sales1.`). You can also use **Server / PC → Join simulated domain** and **Sign in with lab account**, or the PC desktop's **Other user** tile.
7. **Link the policy.** The objective passes for a policy named `SalesDrive` on OU `Sales` that maps drive **S**. Either run `gpo link SalesDrive Sales DriveMap S` (or **Server / PC → Create and link Group Policy** with those four values), or in **Drive Policy** / **Group Policy Management** save a mapping of `S:` to `\\SRV01\Sales` with that same policy name and OU. The older `DriveMap=S` form passes this policy objective and appears in `gpresult`, but it has no share path and does not create a drive in File Explorer. Use the full mapping if you want to open **S:** in File Explorer, as in Tutorial 03.
8. **Verify the policy.** Select **PC01**, run `gpresult /r`. **Expected:** `SalesDrive  Sales  DriveMap=S`, or `SalesDrive  Sales  MappedDrive=S: \\SRV01\Sales`.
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
