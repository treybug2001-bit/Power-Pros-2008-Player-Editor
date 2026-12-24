@echo off
rem Builds "Player Editor.exe" with the C# compiler that comes with Windows. Nothing to install.
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set GAC=%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll
set WM=%WINDIR%\System32\WinMetadata
"%FW%\csc.exe" -nologo -optimize+ -target:winexe -out:"Player Editor.exe" -lib:"%FW%\WPF" -r:PresentationFramework.dll -r:PresentationCore.dll -r:WindowsBase.dll -r:System.Xaml.dll -r:System.Core.dll -r:System.dll -r:System.Web.Extensions.dll -r:UIAutomationProvider.dll -r:UIAutomationTypes.dll -r:"%GAC%" -r:System.Runtime.WindowsRuntime.dll -r:"%WM%\Windows.Foundation.winmd" -r:"%WM%\Windows.Graphics.winmd" -r:"%WM%\Windows.Media.winmd" -r:"%WM%\Windows.Storage.winmd" -r:"%WM%\Windows.AI.winmd" -resource:data\names.csv,names.csv src\*.cs
if errorlevel 1 exit /b 1
echo Built "%~dp0Player Editor.exe"
