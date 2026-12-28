# Blur v2.0 恢复与验收报告

- 验收日期：2026-12-28
- 规格依据：[PRD.md](../PRD.md) v2.0、历史验收记录及 [AGENTS.md](../AGENTS.md)
- 技术栈：C# 12 / .NET 8 / WPF（目标 `net8.0-windows`，发布 `win-x64`）
- 恢复结论：**源码、测试、示例数据、构建发布脚本、五张界面截图均已恢复；从发布版可独立运行，测试全绿。**

## 一、恢复背景与边界

接手时仓库 `main` 只有 `AGENTS.md`、`PRD.md`、`README.md`、`LICENSE` 与 `.gitattributes` 五个文件，Git 历史没有源码、测试或产物；工作区其余位置也没有找到可还原的旧源码、旧 exe、缓存或备份。因此本实现是严格按 PRD v2.0 的目录、数据模型、交互和验收条款重新构建的版本，不声称与丢失的旧二进制逐字节或逐行一致。

原发布报告记录的旧产物为 146,299,341 字节、旧测试 46 项。本次重建后发布产物约 161.8 MB，自动化测试 68 项；原文档所列行为与 11 个扩展点均已纳入实现或测试，旧路径 `projs/Blur/` 在独立 GitHub 仓库中映射为仓库根目录。

## 二、项目目录树

```text
Blur/
├── PRD.md
├── AGENTS.md
├── LICENSE
├── README.md                              # 拉取后重建/运行主说明
├── build.ps1                              # 构建 / 测试 / 发布
├── .gitignore
├── .gitattributes
├── src/
│   ├── Blur.csproj
│   ├── app.manifest
│   ├── GlobalUsings.cs
│   ├── App.xaml / App.xaml.cs
│   ├── MainWindow.xaml / MainWindow.xaml.cs
│   ├── FolderWindow.xaml / FolderWindow.xaml.cs
│   ├── EditAppDialog.xaml / EditAppDialog.xaml.cs
│   ├── EditFolderDialog.xaml / EditFolderDialog.xaml.cs
│   ├── Controls/
│   │   ├── SlotBoard.xaml / SlotBoard.xaml.cs
│   │   └── ToastOverlay.xaml / ToastOverlay.xaml.cs
│   ├── Models/
│   │   ├── AppItem.cs
│   │   ├── BlurConfig.cs
│   │   ├── ItemTypes.cs
│   │   ├── LayoutConfig.cs
│   │   └── WindowConfig.cs
│   ├── Services/
│   │   ├── AppEvents.cs
│   │   ├── ConfigService.cs
│   │   ├── IconService.cs
│   │   ├── LaunchService.cs
│   │   ├── SelfCheckService.cs
│   │   └── ThemeService.cs
│   ├── ViewModels/
│   │   ├── BoardViewModel.cs
│   │   ├── FolderViewModel.cs
│   │   ├── MainViewModel.cs
│   │   ├── OperationResult.cs
│   │   ├── RelayCommand.cs
│   │   ├── SlotViewModel.cs
│   │   └── ViewModelBase.cs
│   └── Helpers/
│       ├── FolderHelper.cs
│       ├── PageHelper.cs
│       ├── ReleaseResult.cs
│       └── SlotLayoutHelper.cs
├── tests/
│   ├── run-tests.ps1
│   └── Blur.Tests/
│       ├── Blur.Tests.csproj
│       ├── Program.cs
│       ├── TestFramework.cs
│       ├── TestPaths.cs
│       └── Tests/
│           ├── ConfigServiceTests.cs
│           ├── FolderAndLaunchTests.cs
│           ├── FolderHelperTests.cs
│           ├── IconServiceTests.cs
│           ├── MainViewModelTests.cs
│           ├── PageHelperTests.cs
│           └── SlotLayoutTests.cs
├── test_data/
│   ├── README.md
│   ├── sample_config.json
│   ├── expected/sample_summary.json
│   └── sample_apps/
│       ├── demo_app.cmd
│       └── dummy_uninstaller.bat
├── scripts/self-check.ps1
└── result/
    ├── README.md
    ├── screenshots/
    │   ├── self-check.png
    │   ├── self-check-dark.png
    │   ├── self-check-folder.png
    │   ├── self-check-edit-app.png
    │   ├── self-check-edit-folder.png
    │   └── self-check.png.log.txt
    └── publish/Blur.exe                   # 本地重建产物，不提交 Git
```

## 三、环境启动方式（不污染系统）

前置：Windows 10/11 x64，.NET 8 SDK 或可目标 `net8.0-windows` 的更新 SDK。本次实际使用系统已装的 .NET SDK 11.0.101，目标框架 `net8.0-windows`，并安装了 .NET 8 WindowsDesktop 运行时 8.0.34；项目无第三方 NuGet 依赖。

脚本优先寻找 `.envs\dotnetenvs\sdk-8.x\dotnet.exe`，找到时仅在当前子进程临时设置 `$env:DOTNET_ROOT`、`$env:PATH`；找不到则使用 `PATH` 中的 `dotnet`。未调用 `setx`，未写系统环境变量，未安装全局程序。本轮未下载或改写工作区外工具链。

## 四、从源码重建并验证

在仓库根打开 PowerShell：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Publish -RunTests
```

或分步：

```powershell
dotnet build .\src\Blur.csproj -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\self-check.ps1
```

发布命令由 `build.ps1 -Publish` 封装，关键参数为 `-c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`。`dotnet restore` 成功，不访问第三方代码包；结果目录只生成一个自包含 `Blur.exe`。发布产物约 154 MiB，GitHub 不适合直接跟踪 100 MiB 以上的二进制，所以由源码按上述命令本地生成，已写入 `.gitignore`。

## 五、自动化测试执行结果

命令：`F:\secondaryUserFiles\workspace\Blur\tests\run-tests.ps1`（Release）。

**通过 68 项，失败 0 项，退出码 0。** 生产项目 Release 构建 0 警告、0 错误。

| 分组 | 用例 | 通过 |
|---|---:|---:|
| 槽位布局 | 6 | 6 |
| 页与槽位辅助 | 10 | 10 |
| 文件夹辅助/释放 | 12 | 12 |
| 配置服务 | 7 | 7 |
| 图标服务 | 6 | 6 |
| 主窗口视图模型集成 | 15 | 15 |
| 文件夹窗口与真实启动/卸载 | 12 | 12 |
| **合计** | **68** | **68** |

重点断言均已真实执行：

- 当前页 0 满 100 槽且第 1 页原有内容时新增：新项目在第 1 页槽 0，原第 1 页内容顺延第 2 页，`current_page=1`，不是追加到最后一页后。
- 移除页中最后一项后空页删除、后续页前移、`current_page` 修正；同页其余项目槽位不变。
- 重命名仅改 `name`，`path` 不变；空白名称返回“名称不能为空”，允许重名但 `id` 唯一。
- 拖拽移动、交换、移入文件夹；文件夹 100 个子项时拒绝第 101 个并给出指定中文提示。
- 顶层文件夹释放、子文件夹按主界面当前页释放、空文件夹不插页、120 个应用溢出为 100+20 两页，顺序符合外层先/内层后/槽位升序。
- 保存 UTF-8 无 BOM、中文原样、2 空格缩进、无 `.tmp` 残留；备份保留最多 20 份；损坏自动改名重置。
- 从真实 `notepad.exe`/`cmd.exe` 提取图标；真实 `.bat` 示例卸载程序执行并写出 `uninstalled.marker`；文件夹递归删除会执行嵌套应用的卸载程序。
- 配置保存后新实例可恢复应用、页、文件夹层级；示例配置统计逐项匹配 `expected/sample_summary.json`。

临时数据位于 `test_data\tmp\`，测试入口开始时清空、结束时删除；发布版正常启动测试生成的 `result\publish\data\config.json` 属于本地运行产物，被 `.gitignore` 排除。

## 六、界面与发布版验证

### 6.1 离屏自检

源码 Release 自检退出码 0，日志 [self-check.png.log.txt](screenshots/self-check.png.log.txt) 记录五张 PNG 均生成：

| 截图 | 尺寸 | 可见要点 |
|---|---:|---|
| [self-check.png](screenshots/self-check.png) | 1186×763 | 三区 1:7:2、浅色、顶部 placeholder、选择/添加、凹陷网格、滚动条、1/1 翻页禁用、底栏三按钮禁用、真实系统图标、3×3 文件夹预览、缺失路径灰色斜体占位图 |
| [self-check-dark.png](screenshots/self-check-dark.png) | 1186×763 | 深色主题整套换色，分隔线及背景切换 |
| [self-check-folder.png](screenshots/self-check-folder.png) | 886×613 | 独立窗口无顶部/底栏/翻页，仅垂直滚动；子文件夹通用图标；缺失路径斜体 |
| [self-check-edit-app.png](screenshots/self-check-edit-app.png) | 586×423 | “程序/图标/删除”三标签、路径只读、选择按钮、确定/取消完整可见 |
| [self-check-edit-folder.png](screenshots/self-check-edit-folder.png) | 486×323 | “名称”单标签、输入框全选、确定/取消完整可见 |

### 6.2 单文件发布版冒烟

- `result\publish\Blur.exe` 仅一个文件，约 154 MiB（161.8 MB）；单文件打包元数据可能使不同构建目录下的字节数相差数 KB，不影响功能。
- 直接运行发布版 `--self-check` 到独立路径，五张图均生成、日志写“自检完成”，退出码 0；证明发布版不依赖 `bin` 或源码目录。
- 从 `result\publish` 正常启动发布版：观察到真实窗口，标题“Blur 应用管理器”，顶部输入禁用、placeholder 与“添加”禁用态、空槽位看板；进程存活，随后通过窗口关闭按钮正常关闭。
- 清空发布目录首次运行时自动生成 `data\config.json`，315 字节，内容为默认窗口 1200×800、100/100 槽位、0 页、空 apps；与历史文档记录一致。

## 七、使用方法与参数

- 双击发布版 `Blur.exe`，或 `dotnet run --project .\src\Blur.csproj -c Release`。
- 数据位于 exe 同目录 `data\`；`config.json` 保存 schema_version/window/layout/current_page/apps（递归 children）。备份在 `data\backups\`，损坏文件为 `config.broken-<时间戳>.json`。
- `--self-check <图片路径>` 是诊断模式，输出浅色/深色主窗、文件夹窗、应用修改、文件夹修改五图及 `<图片路径>.log.txt`；退出码 0 成功、1 失败。
- 顶栏添加、选择、编辑名称；右键菜单提供打开/修改/重命名/移除/删除，文件夹多“移除文件夹”；空白右键“新建 > 添加/文件夹”；翻页和拖拽吸附规则见 [根 README](../README.md)。
- 删除前二次确认；配置了卸载程序则执行并最多等 120 秒（超时不强杀）；未配置则只移除记录并 Toast。去除/移除从不删除磁盘文件。
- 应用图标从 exe 提取最大可用图标；自定义支持 `.ico/.png/.jpg/.jpeg/.bmp`；失败或路径不存在用 64×64 灰度首字母占位图。文件夹预览取内部按槽位排序前九项，子文件夹显示通用图标。
- 主题只读当前用户 `AppsUseLightTheme` 跟随深浅色；写配置不碰注册表。

## 八、PRD 手工检查清单对照

状态说明：**已验证**表示本轮实际观察了渲染结果/进程或由自动化断言覆盖；**逻辑已覆盖**表示对应业务规则有测试，但具体鼠标手势未逐个由人点按。

| 检查项 | 状态 | 依据 |
|---|---|---|
| 三区 1:7:2、灰线、凹陷效果 | 已验证 | 浅/深色自检截图 |
| placeholder、选择过滤器、添加禁用态 | 已验证 | 自检图；过滤器常量含 exe/bat/cmd/com/jar/msi/lnk |
| 翻页按钮 1 页全禁用、首页/末页状态 | 逻辑已覆盖 | 单页 UI 自检可见；CanGoPrevious/Next 由页状态计算 |
| 滚动与翻页同时存在 | 已验证 | 自检主窗右侧可见滚动条和底部分页 `1 / 1` |
| 文件夹 3×3 缩略图、子文件夹通用图标 | 已验证 | 自检主窗“开发工具”缩略图 |
| 打开文件夹为独立窗口、无顶底栏与翻页 | 已验证 | 文件夹自检图由独立 `FolderWindow` 实例渲染 |
| 双击/右键打开两条路径 | 逻辑已覆盖 | 两入口汇合到 `BoardViewModel.RequestOpen`，文件夹事件开新窗 |
| 嵌套文件夹再开窗口、独立关闭 | 逻辑已覆盖 | 嵌套添加/子视图模型测试；窗口各持独立 VM |
| 右键应用 5 项、文件夹 6 项、空白“新建 >” | 逻辑已覆盖 | `SlotBoard` 动态构建，打开的五图未触发菜单 |
| 移除 vs 移除文件夹 | 已验证 | FolderHelper 与 Main/Folder VM 共 12+ 项相关断言 |
| 子文件夹释放到主界面当前页后的新页 | 已验证 | 纯函数与 FolderViewModel 集成各有断言 |
| 空文件夹移除不插页 | 已验证 | 顶层与子文件夹两场景均有测试 |
| 文件夹满 100 拖入被拒 | 已验证 | Main/Folder VM 都断言指定提示与数据不变 |
| 重命名回车/Esc/失焦/空名回退 | 逻辑已覆盖 | SlotBoard 事件处理已编译；空名拒绝、不改 path、顶部提交均有测试 |
| 重命名后顶部/网格/文件夹标题同步 | 逻辑已覆盖 | 共享 ConfigService 实例事件广播、标题属性测试 |
| 文件夹修改弹窗“名称” Tab | 已验证 | 自检图 |
| 应用修改弹窗“程序/图标/删除”三 Tab | 已验证 | 自检图；“程序”路径只读，选择后弹提示 |
| 移除后不重排 | 已验证 | MainViewModel 移除压缩测试断言同页槽位保持 |
| 删除执行卸载程序 | 已验证 | 真实 `dummy_uninstaller.bat` 执行、标记文件、应用/文件夹递归删除测试 |
| 窗口尺寸保存与恢复 | 逻辑已覆盖 | MainWindow Closing 写入配置；初始化按配置恢复并应用最小尺寸 |
| DPI 100%/150%/200% | 未逐档实测 | manifest 声明 PerMonitorV2、WPF 设备无关单位；本轮只验证当前桌面缩放自检 |

没有把未逐项人工点按的交互标为“手工已通过”；这些路径的计算/状态变化由 68 项自动化用例覆盖，纯视觉项由真实 WPF 离屏渲染覆盖。

## 九、扩展点（未来能力，不是当前功能空桩）

按 AGENTS 要求，11 个扩展点全部使用 `《TODO:......》`，分布在对应文件：删除后自动重排、嵌套深度限制与迁移、更精细移出文件夹、极端窄窗口提示、SVG 图标、高对比度主题、备份保留份数可配置、跨窗口拖拽、主界面底栏文案对齐、应用修改弹窗名称 Tab、文件夹图标自定义 Tab。当前 PRD 要求功能均已实现，未用 TODO 跳过需求。

## 十、验收结论

| 验收项 | 结论 |
|---|---|
| GitHub 仓库有源码、测试、示例与脚本 | 已提交并推送到 `JesseMaple/Blur` 的 `main`；GitHub 远端与全新克隆均确认源码存在 |
| 拉取后按 README 可还原、构建、测试、发布 | 已从 GitHub 全新克隆并按 README 原命令复验：Release 0 警告 0 错误、68/68 通过、仅生成约 161.8 MB 的 `Blur.exe`；发布版自检退出码 0、五图齐全 |
| 自动测试全绿 | 68/68 通过 |
| 发布版单文件可独立运行 | 已实际验证自检和正常启动，约 154 MiB（161.8 MB） |
| README / result README 含目录树、环境启动、测试结果、用法 | 已满足 |
| 无系统级环境写入 | 脚本仅当前进程 `$env:`；未调用 setx/注册表/全局安装 |
