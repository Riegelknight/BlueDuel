@echo off
cd /d "%~dp0"
set PY=
py -3.11 --version >nul 2>nul && set PY=py -3.11
if not defined PY python --version >nul 2>nul && set PY=python
if not defined PY echo Python fehlt / Python is missing: https://www.python.org/downloads/release/python-3119/
if not defined PY pause
if not defined PY exit /b 1
if not exist .venv\ok echo Einmalige Einrichtung, bitte warten / one-time setup, please wait ...
if not exist .venv\ok %PY% -m venv .venv
if not exist .venv\ok .venv\Scripts\python -m pip install -r requirements.txt && echo ok> .venv\ok
if not exist .venv\ok echo Einrichtung fehlgeschlagen / setup failed. Python 3.11?
if not exist .venv\ok pause
if not exist .venv\ok exit /b 1
start "" .venv\Scripts\pythonw packer.py
