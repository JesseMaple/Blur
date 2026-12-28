@echo off
chcp 65001 >nul
echo Blur 示例应用
echo 此窗口由 Blur 示例数据启动。
if not "%~1"=="" echo 已启动>"%~1"
exit /b 0
