@echo off
REM GameData.xlsx 감시 -> 저장 시마다 자동 JSON 변환 (Ctrl+C 로 종료)
cd /d "%~dp0"
set "OUT=%~dp0..\..\Resources\Tables"
python excel_to_json.py GameData.xlsx --out "%OUT%" --watch
pause
