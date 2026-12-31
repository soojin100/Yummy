@echo off
REM GameData.xlsx -> Unity JSON (1회 변환, 더블클릭 실행)
REM 이 bat 파일이 있는 폴더(Assets\8.Datas\Excel) 기준으로 동작합니다.
cd /d "%~dp0"
set "OUT=%~dp0..\..\Resources\Tables"
python excel_to_json.py GameData.xlsx --out "%OUT%"
echo.
pause
