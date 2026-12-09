# Tutorial 03: Drive lab — give a Sales employee their S: drive

**Open it:** choose **Labs → Mapped drive (Sales)**. The lab is called *Sales mapped drive*.
**Objectives graded:** 5. **Time:** 15 minutes.

## Starting point
- **SRV01** (`10.77.51.10`) is already the domain controller for `corp.test` and is the file server.
- **PC01** (`10.77.51.20`, DNS `10.77.51.10`) is already joined to `corp.test`.
- Users **sales1** (OU *Sales*, member of group *SalesStaff*) and **accounting1** (OU *Accounting*) exist. Both use the fictional practice password `Demo-Drive-1`.
- Missing: the **Sales** share, its permissions, and the drive policy.

## Steps
1. Click **Grade**. **Expected:** `0 / 5`.
2. Double-click **SRV01** to open the server desktop. The window opens locked: click **Send Ctrl+Alt+Del** → **Administrator**, type `Practice123!` and click **Sign in**. Open **Start → File Shares** (or Server Manager → **File Shares** tab).
3. Click **New share…**, type `Sales` in **Share name**, and click **Create**. **Expected:** Sales appears in the shares list.
4. Open **Permissions…**, select `Sales`, type `SalesStaff` in **User or group**, leave **Allow Read (clear to deny)** ticked, and click **Set Share permission**. Then click **Set NTFS permission** and **Close**. **Expected:** the list shows SalesStaff Read allowed on both the Share and NTFS lists. Both are needed: Windows grants the more restrictive of the two.
5. Open the **Drive Policy** tab (or **Start → Drive Policy**). Enter **Policy name** `SalesDrive`, **Target organizational unit (OU)** `Sales`, **Drive letter** `S:`, **Simulated share path** `\\SRV01\Sales`. Click **Save drive policy**. Close the server window.
   - The same policy can be made in **Start → Group Policy Management → New drive mapping**.
6. Double-click **PC01**. Change the account type to **Domain account**, sign in as `sales1` with `Demo-Drive-1`.
7. Open **File Explorer** and expand **Mapped network drives**. Select **S:** and click **Open selected drive**. **Expected:** `S:  Read access granted to \\SRV01\Sales.`
8. Close the PC window and click **Grade** in the main window. **Expected:** `5 / 5 objectives met`.
9. Optional check of policy scope: sign out (**Start → Sign out / Switch user**), sign in as `accounting1`. S: does not appear, because the policy is linked to the *Sales* OU only. Sign back in as `sales1` before grading again.

> **Screenshot placeholder (to be captured after the UI redesign):** PC File Explorer showing S: with Read access granted.

## How this works on real Windows
- **Create the share (Windows Server 2022):** **Server Manager → File and Storage Services → Shares → Tasks → New Share… → SMB Share – Quick**, or right-click a folder → **Properties → Sharing → Advanced Sharing**. Set **Permissions** (share) and the **Security** tab (NTFS). PowerShell: `New-SmbShare -Name Sales -Path D:\Shares\Sales -ReadAccess 'CORP\SalesStaff'` and `icacls D:\Shares\Sales /grant 'CORP\SalesStaff:(OI)(CI)RX'`.
- **Map the drive with Group Policy:** **Group Policy Management** → right-click the *Sales* OU → **Create a GPO in this domain, and Link it here…** → edit → **User Configuration → Preferences → Windows Settings → Drive Maps → New → Mapped Drive** (Action *Update*, Location `\\SRV01\Sales`, Drive letter `S:`).
- **Check on the client:** `gpupdate /force`, `gpresult /r`, `net use`.
- EITS simplifies: there is no real folder, `gpupdate` is not needed (policy applies at sign-in), and only Read is tested.
