Run from the repository root in PowerShell on an interactive Windows desktop with blur support and enough free screen space. Keep the pointer away from the test windows.

```powershell
.\tests\build.cmd
$dir = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
$sample = Join-Path $dir sample
New-Item -ItemType Directory "$sample\folder"
Set-Content "$sample\example.txt" demo
.\bin\Smoke.exe --test $sample
$LASTEXITCODE
```

Exit code 0 indicates success. The fixture contains exactly one file and one folder. The harness uses a separate layout file. It checks display names, menus, tabs, layout persistence, scrolling, edge hiding and animation reversal. The optional workflow in docs/build-workflow.yml compiles both targets without opening windows. To enable it, copy it to .github/workflows/build.yml in your fork.

