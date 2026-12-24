@echo off
rem Tests and builds dist\StudyTimer.exe with the C# compiler that is part of Windows.
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist dist mkdir dist

"%FW%\csc.exe" /nologo /out:dist\Tests.exe src\Core.cs tests\Tests.cs || exit /b 1
dist\Tests.exe || exit /b 1

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /out:dist\StudyTimer.exe ^
  /win32icon:src\app.ico /resource:src\MainWindow.xaml,MainWindow.xaml ^
  /lib:"%FW%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll ^
  src\Core.cs src\App.cs || exit /b 1

echo Built dist\StudyTimer.exe
