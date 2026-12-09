## What this means

The computer has shared folders open to the "Everyone" group. Anyone on the same network — in a café, a hotel, or an infected neighbouring computer in the office — can view these files, and often change or encrypt them.

## Before you start

- **Other computers in the office**, a network scanner ("scan to folder"), a printer or a TV may write to these folders or read from them. First give them access through a specific account (step 3), and only then remove the "Everyone" group — otherwise they will stop working.
- Administrative shares with `$` at the end of the name (`C$`, `ADMIN$`) are not part of this finding.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `fsmgmt.msc` and press Enter.
2. Open **Shares** and double-click the folder from the technical details of the finding.
3. On the **Share Permissions** tab click **Add** and add the accounts that need access (for other office PCs, it is better to create a separate account with a password).
4. Select **Everyone** and click **Remove**, then **OK**.
5. If the folder no longer needs to be shared on the network, right-click it → **Stop Sharing**.

## PowerShell commands

Run PowerShell as administrator. See which folders are open to everyone (the name of the "Everyone" group is found automatically in any Windows language):

```powershell
$everyone = (New-Object Security.Principal.SecurityIdentifier 'S-1-1-0').Translate([Security.Principal.NTAccount]).Value
Get-SmbShare | Where-Object { $_.Name -notlike '*$' } | Get-SmbShareAccess | Where-Object AccountName -eq $everyone | Select-Object Name, AccountName, AccessRight
```

Give access to a specific user, then remove "Everyone" (put in the folder name and the user name):

```powershell
$everyone = (New-Object Security.Principal.SecurityIdentifier 'S-1-1-0').Translate([Security.Principal.NTAccount]).Value
Grant-SmbShareAccess -Name 'FolderName' -AccountName "$env:COMPUTERNAME\UserName" -AccessRight Change -Force
Revoke-SmbShareAccess -Name 'FolderName' -AccountName $everyone -Force
```

## How to check

Run the first command again — it must print nothing. From another computer that needs access, open the folder: Windows asks for a user name and password. Run WinAudit again: the finding “Shared folders are open to everyone on the network” will be gone.

## If something goes wrong

- The scanner or another PC stopped writing to the folder — in the scanner's settings, enter the user name and password of the account from step 3.
- To give access back to everyone (not recommended):

```powershell
$everyone = (New-Object Security.Principal.SecurityIdentifier 'S-1-1-0').Translate([Security.Principal.NTAccount]).Value
Grant-SmbShareAccess -Name 'FolderName' -AccountName $everyone -AccessRight Change -Force
```
