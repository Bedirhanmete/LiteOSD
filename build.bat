@echo off
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "LIBDIR=%~dp0lib"
set "DIST=%~dp0dist"
set "LHM=%LIBDIR%\LibreHardwareMonitorLib.dll"
set "HIDS=%LIBDIR%\HidSharp.dll"

echo === LiteOSD derleme ===

if not exist "%CSC%" goto :no_csc

if not exist "%LIBDIR%" mkdir "%LIBDIR%"
if not exist "%DIST%" mkdir "%DIST%"

if not exist "%LHM%" goto :download
if not exist "%HIDS%" goto :download
goto :copy

:download
echo Bagimliliklar NuGet'ten indiriliyor (bir kere yapilir)...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; $tmp=Join-Path $env:TEMP ('liteosd_'+[guid]::NewGuid().ToString('N')); New-Item -ItemType Directory -Path $tmp -Force | Out-Null; $pk=@(@('LibreHardwareMonitorLib','0.9.3'),@('HidSharp','2.1.0')); foreach($p in $pk){ $nupkg=Join-Path $tmp ($p[0]+'.nupkg'); $zip=Join-Path $tmp ($p[0]+'.zip'); $dir=Join-Path $tmp $p[0]; Invoke-WebRequest -UseBasicParsing -Uri ('https://www.nuget.org/api/v2/package/'+$p[0]+'/'+$p[1]) -OutFile $nupkg; Copy-Item $nupkg $zip -Force; Expand-Archive -Path $zip -DestinationPath $dir -Force }; function Pick($root,$name,$prefs){ foreach($pf in $prefs){ $f=Get-ChildItem -Path $root -Recurse -Filter $name -ErrorAction SilentlyContinue | Where-Object { $_.FullName -match $pf } | Select-Object -First 1; if($f){ return $f } }; return $null }; $a=Pick (Join-Path $tmp 'LibreHardwareMonitorLib') 'LibreHardwareMonitorLib.dll' @('net472','net48','net47','net462','netstandard'); $b=Pick (Join-Path $tmp 'HidSharp') 'HidSharp.dll' @('net35','net40','netstandard'); if(-not $a){ throw 'LibreHardwareMonitorLib.dll paket icinde bulunamadi' }; if(-not $b){ throw 'HidSharp.dll paket icinde bulunamadi' }; Copy-Item $a.FullName (Join-Path $env:LIBDIR 'LibreHardwareMonitorLib.dll') -Force; Copy-Item $b.FullName (Join-Path $env:LIBDIR 'HidSharp.dll') -Force; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue"
if errorlevel 1 (
  echo [HATA] Indirme veya acma basarisiz. Internet baglantisini kontrol edin.
  goto :fail
)

:copy
copy /Y "%LHM%" "%DIST%" >nul
copy /Y "%HIDS%" "%DIST%" >nul
copy /Y "%~dp0README.md" "%DIST%" >nul

echo Derleniyor...
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 /out:dist\LiteOSD.exe /win32manifest:app.manifest /r:dist\LibreHardwareMonitorLib.dll /r:dist\HidSharp.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
if errorlevel 1 goto :fail
if not exist "dist\LiteOSD.exe" goto :fail

echo.
echo [OK] Derleme basarili: %DIST%\LiteOSD.exe
echo Tasinabilir klasor: %DIST%
pause
exit /b 0

:no_csc
echo [HATA] csc.exe bulunamadi: %CSC%
echo .NET Framework 4.8 kurulu olmali.
goto :fail

:fail
echo.
echo [HATA] Derleme basarisiz.
pause
exit /b 1
