param(
    [Parameter(Mandatory)] [string] $Unity,
    [Parameter(Mandatory)] [string] $Project,
    [int] $TimeoutSeconds = 120
)
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('notifications-hash-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root | Out-Null
try {
    $hashes = @()
    for ($i = 0; $i -lt 2; $i++) {
        $output = Join-Path $root ("hash-$i.txt")
        $log = Join-Path $root ("editor-$i.log")
        $env:NOTIFICATIONS_HASH_OUTPUT = $output
        $arguments = @('-batchmode', '-nographics', '-projectPath', $Project,
            '-executeMethod', 'RiseOn.Notifications.Tests.NotificationBatch.WriteCanonicalHash', '-quit', '-logFile', $log)
        $process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru -WindowStyle Hidden
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) { Stop-Process -Id $process.Id -Force; throw "Editor hash process $i exceeded the finite timeout." }
        if ($process.ExitCode -ne 0) { throw "Editor hash process $i failed with exit code $($process.ExitCode). See $log" }
        if (-not (Test-Path -LiteralPath $output)) { throw "Editor hash process $i did not write its hash output. See $log" }
        $hashes += [IO.File]::ReadAllText($output).Trim()
    }
    if ($hashes[0] -notmatch '^[0-9a-f]{64}$' -or $hashes[1] -notmatch '^[0-9a-f]{64}$') { throw 'Canonical hash output was not a SHA-256 hex digest.' }
    if ($hashes[0] -ne $hashes[1]) { throw 'Canonical hash changed between separate Editor processes.' }
    Write-Output $hashes[0]
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item Env:NOTIFICATIONS_HASH_OUTPUT -ErrorAction SilentlyContinue
}
