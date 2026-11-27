[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Exe,
    [ValidateRange(1, 2147483)]
    [int] $Seconds = 10
)

$ErrorActionPreference = 'Stop'
$process = $null
try {
    $file = Get-Item -LiteralPath $Exe
    $process = Start-Process -FilePath $file.FullName -WorkingDirectory $file.DirectoryName -PassThru
    if ($process.WaitForExit($Seconds * 1000)) {
        throw "$($file.Name) exited early with code $($process.ExitCode)"
    }
    Stop-Process -InputObject $process
    Write-Output "running after $Seconds s"
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
} finally {
    if ($process) { $process.Dispose() }
}
exit 0
