# SystemPanel

Windows 桌面顶部的透明监控条，带联想拯救者风扇控制。用 C# 和 WPF 编写。

![SystemPanel 显示 CPU、内存、GPU 占用率和 CPU 温度](SystemPanel/preview.png)

监控条固定在主屏顶部居中，挂载到资源管理器的桌面层。打开应用时，窗口可以正常盖住它。监控条不接收鼠标点击，操作都在系统托盘里。

## 读数与风扇

- 青色、黄色和紫色分别表示 CPU、物理内存和 GPU 占用率。多显卡时优先读取 NVIDIA。
- 温度计显示 CPU Package 实时温度。每两秒刷新一次，缺失的传感器读数显示为双横线。
- 右键托盘的三色柱形图标可以强制散热、恢复默认散热或退出。程序启动时不切换风扇模式。

风扇控制依赖联想 LENOVO_GAMEZONE_DATA 接口，具体支持情况取决于机型和固件。强制散热会同时切到性能模式。恢复默认散热会关闭强制风扇并切回默认档，不会恢复此前的自定义模式。

## 从源码运行

适用于 Windows 10 1607 及以上版本或 Windows 11，使用 x64 和 .NET Framework 4.8。解压源码后，在仓库根目录打开 PowerShell。

~~~powershell
.\SystemPanel\build.ps1
.\SystemPanel\SystemPanel.exe
~~~

首次构建会下载并校验 NuGet CLI，从 NuGet.org 恢复 LibreHardwareMonitorLib 0.9.6 及其依赖。运行时请保留同目录的 DLL。部分温度传感器和风扇控制需要管理员权限。

## 登录自启

先把程序与 DLL 放在固定位置，再从该目录运行以下命令。第一条将当前程序注册为登录任务 SystemPanelOverlay，登录后延迟 8 秒启动。第二条用于取消自启。

~~~powershell
.\SystemPanel.exe --enable-autostart
.\SystemPanel.exe --disable-autostart
~~~

## 调试

执行 `.\SystemPanel\build.ps1 -Diagnostics` 后启动诊断版。它会把前三次读数、窗口位置和桌面挂载状态写入程序目录下的 `sample.txt`，并输出预览图 `sample.png`。切换版本前请从托盘退出旧进程。

## 许可

项目源码采用 [MIT 许可证](LICENSE)。[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 及其依赖遵循各自的许可证。
