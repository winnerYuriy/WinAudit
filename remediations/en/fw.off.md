## What this means

Windows Firewall is turned off for at least one network type, and there is no other firewall on the computer. Without it, anyone on the same network (in a café, a hotel, or an infected neighbouring computer in the office) can reach every program on this PC that waits for connections.

## Before you start

- **Other computers in the office** may connect to this PC: to a shared printer, shared folders, a database (accounting software and the like). After the firewall is turned on, Windows will ask for permission the first time such a program runs — allow it for a **private** network. If there was no prompt and other computers can no longer connect, see the last section.
- If the report has the finding “The firewall is turned off by a policy”, follow its guide first: otherwise the firewall will not turn on.
- You will need administrator rights.

## Steps in Windows

1. Press **Win+R**, type `windowsdefender:` and press Enter — "Windows Security" opens.
2. Open **Firewall & network protection**.
3. For every network marked "Firewall is off" (**Domain network**, **Private network**, **Public network**), open it and turn on **Microsoft Defender Firewall**.

## PowerShell commands

Run PowerShell as administrator and turn on the firewall for all networks:

```powershell
Set-NetFirewallProfile -Profile Domain, Private, Public -Enabled True
```

## How to check

```powershell
Get-NetFirewallProfile | Select-Object Name, Enabled
```

All three profiles must show `True`. Run WinAudit again: the finding “Firewall is turned off” will be gone.

## If something goes wrong

- Another computer no longer sees the printer or a shared folder — in "Windows Security" → **Firewall & network protection → Allow an app through firewall** → **Change settings** → check "File and Printer Sharing" for the **private** network.
- Other computers cannot connect to the database — in the same place click **Allow another app** and choose the database server file (for example, `postgres.exe`), for the private network only. Or ask the program's developer which port it needs.
- Make sure the office network is marked as **private**: **Settings → Network & internet → (your connection) → Network profile type → Private network**.
- To turn off the firewall for one network temporarily: `Set-NetFirewallProfile -Profile Private -Enabled False` — but only for testing, not for good.
