# DshStarter

[English](README.md) | 简体中文

**发行版本：v0.1.0**

DshStarter 是一个面向 Windows 的 DeepSeek Harness（`@deepseek-ai/dsh`）图形化启动器。它将环境检测、dsh 安装与维护、多实例 Web 服务、插件管理、headless 任务以及常用命令行辅助功能集成在一个 WinForms 桌面程序中。

## 功能特性

- **概览面板**：展示 dsh、Node.js/npm、DSH_HOME 与 API 环境状态，并在概览页显著提示管理员权限状态：
  - 未获得管理员权限时，提示当前程序没有管理员权限，全局 npm 安装等操作可能受影响。
  - 已获得管理员权限时，提示当前程序已获得管理员权限，所有功能均可使用。
- **Node.js 检测**：
  - 自动探测 Node.js，或使用设置中配置的 Node.js 路径（`node.exe` 或其所在目录）。
  - 每次启动都会提示检测结果与版本号：
    - 自动检测到 Node.js（显示版本号与路径）。
    - 通过设置检测到 Node.js。
    - 设置中配置的 Node.js 路径无法使用。
    - 完全未检测到 Node.js。
    - 版本低于建议的 24.22.3 或无法识别版本号时给出警告。
  - 任何情况都不会阻止进入程序：未安装 Node.js 也可以继续启动。缺少 Node.js 时会在左下角“设置”按钮上方提示“若已安装 Node.js，请在设置中配置”。
- **Web 服务**：
  - 在“端口”输入框中填写端口号，点击“启动服务”即可在该端口启动 dsh Web 实例。
  - 支持在不同端口同时运行多个 dsh 实例；已启动服务后启动按钮不会变灰。
  - “打开界面”按钮旁提供下拉框，列出当前已启动的 Web 服务，用于选择要打开的实例；没有已启动服务时，下拉框与“打开界面”按钮均为灰色禁用状态。
  - 捕获 dsh 输出的带令牌访问地址（`http://127.0.0.1:<端口>/?token=...`），并直接打开。
  - 扫描并识别 `node.exe` 监听端口，可识别返回 HTML 的 Web 界面（包括需要令牌的 dsh 页面），并支持在确认后停止外部 node 监听进程。
  - 停止服务时只停止当前选中的端口实例；退出程序时会询问并统一停止本程序启动的全部服务。
- **dsh 安装与维护**：
  - 从 npm 仓库分别检查 `@deepseek-ai/dsh` 的 `latest`、`next`、`alpha` 版本。
  - 支持检查所有可用版本（`npm view @deepseek-ai/dsh versions`）。
  - 支持分别安装 `latest`、`next`、`alpha` 版本，或安装指定版本、卸载 dsh，以及查看组合配置（`--profile web --dump-config`）。
  - 修改全局 npm 包的操作都会先弹出确认，并在维护日志中显示命令输出。
- **插件管理**：
  - 列出 `web` profile 中已安装的插件（`dsh plugin --profile web list --depth 0 --json`）。
  - 支持检查更新、全部更新、更新到最新版本或指定版本、安装插件与卸载所选插件。
  - 修改插件前如果存在运行中的 Web 服务，会给出提示。
- **运行任务（headless）**：以无界面方式运行一次 dsh 任务，任务内容作为单个完整参数传递，不经过 shell 拆分；支持实时输出与取消操作。
- **数据与命令行**：
  - 打开 DSH_HOME、profile 目录、sessions、工作目录、日志目录，或编辑 `cordis.patch.yml`。
  - 在指定目录运行快速命令或打开交互式 CMD 窗口，可直接使用 `node`、`npm`、`dsh` 等命令。
- **设置与工作目录**：
  - 设置保存在 `%LOCALAPPDATA%\DshStarter\settings.json`。
  - 可配置 Node.js 路径覆盖、dsh 路径覆盖、启动后自动打开浏览器以及工作目录。
  - 可在主窗口右上角切换当前工作目录。

## 运行要求

### 运行环境

- Windows 10（1903 或更高版本）或 Windows 11，x64。
- 选择以下任一构建版本：
  - **.NET Framework 4.8 版本**：使用受支持 Windows 自带的 .NET Framework 4.8，无需额外安装运行时。
  - **.NET 8 版本**：需要安装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)（x64），为依赖运行时的单文件程序。
- 安装或运行 dsh 需要 Node.js 与 npm，建议使用 **Node.js 24.22.3 或更高版本**。
- 可在程序的“安装与环境”页面安装 `@deepseek-ai/dsh`，也可以手动安装：
  ```powershell
  npm install -g @deepseek-ai/dsh
  ```
- 可选环境变量：
  - `DEEPSEEK_API_KEY`：DeepSeek API 密钥。
  - `DEEPSEEK_BASE_URL`：自定义 API 地址。
  - `DSH_HOME`：dsh 数据目录，默认 `%USERPROFILE%\.dsh`。
- 程序不强制要求管理员权限，但全局 npm 操作可能需要管理员权限，普通权限下可能受影响。

### 下载

可从 [Releases](https://github.com/KanbaraFu/dsh-starter/releases) 页面下载 `v0.1.0` 预构建程序：

| 版本 | 文件 | 运行时要求 |
| --- | --- | --- |
| .NET Framework 4.8 | `DshStarter-framework48.exe` | Windows 10 1903+ / Windows 11 自带，无需额外运行时 |
| .NET 8 | `DshStarter-net8.exe` | .NET 8 Desktop Runtime（x64），依赖运行时的单文件程序 |

无需安装，将可执行文件放在任意目录后直接运行即可。

## 从源码构建

前置条件：

- .NET SDK 8.0（可构建 `net8.0-windows`；具备 .NET Framework 4.8 目标包时可同时构建 `net48`）。
- Windows 与 PowerShell。
- 不依赖任何第三方 NuGet 包。

构建两个目标框架：

```powershell
dotnet build src\DshStarter\DshStarter.csproj -c Release
```

构建并发布两个小体积可执行文件：

```powershell
.\build.ps1
```

也可以只构建单个版本：

```powershell
.\build.ps1 -Variant Framework48
.\build.ps1 -Variant Net8
```

输出位置：

- `dist\framework48\DshStarter.exe`：.NET Framework 4.8 版本（约 170 KB）。
- `dist\net8\DshStarter.exe`：.NET 8 依赖运行时单文件版本（约 330 KB）。

`dist\`、`bin\`、`obj\` 目录已通过 `.gitignore` 忽略。

## 测试

测试项目同时面向 `net48` 与 `net8.0-windows`。请先执行 `dotnet build tests\DshStarter.Checks\DshStarter.Checks.csproj -c Release` 构建测试程序。

### 纯逻辑检查

```powershell
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe
tests\DshStarter.Checks\bin\Release\net48\DshStarter.Checks.exe
```

覆盖语义化版本、版本解析、Node.js 启动策略、参数转义、JSON 序列化、端口规则、命令参数与程序版本号。

### 集成检查

```powershell
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe --integration
tests\DshStarter.Checks\bin\Release\net48\DshStarter.Checks.exe --integration
```

使用临时 `DSH_HOME` 对真实 Node.js、npm、dsh 与 npm 仓库进行测试。要求系统中已安装 Node.js 与 `@deepseek-ai/dsh`，且位于 `PATH` 中。检查内容包括同时启动两个受管理的 Web 服务、单独停止其中一个而另一个保持运行、停止全部服务、捕获令牌访问地址以及停止外部 node 监听进程。

当前集成检查中的版本断言基于开发环境参考版本：Node.js `24.22.3` 与 dsh `0.3.0-rc.1`。

### UI 冒烟检查

```powershell
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe --ui dist\net8\DshStarter.exe
tests\DshStarter.Checks\bin\Release\net8.0-windows\DshStarter.Checks.exe --ui dist\framework48\DshStarter.exe
```

启动真实可执行文件，通过 Win32 消息与鼠标操作驱动 WinForms 界面并保存截图。UI 冒烟测试会在 `3080` 和 `3081` 端口启动真实 dsh Web 服务，因此需要确保这两个端口空闲。测试会临时写入测试设置，并在结束后还原原有的 `%LOCALAPPDATA%\DshStarter\settings.json`。

## 配置与数据位置

- 设置文件：`%LOCALAPPDATA%\DshStarter\settings.json`
  - `WorkDir`：dsh 命令的默认工作目录。
  - `DshPathOverride`：可选的 dsh CLI 路径覆盖。
  - `NodePathOverride`：可选的 Node.js 路径覆盖（`node.exe` 或其所在目录）。
  - `AutoOpenBrowser`：启动 Web 服务后是否自动打开浏览器。
- DSH_HOME：若设置环境变量 `DSH_HOME` 则使用该值，否则为 `%USERPROFILE%\.dsh`。
- Web profile：`%DSH_HOME%\profiles\web`。

## 项目结构

```text
.
├─ src\DshStarter\
│  ├─ Core\             启动器核心逻辑、进程/端口/插件/Web 服务管理与兼容辅助代码
│  ├─ UI\               WinForms 页面、对话框、控件与主题
│  ├─ Program.cs        程序入口
│  ├─ DshStarter.csproj 多目标项目（net48; net8.0-windows）
│  ├─ app.manifest      .NET 8 清单文件
│  └─ app.net48.manifest .NET Framework 4.8 清单文件
├─ tests\DshStarter.Checks\
│  ├─ Program.cs        纯逻辑与集成检查
│  └─ UiSmoke.cs        真实可执行文件 UI 冒烟检查
├─ build.ps1            构建与发布脚本
├─ dsh.cmd              批处理启动脚本（支持 latest / next / alpha 检查与安装等）
└─ .gitignore
```

## 说明

- 仓库中的 `dsh.cmd` 为可独立运行的批处理启动面板，支持检查与安装 `latest`、`next`、`alpha` 版本，以及通过 `npm view @deepseek-ai/dsh versions` 查询所有可用版本。
- 安装、更新或卸载 dsh 与插件会改变全局 npm 环境，操作前都会弹出确认对话框。
- Web 服务日志可能包含带登录令牌的访问地址，请勿公开分享日志内容。
- API 密钥与自定义 API 地址从环境变量读取，不会写入设置文件。

## 免责声明

DshStarter 为非官方第三方启动器，与 DeepSeek 无关联，也未获其认可或赞助。DeepSeek 与 DeepSeek Harness 为其各自权利人的商标。

## 许可证

本项目基于 [MIT 许可证](LICENSE) 发布。Copyright (c) 2026 KanbaraFu。

## 更新日志

- `v0.1.0`：
  - “安装与环境”页将“检查最新版本”改为“检查 latest 版本”“检查 next 版本”“检查 alpha 版本”三个按钮，分别查询对应 npm dist-tag，并显示各自版本及与当前已安装版本的比较。
  - “安装最新版”改为“安装 latest 版本”“安装 next 版本”“安装 alpha 版本”三个按钮，分别执行 `npm install -g @deepseek-ai/dsh@latest`、`@next`、`@alpha`。
  - 新增“检查所有可用版本”按钮，执行 `npm view @deepseek-ai/dsh versions` 并展示完整版本列表。
  - 新增 npm registry dist-tag 查询与缓存支持，清理缓存时同步清除 dsh 各标签版本缓存。
  - `dsh.cmd` 同步新增 latest / next / alpha 版本检查与安装、检查所有可用版本，并更新帮助信息、缓存清理与安装菜单说明。
  - 版本号升级至 `v0.1.0`。
- `v0.0.1`：首个发行版本。
