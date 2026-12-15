@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo Error: No se encontro csc.exe en %CSC%
    exit /b 1
)

if not exist "dist" mkdir "dist"

"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ ^
    /win32icon:"assets\TrayBatt.ico" ^
    /out:"dist\TrayBatt.exe" ^
    /r:System.dll ^
    /r:System.Core.dll ^
    /r:System.Drawing.dll ^
    /r:System.Windows.Forms.dll ^
    /recurse:"src\*.cs"

if %errorlevel% neq 0 (
    echo Error al compilar TrayBatt.exe
    exit /b %errorlevel%
)

echo Compilacion exitosa: dist\TrayBatt.exe
endlocal
