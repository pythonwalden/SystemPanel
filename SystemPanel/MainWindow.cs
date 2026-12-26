using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SystemPanel
{
    sealed class Strip : StackPanel
    {
        readonly TextBlock[] values = new TextBlock[4];
        readonly Border[] fills = new Border[3];
        const int Track = 84;
        static TextBlock Label(string text, double width, Brush color, double size)
        {
            return new TextBlock {
                Text = text, Width = width, Foreground = color, FontSize = size,
                FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public Strip()
        {
            Orientation = Orientation.Horizontal;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
            UseLayoutRounding = true;
            Effect = new DropShadowEffect { ShadowDepth = 1, Direction = 270, BlurRadius = 4, Opacity = .98 };
            var names = new[] { "CPU", "RAM", "GPU" };
            var colors = new[] { "#62E8FF", "#FFD174", "#C5A4FF" };
            for (int i = 0; i < 3; ++i)
            {
                var accent = (Brush)new BrushConverter().ConvertFromString(colors[i]);
                Children.Add(Label(names[i], 36, accent, 13));
                var bar = new Grid { Width = Track, Height = 5, VerticalAlignment = VerticalAlignment.Center };
                bar.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(85,255,255,255)), CornerRadius = new CornerRadius(3) });
                fills[i] = new Border { Background = accent, CornerRadius = new CornerRadius(3),
                    HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
                bar.Children.Add(fills[i]);
                Children.Add(bar);
                values[i] = Label("--%", 43, Brushes.White, 14);
                values[i].TextAlignment = TextAlignment.Right;
                values[i].Margin = new Thickness(0,0,24,0);
                Children.Add(values[i]);
            }
            Children.Add(new System.Windows.Shapes.Path {
                Data = Geometry.Parse("M 4,10 L 4,3 A 2.5,2.5 0 0 1 9,3 L 9,10 A 4.5,4.5 0 1 1 4,10 Z M 6.5,7 L 6.5,14"),
                Stroke = Brushes.White, StrokeThickness = 1.6, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1,0,6,0)
            });
            Children.Add(values[3] = Label("--°C", 48, Brushes.White, 15));
        }

        public void Display(Metrics m)
        {
            var loads = new[] { m.Cpu, m.Ram, m.Gpu };
            for (int i = 0; i < 3; ++i)
            {
                double? v = loads[i];
                if (!(v >= 0 && v <= 100)) v = null;
                fills[i].Width = Track * v.GetValueOrDefault() / 100;
                values[i].Text = v.HasValue ? v.Value.ToString("0") + "%" : "--%";
            }
            values[3].Text = m.Temperature > 0 && m.Temperature < 130 ?
                m.Temperature.Value.ToString("0") + "°C" : "--°C";
        }
    }

    sealed class Desktop : IDisposable
    {
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref System.Drawing.Point point);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        HwndSource source;
        IntPtr host;
        Strip strip;
#if DIAGNOSTICS
        int samples;
#endif
        System.Drawing.Rectangle placement;

        static IntPtr FindDesktop()
        {
            foreach (string cls in new[] { "Progman", "WorkerW" })
            {
                IntPtr h = IntPtr.Zero;
                while ((h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero)
                    if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return h;
            }
            return IntPtr.Zero;
        }

        public void Update(Metrics m)
        {
            // 没有桌面宿主时等待 Explorer 恢复，绝不创建顶层窗口。
            if (!IsWindow(host) || FindWindowEx(host, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
            {
                Dispose();
                host = FindDesktop();
            }
            if (host == IntPtr.Zero) return;
            double scale = GetDpiForWindow(host) / 96.0;
            var screen = Forms.Screen.PrimaryScreen.Bounds;
            var size = new System.Drawing.Size(Math.Min(screen.Width, (int)(660*scale)), (int)(38*scale));
            var pos = new System.Drawing.Point(screen.Left + (screen.Width-size.Width)/2, screen.Top+(int)(6*scale));
            if (!ScreenToClient(host, ref pos)) return;
            var rect = new System.Drawing.Rectangle(pos, size);
            if (source == null || source.IsDisposed || rect != placement)
            {
                Dispose();
                var param = new HwndSourceParameters("SystemPanel", size.Width, size.Height) {
                    ParentWindow = host, WindowStyle = 0x40000000 | 0x10000000, // WS_CHILD | WS_VISIBLE
                    ExtendedWindowStyle = 0x08000000 | 0x20, // NOACTIVATE | TRANSPARENT
                    UsesPerPixelTransparency = true, PositionX = pos.X, PositionY = pos.Y
                };
                source = new HwndSource(param);
                source.CompositionTarget.BackgroundColor = Colors.Transparent;
                source.RootVisual = new Viewbox { Child = strip = new Strip(), Margin = new Thickness(6),
                    StretchDirection = StretchDirection.DownOnly, IsHitTestVisible = false };
                // 只在桌面子窗口中排到图标视图前，不改变应用窗口层级。
                placement = rect;
            }
            if (GetTopWindow(host) != source.Handle)
                SetWindowPos(source.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x13);
            strip.Display(m);
#if DIAGNOSTICS
            if (++samples > 3) return;
            var root = (FrameworkElement)source.RootVisual;
            root.UpdateLayout();
            var output = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sample");
            System.IO.File.AppendAllText(output + ".txt", string.Format("parent={0} first={1} visible={2} rect={3} size={4} cpu={5} ram={6} gpu={7} temp={8}\n",
                GetParent(source.Handle)==host, GetTopWindow(host)==source.Handle, IsWindowVisible(source.Handle), rect, root.RenderSize, m.Cpu,m.Ram,m.Gpu,m.Temperature));
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(size.Width,size.Height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using(var f=System.IO.File.Create(output + ".png")) encoder.Save(f);
#endif
        }
        public void Dispose() { if (source != null && !source.IsDisposed) source.Dispose(); source = null; }
    }

    static class Program
    {
        static readonly ManualResetEvent stop = new ManualResetEvent(false);
        static bool forced;
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        static System.Drawing.Icon TrayIcon()
        {
            using (var bmp = new System.Drawing.Bitmap(32,32))
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.FillRectangle(System.Drawing.Brushes.DeepSkyBlue, 3, 15, 6, 13);
                g.FillRectangle(System.Drawing.Brushes.Gold, 13, 4, 6, 24);
                g.FillRectangle(System.Drawing.Brushes.Plum, 23, 10, 6, 18);
                var h = bmp.GetHicon();
                try { return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(h).Clone(); }
                finally { DestroyIcon(h); }
            }
        }
        static void SetFan(bool on)
        {
            try { FanControl.Set(on ? FanControl.State.Forced : FanControl.State.Normal); forced = on; }
            catch (Exception ex) { MessageBox.Show(ex.Message, "风扇控制失败"); }
        }
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                string a = args[0].TrimStart('-', '/').ToLowerInvariant();
                if (a == "enable-autostart") { Autostart.Install(Forms.Application.ExecutablePath); return; }
                if (a == "disable-autostart") { Autostart.Remove(); return; }
            }
            bool created;
            using (var mutex = new Mutex(true, "Global\\SystemPanel_Overlay_9F1C", out created))
            {
                if (!created) return;
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                using (var desktop = new Desktop())
                using (var icon = TrayIcon())
                using (var tray = new Forms.NotifyIcon())
                using (var menu = new Forms.ContextMenuStrip())
                {
                    tray.Icon = icon;
                    tray.Text = "SystemPanel · CPU 温度与系统负载";
                    tray.ContextMenuStrip = menu;
                    menu.Items.Add("强制散热（性能模式）", null, delegate { SetFan(true); });
                    menu.Items.Add("恢复默认散热", null, delegate { SetFan(false); });
                    menu.Items.Add(new Forms.ToolStripSeparator());
                    menu.Items.Add("退出监控", null, delegate { app.Shutdown(); });
                    tray.Visible = true;
                    var worker = new Thread(delegate() {
                        using (var sensors = new Sensors())
                        {
                            try { sensors.Open(); } catch (Exception e) { Trace.WriteLine(e); }
                            while (!stop.WaitOne(0))
                            {
                                Metrics m = sensors.Sample();
                                app.Dispatcher.BeginInvoke(new Action(delegate {
                                    try { desktop.Update(m); }
                                    catch (System.ComponentModel.Win32Exception) { desktop.Dispose(); }
                                }));
                                if (stop.WaitOne(2000)) break;
                            }
                        }
                    }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
                    worker.Start();
                    app.Run();
                    stop.Set();
                    if (forced) SetFan(false);
                    worker.Join(3000);
                }
            }
        }
    }
}
