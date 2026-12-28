@echo off
chcp 65001 >nul
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /target:winexe /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.Xaml.dll /r:%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll /r:%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll /r:%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll /win32icon:src\ShengLing.ico /out:app\声令桌面.exe src\*.cs
if errorlevel 1 exit /b 1
echo Built app\声令桌面.exe
