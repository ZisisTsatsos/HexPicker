@echo off
rem Builds HexPicker.exe using the C# compiler that ships with Windows (no installs needed).
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

set ICON=
if exist HexPicker.ico set ICON=/win32icon:HexPicker.ico

"%CSC%" /nologo /target:winexe /optimize+ %ICON% /out:HexPicker.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll HexPicker.cs

if exist HexPicker.exe (
    echo.
    echo Done! Run HexPicker.exe - it will appear in the tray ^(hidden icons^).
) else (
    echo.
    echo Build failed.
)
pause
