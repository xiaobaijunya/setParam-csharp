@echo off
rem 一键启动（永远跑"刚编译出来"的那份，避免误开旧副本）
cd /d "%~dp0"
set "EXE=src\SetParam.App\bin\Release\net10.0\setParam.exe"

if not exist "%EXE%" (
  echo [1/2] 第一次运行，正在编译 Release...
  dotnet build setParam.slnx -c Release
  if errorlevel 1 (
    echo 编译失败，请检查上面的错误。
    pause
    exit /b 1
  )
)

echo [2/2] 启动 %EXE%
start "" "%EXE%" %*
