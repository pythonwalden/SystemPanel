using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace SystemPanel
{
    sealed class Metrics
    {
        public double? Cpu, Ram, Gpu, Temperature;
    }

    sealed class Sensors : IDisposable
    {
        readonly Computer computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
        IHardware cpu, gpu;
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length, Load;
            public ulong Total, Available, Page, FreePage, Virtual, FreeVirtual, Extended;
        }
        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        public void Open()
        {
            computer.Open();
            foreach (var h in computer.Hardware)
            {
                if (h.HardwareType == HardwareType.Cpu) cpu = h;
                if (h.HardwareType == HardwareType.GpuNvidia ||
                    (gpu == null && (h.HardwareType == HardwareType.GpuAmd || h.HardwareType == HardwareType.GpuIntel)))
                    gpu = h;
            }
        }

        public Metrics Sample()
        {
            var m = new Metrics();
            var ram = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (GlobalMemoryStatusEx(ref ram) && ram.Total > 0)
                m.Ram = 100.0 * (ram.Total - ram.Available) / ram.Total;
            try
            {
                if (cpu != null)
                {
                    cpu.Update();
                    foreach (var s in cpu.Sensors)
                    {
                        if (s.SensorType == SensorType.Load && s.Name == "CPU Total") m.Cpu = s.Value;
                        if (s.SensorType == SensorType.Temperature && s.Name == "CPU Package") m.Temperature = s.Value;
                    }
                }
            }
            catch (Exception e) { Trace.WriteLine(e); }
            try
            {
                if (gpu != null)
                {
                    gpu.Update();
                    foreach (var s in gpu.Sensors)
                        if (s.SensorType == SensorType.Load && s.Name == "GPU Core") m.Gpu = s.Value;
                }
            }
            catch (Exception e) { Trace.WriteLine(e); }
            return m;
        }

        public void Dispose() { computer.Close(); }
    }
    // ================= 风扇控制（联想 GameZone WMI） =================
    static class FanControl
    {
        public enum State { Normal, Forced }

        static void Write(string method, int value)
        {
            using (var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM LENOVO_GAMEZONE_DATA"))
            using (var results = searcher.Get())
            {
                foreach (ManagementObject mo in results)
                {
                    using (var inParams = mo.GetMethodParameters(method))
                    {
                        if (inParams.Properties.Count == 0)
                            throw new InvalidOperationException("该方法不接受参数：" + method);
                        inParams["Data"] = value;
                        using (var outParams = mo.InvokeMethod(method, inParams, null)) { }
                    }
                }
            }
        }

        static int? Read(string method)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM LENOVO_GAMEZONE_DATA"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (var inParams = mo.GetMethodParameters(method))
                        using (var outParams = mo.InvokeMethod(method, inParams, null))
                        {
                            if (outParams == null) return null;
                            object v = outParams["Data"];
                            if (v == null) return null;
                            return Convert.ToInt32(v);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static void Set(State s)
        {
            if (s == State.Forced)
            {
                Write("SetSmartFanMode", 3);   // 性能档
                Write("SetFanCooling", 1);     // 强制风扇
            }
            else
            {
                Write("SetFanCooling", 0);
                Write("SetSmartFanMode", 2);   // 默认档
            }
        }

        public static string Describe()
        {
            return "mode=" + Read("GetSmartFanMode") + " cooling=" + Read("GetFanCoolingStatus");
        }

        /// <summary>本机是否存在联想 GameZone 的 WMI 接口（非联想机型装不了，按钮要置灰）。</summary>
        public static bool Supported()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM LENOVO_GAMEZONE_DATA"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject mo in results) { mo.Dispose(); return true; }
                }
            }
            catch { }
            return false;
        }

        public static bool IsElevated()
        {
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    var p = new System.Security.Principal.WindowsPrincipal(id);
                    return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }
    }

    // ================= 开机自启（计划任务，静默提权） =================
    static class Autostart
    {
        const string TaskName = "SystemPanelOverlay";
        // 不写 %TEMP%（某些权限上下文下会拒绝写入），直接放程序目录，建完就删
        static string XmlPathFor(string exePath)
        {
            string d = Path.GetDirectoryName(exePath);
            if (string.IsNullOrEmpty(d)) d = Path.GetTempPath();
            return Path.Combine(d, "SystemPanelOverlay.task.xml");
        }

        public static bool Exists()
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/Query /TN \"" + TaskName + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.WaitForExit(5000); return p.ExitCode == 0; }
            }
            catch { return false; }
        }

        public static void Install(string exePath)
        {
            string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>SystemPanel 桌面硬件监控面板</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId>" +
                "  <Delay>PT8S</Delay></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType>" +
                "  <RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                "  <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "  <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "  <AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable>" +
                "  <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>" +
                "  <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>" +
                "  <AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled>" +
                "  <Hidden>false</Hidden><RunOnlyIfIdle>false</RunOnlyIfIdle>" +
                "  <WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + exePath + "</Command>" +
                "  <WorkingDirectory>" + Path.GetDirectoryName(exePath) + "</WorkingDirectory></Exec></Actions>\r\n" +
                "</Task>\r\n";
            string xmlPath = XmlPathFor(exePath);
            File.WriteAllText(xmlPath, xml, System.Text.Encoding.Unicode);
            try { Run("schtasks.exe", "/Create /TN \"" + TaskName + "\" /XML \"" + xmlPath + "\" /F"); }
            finally { try { File.Delete(xmlPath); } catch { } }
        }

        public static void Remove()
        {
            Run("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F");
        }

        static void Run(string file, string args)
        {
            var psi = new ProcessStartInfo(file, args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi))
            {
                string err = p.StandardError.ReadToEnd();
                p.StandardOutput.ReadToEnd();
                p.WaitForExit(15000);
                if (p.ExitCode != 0) throw new Exception((err ?? "").Trim());
            }
        }
    }
}
