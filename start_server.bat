@echo off
cd /d "e:\cs\Counter Strike\Cat Danty\CatDanty"
powershell -ExecutionPolicy Bypass -NoProfile -Command "Start-Process powershell -Verb RunAs -ArgumentList '-ExecutionPolicy Bypass -NoProfile -NoExit -File ""server_simple.ps1""' -WorkingDirectory '%CD%'"
