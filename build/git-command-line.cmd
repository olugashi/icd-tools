@echo off
rem Opens a command line that can run Git, also if Git is not installed on the computer.
set "PATH=%PATH%;%~dp0tools\git\cmd"
cmd /k git --version
