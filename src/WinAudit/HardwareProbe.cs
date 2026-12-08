using System;
using System.Linq;
using System.Management;
using WinAudit.Core;

namespace WinAudit
{
    /// <summary>Reads the hardware identifiers for the machine code via WMI. Each value may be null.</summary>
    internal static class HardwareProbe
    {
        public static HardwareComponents Read()
        {
            return new HardwareComponents
            {
                SmbiosUuid = First("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID"),
                BoardSerial = First("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber"),
                DiskSerial = SystemDiskSerial(),
                MacAddress = First("SELECT MACAddress, Index FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE AND PNPDeviceID LIKE 'PCI%'", "MACAddress", "Index"),
            };
        }

        private static string First(string query, string property, string orderBy = null)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(query))
                using (var results = s.Get())
                {
                    var items = results.Cast<ManagementBaseObject>().ToList();
                    if (orderBy != null) items = items.OrderBy(o => Convert.ToInt64(o[orderBy] ?? long.MaxValue)).ToList();
                    foreach (var o in items)
                    {
                        var v = o[property] as string;
                        if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
                    }
                }
            }
            catch (Exception ex) when (ex is ManagementException || ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.COMException) { }
            return null;
        }

        /// <summary>Serial number of the physical disk that holds %SystemDrive%.</summary>
        private static string SystemDiskSerial()
        {
            try
            {
                var drive = (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:").TrimEnd('\\');
                using (var parts = new ManagementObjectSearcher("ASSOCIATORS OF {Win32_LogicalDisk.DeviceID='" + drive + "'} WHERE AssocClass = Win32_LogicalDiskToPartition"))
                    foreach (ManagementObject part in parts.Get())
                        using (var disks = new ManagementObjectSearcher("ASSOCIATORS OF {Win32_DiskPartition.DeviceID='" + part["DeviceID"] + "'} WHERE AssocClass = Win32_DiskDriveToDiskPartition"))
                            foreach (ManagementObject disk in disks.Get())
                            {
                                var serial = disk["SerialNumber"] as string;
                                if (!string.IsNullOrWhiteSpace(serial)) return serial.Trim();
                            }
            }
            catch (Exception ex) when (ex is ManagementException || ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.COMException) { }
            return null;
        }
    }
}
