@echo off
setlocal
cd /d "%~dp0"
if not exist dist mkdir dist
set FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319
set FLAGS=/define:PREVIEW
if /i "%1"=="preview" goto compile
cargo test --release || exit /b 1
cargo build --release || exit /b 1
copy /y target\release\foxtran_core.dll dist\ || exit /b 1
set FLAGS=
:compile
"%FX%\csc.exe" /nologo /codepage:65001 /platform:x64 /target:winexe /optimize+ %FLAGS% /out:dist\Foxtran.exe /win32icon:windows\fox.ico /resource:windows\translate.png,translate.png /resource:windows\read.png,read.png /resource:windows\Theme.xaml,Theme.xaml /resource:windows\fox.ico,fox.ico /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" /r:"%FX%\WPF\WindowsFormsIntegration.dll" /r:System.Xaml.dll /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\UIAutomationClient.dll" /r:"%FX%\WPF\UIAutomationTypes.dll" /r:System.Web.Extensions.dll /r:System.Security.dll windows\*.cs



