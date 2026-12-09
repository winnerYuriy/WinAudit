## What this means

The antivirus found malicious programs but has not removed them yet: they may be active on the computer right now.

## Before you start

- Save your open documents: a restart may be needed for complete removal.
- An offline scan (step 5) restarts the computer and takes about 15 minutes.
- Do not restore files from quarantine unless you are sure it is a false alarm.
- If the threat is named something like `HackTool:Win32/AutoKMS` or `HackTool:Win32/KMSActivator`, it is an activator program: also follow the guide for the finding “Traces of an activator program found”.

## Steps in Windows

1. Press **Win+R**, type `windowsdefender:` and press Enter.
2. Open **Virus & threat protection**. Under "Current threats" click **Start actions** (or **Remove** next to each threat).
3. If Windows asks to restart the computer, do it.
4. Open **Scan options**, choose **Full scan** and click **Scan now**. It can take an hour or longer.
5. If the threats come back, in **Scan options** choose **Microsoft Defender Offline scan** → **Scan now**.

## PowerShell commands

Run PowerShell as administrator. See which threats were found and where they are:

```powershell
Get-MpThreatDetection | Select-Object ThreatID, InitialDetectionTime, ActionSuccess, Resources | Format-List
```

Remove the threats found and run a full scan:

```powershell
Remove-MpThreat
Start-MpScan -ScanType FullScan
```

Offline scan (the computer restarts immediately):

```powershell
Start-MpWDOScan
```

## How to check

```powershell
Get-MpThreat | Select-Object ThreatName, IsActive
```

The list must have no threats with `IsActive` = `True`. Run WinAudit again: the finding “The antivirus found threats that are not removed yet” will be gone.

## If something goes wrong

- If the threat was spyware or a "stealer" (`Trojan:`, `PWS:`, `Spy` in the name), change your email, bank and social media passwords **from another, clean device**, for example from your phone.
- If the antivirus cannot remove the threat, run an offline scan. If that does not help either, contact a specialist: Windows may need to be reinstalled.
- If the antivirus removed a file you need by mistake: "Windows Security" → **Virus & threat protection → Protection history** → choose the entry → **Actions → Restore**. Do this only for files you are sure about.
