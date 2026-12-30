// Bluetooth devices: Windows keeps the battery of a paired device (the value Settings > Bluetooth shows)
// in a device property of its device nodes. PowerShell reads it; that takes a few seconds, so the app
// asks only every few scans.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PilGostergesi
{
    internal class BluetoothDriver : IDriver
    {
        public string Id { get { return "bluetooth"; } }

        // output: percent <TAB> class <TAB> name
        private const string ScanScript = @"
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$key = '{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2'
$t = [char]9
$all = @(Get-PnpDevice -PresentOnly)
$map = @{}
foreach ($d in $all) { $map[$d.InstanceId] = $d }
$all | Get-PnpDeviceProperty -KeyName $key | Where-Object { $_.Type -ne 'Empty' -and $null -ne $_.Data } | ForEach-Object {
    $d = $map[$_.InstanceId]
    $n = $d.FriendlyName
    if (-not $n) { $n = $d.Name }
    Write-Output ((@([string]$_.Data, [string]$d.Class, [string]$n)) -join $t)
}
";

        private const string DiagScript = @"
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$key = '{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2'
$t = [char]9
Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like 'BTH*' -or $_.InstanceId -like 'HID\{00001812*' -or $_.Class -eq 'Bluetooth' } | ForEach-Object {
    $p = Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName $key
    Write-Output ((@([string]$_.Class, [string]$_.FriendlyName, [string]$_.InstanceId, [string]$p.Type, [string]$p.Data)) -join $t)
}
";

        public static string RunPowerShell(string script, int timeoutMs)
        {
            ProcessStartInfo psi = new ProcessStartInfo("powershell.exe");
            psi.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand "
                            + Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            using (Process p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(timeoutMs);
                return output.TrimStart('\uFEFF');
            }
        }

        public static string Diagnose()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString);
            sb.AppendLine("--- class | name | id | type | battery ---");
            sb.Append(RunPowerShell(DiagScript, 90000));
            return sb.ToString();
        }

        public static List<Device> Parse(string output)
        {
            Dictionary<string, Device> seen = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);
            List<Device> list = new List<Device>();
            foreach (string raw in output.Split('\n'))
            {
                string line = raw.Trim('\r', '\uFEFF', ' ');
                if (line.Length == 0) continue;
                string[] p = line.Split('\t');
                if (p.Length < 3) continue;

                int level;
                if (!int.TryParse(p[0].Trim(), out level)) continue;
                if (level < 0 || level > 100) continue;

                string name = p[2].Trim();
                if (name.Length == 0 || seen.ContainsKey(name)) continue;

                Device d = new Device();
                d.Id = "bt:" + name.ToLowerInvariant();
                d.Name = name;
                d.Level = level;
                d.Kind = Kinds.Classify(name);
                d.Source = "bluetooth";
                seen[name] = d;
                list.Add(d);
            }
            list.Sort(Device.Compare);
            return list;
        }

        public List<Device> Read(DriverContext ctx)
        {
            return Parse(RunPowerShell(ScanScript, 90000));
        }
    }
}
