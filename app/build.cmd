@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo csc.exe not found
  exit /b 1
)
set HERE=%~dp0
"%CSC%" /nologo /target:winexe /optimize+ ^
  /out:"%HERE%..\singbox-ui.exe" ^
  /win32manifest:"%HERE%app.manifest" ^
  /win32icon:"%HERE%app.ico" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Management.dll ^
  "%HERE%*.cs"
if errorlevel 1 (
  echo build failed
  exit /b 1
)
echo build ok: %HERE%..\singbox-ui.exe
