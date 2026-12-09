## What this means

A database server runs on the computer and accepts connections from the network, not only from this computer. If access to it is not limited, an attacker on the same network (or from the internet, if the port is open on the router) can guess the password, steal the data or encrypt it and demand a ransom.

## Before you start

- **Important:** other computers in the office may use the database (for example, an accounting or warehouse program on several workstations). Then **do not close** access completely, but limit it to the local network (`LocalSubnet`) — this is "Option B" below.
- If you do not know who else works with the database, ask whoever installed the program, or do "Option B" first: it is safer.
- You need administrator rights.
- Before changing the database configuration files, make a copy of them.

## Steps in Windows

**Option A — only this computer uses the database.** Set the server to listen only on the address `127.0.0.1`:

1. **PostgreSQL** (port 5432): open the server's data folder (usually `C:\Program Files\PostgreSQL\<version>\data`) and open `postgresql.conf` in Notepad as administrator. Find the `listen_addresses` line and make it: `listen_addresses = 'localhost'`. Save the file.
2. **Firebird** (port 3050): open `firebird.conf` in the Firebird folder (for example, `C:\Program Files\Firebird\Firebird_3_0`). Find the `RemoteBindAddress` line, remove the `#` at its start and set `RemoteBindAddress = 127.0.0.1`. Save the file.
3. **MySQL** (port 3306): in the `my.ini` file (usually `C:\ProgramData\MySQL\MySQL Server <version>`), in the `[mysqld]` section set `bind-address = 127.0.0.1`.
4. **Microsoft SQL Server** (port 1433): open "SQL Server Configuration Manager" → "SQL Server Network Configuration" → "Protocols" and disable **TCP/IP** if the program works only on this computer.
5. Restart the database service: press **Win+R**, type `services.msc`, find the service (PostgreSQL, Firebird, MySQL or SQL Server), right-click → **Restart**.

**Option B — other computers in the office use the database.** Leave the server as it is, but allow connections only from the local network:

1. Press **Win+R**, type `wf.msc` and press Enter.
2. Open **Inbound Rules** and find the rule with the database port (5432, 3050, 3306 or 1433).
3. Double-click the rule → **Scope** tab → under "Remote IP address" choose **These IP addresses** → **Add** → **Predefined set of computers** → **Local subnet**.
4. For PostgreSQL, also check the `pg_hba.conf` file in the data folder: the `host` lines must have your network's addresses (for example, `192.168.1.0/24`), not `0.0.0.0/0` or `all`.
5. Make sure the router does not forward this port to the internet.

## PowerShell commands

Run PowerShell as administrator. See which firewall rules let connections reach the database: by port number or by the server program itself on any port (replace 5432 with your port: Firebird — 3050, MySQL — 3306, SQL Server — 1433). The `Remote` column shows where connections are allowed from: `Any` — from everywhere, `LocalSubnet` — only from the local network.

```powershell
$port = '5432'; $prog = 'postgres|fbserver|firebird|mysqld|sqlservr'
Get-NetFirewallRule -Direction Inbound -Enabled True -Action Allow | Where-Object { ($_ | Get-NetFirewallPortFilter).LocalPort -contains $port -or ($_ | Get-NetFirewallApplicationFilter).Program -match $prog } | ForEach-Object { [pscustomobject]@{ Name = $_.DisplayName; Profile = $_.Profile; Remote = (($_ | Get-NetFirewallAddressFilter).RemoteAddress -join ', ') } }
```

Option B: limit all these rules to the local network. No service restart is needed — connected users will not notice anything:

```powershell
$port = '5432'; $prog = 'postgres|fbserver|firebird|mysqld|sqlservr'
Get-NetFirewallRule -Direction Inbound -Enabled True -Action Allow | Where-Object { ($_ | Get-NetFirewallPortFilter).LocalPort -contains $port -or ($_ | Get-NetFirewallApplicationFilter).Program -match $prog } | Set-NetFirewallRule -RemoteAddress LocalSubnet
```

**Only for Option A**, after changing the configuration file, restart the database service. This drops the connections of everyone working with the database right now, so do it when nobody is using it (the service name is shown in `services.msc`):

```powershell
Get-Service *postgres*, *firebird*, *mysql*, MSSQLSERVER -ErrorAction SilentlyContinue | Restart-Service
```

## How to check

For Option A, run (replace 5432 with your port):

```powershell
Get-NetTCPConnection -State Listen -LocalPort 5432 | Format-Table LocalAddress, LocalPort
```

The `LocalAddress` column must show `127.0.0.1` or `::1`, not `0.0.0.0` or `::`. Run WinAudit again: the finding “… database is reachable from the network” will be gone.

For Option B, run the first command from the "PowerShell commands" section again: the `Remote` column of every rule must show `LocalSubnet`. The server still listens on `0.0.0.0` — that is normal, the firewall filters the connections. Run WinAudit again: the finding stays, but as a warning, not a critical one — the database is reachable only from your network.

## If something goes wrong

- A program on another computer no longer connects to the database — restore the previous configuration file from the copy (or put the `listen_addresses`, `RemoteBindAddress`, `bind-address` line back as it was), restart the service and use Option B.
- The database service does not start after the change — most often this is a mistake in the configuration line. Restore the copy of the file and restart the service.
- To undo the firewall limit from Option B, run the same command with `-RemoteAddress Any`.
