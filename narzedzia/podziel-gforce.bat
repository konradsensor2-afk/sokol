@echo off
rem Dzieli plik na czesci po 9 MB. Oryginalu nie zmienia i niczego nie wysyla.
if "%~1"=="" (echo Przeciagnij plik SOKOL-G-Force-1.0.0.zip na ikone tego skryptu.& pause & exit /b 1)
set "PLIK=%~f1"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$f=$env:PLIK; $k=Join-Path ([Environment]::GetFolderPath('Desktop')) 'G-Force-czesci'; if($env:CEL){$k=$env:CEL}; $null=New-Item -ItemType Directory -Force $k; $b=New-Object byte[] 9000000; $s=[IO.File]::OpenRead($f); $i=0; try { while(($n=$s.Read($b,0,$b.Length)) -gt 0){ $i++; $o=[IO.File]::Create((Join-Path $k ('gforce-czesc-{0:00}.bin' -f $i))); $o.Write($b,0,$n); $o.Close() } } finally { $s.Close() }; $h=(Get-FileHash -Algorithm SHA256 -LiteralPath $f).Hash; [IO.File]::WriteAllText((Join-Path $k 'gforce-suma.txt'), $h+' '+$i+' '+[IO.Path]::GetFileName($f)); Write-Host ('Gotowe. Czesci: '+$i+'. Folder: '+$k)"
pause
