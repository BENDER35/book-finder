@echo off
rem Lanzador Windows para book finder (delega en el .ps1 de esta carpeta)
setlocal
powershell -ExecutionPolicy Bypass -File "%~dp0book-finder.ps1" %*
exit /b %ERRORLEVEL%
