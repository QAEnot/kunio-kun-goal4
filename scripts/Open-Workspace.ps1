# Launch VS Code with the workspace SDK available to extensions and terminals.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-LocalDotnet.ps1')

if (-not (Get-Command code -ErrorAction SilentlyContinue)) {
    throw 'VS Code command "code" is not on PATH. Enable it or launch your IDE from this SDK-enabled PowerShell session.'
}

$kunioWorkspace = Join-Path (Split-Path $PSScriptRoot -Parent) 'kunio-kun.code-workspace'
& code $kunioWorkspace
if ($LASTEXITCODE -ne 0) {
    throw "VS Code failed to open the workspace (exit code $LASTEXITCODE)."
}
