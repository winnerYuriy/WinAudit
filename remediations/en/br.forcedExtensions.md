## What this means

An extension has been force-installed in Google Chrome or Microsoft Edge by a policy. It cannot be removed the usual way, and the browser settings show "Managed by your organization". Adware and spyware do this: the extension sees every site you open and can steal passwords. The extension IDs are listed in the technical details of this finding.

## Before you start

- **If the computer belongs to an organization**, its IT administrator may have installed the extension (for example, a password manager or phishing protection) — ask them first.
- Save a copy of the policies (command below) so you can bring them back if needed.
- You will need administrator rights.

## Steps in Windows

1. In Chrome open the address `chrome://policy`, in Edge — `edge://policy`. Find the `ExtensionInstallForcelist` policy: its value is the extension ID (32 letters) and an update address.
2. Find out what the extension is: open `chromewebstore.google.com/detail/<ID>` or `microsoftedge.microsoft.com/addons/detail/<ID>`. If there is no such page, the extension is not from the official store, and that is a bad sign.
3. Run the commands in the next section to remove the policy.
4. Close the browser completely and open it again. Open `chrome://extensions` or `edge://extensions` and remove the extension.
5. Run a full antivirus scan: the program that set the policy may still be on the computer.

## PowerShell commands

Run PowerShell as administrator. View the force-installed extensions:

```powershell
foreach ($k in 'HKLM:\SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKLM:\SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Microsoft\Edge\ExtensionInstallForcelist') {
  if (Test-Path $k) { $p = Get-ItemProperty $k; $p.PSObject.Properties | Where-Object Name -notlike 'PS*' | ForEach-Object { [pscustomobject]@{ Key = $k; Value = $_.Value } } }
}
```

Save a copy of the browser policies to the desktop:

```powershell
reg export "HKLM\SOFTWARE\Policies\Google\Chrome" "$env:USERPROFILE\Desktop\chrome-policy.reg" /y
reg export "HKLM\SOFTWARE\Policies\Microsoft\Edge" "$env:USERPROFILE\Desktop\edge-policy.reg" /y
```

Remove the forced installation:

```powershell
foreach ($k in 'HKLM:\SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Google\Chrome\ExtensionInstallForcelist', 'HKLM:\SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist', 'HKCU:\Software\Policies\Microsoft\Edge\ExtensionInstallForcelist') {
  Remove-Item -Path $k -Recurse -ErrorAction SilentlyContinue
}
```

## How to check

Restart the browser and open `chrome://policy` or `edge://policy` — the `ExtensionInstallForcelist` policy must not be there, and the extension can be removed. Run WinAudit again: the finding “An extension is force-installed in the browser” will be gone.

## If something goes wrong

- The policy comes back — the program that sets it is still on the computer. Check Task Scheduler and the installed programs, and run a Microsoft Defender Offline scan.
- An extension the organization needs disappeared — bring the policies back by double-clicking the saved `chrome-policy.reg` or `edge-policy.reg` files and confirming the import.
