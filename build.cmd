@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo The x64 .NET Framework C# compiler is required.
    popd
    exit /b 1
)
if not exist "release\" mkdir "release"
set "OPTIONS=/nologo /optimize+ /target:winexe /platform:x64 /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll"
"%CSC%" %OPTIONS% /out:release\DoulongTX.exe /main:Entry src\*.cs
if errorlevel 1 (
    popd
    exit /b 1
)
"%CSC%" %OPTIONS% /out:release\RestoreTX.exe /main:RestoreEntry src\Native.cs src\Startup.cs
if errorlevel 1 (
    popd
    exit /b 1
)
if exist "assets\laugh-source.wav" (
    copy /y "assets\LICENCE.txt" "release\LICENCE.txt" >nul || (popd & exit /b 1)
    copy /y "assets\NOTICE.md" "release\NOTICE.md" >nul || (popd & exit /b 1)
    if not exist "release\laugh-source.wav" (
        copy /b "assets\laugh-source.wav" "release\laugh-source.wav" >nul || (popd & exit /b 1)
    )
)
echo Built release\DoulongTX.exe and release\RestoreTX.exe.
popd
exit /b 0
