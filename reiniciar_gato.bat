@echo off
taskkill /IM CatDanty.exe >NUL 2>&1
timeout /t 1 >NUL
start "" "CatDanty.exe"
