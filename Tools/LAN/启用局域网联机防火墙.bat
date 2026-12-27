@echo off
chcp 65001 >nul
setlocal
title LumenTrail - Allow LAN Ports
set "RULETCP=LumenTrail LAN 47777"
set "RULEUDP=LumenTrail LAN UDP 47778"

net session >nul 2>&1
if not "%errorlevel%"=="0" (
    echo 需要管理员权限放行入站端口, 正在打开 UAC 授权窗口...
    echo 请在弹窗中点击 是. Windows 防火墙属于电脑本身, 两台电脑都要各运行一次本脚本.
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -Verb RunAs -FilePath '%~f0'"
    exit /b
)

rem Old rules were bound to one exe path. Port-only rules survive moving the game folder.
netsh advfirewall firewall delete rule name="%RULETCP%" >nul 2>&1
netsh advfirewall firewall delete rule name="%RULEUDP%" >nul 2>&1

netsh advfirewall firewall add rule name="%RULETCP%" dir=in action=allow enable=yes profile=any protocol=TCP localport=47777 remoteip=localsubnet
if errorlevel 1 goto :failed
netsh advfirewall firewall add rule name="%RULEUDP%" dir=in action=allow enable=yes profile=any protocol=UDP localport=47778 remoteip=localsubnet
if errorlevel 1 goto :failed

echo.
echo 已放行, 仅允许本机局域网/热点同网段访问:
echo   TCP 47777 房间连接; UDP 47778 四位房间号发现与主动查询.
echo 规则按端口生效, 移动或重新解压游戏文件夹后仍然有效, 不需要重跑.
echo.
echo 请在两台电脑上都运行本脚本. 若已放行仍失败, 多为 Wi-Fi 路由器启用了 AP隔离/客户端隔离,
echo 请改用手机热点或关闭路由器的客户端隔离后再试.
echo.
netsh advfirewall firewall show rule name="%RULETCP%"
echo.
netsh advfirewall firewall show rule name="%RULEUDP%"
echo.
pause
exit /b 0

:failed
echo.
echo 添加防火墙规则失败. 请在 UAC 中点击 是, 或右键本脚本选择 以管理员身份运行.
echo 若装有第三方防火墙/安全软件, 请同时允许 LumenTrail.exe 的局域网 TCP 47777 与 UDP 47778.
pause
exit /b 1