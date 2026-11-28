[CmdletBinding()]
param(
    [Parameter(Mandatory)] [ValidateSet('On', 'Off', 'Query')] [string] $State
)

$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class DisplayHdrConfig
{
    [StructLayout(LayoutKind.Sequential)] public struct Luid { public uint LowPart; public int HighPart; }
    [StructLayout(LayoutKind.Sequential)] public struct Header { public uint Type, Size; public Luid AdapterId; public uint Id; }
    [DllImport("user32.dll", SetLastError=true)] public static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll", SetLastError=true)] public static extern int QueryDisplayConfig(uint flags, ref uint paths, IntPtr pathInfo, ref uint modes, IntPtr modeInfo, IntPtr topologyId);
    [DllImport("user32.dll", EntryPoint="DisplayConfigGetDeviceInfo", SetLastError=true)] public static extern int GetDeviceInfo(IntPtr request);
    [DllImport("user32.dll", EntryPoint="DisplayConfigSetDeviceInfo", SetLastError=true)] public static extern int SetDeviceInfo(IntPtr request);

    public static byte[] ReadTargets()
    {
        uint paths, modes;
        int rc = GetDisplayConfigBufferSizes(2, out paths, out modes);
        if (rc != 0) throw new Win32Exception(rc, "GetDisplayConfigBufferSizes failed.");
        IntPtr p = Marshal.AllocHGlobal(checked((int)paths * 72));
        IntPtr m = Marshal.AllocHGlobal(checked((int)Math.Max(modes, 1) * 64));
        try {
            rc = QueryDisplayConfig(2, ref paths, p, ref modes, m, IntPtr.Zero);
            if (rc != 0) throw new Win32Exception(rc, "QueryDisplayConfig failed.");
            byte[] result = new byte[paths * 12];
            for (int i=0; i<paths; i++) {
                int offset=i*72+20;
                Marshal.Copy(IntPtr.Add(p, offset), result, i*12, 8);
                Marshal.Copy(IntPtr.Add(p, offset+8), result, i*12+8, 4);
            }
            return result;
        } finally { Marshal.FreeHGlobal(p); Marshal.FreeHGlobal(m); }
    }

    public static int ReadState(byte[] target, out bool enabled, out string source)
    {
        IntPtr p=MakeRequest(target, 15, 36);
        try {
            int rc=GetDeviceInfo(p);
            if (rc==0) { enabled=Marshal.ReadInt32(p, 32)==2; source="type=15"; return 0; }
            Marshal.FreeHGlobal(p); p=MakeRequest(target, 9, 32);
            rc=GetDeviceInfo(p);
            enabled=rc==0 && (Marshal.ReadInt32(p,20)&1)!=0; source="type=9"; return rc;
        } finally { Marshal.FreeHGlobal(p); }
    }

    public static int WriteState(byte[] target, bool enabled, out string source)
    {
        IntPtr p=MakeRequest(target,16,24);
        try {
            Marshal.WriteInt32(p,20,enabled?1:0);
            int rc=SetDeviceInfo(p);
            if(rc==0){source="type=16";return 0;}
            Marshal.FreeHGlobal(p); p=MakeRequest(target,10,24);
            Marshal.WriteInt32(p,20,enabled?1:0);
            rc=SetDeviceInfo(p); source="type=10"; return rc;
        } finally { Marshal.FreeHGlobal(p); }
    }

    private static IntPtr MakeRequest(byte[] target, uint type, uint size)
    {
        IntPtr p=Marshal.AllocHGlobal((int)size);
        for(int i=0;i<size;i++) Marshal.WriteByte(p,i,0);
        Marshal.WriteInt32(p,0,(int)type); Marshal.WriteInt32(p,4,(int)size);
        Marshal.Copy(target,0,p,8); Marshal.Copy(target,8,IntPtr.Add(p,16),4);
        return p;
    }
}
'@

$targets = [DisplayHdrConfig]::ReadTargets()
if ($targets.Length -eq 0) { throw 'No active display targets were found.' }
$desired = $State -eq 'On'
$allEnabled = $true
$lastError = $null
for ($offset = 0; $offset -lt $targets.Length; $offset += 12) {
    $target = [byte[]]::new(12)
    [Array]::Copy($targets, $offset, $target, 0, 12)
    if ($State -ne 'Query') {
        $writeSource = ''
        $writeResult = [DisplayHdrConfig]::WriteState($target, $desired, [ref] $writeSource)
        if ($writeResult -ne 0) { $lastError = "DisplayConfigSetDeviceInfo $writeSource returned $writeResult"; continue }
    }
    $confirmed = $false
    $readSource = ''
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        $actual = $false
        $readResult = [DisplayHdrConfig]::ReadState($target, [ref] $actual, [ref] $readSource)
        if ($readResult -eq 0 -and ($State -eq 'Query' -or $actual -eq $desired)) { $confirmed = $true; break }
        Start-Sleep -Milliseconds 250
    }
    if (-not $confirmed) { $allEnabled = $false; $lastError = "HDR state readback mismatch ($readSource, return code $readResult)" }
    elseif ($State -eq 'Query' -and -not $actual) { $allEnabled = $false }
}
if ($lastError) { [Console]::Error.WriteLine($lastError); exit 1 }
if ($State -eq 'Query') { if ($allEnabled) { 'hdr=on' } else { 'hdr=off' } }
else { if ($desired) { 'hdr=on' } else { 'hdr=off' } }
