# Blur 应用管理器

Blur 是一个面向 Windows 10/11（x64）的桌面式应用管理器：用“图标网格 + 分页 + 可嵌套文件夹”整理应用，双击即可启动，配置完全保存在 exe 同目录的 `data/config.json`。

当前仓库是依据原有 [PRD.md](PRD.md) v2.0 与验收记录恢复出的 **v2.0 可构建实现**。原仓库的 `v1.0` 提交仅包含文档，没有源码或二进制；现在源码、测试、示例数据、构建脚本和验收截图均已补齐。发布用二进制不提交到 Git，任何克隆都可按下文命令从源码重建。

![Blur 主窗口浅色界面](result/screenshots/self-check.png)

## 一、从全新克隆重建

### 1. 前置条件

- Windows 10 或 Windows 11，x64。
- .NET 8 SDK；或能够以 `net8.0-windows` 为目标框架的更高版本 SDK（本次验证使用 SDK 11.0.101，目标框架仍为 `net8.0-windows`、运行时为 .NET 8）。
- Windows PowerShell 5.1 或 PowerShell 7。
- 项目不引用任何第三方 NuGet 包或第三方 UI 框架；首次还原可能需要从 NuGet 获取 .NET 8 的 targeting pack。

仓库也支持工作区原有的便携 SDK 约定：如果把 .NET 8 SDK 放到 `.envs\dotnetenvs\sdk-8.x\`，三个脚本会优先使用它，并只在当前进程临时设置 `DOTNET_ROOT`、`PATH`；不会调用 `setx`，也不会修改系统环境变量或注册表。没有该目录时自动使用 `PATH` 中的 `dotnet`。

### 2. 一条命令完成构建、测试与发布

在仓库根目录打开 PowerShell：

```powershell
git clone https://github.com/JesseMaple/Blur.git
Set-Location .\Blur
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Publish -RunTests
```

`-ExecutionPolicy Bypass` 仅作用于这一次 PowerShell 进程。若本机执行策略允许，直接运行 `.\build.ps1 -Publish -RunTests` 即可。

脚本会依次执行：

1. `dotnet restore src\Blur.csproj`
2. `dotnet build src\Blur.csproj -c Release`
3. `dotnet publish`（`win-x64`、自包含、单文件、内嵌原生库）
4. `tests\run-tests.ps1`，执行 Release 自动化测试

也可以分别执行：

```powershell
# 仅构建
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# 仅发布
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Publish

# 仅测试（自动构建测试工程）
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1

# 只运行名称匹配的测试
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1 -Filter "释放"
```

不使用脚本时，等价的核心命令如下：

```powershell
dotnet build .\src\Blur.csproj -c Release
dotnet run --project .\tests\Blur.Tests\Blur.Tests.csproj -c Release
dotnet publish .\src\Blur.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=None -p:DebugSymbols=false -o .\result\publish
```

### 3. 预期产物

| 产物 | 位置 | 说明 |
|---|---|---|
| 框架依赖构建 | `src\bin\Release\net8.0-windows\Blur.exe` | 体积小，需要本机 .NET 8 桌面运行时 |
| 自动化测试 | `tests\Blur.Tests\bin\Release\net8.0-windows\Blur.Tests.exe` | 68 项用例，无第三方测试框架 |
| 单文件自包含发布 | `result\publish\Blur.exe` | 约 161.8 MB（154 MiB）；仅此一个文件，打包大小可能因构建目录不同相差数 KB |

`result/publish/`、各 `bin/`、`obj/` 与 `.envs/` 均被 `.gitignore` 排除。因发布文件约 154 MiB，不写入 GitHub 仓库；拉取源码后重新生成即可。

## 二、运行程序

```powershell
# 推荐：运行刚生成的自包含单文件
.\result\publish\Blur.exe

# 或直接从源码运行（需要 .NET 8 桌面运行时）
dotnet run --project .\src\Blur.csproj -c Release
```

首次运行时程序在 **exe 所在目录** 创建 `data\config.json`。发布版的配置位置是 `result\publish\data\config.json`；移动 exe 时请一并移动 `data\`。中文原样写入 UTF-8（无 BOM）、2 空格缩进，采用临时文件原子替换；每次覆盖旧配置前备份到 `data\backups\config-<时间戳>.json`，最多保留 20 份。配置损坏时旧文件改名为 `config.broken-<时间戳>.json` 并自动重建空配置。

### 命令行参数

| 参数 | 说明 |
|---|---|
| 无参数 | 正常启动图形界面 |
| `--self-check <输出图片路径>` | 离屏渲染主窗口浅色/深色、文件夹窗口、应用修改弹窗、文件夹修改弹窗，写出同名 PNG 和 `<图片路径>.log.txt`；全部成功退出码 0，否则 1。该模式使用独立临时数据目录，不读写用户 `data/` |

复验界面可以执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\self-check.ps1
# 或指定输出基路径
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\self-check.ps1 -Output .\result\screenshots\self-check.png
```

自检会生成五个文件：`self-check.png`、`self-check-dark.png`、`self-check-folder.png`、`self-check-edit-app.png`、`self-check-edit-folder.png`。仓库已包含本次实际生成的图片与日志。

### 主要操作

| 操作 | 方式 |
|---|---|
| 添加应用 | 顶部“选择”回填文件名，可修改名称后点“添加”；或在空白槽位右键“新建 > 添加”，选完立即加入 |
| 启动应用 | 双击应用图标，或右键“打开” |
| 创建文件夹 | 空白槽位右键“新建 > 文件夹”，默认名称“新建文件夹” |
| 打开文件夹 | 双击或右键“打开”；每层都是独立窗口，无顶栏、底栏、翻页，只有垂直滚动 |
| 修改 | 底栏“修改”或右键“修改”：应用可设置图标与卸载程序，程序路径只读；文件夹只改名称 |
| 重命名 | 顶部输入框提交、右键“重命名”内联编辑（回车/失焦确认、Esc 取消）、文件夹修改弹窗；空名拒绝，允许重名 |
| 翻页 | 中部底部“上一页 / 下一页”；还可拖到翻页按钮停留 500ms，把项目移到相邻页 |
| 拖拽 | 拖到空槽为移动；拖到应用为交换；拖到文件夹为移入；文件夹满 100 项时拒绝并提示 |
| 去除 / 移除 | 只从配置删除记录，不删除磁盘文件、不执行卸载；同页其他项目不重排，空页自动压缩 |
| 删除 | 二次确认后执行已配置的卸载程序（最多等待 120 秒，不强制结束），最终移除记录；未配置时中文提示 |
| 移除文件夹 | 空文件夹直接移除；非空则在基准页后插入足够新页并释放内部应用，移除文件夹壳 |

“移除文件夹”的关键规则：顶层文件夹以自身页为基准；在文件夹窗口内对子文件夹执行时，以 **主界面当前页** 为基准，把内容释放到主界面的新页，不留在父文件夹。内部应用按“同层直接应用先于子文件夹、同层 `slot_index` 升序”递归展平。

## 三、验证结果

验证日期：2026-12-28。

| 项目 | 结果 |
|---|---|
| `dotnet build .\src\Blur.csproj -c Release` | 成功，0 警告，0 错误 |
| Release 自动化测试 | **68 项通过，0 项失败，退出码 0** |
| `--self-check`（Release 源码运行） | 退出码 0，成功生成 5 张 PNG 和 UTF-8 日志 |
| `build.ps1 -Publish` | 成功，仅生成 `result\publish\Blur.exe`（约 161.8 MB） |
| 发布版 `Blur.exe --self-check` | 成功，五个界面均离屏渲染，退出码 0 |
| 发布版正常启动冒烟 | 进程存活，窗口标题“Blur 应用管理器”，自动生成 315 字节初始 `data\config.json` |
| GitHub 全新克隆复验 | 已从远端重新克隆，按本 README 的原始命令完成 Release 构建、68 项测试、单文件发布与发布版自检 |

测试分组与数量：

| 分组 | 数量 | 覆盖重点 |
|---|---:|---|
| SlotLayoutTests | 6 | 动态列数、上下限与非法输入、行数、行列换算 |
| PageHelperTests | 10 | 空槽、插页位置、多页插入、页压缩、当前页修正 |
| FolderHelperTests | 12 | 展平顺序、100 容量、递归查找、嵌套保护、顶层/子文件夹/空文件夹释放、120 应用溢出两页 |
| ConfigServiceTests | 7 | 默认值、中文 UTF-8 往返、20 份备份、损坏恢复、非法参数修正、示例摘要 |
| IconServiceTests | 6 | 真实 exe 图标、缓存、占位图、自定义 PNG、3×3 缩略图、坏路径回退 |
| MainViewModelTests | 15 | 添加→重启恢复、当前页后插页、移除不重排与页压缩、重命名、拖拽/交换/移入、满文件夹、翻页持久化、释放文件夹 |
| FolderAndLaunchTests | 12 | 文件夹窗口、嵌套创建与释放到主界面、外部移除关闭同步、真实 `.bat` 卸载和递归删除 |

测试临时文件位于 `test_data\tmp\`，每次运行自动清理；不会写入真实 `data/`。交互逻辑由上述自动化用例覆盖；本轮还完成了离屏界面验证和发布版真实启动，但未对每一项鼠标手势在真实桌面上逐项人工点按。

## 四、仓库结构

```text
Blur/
├── PRD.md                              # 产品需求 v2.0（原始输入）
├── AGENTS.md                           # 工作区开发规范（原始输入）
├── LICENSE
├── README.md                           # 本说明
├── build.ps1                           # 构建 / 测试 / 单文件发布入口
├── src/
│   ├── Blur.csproj                     # net8.0-windows / WPF / WinExe
│   ├── app.manifest                    # asInvoker + PerMonitorV2 DPI
│   ├── App.xaml / App.xaml.cs          # 应用入口、资源、--self-check
│   ├── MainWindow.xaml / .cs           # 三区主窗口、翻页、底栏、拖拽悬停
│   ├── FolderWindow.xaml / .cs         # 无顶/底栏的独立文件夹窗口
│   ├── EditAppDialog.xaml / .cs        # 程序（只读）/ 图标 / 删除 三标签
│   ├── EditFolderDialog.xaml / .cs     # 名称单标签，新建与修改共用
│   ├── Controls/
│   │   ├── SlotBoard.xaml / .cs        # 动态网格、选择、拖拽、右键、内联重命名
│   │   └── ToastOverlay.xaml / .cs     # 中文底部提示层
│   ├── Models/                         # BlurConfig、LayoutConfig、WindowConfig、AppItem 等
│   ├── Services/                       # 配置、图标、启动、主题、事件、自检
│   ├── ViewModels/                     # Main、Folder、Slot、共享看板基类与命令
│   └── Helpers/                        # SlotLayoutHelper、PageHelper、FolderHelper
├── tests/
│   ├── run-tests.ps1                   # 一键 Release 测试并返回退出码
│   └── Blur.Tests/                     # 控制台测试工程、框架和 7 个测试分组
├── test_data/
│   ├── sample_config.json              # 2 个顶层应用 + 1 个含 2 子项的文件夹
│   ├── expected/sample_summary.json    # 示例预期统计
│   ├── sample_apps/                    # 示例程序和真实卸载脚本
│   └── README.md
├── scripts/self-check.ps1              # 重建并运行界面离屏自检
└── result/
    ├── README.md                       # 验收报告与手工检查清单
    ├── screenshots/                    # 五张真实自检截图及日志
    └── publish/                        # 本地重建产物（被 Git 忽略）
```

PRD 与旧报告按原工作区写作 `projs/Blur/...`；在当前 GitHub 仓库中 **`Blur/` 仓库根目录就是项目根目录**，因此实际文件位于 `src/`、`tests/`、`result/`，命令也以仓库根为当前目录。本恢复版将旧报告声称的 46 项测试扩充为 68 项，覆盖同一批 PRD 要求并补足了边界断言。

## 五、扩展点

当前功能不使用 TODO 占位。仅在 `src/` 中按 AGENTS 约定标注 PRD 第 8 章的 11 个未来扩展点：删除后自动重排、嵌套深度限制/迁移、更精细移出文件夹、极窄窗口提示、SVG 图标、高对比度、备份份数配置、跨窗口拖拽、底栏文案对齐、应用名称 Tab、文件夹自定义图标 Tab。搜索 `《TODO:` 可定位。

## 六、许可

详见 [LICENSE](LICENSE)。
