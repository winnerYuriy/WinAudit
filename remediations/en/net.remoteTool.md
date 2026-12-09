## What this means

A remote access program (AnyDesk, TeamViewer, RustDesk, Ammyy Admin, LiteManager and the like) is installed as a service and runs all the time. So anyone can connect to the computer at any moment, even when nobody is sitting at it. If the password is weak or scammers learn it (most often by phoning on behalf of a "bank" or "support service"), they get full access.

## Before you start

- **If you are connected to this computer remotely right now with this very program**, do not turn it off or uninstall it — the connection will drop.
- If an IT specialist or a colleague connects to the computer with this program, agree with them before changing the settings.
- You will need administrator rights.

## Steps in Windows

**Option A — permanent access is not needed:**

1. Open **Settings → Apps → Installed apps**.
2. Find the program (its name is in the finding) and click **Uninstall**. When you need help, it can be run without installation from the vendor's official site.

**Option B — the program is needed:**

1. Open the program's settings and turn off **unattended access** if it is not needed all the time.
2. Set a strong access password and turn on **two-step verification** in the program's account.
3. Switch the program's service to manual start (command in the next section): then it does not run until someone starts it.

Never give the program's ID and password to people who called you: banks, the police and support services do not work this way.

## PowerShell commands

Run PowerShell as administrator. View the services of remote access programs:

```powershell
Get-Service | Where-Object { $_.Name -match 'AnyDesk|TeamViewer|RustDesk|Ammyy|LiteManager|ROMServer|Radmin|Splashtop|Ultra|TightVNC|RealVNC' -or $_.DisplayName -match 'AnyDesk|TeamViewer|RustDesk|Ammyy|LiteManager|Radmin|Splashtop|VNC' } | Select-Object Name, DisplayName, Status, StartType
```

Option B — switch the service to manual start and stop it (put in the name from the `Name` column):

```powershell
Set-Service -Name 'ServiceName' -StartupType Manual
Stop-Service -Name 'ServiceName'
```

## How to check

Run the first command again: the service must have `StartType` = `Manual` or be gone from the list (if the program was uninstalled). Run WinAudit again: the finding “Remote access program … runs all the time” will be gone.

## If something goes wrong

- The program is needed again for permanent access — bring back the automatic start: `Set-Service -Name 'ServiceName' -StartupType Automatic`, then `Start-Service -Name 'ServiceName'`.
- If you have already given the ID and password to a stranger, disconnect the computer from the internet immediately, uninstall the program, change your bank and email passwords from another device and tell your bank.
