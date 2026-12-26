@echo off
setlocal EnableExtensions EnableDelayedExpansion

rem ==============================================================
rem  查找真实的 dsh CLI（跳过本脚本自身，避免递归调用）
rem ==============================================================
set "REAL_DSH="
call :find_real_dsh

rem ==============================================================
rem  带参数调用：原样透传给真实 dsh，例如 dsh web / dsh --version
rem ==============================================================
if "%~1"=="" goto :interactive
if not defined REAL_DSH (
    echo.
    echo [错误] 未找到真正的 dsh 命令（@deepseek-ai/dsh）。
    echo        可运行 dsh 打开面板后选择 [10] 安装。
    echo.
    exit /b 1
)
goto :passthrough

:interactive
title DeepSeek Harness 启动面板
call :detect_admin

rem ==================== 可按需修改的默认设置 ====================
set "DSH_HOME_FROM_ENV="
if defined DSH_HOME set "DSH_HOME_FROM_ENV=1"
if not defined DSH_HOME set "DSH_HOME=%USERPROFILE%\.dsh"
set "DSH_PROFILE=web"
rem 默认 Web 端口（与 dsh-web-app 内置默认值 3080 一致，如自定义过启动端口可在此调整）
set "WEB_PORT=3080"
set "DEFAULT_WORKDIR=%USERPROFILE%\Documents\deepseek-harness\default-workspace"
if not exist "%DEFAULT_WORKDIR%\" if exist "%USERPROFILE%\Documents\deepseek-harness\" set "DEFAULT_WORKDIR=%USERPROFILE%\Documents\deepseek-harness"
if not exist "%DEFAULT_WORKDIR%\" set "DEFAULT_WORKDIR=%USERPROFILE%"
set "WORKDIR=%DEFAULT_WORKDIR%"
rem ==============================================================

if exist "%WORKDIR%\" cd /d "%WORKDIR%"

if defined REAL_DSH (
    set "DSH_VER=未知"
    for /f "delims=" %%v in ('call "%REAL_DSH%" --version 2^>nul') do set "DSH_VER=%%v"
) else (
    set "DSH_VER=未安装"
)

goto :menu

rem ==============================================================
rem                        参数透传模式
rem ==============================================================
:passthrough
"%REAL_DSH%" %*
exit /b %ERRORLEVEL%

rem ==============================================================
rem                          主面板
rem ==============================================================
:menu
cls
echo ============================================================
echo              DeepSeek Harness 启动面板  ^(dsh^)
echo ============================================================
if defined IS_ADMIN (
    echo   [权限检测] 当前程序拥有管理员权限，所有功能均可使用。
) else (
    echo   [权限检测] 当前程序没有管理员权限，部分功能可能会受到影响，
    echo              建议以管理员身份运行此程序。
)
echo   版本    : %DSH_VER%
if defined DEEPSEEK_BASE_URL (echo   API 地址: %DEEPSEEK_BASE_URL%) else (echo   API 地址: 未设置 DEEPSEEK_BASE_URL)
if defined DEEPSEEK_API_KEY (echo   密钥    : 已配置) else (echo   密钥    : 未配置 DEEPSEEK_API_KEY)
echo   数据目录: %DSH_HOME%
echo   工作目录: %WORKDIR%
echo ============================================================
echo.
echo   [1] 启动 Web 界面（新窗口运行）
echo   [2] 启动 Web 界面（指定端口）
echo   [3] 关闭 Web 界面（默认端口 / 指定端口 / 查询占用端口）
echo   [4] 无界面执行任务（headless）
echo   [5] 插件管理（profile: %DSH_PROFILE%）
echo   [6] 查看组合配置（dump-config）
echo   [7] 环境自检
echo   [8] 配置与数据目录
echo   [9] 切换启动工作目录
echo   [10] 安装 / 更新 dsh（latest / next / alpha / 指定版本）
echo   [A] 卸载 dsh
echo   [B] 命令行模式（先选目录，输入 exit 返回）
echo   [C] 清除内存缓存（插件列表 / 版本 / 环境 / dsh 各标签版本）
echo   [0] 退出
echo.
echo   ------------------------------------------------------------
echo   也可直接输入 dsh 命令，例如:
echo     dsh web          dsh web --port 8080       dsh --version
echo     dsh headless "任务内容"                      dsh --help
echo   输入 b 选择目录后进入命令行模式，c 清除内存缓存，help 查看帮助，0 退出。
echo   ------------------------------------------------------------
echo.
set "LINE="
set /p "LINE=dsh> "
if not defined LINE goto :menu

if /i "!LINE!"=="0" goto :quit
if /i "!LINE!"=="1" goto :launch_web
if /i "!LINE!"=="2" goto :launch_web_port
if /i "!LINE!"=="3" goto :web_close_menu
if /i "!LINE!"=="4" goto :launch_headless
if /i "!LINE!"=="5" goto :plugins
if /i "!LINE!"=="6" goto :dump_config
if /i "!LINE!"=="7" goto :check_env
if /i "!LINE!"=="8" goto :data_menu
if /i "!LINE!"=="9" goto :swap_workdir
if /i "!LINE!"=="10" goto :install_menu
if /i "!LINE!"=="a" goto :uninstall_dsh
if /i "!LINE!"=="b" goto :cmd_dir_menu
if /i "!LINE!"=="c" goto :clear_cache
if /i "!LINE!"=="install" goto :install_menu
if /i "!LINE!"=="uninstall" goto :uninstall_dsh

if /i "!LINE!"=="q" goto :quit
if /i "!LINE!"=="exit" goto :quit
if /i "!LINE!"=="quit" goto :quit
if /i "!LINE!"=="help" goto :help
if /i "!LINE!"=="?" goto :help
if /i "!LINE!"=="env" goto :check_env
if /i "!LINE!"=="version" goto :show_version
if /i "!LINE!"=="cls" goto :menu
if /i "!LINE!"=="dsh" goto :help_dsh

call :run_line
goto :menu

rem ==============================================================
rem                    执行用户直接输入的整行命令
rem ==============================================================
:run_line
set "TMPCMD=%TEMP%\dsh_repl_%RANDOM%_%RANDOM%.cmd"
>"!TMPCMD!" echo @echo off
>>"!TMPCMD!" echo(!LINE!
call "!TMPCMD!"
set "RC=!ERRORLEVEL!"
del "!TMPCMD!" >nul 2>nul
if not "!RC!"=="0" echo [提示] 命令退出码: !RC!
call :pause_any
goto :eof

rem ==============================================================
rem                       1. 启动 Web 界面
rem ==============================================================
:launch_web
call :need_real
if errorlevel 1 goto :menu
cls
if not exist "%WORKDIR%\" (
    echo [错误] 工作目录不存在: %WORKDIR%
    echo        请先通过选项 [8] 重新选择工作目录。
    call :pause_any
    goto :menu
)
echo 正在新窗口中启动 DeepSeek Harness Web 界面...
echo 工作目录: %WORKDIR%
echo.
echo 提示: 浏览器会自动打开；关闭新窗口或按 Ctrl+C 可停止服务。
start "DeepSeek Harness Web" /d "%WORKDIR%" cmd /k call "%REAL_DSH%" %DSH_PROFILE%
echo.
echo 已发出启动指令。当前面板保持可用。
call :pause_any
goto :menu

rem ==============================================================
rem                   2. 启动 Web 界面（指定端口）
rem ==============================================================
:launch_web_port
call :need_real
if errorlevel 1 goto :menu
cls
if not exist "%WORKDIR%\" (
    echo [错误] 工作目录不存在: %WORKDIR%
    echo        请先通过选项 [8] 重新选择工作目录。
    call :pause_any
    goto :menu
)
echo 工作目录: %WORKDIR%
echo.
set "PORT="
set /p "PORT=请输入端口号 1-65535（留空取消）: "
if not defined PORT goto :menu
echo(!PORT!| findstr /r /c:"^[0-9][0-9]*$" >nul
if errorlevel 1 (
    echo [错误] 端口必须是纯数字。
    call :pause_any
    goto :launch_web_port
)
if %PORT% LSS 1 (
    echo [错误] 端口超出范围。
    call :pause_any
    goto :launch_web_port
)
if %PORT% GTR 65535 (
    echo [错误] 端口超出范围。
    call :pause_any
    goto :launch_web_port
)
echo.
echo 正在新窗口中启动 Web 界面，端口: %PORT%
start "DeepSeek Harness Web :%PORT%" /d "%WORKDIR%" cmd /k call "%REAL_DSH%" %DSH_PROFILE% --port %PORT%
echo.
echo 已发出启动指令。当前面板保持可用。
call :pause_any
goto :menu

rem ==============================================================
rem                     3. 关闭 Web 界面
rem ==============================================================
:web_close_menu
cls
echo ============================================================
echo    关闭 Web 界面  ^(profile: %DSH_PROFILE%^)
echo ============================================================
echo   默认端口: %WEB_PORT%
echo.
echo   [1] 关闭默认端口上的 Web 界面（%WEB_PORT%）
echo   [2] 关闭指定端口上的 Web 界面
echo   [3] 查询 Web 界面已占用的端口
echo   [0] 返回主面板（直接回车亦可）
echo.
set "WCHOICE="
set /p "WCHOICE=请选择（直接回车返回主面板）: "
if not defined WCHOICE goto :menu
set "WCHOICE=%WCHOICE:"=%"
if "!WCHOICE!"=="0" goto :menu
if "!WCHOICE!"=="1" goto :web_close_default
if "!WCHOICE!"=="2" goto :web_close_specify
if "!WCHOICE!"=="3" goto :web_query_ports
echo.
echo [提示] 无效的选项: !WCHOICE!
call :pause_any
goto :web_close_menu

:web_close_default
set "CLOSE_PORT=%WEB_PORT%"
set "CLOSE_SRC=默认端口"
goto :web_close_by_port

:web_close_specify
cls
echo ============================================================
echo   关闭指定端口上的 Web 界面
echo ============================================================
echo   默认端口为 %WEB_PORT%，也可输入启动时 --port 指定的端口。
echo.
set "CPORT="
set /p "CPORT=请输入要关闭的 Web 界面端口（1-65535，留空取消）: "
if not defined CPORT goto :web_close_menu
set "CPORT=%CPORT:"=%"
set "CPORT=!CPORT: =!"
if not defined CPORT goto :web_close_menu
set "CPORT_BAD="
for /f "delims=0123456789" %%x in ("!CPORT!") do set "CPORT_BAD=1"
if defined CPORT_BAD (
    echo.
    echo [错误] 端口必须是纯数字。
    call :pause_any
    goto :web_close_specify
)
set "CPORT_NUM=0"
set /a CPORT_NUM=!CPORT! 2>nul
if !CPORT_NUM! LSS 1 (
    echo.
    echo [错误] 端口超出范围（1-65535）。
    call :pause_any
    goto :web_close_specify
)
if !CPORT_NUM! GTR 65535 (
    echo.
    echo [错误] 端口超出范围（1-65535）。
    call :pause_any
    goto :web_close_specify
)
set "CLOSE_PORT=!CPORT_NUM!"
set "CLOSE_SRC=指定端口"
goto :web_close_by_port

:web_close_by_port
cls
echo ============================================================
echo   关闭 Web 界面（!CLOSE_SRC!: !CLOSE_PORT!）
echo ============================================================
call :web_collect_port !CLOSE_PORT!
if !WEB_PID_COUNT! EQU 0 (
    echo.
    echo   [提示] 端口 !CLOSE_PORT! 当前没有监听进程，Web 界面可能未在运行。
    echo          可返回上一级选择 [3] 查询 Web 界面已占用的端口。
    call :pause_any
    goto :web_close_menu
)
echo.
echo   端口 !CLOSE_PORT! 上的监听进程:
for %%P in (!WEB_PIDS!) do (
    echo     PID: %%P    进程: !WIMG[%%P]!
)
set "HAS_NONNODE="
for %%P in (!WEB_PIDS!) do (
    if /i not "!WIMG[%%P]!"=="node.exe" set "HAS_NONNODE=1"
)
if defined HAS_NONNODE (
    echo.
    echo   [提示] 该端口并非由 node.exe（dsh Web 界面）监听，为安全起见不执行关闭。
    echo          如确认需要结束该进程，请使用任务管理器手动处理。
    call :pause_any
    goto :web_close_menu
)
echo.
echo   即将结束上述 node.exe 进程，Web 界面将无法继续访问。
echo   提示: 如由本面板启动，原命令行窗口可能仍会保留，可在确认后手动关闭。
echo.
set "YN1="
set /p "YN1=确认关闭端口 !CLOSE_PORT! 上的 Web 界面? (Y/N): "
if /i not "!YN1!"=="Y" (
    echo.
    echo [已取消] 未做任何更改。
    call :pause_any
    goto :web_close_menu
)
set "YN2="
set /p "YN2=二次确认: 关闭后正在使用该界面的页面与任务会被中断，确定继续? (Y/N): "
if /i not "!YN2!"=="Y" (
    echo.
    echo [已取消] 未做任何更改。
    call :pause_any
    goto :web_close_menu
)
echo.
for %%P in (!WEB_PIDS!) do (
    echo   正在结束进程 PID %%P ...
    taskkill /PID %%P /T /F
)
ping -n 2 127.0.0.1 >nul
echo.
call :web_collect_port !CLOSE_PORT!
if !WEB_PID_COUNT! EQU 0 (
    echo   [成功] 已关闭端口 !CLOSE_PORT! 上的 Web 界面。
) else (
    echo   [提示] 已执行结束进程，但端口 !CLOSE_PORT! 仍有监听（PID: !WEB_PIDS!）。
    echo          可稍后重新查询，或使用任务管理器检查。
)
call :pause_any
goto :web_close_menu

:web_query_ports
cls
echo ============================================================
echo   查询 Web 界面已占用的端口（profile: %DSH_PROFILE%）
echo ============================================================
echo   正在扫描 node.exe 的监听端口并识别 Web 界面，请稍候...
echo.
where node >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 node 命令，无法探测端口。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :web_close_menu
)
call :prepare_probe_js
if errorlevel 1 (
    echo [错误] 无法准备端口探测组件，请检查系统 certutil 是否可用。
    call :pause_any
    goto :web_close_menu
)
for /f "delims==" %%v in ('set ISNODEPID[ 2^>nul') do set "%%v="
for /f "tokens=1,2 delims=," %%A in ('tasklist /FI "IMAGENAME eq node.exe" /FO CSV /NH 2^>nul') do (
    if /i "%%~A"=="node.exe" set "ISNODEPID[%%~B]=1"
)
for /f "delims==" %%v in ('set PORTSEEN[ 2^>nul') do set "%%v="
for /f "delims==" %%v in ('set PORT_PID[ 2^>nul') do set "%%v="
set "PROBE_LIST="
for /f "tokens=2,4,5" %%A in ('netstat -ano ^| findstr /i "LISTENING"') do (
    set "LA=%%A"
    set "LPID=%%C"
    if defined ISNODEPID[!LPID!] (
        set "LATMP=!LA::= !"
        for %%q in (!LATMP!) do set "LPORT=%%q"
        if not defined PORTSEEN[!LPORT!] (
            set "PORTSEEN[!LPORT!]=1"
            set "PORT_PID[!LPORT!]=!LPID!"
            set "PROBE_LIST=!PROBE_LIST!!LPORT!,"
        )
    )
)
if not defined PROBE_LIST (
    echo   未发现由 node.exe 监听的端口，未检测到运行中的 Web 界面。
    call :cleanup_probe_js
    call :pause_any
    goto :web_close_menu
)
set "PROBE_LIST=!PROBE_LIST:~0,-1!"
set "DSH_PROBE_PORTS=!PROBE_LIST!"
set "WEBFOUND=0"
echo   Web 界面端口列表:
echo   ------------------------------------------------------------
for /f "tokens=1,2 delims=|" %%A in ('node "%PROBE_JS%" 2^>nul') do (
    if "%%A"=="WEB" (
        set /a WEBFOUND+=1
        set "FPID=!PORT_PID[%%B]!"
        if "%%B"=="%WEB_PORT%" (
            echo   端口 %%B    PID !FPID!    [默认端口]
        ) else (
            echo   端口 %%B    PID !FPID!
        )
    )
)
echo   ------------------------------------------------------------
if !WEBFOUND! EQU 0 (
    echo   未检测到正在运行的 Web 界面。
    echo   提示: 仅识别监听端口返回 HTML 页面的 node.exe 进程（dsh Web 界面）。
    echo         若刚启动，请稍等片刻后重试。
) else (
    echo   共发现 !WEBFOUND! 个 Web 界面端口。可使用本菜单 [1] 或 [2] 关闭对应端口。
)
call :cleanup_probe_js
call :pause_any
goto :web_close_menu

rem ==============================================================
rem                     4. headless 执行任务
rem ==============================================================
:launch_headless
call :need_real
if errorlevel 1 goto :menu
cls
if not exist "%WORKDIR%\" (
    echo [错误] 工作目录不存在: %WORKDIR%
    echo        请先通过选项 [8] 重新选择工作目录。
    call :pause_any
    goto :menu
)
echo 工作目录: %WORKDIR%
echo.
set "TASK="
set /p "TASK=请输入要交给 Harness 的任务（留空取消）: "
if not defined TASK goto :menu
set "TASK=%TASK:"=%"
if not defined TASK goto :menu
echo.
echo 正在执行，请稍候...
echo ------------------------------------------------------------
pushd "%WORKDIR%"
call "%REAL_DSH%" headless "%TASK%"
set "RC=%ERRORLEVEL%"
popd
echo ------------------------------------------------------------
echo.
if not "%RC%"=="0" echo [提示] 执行结束，返回码: %RC%
call :pause_any
goto :menu

rem ==============================================================
rem                        5. 插件管理
rem ==============================================================
:plugins
call :need_real
if errorlevel 1 goto :menu
cls
echo ============================================================
echo    插件管理  ^(profile: %DSH_PROFILE%^)
echo ============================================================
echo   提示: 安装/卸载/更新插件前，请先停止正在运行的 Web 服务。
echo.
echo   [1] 查看已安装插件
echo   [2] 安装插件（add）
echo   [3] 卸载插件（remove）
echo   [4] 更新插件（列出已安装插件，按序号选择）
echo   [5] 查看已安装插件的最新版本
echo   [0] 返回主面板（直接回车亦可）
echo.
set "PCHOICE="
set /p "PCHOICE=请选择（直接回车返回主面板）: "
if not defined PCHOICE goto :menu
if "!PCHOICE!"=="1" goto :plugin_list
if "!PCHOICE!"=="2" goto :plugin_add
if "!PCHOICE!"=="3" goto :plugin_remove
if "!PCHOICE!"=="4" goto :plugin_update
if "!PCHOICE!"=="5" goto :plugin_latest
if "!PCHOICE!"=="0" goto :menu
echo.
echo [提示] 无效的选项: !PCHOICE!
call :pause_any
goto :plugins

:plugin_list
cls
echo 已安装插件列表（profile: %DSH_PROFILE%）:
echo ------------------------------------------------------------
if defined CACHE_PLUG_LIST goto :plugin_list_show_cached
set "PLL_N=0"
set "PL_JSON=%TEMP%\dsh_pluglist_%RANDOM%%RANDOM%.json"
call "%REAL_DSH%" plugin --profile %DSH_PROFILE% list --depth 0 --json > "%PL_JSON%" 2>nul
if exist "%PL_JSON%" (
    for /f "delims=" %%L in ('node -e "const fs=require('fs');const j=JSON.parse(fs.readFileSync(process.argv[1],'utf8'))[0]||{};for(const s of ['dependencies','devDependencies','optionalDependencies']){const d=j[s]||{};for(const k of Object.keys(d))console.log(k+'@'+(d[k]&&d[k].version))}" "%PL_JSON%" 2^>nul') do (
        set /a PLL_N+=1
        set "PLL[!PLL_N!]=%%L"
    )
    del /q "%PL_JSON%" >nul 2>nul
)
if !PLL_N! GTR 0 (
    set "CACHE_PLUG_LIST=1"
) else (
    echo   （未查询到已安装插件，或命令执行失败）
)
goto :plugin_list_echo

:plugin_list_show_cached
echo   [缓存] 使用内存缓存中的列表，跳过重复查询（主面板按 C 可清除）
:plugin_list_echo
for /l %%i in (1,1,!PLL_N!) do echo   !PLL[%%i]!
echo ------------------------------------------------------------
call :pause_any
goto :plugins

:plugin_add
cls
echo 安装插件到 profile: %DSH_PROFILE%
echo 可填包名或包名@版本号，例如: dsh-interview 或 pkg@1.2.3
echo.
set "PKG="
set /p "PKG=请输入要安装的插件包名（留空取消）: "
if not defined PKG goto :plugins
set "PKG=%PKG:"=%"
if not defined PKG goto :plugins
echo.
echo 即将执行: dsh plugin --profile %DSH_PROFILE% add %PKG%
echo.
call "%REAL_DSH%" plugin --profile %DSH_PROFILE% add %PKG%
echo.
echo [完成] 插件命令已结束，返回码: %ERRORLEVEL%
call :invalidate_plugin_cache
call :pause_any
goto :plugins

:plugin_remove
cls
echo 卸载 profile %DSH_PROFILE% 中的插件
echo 提示: 可先回上一级选 [1] 查看已安装列表。
echo.
set "PKG="
set /p "PKG=请输入要卸载的插件包名（留空取消）: "
if not defined PKG goto :plugins
set "PKG=%PKG:"=%"
if not defined PKG goto :plugins
echo.
echo 即将执行: dsh plugin --profile %DSH_PROFILE% remove %PKG%
echo.
call "%REAL_DSH%" plugin --profile %DSH_PROFILE% remove %PKG%
echo.
echo [完成] 插件命令已结束，返回码: %ERRORLEVEL%
call :invalidate_plugin_cache
call :pause_any
goto :plugins

:plugin_update
cls
echo ============================================================
echo   更新插件 - 列出已安装插件（profile: %DSH_PROFILE%）
echo ============================================================
if defined CACHE_PLUG_VERS (
    echo   [缓存] 使用内存缓存中的版本信息，跳过重复查询（主面板按 C 可清除）
    echo.
    goto :plugin_update_list
)
echo   正在查询已安装插件的当前版本与最新版本，请稍候...
echo.
where node >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 node 命令，无法查询插件版本。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :plugins
)
call :prepare_latest_js
if errorlevel 1 (
    echo [错误] 无法准备查询组件，请检查系统 certutil 是否可用。
    call :pause_any
    goto :plugins
)
set "COUNT=0"
set "COUNT_NEW=0"
set "COUNT_SAME=0"
set "COUNT_ERR=0"
set "QERR="
for /f "tokens=1-7 delims=|" %%A in ('node "%LATEST_JS%" 2^>nul') do (
    if "%%A"=="E" (
        if "%%B"=="EMPTY" set "QERR=EMPTY"
        if "%%B"=="NO_PACKAGE_JSON" set "QERR=NOPKG"
    ) else (
        set "TN=%%A"
        set "TC=%%B"
        set "TL=%%C"
        set "TS=%%D"
        set "TNP=%%E"
        set "TCP=%%F"
        set "TLP=%%G"
        set "TN=!TN: =!"
        set "TC=!TC: =!"
        set "TL=!TL: =!"
        set "TS=!TS: =!"
        set /a COUNT+=1
        set "PL_NAME[!COUNT!]=!TN!"
        set "PL_CUR[!COUNT!]=!TC!"
        set "PL_LAT[!COUNT!]=!TL!"
        set "PL_ST[!COUNT!]=!TS!"
        set "PL_PN[!COUNT!]=!TNP!"
        set "PL_PC[!COUNT!]=!TCP!"
        set "PL_PL[!COUNT!]=!TLP!"
        if "!TS!"=="SAME" set /a COUNT_SAME+=1
        if "!TS!"=="NEW" set /a COUNT_NEW+=1
        if "!TS!"=="ERR" set /a COUNT_ERR+=1
    )
)
if "!QERR!"=="EMPTY" (
    echo [提示] 该 profile 当前没有已安装的插件。
    call :cleanup_latest_js
    call :pause_any
    goto :plugins
)
if "!QERR!"=="NOPKG" (
    echo [错误] 找不到该 profile 的 package.json 配置文件。
    call :cleanup_latest_js
    call :pause_any
    goto :plugins
)
if !COUNT! EQU 0 (
    echo [错误] 查询失败，未获得任何插件的版本信息。
    echo        请检查网络连接或稍后重试。
    call :cleanup_latest_js
    call :pause_any
    goto :plugins
)
set "CACHE_PLUG_VERS=1"

:plugin_update_list
call :plugin_show_list
echo.

:plugin_update_pick
echo   输入插件序号选择要更新的插件（1-!COUNT!），r=重新查询，a=更新全部，0 或直接回车=返回:
set "SEL="
set /p "SEL=请选择（直接回车返回）: "
if not defined SEL goto :plugin_update_back
set "SEL=%SEL:"=%"
if not defined SEL goto :plugin_update_back
if "!SEL!"=="0" goto :plugin_update_back
if /i "!SEL!"=="r" (
    call :cleanup_latest_js
    call :invalidate_plugin_cache
    goto :plugin_update
)
if /i "!SEL!"=="a" (
    call :cleanup_latest_js
    goto :plugin_update_all
)
set "SEL_BAD="
for /f "delims=0123456789" %%x in ("!SEL!") do set "SEL_BAD=1"
if defined SEL_BAD (
    echo [提示] 请输入有效的插件序号（1-!COUNT!）。
    goto :plugin_update_pick
)
set "SEL_NUM=0"
set /a SEL_NUM=!SEL! 2>nul
if !SEL_NUM! LSS 1 (
    echo [提示] 请输入有效的插件序号（1-!COUNT!）。
    goto :plugin_update_pick
)
if !SEL_NUM! GTR !COUNT! (
    echo [提示] 序号超出范围，请输入 1-!COUNT! 之间的数字。
    goto :plugin_update_pick
)
set "SEL=!SEL_NUM!"

:plugin_update_action
call set "SEL_NAME=%%PL_NAME[!SEL!]%%"
call set "SEL_CUR=%%PL_CUR[!SEL!]%%"
call set "SEL_LAT=%%PL_LAT[!SEL!]%%"
call set "SEL_ST=%%PL_ST[!SEL!]%%"
cls
echo ============================================================
echo   更新插件: !SEL_NAME!
echo ============================================================
echo   当前版本 : !SEL_CUR!
if "!SEL_ST!"=="ERR" (
    echo   最新版本 : 查询失败
) else (
    echo   最新版本 : !SEL_LAT!
)
if "!SEL_ST!"=="SAME" echo   [提示] 当前版本已是最新版本，如需更换版本请选 [2]。
echo.
echo   [1] 更新到最新版本
echo   [2] 更新到指定版本
echo   [0] 返回插件列表（直接回车亦可）
echo.
set "ACHOICE="
set /p "ACHOICE=请选择（直接回车返回插件列表）: "
if not defined ACHOICE goto :plugin_update_list
set "ACHOICE=%ACHOICE:"=%"
if "!ACHOICE!"=="0" goto :plugin_update_list
if "!ACHOICE!"=="1" goto :plugin_update_latest
if "!ACHOICE!"=="2" goto :plugin_update_version
echo.
echo [提示] 无效的选项: !ACHOICE!
call :pause_any
goto :plugin_update_action

:plugin_update_latest
cls
echo ============================================================
echo   更新插件到最新版本
echo ============================================================
echo   插件名称 : !SEL_NAME!
echo   当前版本 : !SEL_CUR!
if "!SEL_ST!"=="SAME" (
    echo.
    echo [提示] 该插件已是最新版本 !SEL_CUR!，无需更新。
    echo        如需更换版本，可返回上一步选择 [2] 更新到指定版本。
    call :pause_any
    goto :plugin_update_action
)
if "!SEL_ST!"=="ERR" (
    echo   最新版本 : 查询失败（将由 pnpm 按 latest 标签解析）
) else (
    echo   最新版本 : !SEL_LAT!
)
echo.
echo   即将执行:
echo     dsh plugin --profile %DSH_PROFILE% update !SEL_NAME! --latest
echo.
set "YN="
set /p "YN=确认更新到最新版本? (Y/N): "
if /i not "!YN!"=="Y" (
    echo.
    echo [已取消] 未做任何更改。
    call :pause_any
    goto :plugin_update_action
)
echo.
call "%REAL_DSH%" plugin --profile %DSH_PROFILE% update "!SEL_NAME!" --latest
set "UP_RC=!ERRORLEVEL!"
echo.
if not "!UP_RC!"=="0" (
    echo [失败] 更新命令已结束，返回码: !UP_RC!，请检查上方输出。
    call :pause_any
    goto :plugin_update
)
echo [完成] 更新命令已执行，正在确认更新后的版本...
set "DSH_QUERY_PKG=!SEL_NAME!"
call :query_plugin_versions
set "DSH_QUERY_PKG="
echo.
if "!QF!"=="FOUND" (
    echo   更新前版本 : !SEL_CUR!
    echo   目标版本   : !SEL_LAT!
    echo   更新后版本 : !QCUR!
    if "!QST!"=="SAME" echo   [成功] 已更新到最新版本 !QCUR!。
    if "!QST!"=="NEW" echo   [提示] 当前安装版本仍低于最新版本 !QLAT!，可稍后重试或检查上方输出。
    if "!QST!"=="ERR" echo   [提示] 最新版本查询失败，本地当前安装版本为 !QCUR!。
) else (
    echo   [提示] 无法回读更新后的版本，将重新查询插件列表确认。
)
call :cleanup_latest_js
call :invalidate_plugin_cache
call :pause_any
goto :plugin_update

:plugin_update_version
cls
echo ============================================================
echo   更新插件到指定版本
echo ============================================================
echo   插件名称 : !SEL_NAME!
echo   当前版本 : !SEL_CUR!
echo.
echo   版本号要求: 形如 主版本.次版本.补丁版本，例如 0.4.23
echo   也可带预发布/构建标记，例如 0.4.23-rc.1、1.0.0+build.1
echo   可直接粘贴 v0.4.23，输入 0 或留空返回上一步。
echo.
set "VER="
set /p "VER=请输入要更新到的版本号（例如 0.4.23）: "
if not defined VER goto :plugin_update_action
set "VER=%VER:"=%"
set "VER=!VER: =!"
if not defined VER goto :plugin_update_action
if "!VER!"=="0" goto :plugin_update_action
if /i "!VER:~0,1!"=="v" set "VER=!VER:~1!"
if not defined VER goto :plugin_update_version
set "DSH_CHECK_VER=!VER!"
set "BADFMT=1"
node -e "process.exit(/^(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$/.test(process.env.DSH_CHECK_VER)?0:1)" >nul 2>nul && set "BADFMT="
set "DSH_CHECK_VER="
if defined BADFMT (
    echo.
    echo [错误] 版本号格式不合法: !VER!
    echo        请遵守 主版本.次版本.补丁版本 的格式，例如 0.4.23
    echo        可带预发布标记（如 0.4.23-rc.1）或构建标记（如 1.0.0+build.1）。
    call :pause_any
    goto :plugin_update_version
)
echo.
if /i "!VER!"=="!SEL_CUR!" echo   [提示] 输入版本与当前版本相同，继续执行不会改变已安装版本。
echo   即将执行:
echo     dsh plugin --profile %DSH_PROFILE% update !SEL_NAME!@!VER!
echo.
set "YN="
set /p "YN=确认更新到指定版本 !VER!? (Y/N): "
if /i not "!YN!"=="Y" (
    echo.
    echo [已取消] 未做任何更改。
    call :pause_any
    goto :plugin_update_action
)
echo.
call "%REAL_DSH%" plugin --profile %DSH_PROFILE% update "!SEL_NAME!@!VER!"
set "UP_RC=!ERRORLEVEL!"
echo.
if not "!UP_RC!"=="0" (
    echo [失败] 更新命令已结束，返回码: !UP_RC!，请检查上方输出。
    call :pause_any
    goto :plugin_update
)
echo [完成] 更新命令已执行，正在确认更新后的版本...
set "DSH_QUERY_PKG=!SEL_NAME!"
call :query_plugin_versions
set "DSH_QUERY_PKG="
echo.
if "!QF!"=="FOUND" (
    echo   更新前版本 : !SEL_CUR!
    echo   目标版本   : !VER!
    echo   更新后版本 : !QCUR!
    if "!QCUR!"=="!VER!" (
        echo   [成功] 已更新到指定版本 !VER!。
    ) else (
        echo   [提示] 更新后版本与目标版本不一致，请检查上方命令输出。
    )
) else (
    echo   [提示] 无法回读更新后的版本，将重新查询插件列表确认。
)
call :cleanup_latest_js
call :invalidate_plugin_cache
call :pause_any
goto :plugin_update

:plugin_update_all
cls
echo ============================================================
echo   更新 profile %DSH_PROFILE% 中的全部插件依赖
echo ============================================================
echo   即将执行:
echo     dsh plugin --profile %DSH_PROFILE% update
echo.
set "YN="
set /p "YN=确认更新全部插件? (Y/N): "
if /i not "!YN!"=="Y" (
    echo.
    echo [已取消] 未做任何更改。
    call :pause_any
    goto :plugin_update
)
echo.
call "%REAL_DSH%" plugin --profile %DSH_PROFILE% update
echo.
echo [完成] 插件命令已结束，返回码: %ERRORLEVEL%
call :invalidate_plugin_cache
call :pause_any
goto :plugin_update

:plugin_update_back
call :cleanup_latest_js
goto :plugins

rem ==============================================================
rem      5. 查看已安装插件的最新版本（独立于已安装插件列表）
rem ==============================================================
:plugin_latest
cls
echo ============================================================
echo   已安装插件的最新版本（profile: %DSH_PROFILE%）
echo ============================================================
echo   数据来源: npm registry 的 latest 标签
if defined CACHE_PLUG_VERS (
    set "PL_FROM_CACHE=1"
    goto :plugin_latest_show
)
set "PL_FROM_CACHE="
echo   正在查询全部已安装插件，请稍候（最长约 15 秒）...
echo.
where node >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 node 命令，无法查询最新版本。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :plugins
)
call :prepare_latest_js
if errorlevel 1 (
    echo [错误] 无法准备查询组件，请检查系统 certutil 是否可用。
    call :pause_any
    goto :plugins
)
set "COUNT=0"
set "COUNT_NEW=0"
set "COUNT_SAME=0"
set "COUNT_ERR=0"
set "QERR="
for /f "tokens=1-7 delims=|" %%A in ('node "%LATEST_JS%" 2^>nul') do (
    if "%%A"=="E" (
        if "%%B"=="EMPTY" set "QERR=EMPTY"
        if "%%B"=="NO_PACKAGE_JSON" set "QERR=NOPKG"
    ) else (
        set "TN=%%A"
        set "TC=%%B"
        set "TL=%%C"
        set "TS=%%D"
        set "TNP=%%E"
        set "TCP=%%F"
        set "TLP=%%G"
        set "TN=!TN: =!"
        set "TC=!TC: =!"
        set "TL=!TL: =!"
        set "TS=!TS: =!"
        set /a COUNT+=1
        set "PL_NAME[!COUNT!]=!TN!"
        set "PL_CUR[!COUNT!]=!TC!"
        set "PL_LAT[!COUNT!]=!TL!"
        set "PL_ST[!COUNT!]=!TS!"
        set "PL_PN[!COUNT!]=!TNP!"
        set "PL_PC[!COUNT!]=!TCP!"
        set "PL_PL[!COUNT!]=!TLP!"
        if "!TS!"=="SAME" set /a COUNT_SAME+=1
        if "!TS!"=="NEW" set /a COUNT_NEW+=1
        if not "!TS!"=="SAME" if not "!TS!"=="NEW" set /a COUNT_ERR+=1
    )
)
call :cleanup_latest_js
echo.
if "!QERR!"=="EMPTY" (
    echo   该 profile 当前没有已安装的插件，无需查询最新版本。
    call :pause_any
    goto :plugins
)
if "!QERR!"=="NOPKG" (
    echo   [错误] 找不到该 profile 的 package.json 配置文件。
    call :pause_any
    goto :plugins
)
if !COUNT! EQU 0 (
    echo   [错误] 查询失败，未获得任何插件的版本信息。
    echo          请检查网络连接或稍后重试。
    call :pause_any
    goto :plugins
)
set "CACHE_PLUG_VERS=1"

:plugin_latest_show
if defined PL_FROM_CACHE echo   [缓存] 使用内存缓存中的版本信息，跳过重复查询（主面板按 C 可清除）
echo.
echo   插件名                      当前版本  最新版本    状态
echo   ------------------------------------------------------------
for /l %%i in (1,1,!COUNT!) do (
    set "PL_STXT=[查询失败]"
    if "!PL_ST[%%i]!"=="SAME" set "PL_STXT=[已是最新]"
    if "!PL_ST[%%i]!"=="NEW" set "PL_STXT=[可更新]"
    set "PL_T1=!PL_PN[%%i]!"
    set "PL_T2=!PL_PC[%%i]!"
    set "PL_T3=!PL_PL[%%i]!"
    set "PL_T1=!PL_T1:#= !"
    set "PL_T2=!PL_T2:#= !"
    set "PL_T3=!PL_T3:#= !"
    echo   !PL_T1!!PL_T2!!PL_T3!!PL_STXT!
)
echo   ------------------------------------------------------------
if !COUNT! GTR 0 (
    echo   共 !COUNT! 个插件：可更新 !COUNT_NEW! 个，已是最新 !COUNT_SAME! 个，查询失败 !COUNT_ERR! 个。
    if !COUNT_NEW! GTR 0 echo   升级提示: 返回插件管理选 [4]，已安装插件会按序号列出，选择对应序号即可更新。
)
call :pause_any
goto :plugins

rem ==============================================================
rem                     6. 查看组合配置
rem ==============================================================
:dump_config
call :need_real
if errorlevel 1 goto :menu
cls
echo 组合配置（仅展示，不会启动服务）:
echo 按空格翻页，按 q 退出阅读，之后回到本面板。
echo.
call "%REAL_DSH%" --profile %DSH_PROFILE% --dump-config | more
echo.
call :pause_any
goto :menu

rem ==============================================================
rem                        7. 环境自检
rem ==============================================================
:check_env
cls
echo ================= DeepSeek Harness 环境自检 =================
echo.
echo [管理员权限]
if defined IS_ADMIN (
    echo   当前程序拥有管理员权限，所有功能均可使用。
) else (
    echo   当前程序没有管理员权限，部分功能可能会受到影响。
    echo   建议以管理员身份运行此程序。
)
echo.
echo [dsh]
if defined REAL_DSH (echo   真实 CLI : %REAL_DSH%) else (echo   真实 CLI : 未安装)
echo   面板脚本 : %~f0
echo   版本     : %DSH_VER%
echo.
echo [Node.js]
where node >nul 2>nul
if errorlevel 1 (
    echo   未找到 node 命令
) else (
    node -v
)
echo.
echo [环境变量]
call :show_api_env
echo.
echo [DSH_HOME 数据目录]
echo   %DSH_HOME%
if exist "%DSH_HOME%\" (echo   状态: 存在) else (echo   状态: 不存在，首次启动时会自动创建)
echo.
echo [已初始化的 profiles]
if exist "%DSH_HOME%\profiles\" (
    dir /b /ad "%DSH_HOME%\profiles"
) else (
    echo   暂无，首次启动时会自动初始化
)
echo.
echo [Web profile 目录]
if exist "%DSH_HOME%\profiles\%DSH_PROFILE%\" (echo   存在) else (echo   尚未初始化，首次启动 Web 界面时自动生成)
echo.
echo [当前工作目录]
echo   %WORKDIR%
if exist "%WORKDIR%\" (echo   状态: 可用) else (echo   状态: [不存在])
echo.
echo ============================================================
call :pause_any
goto :menu

:show_api_env
if defined DEEPSEEK_BASE_URL (echo   DEEPSEEK_BASE_URL = %DEEPSEEK_BASE_URL%) else (echo   DEEPSEEK_BASE_URL = 未设置)
if defined DEEPSEEK_API_KEY (echo   DEEPSEEK_API_KEY  = 已配置) else (echo   DEEPSEEK_API_KEY  = 未配置)
if defined DSH_HOME_FROM_ENV (echo   DSH_HOME          = %DSH_HOME%  [来自环境变量]) else (echo   DSH_HOME          = %DSH_HOME%  [使用默认值])
goto :eof

rem ==============================================================
rem                     8. 配置与数据目录
rem ==============================================================
:data_menu
cls
echo ==================== 配置与数据目录 ====================
echo   DSH 数据目录 : %DSH_HOME%
echo   Profile 目录 : %DSH_HOME%\profiles\%DSH_PROFILE%
echo.
echo   [1] 打开 dsh 数据目录
echo   [2] 编辑 Web profile 用户配置（cordis.patch.yml）
echo   [3] 打开 Web profile 目录
echo   [4] 打开会话记录目录（sessions）
echo   [5] 打开当前工作目录
echo   [6] 打开启动器日志目录（launcher\logs）
echo   [0] 返回主面板（直接回车亦可）
echo.
set "DCHOICE="
set /p "DCHOICE=请选择（直接回车返回主面板）: "
if not defined DCHOICE goto :menu
if "!DCHOICE!"=="1" goto :open_dsh_home
if "!DCHOICE!"=="2" goto :edit_profile_cfg
if "!DCHOICE!"=="3" goto :open_profile_dir
if "!DCHOICE!"=="4" goto :open_sessions_dir
if "!DCHOICE!"=="5" goto :open_workdir
if "!DCHOICE!"=="6" goto :open_logs_dir
if "!DCHOICE!"=="0" goto :menu
echo.
echo [提示] 无效的选项: !DCHOICE!
call :pause_any
goto :data_menu

:open_dsh_home
if exist "%DSH_HOME%\" (
    start "" explorer "%DSH_HOME%"
) else (
    echo [提示] 目录尚不存在: %DSH_HOME%
    call :pause_any
)
goto :data_menu

:edit_profile_cfg
set "CFG_FILE=%DSH_HOME%\profiles\%DSH_PROFILE%\cordis.patch.yml"
if exist "%CFG_FILE%" (
    start "" notepad "%CFG_FILE%"
    goto :data_menu
) else (
    echo [提示] 配置文件尚未生成，请先启动一次 Web 界面。
    echo        预期路径: %CFG_FILE%
    call :pause_any
    goto :data_menu
)

:open_profile_dir
set "PROFILE_DIR=%DSH_HOME%\profiles\%DSH_PROFILE%"
if exist "%PROFILE_DIR%\" (
    start "" explorer "%PROFILE_DIR%"
) else (
    echo [提示] profile 目录尚不存在: %PROFILE_DIR%
    call :pause_any
)
goto :data_menu

:open_sessions_dir
if exist "%DSH_HOME%\sessions\" (
    start "" explorer "%DSH_HOME%\sessions"
) else (
    echo [提示] 会话目录尚不存在: %DSH_HOME%\sessions
    call :pause_any
)
goto :data_menu

:open_workdir
if exist "%WORKDIR%\" (
    start "" explorer "%WORKDIR%"
) else (
    echo [提示] 工作目录不存在: %WORKDIR%
    call :pause_any
)
goto :data_menu

:open_logs_dir
if exist "%DSH_HOME%\launcher\logs\" (
    start "" explorer "%DSH_HOME%\launcher\logs"
) else (
    echo [提示] 日志目录尚不存在: %DSH_HOME%\launcher\logs
    call :pause_any
)
goto :data_menu

rem ==============================================================
rem                     9. 切换启动工作目录
rem ==============================================================
:swap_workdir
cls
echo 当前启动工作目录:
echo   %WORKDIR%
echo.
echo 说明: dsh 会把启动时所在目录作为默认工作区根目录。
echo       可直接把文件夹拖进本窗口后回车。
echo.
set "NEWDIR="
set /p "NEWDIR=请输入新的工作目录（留空取消）: "
if not defined NEWDIR goto :menu
set "NEWDIR=%NEWDIR:"=%"
if not defined NEWDIR goto :menu
if not exist "%NEWDIR%\" (
    echo.
    echo [错误] 目录不存在: %NEWDIR%
    call :pause_any
    goto :swap_workdir
)
for %%I in ("%NEWDIR%") do set "NEWDIR=%%~fI"
set "WORKDIR=%NEWDIR%"
cd /d "%WORKDIR%"
echo.
echo [完成] 启动工作目录已切换为:
echo   %WORKDIR%
call :pause_any
goto :menu

rem ==============================================================
rem                   10. 安装 / 更新 dsh
rem ==============================================================
:install_menu
cls
echo ============================================================
echo                   安装 / 更新 dsh
echo ============================================================
echo.
echo   当前环境:
call :show_node_version
echo   npm 版本  : !NPM_VER_S!
if defined CACHE_ENV_INFO echo   [缓存] 环境信息来自内存缓存（主面板按 C 可清除）
if defined REAL_DSH echo   当前 dsh  : %DSH_VER%
if defined REAL_DSH echo   当前路径  : %REAL_DSH%
if not defined REAL_DSH echo   当前 dsh  : 未安装
echo.
echo   安装包: @deepseek-ai/dsh
echo   提示: 安装或更新前，请先停止正在运行的 dsh / Web 服务。
echo.
echo   [1] 安装 latest 版本（npm install -g @deepseek-ai/dsh@latest）
echo   [2] 安装 next 版本（npm install -g @deepseek-ai/dsh@next）
echo   [3] 安装 alpha 版本（npm install -g @deepseek-ai/dsh@alpha）
echo   [4] 安装指定版本（npm install -g @deepseek-ai/dsh@版本号）
echo   [5] 检查 latest 版本
echo   [6] 检查 next 版本
echo   [7] 检查 alpha 版本
echo   [8] 检查所有可用版本（npm view @deepseek-ai/dsh versions）
echo   [0] 返回主面板（直接回车亦可）
echo.
set "ICHOICE="
set /p "ICHOICE=请选择（直接回车返回主面板）: "
if not defined ICHOICE goto :menu
set "ICHOICE=%ICHOICE:"=%"
if not defined ICHOICE goto :menu
if "!ICHOICE!"=="1" goto :install_latest
if "!ICHOICE!"=="2" goto :install_next
if "!ICHOICE!"=="3" goto :install_alpha
if "!ICHOICE!"=="4" goto :install_version
if "!ICHOICE!"=="5" goto :check_dsh_latest
if "!ICHOICE!"=="6" goto :check_dsh_next
if "!ICHOICE!"=="7" goto :check_dsh_alpha
if "!ICHOICE!"=="8" goto :check_dsh_all_versions
if "!ICHOICE!"=="0" goto :menu
echo.
echo [提示] 无效的选项: !ICHOICE!
call :pause_any
goto :install_menu

:check_dsh_latest
set "CHECK_TAG=latest"
goto :check_dsh_tag

:check_dsh_next
set "CHECK_TAG=next"
goto :check_dsh_tag

:check_dsh_alpha
set "CHECK_TAG=alpha"
goto :check_dsh_tag

:check_dsh_tag
cls
echo ============================================================
echo                   检查 dsh !CHECK_TAG! 版本
echo ============================================================
echo.
echo   当前环境:
call :show_node_version
if defined REAL_DSH echo   当前 dsh  : %DSH_VER%
if defined REAL_DSH echo   当前路径  : %REAL_DSH%
if not defined REAL_DSH echo   当前 dsh  : 未安装
echo   安装包    : @deepseek-ai/dsh
echo.
set "TAG_CACHE_KEY=DSH_TAG_CACHE_%CHECK_TAG%"
set "TAG_VER_KEY=DSH_TAG_VER_%CHECK_TAG%"
call set "TAG_CACHED=%%%TAG_CACHE_KEY%%%"
if defined TAG_CACHED (
    call set "DVER=%%%TAG_VER_KEY%%%"
    echo   [缓存] 使用内存缓存中的查询结果，跳过重复查询（主面板按 C 可清除）。
    echo.
    goto :check_dsh_tag_result
)
where node >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 node 命令，无法查询 !CHECK_TAG! 版本。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :install_menu
)
call :prepare_latest_js
if errorlevel 1 (
    echo [错误] 无法准备查询组件，请检查系统 certutil 是否可用。
    call :pause_any
    goto :install_menu
)
echo   正在向 npm registry 查询 @deepseek-ai/dsh 的 !CHECK_TAG! 版本，请稍候...
set "DSH_QUERY_DSH=1"
set "DSH_QUERY_TAG=!CHECK_TAG!"
set "DVER="
set "DSTAT="
for /f "tokens=1-2 delims=|" %%A in ('node "%LATEST_JS%" 2^>nul') do (
    set "DSTAT=%%A"
    set "DVER=%%B"
)
set "DSH_QUERY_DSH="
set "DSH_QUERY_TAG="
call :cleanup_latest_js
echo.
if not "!DSTAT!"=="DSHOK" (
    echo [错误] 无法从 npm registry 获取 dsh 的 !CHECK_TAG! 版本。
    echo        请检查网络连接或稍后重试。
    call :pause_any
    goto :install_menu
)
call set "DSH_TAG_VER_%CHECK_TAG%=!DVER!"
call set "DSH_TAG_CACHE_%CHECK_TAG%=1"
:check_dsh_tag_result
echo   dsh !CHECK_TAG! 版本 : !DVER!
if not defined REAL_DSH (
    echo.
    echo [提示] 当前尚未安装 dsh，可返回安装菜单选择对应选项安装 !DVER!。
    call :pause_any
    goto :install_menu
)
if /i "!DVER!"=="!DSH_VER!" (
    echo.
    echo [版本相同] 当前版本 !DSH_VER! 与 !CHECK_TAG! 版本相同。
) else (
    echo   当前版本     : !DSH_VER!
    echo.
    set "TAG_MENU=1"
    if /i "!CHECK_TAG!"=="next" set "TAG_MENU=2"
    if /i "!CHECK_TAG!"=="alpha" set "TAG_MENU=3"
    echo [版本不同] 当前版本 !DSH_VER! 与 !CHECK_TAG! 版本 !DVER! 不同。
    echo          可返回选 [!TAG_MENU!] 安装 !CHECK_TAG! 版本，或选 [4] 安装指定版本 !DVER!。
)
set "CHECK_TAG="
set "TAG_CACHE_KEY="
set "TAG_VER_KEY="
set "TAG_CACHED="
set "TAG_MENU="
call :pause_any
goto :install_menu

:check_dsh_all_versions
cls
echo ============================================================
echo                检查 dsh 所有可用版本
echo ============================================================
echo.
echo   当前环境:
call :show_node_version
echo   安装包  : @deepseek-ai/dsh
echo.
where npm >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 npm 命令，无法查询可用版本。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :install_menu
)
echo   正在执行:
echo     npm view @deepseek-ai/dsh versions
echo.
call npm view @deepseek-ai/dsh versions
if errorlevel 1 (
    echo.
    echo [失败] 查询所有可用版本未完成，请检查上方输出与网络连接。
) else (
    echo.
    echo [完成] 以上为 @deepseek-ai/dsh 的所有可用版本。
)
call :pause_any
goto :install_menu

:install_latest
set "INSTALL_TAG=latest"
goto :install_tag

:install_next
set "INSTALL_TAG=next"
goto :install_tag

:install_alpha
set "INSTALL_TAG=alpha"
goto :install_tag

:install_tag
cls
echo ======================== 安装 !INSTALL_TAG! 版本 dsh ========================
echo.
echo   当前环境:
call :show_node_version
echo   当前 dsh  : %DSH_VER%
echo.
echo   即将执行:
echo     npm install -g @deepseek-ai/dsh@!INSTALL_TAG!
echo.
where npm >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 npm 命令，无法安装。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :install_menu
)
set "YN="
set /p "YN=确认安装? (Y/N): "
if /i not "!YN!"=="Y" goto :install_menu
echo.
call npm install -g @deepseek-ai/dsh@!INSTALL_TAG!
if errorlevel 1 (
    echo.
    echo [失败] 安装未完成，请检查上方输出。
) else (
    call :refresh_after_change
    echo.
    echo [完成] 当前 dsh 版本: !DSH_VER!
    echo        真实 CLI 路径: !REAL_DSH!
)
set "INSTALL_TAG="
call :pause_any
goto :install_menu

:install_version
cls
echo ======================= 安装指定版本 dsh =======================
echo.
echo   当前环境:
call :show_node_version
echo   当前 dsh  : %DSH_VER%
echo.
echo   格式: 主版本.次版本.补丁版本，可带预发布/构建标记
echo   示例: 0.3.0-rc.1    0.2.3-alpha.4    1.0.0+build.1
echo   也可以直接粘贴: @deepseek-ai/dsh@版本号（可带前缀 v）
echo.
set "VER="
set /p "VER=请输入要安装的版本号（留空取消）: "
if not defined VER goto :install_menu
set "VER=%VER:"=%"
set "VER=!VER:@deepseek-ai/dsh@=!"
if not defined VER goto :install_menu
if /i "!VER:~0,1!"=="v" set "VER=!VER:~1!"
if not defined VER goto :install_menu
where node >nul 2>nul
if errorlevel 1 (
    echo.
    echo [错误] 未找到 node 命令，无法校验版本号。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :install_version
)
set "DSH_CHECK_VER=!VER!"
set "BADFMT=1"
node -e "process.exit(/^(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$/.test(process.env.DSH_CHECK_VER)?0:1)" >nul 2>nul && set "BADFMT="
set "DSH_CHECK_VER="
if defined BADFMT (
    echo.
    echo [错误] 版本号格式不合法: !VER!
    echo        正确格式为 主版本.次版本.补丁版本，例如 0.3.0-rc.1
    echo        可带预发布标记（如 -rc.1）或构建标记（如 +build.1）；
    echo        各段须为字母/数字/点/减号，主/次/补丁版本不能有前导零。
    call :pause_any
    goto :install_version
)
echo.
echo   即将执行:
echo     npm install -g @deepseek-ai/dsh@!VER!
echo.
where npm >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 npm 命令，无法安装。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :install_menu
)
set "YN="
set /p "YN=确认安装? (Y/N): "
if /i not "!YN!"=="Y" goto :install_menu
echo.
call npm install -g @deepseek-ai/dsh@!VER!
if errorlevel 1 (
    echo.
    echo [失败] 安装未完成，请检查上方输出。
) else (
    call :refresh_after_change
    echo.
    echo [完成] 当前 dsh 版本: !DSH_VER!
    echo        真实 CLI 路径: !REAL_DSH!
)
call :pause_any
goto :install_menu

rem ==============================================================
rem                      A. 卸载 dsh
rem ==============================================================
:uninstall_dsh
cls
echo ============================================================
echo                        卸载 dsh
echo ============================================================
echo.
echo   当前环境:
call :show_node_version
if defined REAL_DSH echo   当前 dsh  : %DSH_VER%
if defined REAL_DSH echo   真实 CLI  : %REAL_DSH%
if not defined REAL_DSH echo   当前 dsh  : 未安装
echo.
if not defined REAL_DSH (
    echo [提示] 当前未检测到已安装的 dsh，无需卸载。
    call :pause_any
    goto :menu
)
echo   即将执行:
echo     npm uninstall -g @deepseek-ai/dsh
echo.
echo   说明: 仅卸载全局 npm 包，不会删除 %DSH_HOME% 下的配置、会话与工作区，
echo         也不会删除本面板脚本；卸载后随时可通过 [9] 重新安装。
echo         请先停止正在运行的 dsh / Web 服务。
echo.
where npm >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 npm 命令，无法卸载。
    echo        请检查 Node.js 安装与 PATH 配置。
    call :pause_any
    goto :menu
)
set "YN="
set /p "YN=确认卸载 dsh? (Y/N): "
if /i not "!YN!"=="Y" goto :menu
echo.
call npm uninstall -g @deepseek-ai/dsh
if errorlevel 1 (
    echo.
    echo [失败] 卸载未完成，请检查上方输出。
) else (
    call :refresh_after_change
    echo.
    echo [完成] dsh 已卸载，当前状态: !DSH_VER!
    echo        配置与会话数据仍保留在 %DSH_HOME%。
)
call :pause_any
goto :menu

rem ==============================================================
rem                       公共子程序
rem ==============================================================
rem ---- 公共: 生成并清理 npm 最新版本查询脚本 ----
:prepare_latest_js
set "LATEST_TMP=%TEMP%\dsh_latest_%RANDOM%%RANDOM%"
set "LATEST_B64=%LATEST_TMP%.b64"
set "LATEST_JS=%LATEST_TMP%.js"
set "JSB64=Y29uc3QgZnM9cmVxdWlyZSgnZnMnKSxvcz1yZXF1aXJlKCdvcycpLHBhdGg9cmVxdWlyZSgncGF0aCcpOwpsZXQgcmVnPSdodHRwczovL3JlZ2lzdHJ5Lm5wbWpzLm9yZy8nOwp0cnl7Y29uc3QgcmM9ZnMucmVhZEZpbGVTeW5jKHBhdGguam9pbihvcy5ob21lZGlyKCksJy5ucG1yYycpLCd1dGY4Jyk7Y29uc3QgbT1yYy5tYXRjaCgvXltcc10qcmVnaXN0cnlbXHNdKj1bXHNdKihcUyspL20pO2lmKG0pcmVnPW1bMV19Y2F0Y2goZSl7fQppZihyZWcuc2xpY2UoLTEpIT09Jy8nKXJlZys9Jy8nOwphc3luYyBmdW5jdGlvbiBsYXRlc3RPZihuLG1zLHRhZyl7CiBjb25zdCBjdGw9bmV3IEFib3J0Q29udHJvbGxlcigpO2NvbnN0IHRtPXNldFRpbWVvdXQoKCk9PmN0bC5hYm9ydCgpLG1zfHwxNTAwMCk7CiB0cnl7CiAgIGNvbnN0IHI9YXdhaXQgZmV0Y2gocmVnK24rJy8nK2VuY29kZVVSSUNvbXBvbmVudCh0YWd8fCdsYXRlc3QnKSx7c2lnbmFsOmN0bC5zaWduYWx9KTsKICAgaWYoci5vayl7Y29uc3Qgaj1hd2FpdCByLmpzb24oKTtpZihqJiZqLnZlcnNpb24pcmV0dXJuIGoudmVyc2lvbn0KIH1jYXRjaChlKXt9CiBmaW5hbGx5e2NsZWFyVGltZW91dCh0bSl9CiByZXR1cm4gJyc7Cn0KKGFzeW5jKCk9PnsKIGlmKHByb2Nlc3MuZW52LkRTSF9RVUVSWV9EU0g9PT0nMScpewogICBjb25zdCB0YWdSYXc9cHJvY2Vzcy5lbnYuRFNIX1FVRVJZX1RBR3x8J2xhdGVzdCc7CiAgIGlmKCEvXltBLVphLXpdW0EtWmEtejAtOS5fLV0qJC8udGVzdCh0YWdSYXcpKXtjb25zb2xlLmxvZygnRFNIRVJSfCcpO3JldHVybn0KICAgY29uc3Qgdj1hd2FpdCBsYXRlc3RPZignQGRlZXBzZWVrLWFpL2RzaCcsMTUwMDAsdGFnUmF3KTsKICAgaWYodiljb25zb2xlLmxvZygnRFNIT0t8Jyt2KTtlbHNlIGNvbnNvbGUubG9nKCdEU0hFUlJ8Jyk7CiAgIHJldHVybjsKIH0KIGNvbnN0IGhvbWU9cHJvY2Vzcy5lbnYuRFNIX0hPTUV8fHBhdGguam9pbihvcy5ob21lZGlyKCksJy5kc2gnKTsKIGNvbnN0IHByb2Y9cGF0aC5qb2luKGhvbWUsJ3Byb2ZpbGVzJyxwcm9jZXNzLmVudi5EU0hfUFJPRklMRXx8J3dlYicpOwogbGV0IGRlcHM9e307CiB0cnl7ZGVwcz0oSlNPTi5wYXJzZShmcy5yZWFkRmlsZVN5bmMocGF0aC5qb2luKHByb2YsJ3BhY2thZ2UuanNvbicpLCd1dGY4JykpLmRlcGVuZGVuY2llcyl8fHt9fWNhdGNoKGUpe2NvbnNvbGUubG9nKCdFfE5PX1BBQ0tBR0VfSlNPTicpO3Byb2Nlc3MuZXhpdCgyKX0KIGZ1bmN0aW9uIGN1cihuKXt0cnl7cmV0dXJuIEpTT04ucGFyc2UoZnMucmVhZEZpbGVTeW5jKHBhdGguam9pbihwcm9mLCdub2RlX21vZHVsZXMnLC4uLm4uc3BsaXQoJy8nKSwncGFja2FnZS5qc29uJyksJ3V0ZjgnKSkudmVyc2lvbn1jYXRjaChlKXtyZXR1cm4gJz8nfX0KIGNvbnN0IG9ubHlSYXc9cHJvY2Vzcy5lbnYuRFNIX1FVRVJZX1BLR3x8Jyc7CiBsZXQgb25seT0nJzsKIGlmKG9ubHlSYXcpewogICBpZighbmV3IFJlZ0V4cCgnXltBLVphLXowLTlALy5fLV0rJCcpLnRlc3Qob25seVJhdykpe2NvbnNvbGUubG9nKCdCQUROQU1FfHx8fCcpO3JldHVybn0KICAgY29uc3QgaGl0PU9iamVjdC5rZXlzKGRlcHMpLmZpbmQoaz0+ay50b0xvd2VyQ2FzZSgpPT09b25seVJhdy50b0xvd2VyQ2FzZSgpKTsKICAgaWYoIWhpdCl7Y29uc29sZS5sb2coJ05PVEZPVU5EfHx8fCcpO3JldHVybn0KICAgb25seT1oaXQ7CiB9CiBjb25zdCBuYW1lcz1vbmx5P1tvbmx5XTpPYmplY3Qua2V5cyhkZXBzKS5zb3J0KCk7CiBpZighbmFtZXMubGVuZ3RoKXtjb25zb2xlLmxvZygnRXxFTVBUWScpO3JldHVybn0KIGNvbnN0IHJvd3M9YXdhaXQgUHJvbWlzZS5hbGwobmFtZXMubWFwKGFzeW5jIG49PnsKICAgY29uc3QgYz1jdXIobik7bGV0IGxhdGVzdD1hd2FpdCBsYXRlc3RPZihuLDE1MDAwKTtsZXQgc3Q9J0VSUic7CiAgIGlmKGxhdGVzdCl7c3Q9KGM9PT1sYXRlc3QpPydTQU1FJzonTkVXJ31lbHNle2xhdGVzdD0nLSd9CiAgIHJldHVybiBbbixjLGxhdGVzdCxzdF07CiB9KSk7CiBpZihvbmx5KXtjb25zb2xlLmxvZygnRk9VTkR8Jytyb3dzWzBdLmpvaW4oJ3wnKSk7cmV0dXJufQogY29uc3QgcGFkVD0ocyx3KT0+cysnIycucmVwZWF0KE1hdGgubWF4KDEsdy1zLmxlbmd0aCkpOwogcm93cy5mb3JFYWNoKHg9PmNvbnNvbGUubG9nKHhbMF0ucGFkRW5kKDI2KSsnfCcreFsxXS5wYWRFbmQoMTIpKyd8Jyt4WzJdLnBhZEVuZCgxMikrJ3wnK3hbM10rJ3wnK3BhZFQoeFswXSwyOCkrJ3wnK3BhZFQoeFsxXSwxMCkrJ3wnK3BhZFQoeFsyXSwxMikpKTsKfSkoKTsK"
>"%LATEST_B64%" echo !JSB64!
certutil -decode "%LATEST_B64%" "%LATEST_JS%" >nul 2>nul
if exist "%LATEST_JS%" exit /b 0
exit /b 1

:cleanup_latest_js
if defined LATEST_B64 del /q "%LATEST_B64%" >nul 2>nul
if defined LATEST_JS del /q "%LATEST_JS%" >nul 2>nul
set "LATEST_TMP="
set "LATEST_B64="
set "LATEST_JS="
set "JSB64="
goto :eof

:plugin_show_list
cls
echo ============================================================
echo   更新插件 - 选择要更新的插件（profile: %DSH_PROFILE%）
echo ============================================================
echo   插件列表（版本信息来源: npm registry 的 latest 标签）:
echo   ------------------------------------------------------------
for /l %%i in (1,1,!COUNT!) do (
    set "STXT=[查询失败]"
    if "!PL_ST[%%i]!"=="SAME" set "STXT=[已是最新]"
    if "!PL_ST[%%i]!"=="NEW" set "STXT=[可更新]"
    set "PL_T1=!PL_PN[%%i]!"
    set "PL_T2=!PL_PC[%%i]!"
    set "PL_T3=!PL_PL[%%i]!"
    set "PL_T1=!PL_T1:#= !"
    set "PL_T2=!PL_T2:#= !"
    set "PL_T3=!PL_T3:#= !"
    echo   %%i. !PL_T1!当前: !PL_T2!最新: !PL_T3!!STXT!
)
echo   ------------------------------------------------------------
echo   共 !COUNT! 个插件：可更新 !COUNT_NEW! 个，已是最新 !COUNT_SAME! 个，查询失败 !COUNT_ERR! 个。
goto :eof

:query_plugin_versions
set "QF="
set "QNAME="
set "QCUR="
set "QLAT="
set "QST="
for /f "tokens=1-5 delims=|" %%A in ('node "%LATEST_JS%" 2^>nul') do (
    set "QF=%%A"
    set "QNAME=%%B"
    set "QCUR=%%C"
    set "QLAT=%%D"
    set "QST=%%E"
)
goto :eof

rem ---- 公共: 收集指定端口上的监听进程（供关闭 Web 界面使用） ----
:web_collect_port
set "CPORT=%~1"
set "WEB_PIDS="
set "WEB_PID_COUNT=0"
for /f "delims==" %%v in ('set WSEEN[ 2^>nul') do set "%%v="
for /f "tokens=2,4,5" %%A in ('netstat -ano ^| findstr /c:":!CPORT! " ^| findstr /i "LISTENING"') do (
    set "WPID=%%C"
    if not defined WSEEN[!WPID!] (
        set "WSEEN[!WPID!]=1"
        set "WIMG[!WPID!]="
        for /f "tokens=1 delims=," %%X in ('tasklist /FI "PID eq !WPID!" /FO CSV /NH 2^>nul') do set "WIMG[!WPID!]=%%~X"
        set "WEB_PIDS=!WEB_PIDS! !WPID!"
        set /a WEB_PID_COUNT+=1
    )
)
if defined WEB_PIDS set "WEB_PIDS=!WEB_PIDS:~1!"
goto :eof

rem ---- 公共: 生成并清理 Web 端口探测脚本 ----
:prepare_probe_js
set "PROBE_TMP=%TEMP%\dsh_probe_%RANDOM%%RANDOM%"
set "PROBE_B64=%PROBE_TMP%.b64"
set "PROBE_JS=%PROBE_TMP%.js"
set "PROBE_JSB64=Y29uc3QgaHR0cD1yZXF1aXJlKCdodHRwJyk7CmNvbnN0IHBvcnRzPVN0cmluZyhwcm9jZXNzLmVudi5EU0hfUFJPQkVfUE9SVFN8fCcnKS5zcGxpdCgnLCcpLm1hcChzPT5wYXJzZUludChzLDEwKSkuZmlsdGVyKG49Pm4+MCYmbjw2NTUzNik7ClByb21pc2UuYWxsKHBvcnRzLm1hcChwPT5uZXcgUHJvbWlzZShyZXM9PnsKICBsZXQgZG9uZT1mYWxzZTsKICBjb25zdCBmaW49b2s9PntpZighZG9uZSl7ZG9uZT10cnVlO3Jlcyh7cCxva30pfX07CiAgdHJ5ewogICAgY29uc3QgcmVxPWh0dHAuZ2V0KHtob3N0OicxMjcuMC4wLjEnLHBvcnQ6cCxwYXRoOicvJyx0aW1lb3V0OjE4MDAsaGVhZGVyczp7J0Nvbm5lY3Rpb24nOidjbG9zZSd9fSxyPT57CiAgICAgIGNvbnN0IGN0PVN0cmluZyhyLmhlYWRlcnNbJ2NvbnRlbnQtdHlwZSddfHwnJykudG9Mb3dlckNhc2UoKTsKICAgICAgci5yZXN1bWUoKTsKICAgICAgci5vbignZW5kJywoKT0+ZmluKGN0LmluZGV4T2YoJ3RleHQvaHRtbCcpPj0wKSk7CiAgICAgIHIub24oJ2Vycm9yJywoKT0+ZmluKGZhbHNlKSk7CiAgICB9KTsKICAgIHJlcS5vbigndGltZW91dCcsKCk9PntyZXEuZGVzdHJveSgpO2ZpbihmYWxzZSl9KTsKICAgIHJlcS5vbignZXJyb3InLCgpPT5maW4oZmFsc2UpKTsKICB9Y2F0Y2goZSl7ZmluKGZhbHNlKX0KfSkpKS50aGVuKGE9PnsKICBhLmZpbHRlcih4PT54Lm9rKS5zb3J0KCh4LHkpPT54LnAteS5wKS5mb3JFYWNoKHg9PmNvbnNvbGUubG9nKCdXRUJ8Jyt4LnApKTsKICBwcm9jZXNzLmV4aXQoMCk7Cn0pOwo="
>"%PROBE_B64%" echo !PROBE_JSB64!
certutil -decode "%PROBE_B64%" "%PROBE_JS%" >nul 2>nul
if exist "%PROBE_JS%" exit /b 0
exit /b 1

:cleanup_probe_js
if defined PROBE_B64 del /q "%PROBE_B64%" >nul 2>nul
if defined PROBE_JS del /q "%PROBE_JS%" >nul 2>nul
set "PROBE_TMP="
set "PROBE_B64="
set "PROBE_JS="
set "PROBE_JSB64="
set "DSH_PROBE_PORTS="
goto :eof

rem ---- 公共: 检测当前是否拥有管理员权限 ----
:detect_admin
set "IS_ADMIN="
fltmc >nul 2>nul
if not errorlevel 1 set "IS_ADMIN=1"
if not defined IS_ADMIN (
    net session >nul 2>nul
    if not errorlevel 1 set "IS_ADMIN=1"
)
goto :eof

:find_real_dsh
for /f "delims=" %%I in ('where dsh.cmd 2^>nul') do (
    if not defined REAL_DSH if /i not "%%~fI"=="%~f0" if /i not "%%~sfI"=="%~sf0" set "REAL_DSH=%%~fI"
)
goto :eof

:refresh_after_change
set "REAL_DSH="
call :find_real_dsh
if not defined REAL_DSH (
    set "DSH_VER=未安装"
    goto :eof
)
set "DSH_VER=未知"
for /f "delims=" %%v in ('call "%REAL_DSH%" --version 2^>nul') do set "DSH_VER=%%v"
goto :eof

:ensure_env_info
if defined CACHE_ENV_INFO goto :eof
set "NODE_VER_S="
where node >nul 2>nul
if errorlevel 1 (
    set "NODE_VER_S=未找到 node 命令"
) else (
    for /f "delims=" %%v in ('node -v 2^>nul') do set "NODE_VER_S=%%v"
    if not defined NODE_VER_S set "NODE_VER_S=未知"
)
set "NPM_VER_S="
where npm >nul 2>nul
if errorlevel 1 (
    set "NPM_VER_S=未找到 npm 命令"
) else (
    for /f "delims=" %%v in ('npm -v 2^>nul') do set "NPM_VER_S=%%v"
    if not defined NPM_VER_S set "NPM_VER_S=未知"
)
set "CACHE_ENV_INFO=1"
goto :eof

:show_node_version
call :ensure_env_info
echo   Node 版本 : !NODE_VER_S!
goto :eof

:need_real
if defined REAL_DSH goto :eof
echo.
echo [提示] 当前未安装 dsh（找不到真实 CLI）。
echo        请先回到主面板选择 [10] 安装 latest / next / alpha 或指定版本。
echo.
call :pause_any
exit /b 1

rem ==============================================================
rem                        帮助与退出
rem ==============================================================
:help
cls
echo ================= DeepSeek Harness 面板帮助 =================
echo.
echo 一、直接输入命令（与真实 dsh CLI 用法相同）
echo   dsh web                          启动 Web 界面（当前窗口）
echo   dsh web --port 8080              指定端口启动
echo   dsh web --no-open                启动但不自动打开浏览器
echo   dsh --version                    查看 dsh 版本
echo   dsh --help                       查看 dsh 官方帮助
echo   dsh headless "任务内容"           无界面执行一次任务
echo   dsh plugin --profile web list --depth 0    查看插件
echo   dsh plugin --profile web add 包名          安装插件
echo   dsh plugin --profile web remove 包名       卸载插件
echo   dsh --profile web --dump-config            查看组合配置
echo.
echo 二、菜单编号
echo   1 启动 Web（新窗口）       2 启动 Web（指定端口）
echo   3 关闭 Web 界面            4 无界面执行任务
echo   5 插件管理                 6 查看组合配置
echo   7 环境自检                 8 配置与数据目录
echo   9 切换启动工作目录         10 安装/更新 dsh
echo   安装菜单: 1 latest / 2 next / 3 alpha / 4 指定版本
echo             5 检查 latest / 6 检查 next / 7 检查 alpha / 8 所有可用版本
echo   A 卸载 dsh                 B 命令行模式（先选目录）
echo   C 清除内存缓存             0 退出
echo.
echo 三、内建命令
echo   help / ?     显示本帮助
echo   env          环境自检
echo   version      查看版本与路径
echo   install      打开 dsh 安装菜单（同选项 10）
echo   uninstall    卸载 dsh（同选项 A）
echo   b            选择目录后进入命令行模式（同选项 B）
echo   c            清除内存缓存（同选项 C）
echo   cls          清屏
echo   exit / q     退出
echo   其它任意一行都会被当作 cmd 命令在当前窗口执行。
echo.
echo 当前工作目录: %WORKDIR%
if defined REAL_DSH (echo 真实 dsh CLI: %REAL_DSH%) else (echo 真实 dsh CLI: 未安装)
echo ============================================================
call :pause_any
goto :menu

:show_version
cls
echo 面板脚本 : %~f0
if defined REAL_DSH (echo 真实 dsh : %REAL_DSH%) else (echo 真实 dsh : 未安装)
echo dsh 版本 : %DSH_VER%
call :pause_any
goto :menu

:help_dsh
cls
echo 你已经在 DeepSeek Harness 启动面板中。
echo 直接输入 dsh 命令即可执行，例如:
echo   dsh web
echo   dsh --version
echo   dsh headless "任务内容"
echo 输入 help 查看完整帮助，输入 0 退出。
call :pause_any
goto :menu

rem ==============================================================
rem            B. 命令行模式（先选择目录，再进入 cmd）
rem ==============================================================
:cmd_dir_menu
cls
echo ============================================================
echo               命令行模式 - 选择执行目录
echo ============================================================
echo   请选择进入命令行模式后所在的目录:
echo.
echo   [1] dsh 数据目录        %DSH_HOME%
echo   [2] Web profile 目录    %DSH_HOME%\profiles\%DSH_PROFILE%
echo   [3] 会话记录目录        %DSH_HOME%\sessions
echo   [4] 当前工作目录        %WORKDIR%
echo   [5] 启动器日志目录      %DSH_HOME%\launcher\logs
echo   [6] dsh.cmd 所在目录    %~dp0
echo   [7] 手动输入目录
echo   [0] 返回主面板（直接回车亦可）
echo.
set "CDIR="
set /p "CDIR=请选择（直接回车返回主面板）: "
if not defined CDIR goto :menu
set "CDIR=%CDIR:"=%"
if not defined CDIR goto :menu
if "!CDIR!"=="0" goto :menu
if "!CDIR!"=="1" goto :cmd_dir_home
if "!CDIR!"=="2" goto :cmd_dir_profile
if "!CDIR!"=="3" goto :cmd_dir_sessions
if "!CDIR!"=="4" goto :cmd_dir_workdir
if "!CDIR!"=="5" goto :cmd_dir_logs
if "!CDIR!"=="6" goto :cmd_dir_script
if "!CDIR!"=="7" goto :cmd_dir_manual
echo.
echo [提示] 无效的选项: !CDIR!
call :pause_any
goto :cmd_dir_menu

:cmd_dir_home
set "CMD_START_DIR=%DSH_HOME%"
goto :cmd_dir_ready

:cmd_dir_profile
set "CMD_START_DIR=%DSH_HOME%\profiles\%DSH_PROFILE%"
goto :cmd_dir_ready

:cmd_dir_sessions
set "CMD_START_DIR=%DSH_HOME%\sessions"
goto :cmd_dir_ready

:cmd_dir_workdir
set "CMD_START_DIR=%WORKDIR%"
goto :cmd_dir_ready

:cmd_dir_logs
set "CMD_START_DIR=%DSH_HOME%\launcher\logs"
goto :cmd_dir_ready

:cmd_dir_script
for %%I in ("%~dp0.") do set "CMD_START_DIR=%%~fI"
goto :cmd_dir_ready

:cmd_dir_manual
cls
echo ============================================================
echo               命令行模式 - 手动输入目录
echo ============================================================
echo   请输入要进入命令行模式的目录，可直接把文件夹拖进本窗口后回车。
echo   留空返回目录选择页。
echo.
set "MDIR="
set /p "MDIR=请输入目录: "
if not defined MDIR goto :cmd_dir_menu
set "MDIR=%MDIR:"=%"
if not defined MDIR goto :cmd_dir_menu
if not exist "!MDIR!\" (
    echo.
    echo [错误] 目录不存在: !MDIR!
    call :pause_any
    goto :cmd_dir_manual
)
for %%I in ("!MDIR!") do set "CMD_START_DIR=%%~fI"
goto :cmd_dir_ready

:cmd_dir_ready
if not exist "!CMD_START_DIR!\" (
    echo.
    echo [提示] 该目录尚不存在: !CMD_START_DIR!
    echo        请先启动一次对应功能生成该目录，或选择其他目录。
    call :pause_any
    goto :cmd_dir_menu
)
goto :cmd_mode

rem ==============================================================
rem            B-2. 在所选目录中进入命令行模式（cmd）
rem ==============================================================
:cmd_mode
cls
echo ============================================================
echo                   命令行模式（cmd 命令行）
echo ============================================================
echo   执行目录: !CMD_START_DIR!
echo   说明    : 这里是独立的 cmd 命令行，可直接输入任意命令，
echo             例如 node -v、dir、dsh --version 等。
echo   退出    : 输入 exit 并回车即可退出命令行模式并返回主面板，
echo             退出后当前目录会回到 dsh.cmd 所在目录。
echo ============================================================
echo.
cd /d "!CMD_START_DIR!"
title DeepSeek Harness 命令行模式
cmd /k
cd /d "%~dp0"
title DeepSeek Harness 启动面板
cls
goto :menu

:invalidate_plugin_cache
set "CACHE_PLUG_LIST="
set "CACHE_PLUG_VERS="
set "PLL_N=0"
set "COUNT=0"
goto :eof

rem ==============================================================
rem                      C. 清除内存缓存
rem ==============================================================
:clear_cache
cls
echo ============================================================
echo                    清除内存缓存
echo ============================================================
echo.
set "CL_PL="
set "CL_PV="
set "CL_ENV="
set "CL_DL="
if defined CACHE_PLUG_LIST set "CL_PL=已安装插件列表"
if defined CACHE_PLUG_VERS set "CL_PV=插件版本信息"
if defined CACHE_ENV_INFO set "CL_ENV=环境信息（Node / npm 版本）"
if defined DSH_TAG_CACHE_latest set "CL_DL=dsh 各标签版本（latest / next / alpha）"
if defined DSH_TAG_CACHE_next set "CL_DL=dsh 各标签版本（latest / next / alpha）"
if defined DSH_TAG_CACHE_alpha set "CL_DL=dsh 各标签版本（latest / next / alpha）"
set "CACHE_PLUG_LIST="
set "CACHE_PLUG_VERS="
set "CACHE_ENV_INFO="
set "DSH_TAG_CACHE_latest="
set "DSH_TAG_CACHE_next="
set "DSH_TAG_CACHE_alpha="
set "DSH_TAG_VER_latest="
set "DSH_TAG_VER_next="
set "DSH_TAG_VER_alpha="
set "PLL_N=0"
set "COUNT=0"
set "NODE_VER_S="
set "NPM_VER_S="
set "CL_ANY="
if defined CL_PL set "CL_ANY=1"
if defined CL_PV set "CL_ANY=1"
if defined CL_ENV set "CL_ANY=1"
if defined CL_DL set "CL_ANY=1"
if not defined CL_ANY (
    echo [提示] 当前内存中没有缓存信息，无需清除。
) else (
    echo [完成] 已清除以下内存缓存:
    if defined CL_PL echo   - !CL_PL!
    if defined CL_PV echo   - !CL_PV!
    if defined CL_ENV echo   - !CL_ENV!
    if defined CL_DL echo   - !CL_DL!
)
echo.
echo   说明: 清除后，再次查看插件列表、插件版本、环境信息或 dsh 各标签版本时会重新查询。
call :pause_any
goto :menu

:pause_any
echo.
pause
goto :eof

:quit
endlocal
exit /b 0
