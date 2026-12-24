<#
.SYNOPSIS
    Turns the .trx files written by `dotnet test --logger trx` into a markdown summary.

.DESCRIPTION
    Writes a table of passed / failed / skipped tests per test project, followed by each failed
    test's full name and message. In GitHub Actions the summary is appended to the file in
    $env:GITHUB_STEP_SUMMARY, so it shows on the run page; run locally, it prints to the console.

    Used by .github/workflows/conference-askus-ci.yml (feature specs/003-github-actions-ci, FR-016).

.PARAMETER ResultsDirectory
    Folder searched (recursively) for *.trx files. Defaults to TestResults.

.EXAMPLE
    pwsh .github/scripts/Write-TestSummary.ps1 -ResultsDirectory TestResults
#>
[CmdletBinding()]
param(
    [string] $ResultsDirectory = 'TestResults'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$maxMessageLength = 500

# Built from code points so the file stays ASCII: Windows PowerShell 5.1 reads a BOM-less
# script as ANSI and would garble literal emoji.
$passIcon = [char]::ConvertFromUtf32(0x2705)   # white heavy check mark
$failIcon = [char]::ConvertFromUtf32(0x274C)   # cross mark
$ellipsis = [char]0x2026

# Markdown table cells and bullets break on '|' and newlines, so both are escaped.
function ConvertTo-MarkdownText([string] $text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return '' }
    $flat = ($text.Trim() -replace '\r?\n', ' ') -replace '\|', '\|'
    if ($flat.Length -gt $maxMessageLength) { $flat = $flat.Substring(0, $maxMessageLength) + $ellipsis }
    return $flat
}

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('## Test results')
$lines.Add('')

$trxFiles = @()
if (Test-Path $ResultsDirectory) {
    $trxFiles = @(Get-ChildItem -Path $ResultsDirectory -Filter '*.trx' -Recurse -File)
}

if ($trxFiles.Count -eq 0) {
    $lines.Add('No test results found.')
}
else {
    $rows = [System.Collections.Generic.List[object]]::new()
    $failures = [System.Collections.Generic.List[object]]::new()

    foreach ($file in $trxFiles) {
        [xml] $trx = Get-Content -Path $file.FullName -Raw -Encoding UTF8
        $ns = [System.Xml.XmlNamespaceManager]::new($trx.NameTable)
        $ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')

        # The file name is only a timestamp; the test assembly path (codeBase) names the project.
        $firstMethod = $trx.SelectSingleNode('//t:TestDefinitions/t:UnitTest/t:TestMethod', $ns)
        $project = if ($null -ne $firstMethod) {
            [System.IO.Path]::GetFileNameWithoutExtension($firstMethod.GetAttribute('codeBase'))
        } else {
            $file.BaseName
        }

        # Map test id -> class name, so failures can be shown with their full name.
        $classById = @{}
        foreach ($test in $trx.SelectNodes('//t:TestDefinitions/t:UnitTest', $ns)) {
            $method = $test.SelectSingleNode('t:TestMethod', $ns)
            if ($null -ne $method) { $classById[$test.GetAttribute('id')] = $method.GetAttribute('className') }
        }

        # Counted from each result's outcome: the ResultSummary counters leave NUnit's
        # ignored tests out of 'notExecuted', so they'd vanish from the skipped column.
        $passed = 0; $failed = 0; $skipped = 0
        foreach ($result in $trx.SelectNodes('//t:Results/t:UnitTestResult', $ns)) {
            switch ($result.GetAttribute('outcome')) {
                'Passed' { $passed++ }
                'Failed' {
                    $failed++
                    $className = $classById[$result.GetAttribute('testId')]
                    $name = if ($className) { "$className.$($result.GetAttribute('testName'))" } else { $result.GetAttribute('testName') }
                    $message = $result.SelectSingleNode('t:Output/t:ErrorInfo/t:Message', $ns)
                    $failures.Add([pscustomobject]@{
                        Name    = $name
                        Message = if ($null -ne $message) { $message.InnerText } else { '' }
                    })
                }
                default { $skipped++ }
            }
        }

        $rows.Add([pscustomobject]@{ Project = $project; Passed = $passed; Failed = $failed; Skipped = $skipped })
    }

    $lines.Add('| Project | Passed | Failed | Skipped |')
    $lines.Add('|---------|-------:|-------:|--------:|')
    foreach ($row in ($rows | Sort-Object Project)) {
        $status = if ($row.Failed -gt 0) { $failIcon } else { $passIcon }
        $lines.Add("| $status $($row.Project) | $($row.Passed) | $($row.Failed) | $($row.Skipped) |")
    }
    $totalPassed = ($rows | Measure-Object -Property Passed -Sum).Sum
    $totalFailed = ($rows | Measure-Object -Property Failed -Sum).Sum
    $totalSkipped = ($rows | Measure-Object -Property Skipped -Sum).Sum
    $lines.Add("| **Total** | **$totalPassed** | **$totalFailed** | **$totalSkipped** |")

    if ($failures.Count -gt 0) {
        $lines.Add('')
        $lines.Add('### Failed tests')
        $lines.Add('')
        foreach ($failure in $failures) {
            $lines.Add("- **$(ConvertTo-MarkdownText $failure.Name)**: $(ConvertTo-MarkdownText $failure.Message)")
        }
    }
}

$summary = ($lines -join "`n") + "`n"

if ($env:GITHUB_STEP_SUMMARY) {
    # The test step's own exit code fails the job; this script only reports.
    # UTF-8 without a BOM: other steps append to the same file, and a BOM mid-file shows as a stray character.
    [System.IO.File]::AppendAllText($env:GITHUB_STEP_SUMMARY, $summary, [System.Text.UTF8Encoding]::new($false))
}
else {
    Write-Output $summary
}
