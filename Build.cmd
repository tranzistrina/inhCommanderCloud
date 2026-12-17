@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /utf8output /codepage:65001 /target:winexe /out:Slate.exe /win32icon:Slate.ico /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll Note.cs
