## What this means

A policy turns off SmartScreen — in Windows, in the Edge browser, or the scam site filter. Windows and the browser will not warn you when you open an unknown program, a malicious file or a phishing site. Exactly which values were found is shown in the technical details of this finding.

## Before you start

- **If the computer belongs to an organization with an IT administrator, do not change anything** — contact the administrator.
- After SmartScreen is on, it will sometimes warn about rare but safe programs. Then click **More info → Run anyway** — only if you are sure where the program came from.
- Save a copy of the policies (command below). You will need administrator rights.

## Steps in Windows

In Windows Pro you can use the Group Policy Editor:

1. Press **Win+R**, type `gpedit.msc` and press Enter.
2. Open **Computer Configuration → Administrative Templates → Windows Components → File Explorer** → "Configure Windows Defender SmartScreen" → **"Not Configured"**.
3. If the Edge templates are installed, in the same place open **Microsoft Edge → SmartScreen settings** → "Configure Microsoft Defender SmartScreen" → **"Not Configured"**.

After the policies are removed (here or with the commands below):

1. Open **Windows Security → App & browser control → Reputation-based protection settings**.
2. Turn on **Check apps and files**, **SmartScreen for Microsoft Edge** and **Potentially unwanted app blocking**.

## PowerShell commands

Run PowerShell as administrator. Save a copy of the policies to the desktop:

```powershell
reg export "HKLM\SOFTWARE\Policies\Microsoft\Windows\System" "$env:USERPROFILE\Desktop\windows-system-policy.reg" /y
reg export "HKLM\SOFTWARE\Policies\Microsoft\Edge" "$env:USERPROFILE\Desktop\edge-policy.reg" /y
```

Remove the policies that turn SmartScreen off:

```powershell
foreach ($hive in 'HKLM:', 'HKCU:') {
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\Windows\System" -Name EnableSmartScreen -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\Edge" -Name SmartScreenEnabled -ErrorAction SilentlyContinue
  Remove-ItemProperty -Path "$hive\SOFTWARE\Policies\Microsoft\MicrosoftEdge\PhishingFilter" -Name EnabledV9 -ErrorAction SilentlyContinue
}
gpupdate /force
```

## How to check

Open the address `edge://policy` in Edge — the `SmartScreenEnabled` policy must not be there. **Windows Security → App & browser control** must not show "This setting is managed by your administrator". Run WinAudit again: the finding “SmartScreen is turned off by a policy” will be gone.

## If something goes wrong

- SmartScreen blocks a program you need and trust — click **More info → Run anyway**. Do not turn SmartScreen off completely.
- The policy comes back — a program or a virus sets it. Scan the computer with an antivirus.
- To bring back the previous state, double-click the saved `.reg` files on the desktop and confirm the import.
