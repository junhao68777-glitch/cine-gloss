param(
    [Parameter(Mandatory)]
    [string[]] $Commands,
    # The app's process id, as printed by scripts/Start-App.ps1. Required when several CineGloss windows are open.
    [int] $ProcessId
)

$ErrorActionPreference = 'Stop'

if (-not $ProcessId) {
    $apps = @(Get-Process -Name CineGloss -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0)
    if ($apps.Count -ne 1) { throw "Found $($apps.Count) CineGloss windows; pass -ProcessId (scripts/Start-App.ps1 prints it)." }
    $ProcessId = $apps[0].Id
}
$pipeName = 'CineGloss.GamepadEmulation.{0}' -f $ProcessId
$pipe = [System.IO.Pipes.NamedPipeClientStream]::new('.', $pipeName, [System.IO.Pipes.PipeDirection]::Out)
try {
    try {
        $pipe.Connect(3000)
    }
    catch {
        throw "Gamepad emulation pipe $pipeName not found. Start the app with scripts/Start-App.ps1 -TestInput (CINEGLOSS_GAMEPAD_EMULATION=1)."
    }

    $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
    $writer = [System.IO.StreamWriter]::new($pipe, $utf8NoBom)
    $writer.AutoFlush = $true

    function Send-Line([string] $line) {
        $writer.WriteLine($line)
        $writer.Flush()
    }

    for ($i = 0; $i -lt $Commands.Count; $i++) {
        $parts = $Commands[$i].Trim() -split '\s+'
        if ($parts.Count -eq 0 -or [string]::IsNullOrWhiteSpace($parts[0])) {
            continue
        }

        $verb = $parts[0].ToLowerInvariant()
        switch ($verb) {
            'press' {
                if ($parts.Count -lt 2) { throw "Invalid press command: $($Commands[$i])" }
                Send-Line "down $($parts[1])"
                Start-Sleep -Milliseconds 80
                Send-Line "up $($parts[1])"
            }
            'hold' {
                if ($parts.Count -lt 3) { throw "Invalid hold command: $($Commands[$i])" }
                $ms = [int]$parts[2]
                Send-Line "down $($parts[1])"
                Start-Sleep -Milliseconds $ms
                Send-Line "up $($parts[1])"
            }
            'rstick' {
                if ($parts.Count -eq 3) {
                    Send-Line "rstick $($parts[1]) $($parts[2])"
                }
                elseif ($parts.Count -ge 4) {
                    $ms = [int]$parts[3]
                    Send-Line "rstick $($parts[1]) $($parts[2])"
                    Start-Sleep -Milliseconds $ms
                    Send-Line 'rstick 0 0'
                }
                else {
                    throw "Invalid rstick command: $($Commands[$i])"
                }
            }
            'lstick' {
                if ($parts.Count -eq 3) {
                    Send-Line "lstick $($parts[1]) $($parts[2])"
                }
                elseif ($parts.Count -ge 4) {
                    $ms = [int]$parts[3]
                    Send-Line "lstick $($parts[1]) $($parts[2])"
                    Start-Sleep -Milliseconds $ms
                    Send-Line 'lstick 0 0'
                }
                else {
                    throw "Invalid lstick command: $($Commands[$i])"
                }
            }
            'wait' {
                if ($parts.Count -lt 2) { throw "Invalid wait command: $($Commands[$i])" }
                Start-Sleep -Milliseconds ([int]$parts[1])
            }
            'down' {
                if ($parts.Count -lt 2) { throw "Invalid down command: $($Commands[$i])" }
                Send-Line "down $($parts[1])"
            }
            'up' {
                if ($parts.Count -lt 2) { throw "Invalid up command: $($Commands[$i])" }
                Send-Line "up $($parts[1])"
            }
            default {
                throw "Unknown gamepad command: $($Commands[$i])"
            }
        }

        if ($i -lt $Commands.Count - 1) {
            Start-Sleep -Milliseconds 60
        }
    }

    $writer.Dispose()
}
finally {
    $pipe.Dispose()
}
