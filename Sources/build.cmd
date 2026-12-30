@echo off
cd /d "%~dp0.."
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /resource:Sources\release-public.xml,release.public /out:Pseudo.exe /win32icon:Images\rouge.ico /r:System.Security.dll /r:System.Windows.Forms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.VisualBasic.dll Sources\*.cs
