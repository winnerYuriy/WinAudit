## What this means

No antivirus is working on the computer: Microsoft Defender is off, and another antivirus is not installed, is turned off or its license has expired. The computer is not protected from viruses and ransomware.

## Before you start

- Do not install two antiviruses at once: they get in each other's way. One is enough — the built-in Microsoft Defender is free and protects well.
- If the computer belongs to an organization, its administrator may manage protection: ask them first.
- If Defender does not turn on, or its settings are greyed out with "managed by your organization" on a home computer, this is often a sign of a virus or an activator that turned protection off. Then also follow the guide for the finding “Windows system tools are blocked” or “Traces of an activator program found”, if they are in the report.

## Steps in Windows

1. Press **Win+R**, type `windowsdefender:` and press Enter — "Windows Security" opens.
2. Open **Virus & threat protection**.
3. If it shows another antivirus with an expired license, renew it or uninstall that antivirus: **Settings → Apps → Installed apps** → the antivirus → **Uninstall**. After uninstalling, Defender turns on by itself (a restart may be needed).
4. If there are no other antiviruses, click **Manage settings** and turn on **Real-time protection** and **Tamper Protection**.
5. Go back and click **Quick scan**.

## PowerShell commands

Run PowerShell as administrator. See which antiviruses are registered in the system:

```powershell
Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct | Select-Object displayName, pathToSignedProductExe
Get-MpComputerStatus | Select-Object AMServiceEnabled, AntivirusEnabled, RealTimeProtectionEnabled
```

Remove the policy that turns Defender off (if there is one) and turn on real-time protection:

```powershell
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender' -Name DisableAntiSpyware -ErrorAction SilentlyContinue
Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection' -Name DisableRealtimeMonitoring -ErrorAction SilentlyContinue
Set-MpPreference -DisableRealtimeMonitoring $false
```

Restart the computer, then update the signatures:

```powershell
Update-MpSignature
```

## How to check

Run `Get-MpComputerStatus | Select-Object AntivirusEnabled, RealTimeProtectionEnabled` — both values must be `True` (or the `AntiVirusProduct` list must have another working antivirus). In "Windows Security", "Virus & threat protection" has a green check mark. Run WinAudit again: the finding “Antivirus is not working” will be gone.

## If something goes wrong

- The `Set-MpPreference` command reports access denied — turn on protection in the "Windows Security" window (step 4): "Tamper Protection" blocks changes from the command line, and that is correct.
- Defender turns off again after a restart — there is probably malware on the computer. Run an offline scan: "Windows Security" → **Virus & threat protection → Scan options → Microsoft Defender Offline scan** (the computer restarts for about 15 minutes).
- If you want to use another antivirus, download it only from the vendor's official site.
