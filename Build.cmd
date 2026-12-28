@echo off
setlocal
cd /d "%~dp0"
set "C=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "S=.test-%RANDOM%-%RANDOM%"
mkdir "%S%" || exit /b 1
set "sources=CustomOS.cs Desktop.cs Audio.cs Mixer.cs Live.cs Calendar.cs Alerts.cs Pointers.cs Workspace.cs Programs.cs Switch.cs Calculator.cs Startup.cs /resource:Release.pub,Release.pub /resource:Galaxy.png,Galaxy.png"
"%C%" /nologo /target:winexe /optimize+ /out:"%S%\CustomOS.exe" %sources% || exit /b 1
"%C%" /nologo /target:exe /main:RestoreTest /out:"%S%\Tests.exe" %sources% RestoreTest.cs || exit /b 1
"%C%" /nologo /target:exe /out:"%S%\Publish.exe" Publish.cs || exit /b 1
copy /y Galaxy.png "%S%\" >nul || exit /b 1
copy /y chip.ini "%S%\" >nul || exit /b 1
pushd "%S%" || exit /b 1
Tests.exe || goto failed
start "" /wait CustomOS.exe --preview
if errorlevel 1 goto failed
if not exist Preview.png goto failed
if not exist Desktop.png goto failed
popd
"%S%\Publish.exe" "%S%" || exit /b 1
for %%F in (Tests.exe Publish.exe previous.exe previous.ready Galaxy.png chip.ini Preview.png Desktop.png PointerTest.png MixerTest.png CalendarTest.png NoticeTest.png) do if exist "%S%\%%F" del /q "%S%\%%F"
rmdir "%S%"
exit /b 0
:failed
popd
exit /b 1


