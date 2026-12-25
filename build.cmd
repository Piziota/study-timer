@echo off
rem Tests and builds the app and its installer into dist, with the C# compiler that is part of Windows 10 and 11.
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set WINRT=%WINDIR%\System32\WinMetadata
set WPF=/lib:"%FW%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll
if not exist dist mkdir dist

"%FW%\csc.exe" /nologo /out:dist\Tests.exe src\Product.cs src\Core.cs src\Installer.cs src\DoNotDisturb.cs tests\Tests.cs || exit /b 1
dist\Tests.exe || exit /b 1

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /out:dist\StudyTimer.exe /win32icon:src\app.ico %WPF% ^
  /r:"%WINRT%\Windows.UI.winmd" /r:"%WINRT%\Windows.Foundation.winmd" /r:System.Runtime.dll ^
  /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll ^
  /resource:src\Theme.xaml,Theme.xaml /resource:src\MainWindow.xaml,MainWindow.xaml /resource:src\AddTime.xaml,AddTime.xaml ^
  /resource:src\EditSession.xaml,EditSession.xaml ^
  src\Product.cs src\Core.cs src\DoNotDisturb.cs src\Ui.cs src\App.cs || exit /b 1

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /out:dist\StudyTimerSetup.exe /win32icon:src\app.ico %WPF% ^
  /resource:src\Theme.xaml,Theme.xaml /resource:src\Setup.xaml,Setup.xaml /resource:src\app.ico,app.ico ^
  /resource:dist\StudyTimer.exe,StudyTimer.exe ^
  src\Product.cs src\Installer.cs src\Ui.cs src\Setup.cs || exit /b 1

echo Built dist\StudyTimer.exe and dist\StudyTimerSetup.exe
