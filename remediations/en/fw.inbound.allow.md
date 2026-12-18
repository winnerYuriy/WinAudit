## What this means

Windows Firewall is turned on, but for one or more network types inbound connections are allowed by default. This means any program that waits for connections is reachable by everyone on the network unless there is a separate blocking rule for it. This is usually not set on purpose, but left over after “fixing” the network or installing a program.

## Before you start

- **Other computers in the office** may connect to this PC: to a shared printer, shared folders, a database (accounting software and the like). Such programs usually already have their own allow rules in Windows, but if they do not, they may stop working after the change. After the fix, check the printer and shared folders from another computer.
- If the computer is in a domain, an administrator sets these options, and this finding does not appear.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `wf.msc` and press Enter — “Windows Defender Firewall with Advanced Security” opens.
2. On the left, right-click **Windows Defender Firewall with Advanced Security** → **Properties**.
3. For each profile named in the finding (**Domain Profile**, **Private Profile**, **Public Profile**) set **Inbound connections** to **Block (default)**.
4. Click **OK**.

## PowerShell commands

Run PowerShell as administrator. Replace `Private` with the profile you need (`Domain`, `Private` or `Public`):

```powershell
Set-NetFirewallProfile -Profile Private -DefaultInboundAction Block
```

## How to check

```powershell
Get-NetFirewallProfile | Select-Object Name, Enabled, DefaultInboundAction
```

Every enabled profile must show `Block` (or `NotConfigured`, which means block by default). Run WinAudit again: the finding about inbound connections will be gone.

## If something goes wrong

- Another computer no longer sees the printer or a shared folder — in “Windows Security” → **Firewall & network protection → Allow an app through firewall** → **Change settings** → tick “File and Printer Sharing” for the **private** network.
- Other computers cannot connect to a database — there, click **Allow another app** and pick the database server file, for the private network only.
- The setting comes back by itself — it is set by a policy; ask your administrator.
- To undo: `Set-NetFirewallProfile -Profile Private -DefaultInboundAction Allow` (for testing only, not permanently).
