@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /win32icon:..\assets\cat.ico /out:..\Freakland.exe Launcher.cs Updates.cs /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll
exit /b %errorlevel%
