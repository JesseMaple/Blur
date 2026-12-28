# 测试数据说明

- `sample_config.json`：完整的 v2.0 配置示例，包含 2 个顶层应用、1 个文件夹以及文件夹内的 2 个子应用。
- `expected/sample_summary.json`：示例配置的统计摘要，测试逐项断言读取结果与统计摘要一致。
- `sample_apps/demo_app.cmd`：可由界面启动的示例程序；传入标记文件路径时会写出“已启动”标记。
- `sample_apps/dummy_uninstaller.bat`：示例卸载程序；无参数运行时在脚本同目录写出 `uninstalled.marker`。
- `tmp/`：测试运行时临时目录，由 `tests/run-tests.ps1` 自动清理和创建，不提交到 Git。

示例配置中的 `D:\PCL\PCL2.exe` 与 Visual Studio Code 路径仅用于演示缺失路径的占位图标和斜体提示；它们不要求真实存在。`notepad.exe`、`cmd.exe` 属于 Windows 自带程序，仅用于图标提取测试。
