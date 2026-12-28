$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
  ./build.cmd
  if($LASTEXITCODE){throw "Build failed"}
  & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /platform:x64 /main:Tests /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.Xaml.dll /r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll /r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll /r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll /out:test.exe src\*.cs Test.cs
  if($LASTEXITCODE){throw "Test build failed"}
  ./test.exe
  if($LASTEXITCODE){throw "Tests failed"}
} finally { Pop-Location }
