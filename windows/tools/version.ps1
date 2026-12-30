# Prints the app's version (X.Y.Z) from VERSION, the only place it's written.
$ErrorActionPreference = 'Stop'
$version = (Get-Content (Join-Path $PSScriptRoot '..' '..' 'VERSION') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "VERSION says '$version', not X.Y.Z" }
$version
