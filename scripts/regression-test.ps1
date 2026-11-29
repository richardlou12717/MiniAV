$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    dotnet build .\src\MiniAV.Cli\MiniAV.Cli.csproj --configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    dotnet run --project .\tests\MiniAV.Core.Regression\MiniAV.Core.Regression.csproj --configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'Core cancellation regression tests failed' }

    dotnet run --project .\tests\MiniAV.ClamAV.Regression\MiniAV.ClamAV.Regression.csproj --configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'ClamAV adapter regression tests failed' }

    # Validate local real-engine smoke script syntax with built-in Windows PowerShell 5.1.
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -Command '$tokens=$null; $errors=$null; [System.Management.Automation.Language.Parser]::ParseFile((Join-Path (Get-Location) "scripts/clamav-local-smoke.ps1"), [ref]$tokens, [ref]$errors) | Out-Null; if ($errors.Count) { $errors | Out-String | Write-Host; exit 1 }'
    if ($LASTEXITCODE -ne 0) { throw 'Windows PowerShell 5.1 smoke-script syntax test failed' }

    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('miniav-test-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $temp | Out-Null
    try {
        # Start-Process separates stderr from PowerShell's terminating-error pipeline.
        function Invoke-CheckedCli {
            param(
                [string[]]$CliArguments,
                [int]$ExpectedExitCode,
                [string]$ExpectedText,
                [string]$ForbiddenText = ''
            )
            $stdout = Join-Path $temp 'stdout.txt'
            $stderr = Join-Path $temp 'stderr.txt'
            $arguments = @(
                'run', '--no-build', '--configuration', 'Release',
                '--project', '.\src\MiniAV.Cli', '--'
            ) + $CliArguments
            $process = Start-Process -FilePath 'dotnet' -ArgumentList $arguments -Wait -PassThru -NoNewWindow -RedirectStandardOutput $stdout -RedirectStandardError $stderr
            $output = (Get-Content $stdout -Raw -ErrorAction SilentlyContinue) + (Get-Content $stderr -Raw -ErrorAction SilentlyContinue)
            if ($process.ExitCode -ne $ExpectedExitCode -or $output -notmatch $ExpectedText -or ($ForbiddenText -and $output -match $ForbiddenText)) {
                throw "CLI failed: expected exit $ExpectedExitCode and '$ExpectedText'; actual exit $($process.ExitCode): $output"
            }
        }

        function Invoke-Scan {
            param(
                [string]$Target,
                [string]$Database,
                [int]$ExpectedExitCode,
                [string]$ExpectedText,
                [string]$ForbiddenText = '',
                [string]$DatabaseFlag = '--db'
            )
            $arguments = @('--path', ('"' + $Target + '"'), $DatabaseFlag, ('"' + $Database + '"'))
            Invoke-CheckedCli $arguments $ExpectedExitCode $ExpectedText $ForbiddenText
        }

        $db = Join-Path $root 'signatures\demo-hashes.json'
        Invoke-Scan -Target (Join-Path $root 'tests\fixtures') -Database $db -ExpectedExitCode 1 -ExpectedText 'MATCHED'
        $ordinary = Join-Path $temp 'ordinary.txt'
        [System.IO.File]::WriteAllText($ordinary, 'ordinary file')
        Invoke-Scan -Target $ordinary -Database $db -ExpectedExitCode 0 -ExpectedText 'NO_MATCH'
        Invoke-Scan -Target (Join-Path $temp 'missing') -Database $db -ExpectedExitCode 2 -ExpectedText 'Target does not exist'
        $bad = Join-Path $temp 'invalid.json'
        [System.IO.File]::WriteAllText($bad, '{"version":"bad","signatures":[{"sha256":"xyz"}]}')
        Invoke-Scan -Target $ordinary -Database $bad -ExpectedExitCode 2 -ExpectedText 'invalid SHA-256'
        # Match both fixture line-ending variants independent of checkout settings.
        $fixtureText = "MiniAV demonstration fixture. This file is harmless."
        $lfFile = Join-Path $temp 'lf.txt'
        $crlfFile = Join-Path $temp 'crlf.txt'
        [System.IO.File]::WriteAllBytes($lfFile, [System.Text.Encoding]::ASCII.GetBytes($fixtureText + "`n"))
        [System.IO.File]::WriteAllBytes($crlfFile, [System.Text.Encoding]::ASCII.GetBytes($fixtureText + "`r`n"))
        Invoke-Scan -Target $lfFile -Database $db -ExpectedExitCode 1 -ExpectedText 'MATCHED \[DEMO-0001: DemoOnly\]'
        Invoke-Scan -Target $crlfFile -Database $db -ExpectedExitCode 1 -ExpectedText 'MATCHED \[DEMO-0001-WIN: DemoOnly\]'

        $custom = Join-Path $temp 'custom signatures.json'
        $customArgument = '"' + $custom + '"'
        $ruleDigest = (Get-FileHash -LiteralPath $ordinary -Algorithm SHA256).Hash.ToLowerInvariant()
        Invoke-CheckedCli @('--custom-add', $customArgument, 'User-1', $ruleDigest, '"Personal fixture"', '"Harmless sample"', '"Local source"') 0 'Added custom SHA-256 rule User-1'
        Invoke-CheckedCli @('--custom-list', $customArgument) 0 '(?s)User-1 \[enabled\].*Personal fixture.*Harmless sample.*Local source'
        Invoke-CheckedCli @('--custom-add', $customArgument, 'Other', $ruleDigest, 'Duplicate') 2 'Duplicate custom SHA-256 digest'
        $otherDigest = (Get-FileHash -LiteralPath $lfFile -Algorithm SHA256).Hash
        Invoke-CheckedCli @('--custom-add', $customArgument, 'user-1', $otherDigest, 'Duplicate') 2 'Duplicate custom signature ID'
        Invoke-CheckedCli @('--custom-add', $customArgument, 'Invalid', 'xyz', 'Invalid') 2 'exactly 64 hexadecimal'
        Invoke-Scan $ordinary $custom 1 'MATCHED \[User-1: Custom Signature Match\]' -DatabaseFlag '--custom-db'
        Invoke-Scan $lfFile $custom 0 'NO_MATCH' -DatabaseFlag '--custom-db'
        Invoke-CheckedCli @('--custom-disable', $customArgument, 'user-1') 0 'Disabled custom SHA-256 rule'
        Invoke-CheckedCli @('--custom-list', $customArgument) 0 'User-1 \[disabled\]'
        Invoke-Scan $ordinary $custom 0 'NO_MATCH' -DatabaseFlag '--custom-db'
        Invoke-CheckedCli @('--custom-enable', $customArgument, 'User-1') 0 'Enabled custom SHA-256 rule'
        Invoke-Scan $ordinary $custom 1 'MATCHED \[User-1: Custom Signature Match\]' -DatabaseFlag '--custom-db'
        if ((Get-FileHash -LiteralPath $ordinary -Algorithm SHA256).Hash -ne $ruleDigest) { throw 'Scan modified the fixture.' }
        Write-Host 'M4.1 custom SHA-256 CLI regression passed'

        Invoke-CheckedCli @('--custom-edit', $customArgument, 'user-1', $otherDigest, '"Renamed fixture"') 0 'Updated custom SHA-256 rule'
        Invoke-CheckedCli @('--custom-list', $customArgument) 0 '(?s)Renamed fixture.*Harmless sample.*Local source'
        Invoke-Scan $ordinary $custom 0 'NO_MATCH' -DatabaseFlag '--custom-db'
        Invoke-Scan $lfFile $custom 1 'MATCHED \[User-1: Custom Signature Match\]' -DatabaseFlag '--custom-db'
        Invoke-CheckedCli @('--custom-disable', $customArgument, 'User-1') 0 'Disabled custom SHA-256 rule'

        $exported = Join-Path $temp 'custom export.json'
        $exportArgument = '"' + $exported + '"'
        Invoke-CheckedCli @('--custom-export', $customArgument, $exportArgument) 0 'Exported 1 custom SHA-256 rules'
        $exportDigest = (Get-FileHash -LiteralPath $exported -Algorithm SHA256).Hash
        Invoke-CheckedCli @('--custom-export', $customArgument, $exportArgument) 2 'Custom signature database error'
        if ((Get-FileHash -LiteralPath $exported -Algorithm SHA256).Hash -ne $exportDigest) { throw 'Export changed its existing destination.' }

        $merged = Join-Path $temp 'merged.json'
        $mergedArgument = '"' + $merged + '"'
        Invoke-CheckedCli @('--custom-add', $mergedArgument, 'AlreadyThere', $ruleDigest, 'Existing') 0 'Added custom SHA-256 rule'
        Invoke-CheckedCli @('--custom-import', $mergedArgument, $exportArgument) 0 'Imported 1 custom SHA-256 rules'
        Invoke-CheckedCli @('--custom-list', $mergedArgument) 0 '(?s)AlreadyThere \[enabled\].*User-1 \[disabled\].*Renamed fixture'
        Invoke-Scan $lfFile $merged 0 'NO_MATCH' -DatabaseFlag '--custom-db'
        Invoke-Scan $ordinary $merged 1 'MATCHED \[AlreadyThere: Custom Signature Match\]' -DatabaseFlag '--custom-db'

        $source = Join-Path $temp 'conflict.json'
        $sourceArgument = '"' + $source + '"'
        $thirdDigest = (Get-FileHash -LiteralPath $crlfFile -Algorithm SHA256).Hash
        Invoke-CheckedCli @('--custom-add', $sourceArgument, 'NewRule', $thirdDigest, 'New') 0 'Added custom SHA-256 rule'
        Invoke-CheckedCli @('--custom-add', $sourceArgument, 'Conflict', $ruleDigest, 'Conflict') 0 'Added custom SHA-256 rule'
        $beforeImport = (Get-FileHash -LiteralPath $merged -Algorithm SHA256).Hash
        Invoke-CheckedCli @('--custom-import', $mergedArgument, $sourceArgument) 2 'Duplicate custom SHA-256 digest'
        if ((Get-FileHash -LiteralPath $merged -Algorithm SHA256).Hash -ne $beforeImport) { throw 'A conflicting import partly modified the destination.' }

        $malformed = Join-Path $temp 'malformed.json'
        [System.IO.File]::WriteAllText($malformed, '{"formatVersion":1,"formatVersion":1,"rules":[]}')
        Invoke-CheckedCli @('--custom-import', $mergedArgument, ('"' + $malformed + '"')) 2 'Custom signature database error'
        if ((Get-FileHash -LiteralPath $merged -Algorithm SHA256).Hash -ne $beforeImport) { throw 'A malformed import modified the destination.' }

        Invoke-CheckedCli @('--custom-delete', $mergedArgument, 'AlreadyThere') 0 'Deleted custom SHA-256 rule'
        Invoke-Scan $ordinary $merged 0 'NO_MATCH' -DatabaseFlag '--custom-db'
        Write-Host 'M4.1 custom signature management regression passed'

        $patterns = Join-Path $temp 'byte rules.json'
        $patternArgument = '"' + $patterns + '"'
        $boundary = Join-Path $temp ('harmless boundary ' + [char]0x6D4B + '.bin')
        $bytes = New-Object byte[] (128 * 1024 + 8)
        $offset = 128 * 1024 - 2
        $bytes[$offset] = 0x4d
        $bytes[$offset + 1] = 0x20
        $bytes[$offset + 2] = 0x41
        $bytes[$offset + 3] = 0x56
        [IO.File]::WriteAllBytes($boundary, $bytes)
        $boundaryDigest = (Get-FileHash -LiteralPath $boundary -Algorithm SHA256).Hash
        Invoke-CheckedCli @('--custom-add-pattern', $patternArgument, 'InvalidPattern', '"?? ??"', 'any', 'Invalid') 2 'at least two fixed bytes'
        Invoke-CheckedCli @('--custom-add-pattern', $patternArgument, 'InvalidOffset', '"4D 41"', '-1', 'Invalid') 2 'zero-based decimal byte offset'
        Invoke-CheckedCli @('--custom-add-pattern', $patternArgument, 'Fixed', '"4d ?? 41 56"', '0', 'Fixed') 0 'Saved custom byte-pattern'
        Invoke-Scan $boundary $patterns 0 'NO_MATCH' -DatabaseFlag '--custom-db'
        Invoke-CheckedCli @('--custom-edit-pattern', $patternArgument, 'Fixed', '"4D ?? 41 56"', "$offset", 'Fixed') 0 'Saved custom byte-pattern'
        Invoke-Scan $boundary $patterns 1 'MATCHED \[Fixed: Custom Signature Match\]' -DatabaseFlag '--custom-db'
        Invoke-CheckedCli @('--custom-disable', $patternArgument, 'Fixed') 0 'Disabled custom'
        Invoke-CheckedCli @('--custom-add-pattern', $patternArgument, 'Anywhere', '"?? 4D ?? 41 56"', 'any', 'Anywhere') 0 'Saved custom byte-pattern'
        Invoke-CheckedCli @('--custom-add-pattern', $patternArgument, 'Duplicate', '"?? 4d  ?? 41 56"', 'any', 'Duplicate') 2 'Duplicate custom byte pattern'
        Invoke-Scan $boundary $patterns 1 'MATCHED \[Anywhere: Custom Signature Match\]' -DatabaseFlag '--custom-db'
        Invoke-CheckedCli @('--custom-add', $patternArgument, 'ExactHash', $boundaryDigest, 'Exact') 0 'Added custom SHA-256 rule'
        Invoke-Scan $boundary $patterns 1 'MATCHED \[ExactHash: Custom Signature Match\]' -DatabaseFlag '--custom-db'
        Invoke-Scan $ordinary $patterns 0 'NO_MATCH' -DatabaseFlag '--custom-db'

        $oversized = Join-Path $temp 'oversized.bin'
        $output = [IO.File]::Create($oversized)
        try { $output.SetLength(32MB + 1) } finally { $output.Dispose() }
        Invoke-Scan $oversized $patterns 3 'file size limit exceeded for custom byte-pattern scan' -DatabaseFlag '--custom-db'

        $heavy = Join-Path $temp 'heavy.json'
        $heavyArgument = '"' + $heavy + '"'
        $heavyPattern = '"' + ('00 ' + ('?? ' * 62) + 'FF') + '"'
        Invoke-CheckedCli @('--custom-add-pattern', $heavyArgument, 'Heavy', $heavyPattern, 'any', 'Heavy') 0 'Saved custom byte-pattern'
        $repeated = Join-Path $temp 'repeated.bin'
        $output = [IO.File]::Create($repeated)
        try { $output.SetLength(3MB) } finally { $output.Dispose() }
        Invoke-Scan $repeated $heavy 3 'byte-pattern work limit exceeded; scan incomplete' -DatabaseFlag '--custom-db'
        if ((Get-FileHash -LiteralPath $boundary -Algorithm SHA256).Hash -ne $boundaryDigest) { throw 'Pattern scan modified the fixture.' }
        Write-Host 'M4.2 custom byte-pattern regression passed'

        # A junction must be reported as SKIPPED, never traversed to outside content.
        $outside = Join-Path $temp 'outside'
        $inside = Join-Path $temp 'scan-root'
        New-Item -ItemType Directory -Path $outside, $inside | Out-Null
        [System.IO.File]::Copy($lfFile, (Join-Path $outside 'outside-match.txt'))
        $junction = Join-Path $inside 'linked-outside'
        New-Item -ItemType Junction -Path $junction -Target $outside -ErrorAction Stop | Out-Null
        Invoke-Scan -Target $inside -Database $db -ExpectedExitCode 0 -ExpectedText 'SUMMARY Matched=0 NoMatch=0 Skipped=1 Errors=0' -ForbiddenText '(?m)^(?:MATCHED|NO_MATCH|ERROR)\s'
        Invoke-Scan -Target $junction -Database $db -ExpectedExitCode 0 -ExpectedText 'SKIPPED \(directory reparse point\)' -ForbiddenText '(?m)^(?:MATCHED|NO_MATCH|ERROR)\s'

        # ClamAV requires explicit opt-in; a missing binary is unavailable, never NO_MATCH.
        $missingClam = Join-Path $temp 'missing-clamav\clamscan.exe'
        $clamOut = Join-Path $temp 'clam-stdout.txt'
        $clamErr = Join-Path $temp 'clam-stderr.txt'
        $clamArgs = @('run', '--no-build', '--configuration', 'Release',
            '--project', '.\src\MiniAV.Cli', '--',
            '--path', ('"' + $ordinary + '"'),
            '--engine', 'clamav', '--clamav-exe', ('"' + $missingClam + '"'))
        $clamProcess = Start-Process -FilePath 'dotnet' -ArgumentList $clamArgs -Wait -PassThru -NoNewWindow -RedirectStandardOutput $clamOut -RedirectStandardError $clamErr
        $clamText = (Get-Content $clamOut -Raw -ErrorAction SilentlyContinue) + (Get-Content $clamErr -Raw -ErrorAction SilentlyContinue)
        if ($clamProcess.ExitCode -ne 3 -or $clamText -notmatch 'ClamAV executable not found' -or $clamText -match '(?m)^NO_MATCH ') {
            throw "Missing ClamAV was not fail-closed: exit $($clamProcess.ExitCode), $clamText"
        }
        Write-Host 'Regression tests passed'
    }
    finally { Remove-Item $temp -Recurse -Force }
}
finally { Pop-Location }
