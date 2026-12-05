// D2DIY 桌面版外壳：Windows 窗口 + WebView2，内嵌工具页面，单个 exe 即可运行。
// 用系统自带的 .NET Framework 编译器（C# 5）编译，见 build_exe.ps1。
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("D2DIY 自制英雄工坊")]
[assembly: AssemblyDescription("D2DIY 自制英雄工坊 · 同人非商业工具")]
[assembly: AssemblyProduct("D2DIY 自制英雄工坊")]
[assembly: AssemblyCompany("艾辰あ")]
[assembly: AssemblyCopyright("非商业同人作品；Dota 2 是 Valve Corporation 的商标")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace D2DIY
{
    static class Program
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibrary(string path);

        public static string DataDir, AppDir, BinDir, Edition;

        [STAThread]
        static int Main(string[] args)
        {
            // 内嵌的 WebView2 托管组件从 exe 资源里加载
            AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbedded;
            return Run(args);
        }

        static Assembly ResolveEmbedded(object sender, ResolveEventArgs e)
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            byte[] data = ReadResource(name);
            return data == null ? null : Assembly.Load(data);
        }

        public static byte[] ReadResource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
            }
        }

        static void Extract(string resource, string dest, bool overwrite)
        {
            byte[] data = ReadResource(resource);
            if (data == null) throw new Exception("缺少内嵌资源：" + resource);
            if (!overwrite && File.Exists(dest) && new FileInfo(dest).Length == data.Length) return;
            File.WriteAllBytes(dest, data);
        }

        // 单独成一个方法：保证用到 WebView2 类型之前，AssemblyResolve 已经注册
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Run(string[] args)
        {
            byte[] ed = ReadResource("edition.txt");
            Edition = ed == null ? "safe" : Encoding.UTF8.GetString(ed).Trim();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            DataDir = Path.Combine(local, "D2DIY");
            string ver = typeof(Program).Assembly.GetName().Version.ToString();
            BinDir = Path.Combine(DataDir, "bin", ver);
            AppDir = Path.Combine(DataDir, "app", Edition);
            Directory.CreateDirectory(BinDir);
            Directory.CreateDirectory(AppDir);
            Extract("WebView2Loader.dll", Path.Combine(BinDir, "WebView2Loader.dll"), false);
            Extract("index.html", Path.Combine(AppDir, "index.html"), true);
            LoadLibrary(Path.Combine(BinDir, "WebView2Loader.dll"));

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string runtime = null;
            try { runtime = CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch (Exception) { }
            if (string.IsNullOrEmpty(runtime))
            {
                if (MessageBox.Show("没有找到 Microsoft Edge WebView2 运行时。\n\nWindows 10/11 一般已经自带；如果没有，点击“确定”打开微软官网下载安装后再运行本程序。",
                    "D2DIY 自制英雄工坊", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK)
                    MainForm.OpenExternal("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
                return 1;
            }
            Application.Run(new MainForm(args));
            return MainForm.ExitCode;
        }
    }

    class MainForm : Form
    {
        public static int ExitCode = 0;
        const string Host = "app.d2diy";
        readonly WebView2 web;
        readonly string selfTestDir;   // --selftest <输出目录>：运行工具自检并截图，然后退出（开发用）
        readonly bool dev;             // --dev：开启开发者工具
        string lastSaveDir;

        public MainForm(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--selftest" && i + 1 < args.Length) selfTestDir = args[i + 1];
                if (args[i] == "--dev") dev = true;
            }
            Text = "D2DIY 自制英雄工坊";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            BackColor = Color.FromArgb(11, 13, 15);
            MinimumSize = new Size(900, 600);
            RestoreBounds_();
            web = new WebView2();
            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = BackColor;
            Controls.Add(web);
            Load += async (s, e) => await InitAsync();
            FormClosing += (s, e) => SaveBounds();
        }

        async Task InitAsync()
        {
            try
            {
                string userData = Path.Combine(Program.DataDir, selfTestDir != null ? "WebView2-selftest" : "WebView2");
                if (selfTestDir != null && Directory.Exists(userData)) { try { Directory.Delete(userData, true); } catch (Exception) { } }
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userData, new CoreWebView2EnvironmentOptions());
                await web.EnsureCoreWebView2Async(env);
                CoreWebView2 cw = web.CoreWebView2;
                CoreWebView2Settings st = cw.Settings;
                st.IsZoomControlEnabled = false;               // 关闭整页缩放（Ctrl+滚轮交给工具）
                st.AreBrowserAcceleratorKeysEnabled = dev;     // 关闭浏览器快捷键（Ctrl+S/O/E/T 等交给工具）
                st.AreDevToolsEnabled = dev;
                st.IsStatusBarEnabled = false;
                st.IsPasswordAutosaveEnabled = false;
                st.IsGeneralAutofillEnabled = false;
                cw.SetVirtualHostNameToFolderMapping(Host, Program.AppDir, CoreWebView2HostResourceAccessKind.Allow);
                cw.DocumentTitleChanged += (s, e) => { Text = cw.DocumentTitle; };
                cw.NewWindowRequested += (s, e) => { e.Handled = true; OpenExternal(e.Uri); };
                cw.NavigationStarting += (s, e) =>
                {
                    string u = e.Uri ?? "";
                    if (u.StartsWith("https://" + Host + "/") || u.StartsWith("about:") || u.StartsWith("data:") || u.StartsWith("blob:")) return;
                    e.Cancel = true; OpenExternal(u);           // 外部链接用系统浏览器打开
                };
                cw.DownloadStarting += OnDownloadStarting;
                cw.Navigate("https://" + Host + "/index.html" + (selfTestDir != null ? "#selftest" : ""));
                if (selfTestDir != null) await RunSelfTest(cw);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "启动失败：" + ex.Message, "D2DIY 自制英雄工坊", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ExitCode = 2; Close();
            }
        }

        // “下载”改为弹出“另存为”窗口
        void OnDownloadStarting(object sender, CoreWebView2DownloadStartingEventArgs e)
        {
            if (selfTestDir != null) { e.Cancel = true; return; }
            CoreWebView2Deferral deferral = e.GetDeferral();
            string suggested = Path.GetFileName(e.ResultFilePath);
            BeginInvoke(new Action(() =>
            {
                try
                {
                    using (SaveFileDialog dlg = new SaveFileDialog())
                    {
                        string ext = Path.GetExtension(suggested);
                        dlg.Title = "保存";
                        dlg.FileName = suggested;
                        dlg.Filter = (ext.Length > 0 ? (ext.TrimStart('.').ToUpper() + " 文件|*" + ext + "|") : "") + "所有文件|*.*";
                        dlg.OverwritePrompt = true;
                        if (lastSaveDir != null && Directory.Exists(lastSaveDir)) dlg.InitialDirectory = lastSaveDir;
                        if (dlg.ShowDialog(this) == DialogResult.OK)
                        {
                            e.ResultFilePath = dlg.FileName;
                            e.Handled = true;                  // 不显示浏览器的下载提示条
                            lastSaveDir = Path.GetDirectoryName(dlg.FileName);
                        }
                        else e.Cancel = true;
                    }
                }
                finally { deferral.Complete(); }
            }));
        }

        async Task RunSelfTest(CoreWebView2 cw)
        {
            Directory.CreateDirectory(selfTestDir);
            string result = null;
            DateTime deadline = DateTime.Now.AddMinutes(4);
            while (DateTime.Now < deadline)
            {
                await Task.Delay(1000);
                // 窗口最小化时 WebView2 会暂停渲染，生成图片会卡住：自检期间保持窗口可见
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                string r = await cw.ExecuteScriptAsync("document.body && document.body.getAttribute('data-selftest')");
                if (r != null && r != "null" && !r.Contains("zip:running")) { result = r; break; }
            }
            string env = await cw.ExecuteScriptAsync(
                "JSON.stringify({app: IS_APP, official: OFFICIAL, secure: isSecureContext, dirPicker: typeof showDirectoryPicker, origin: location.origin, ua: navigator.userAgent})");
            File.WriteAllText(Path.Combine(selfTestDir, "result.txt"),
                "SELFTEST: " + (result ?? "超时未完成") + Environment.NewLine + "ENV: " + env + Environment.NewLine, Encoding.UTF8);
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            await cw.ExecuteScriptAsync("document.querySelector('[data-act=\"keys\"]').click()");
            await Task.Delay(600);
            using (FileStream fs = File.Create(Path.Combine(selfTestDir, "app-keys.png")))
                await cw.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            await cw.ExecuteScriptAsync("document.querySelector('[data-act=\"closekeys\"]').click()");
            await Task.Delay(400);
            using (FileStream fs = File.Create(Path.Combine(selfTestDir, "app.png")))
                await cw.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            ExitCode = result == null ? 3 : 0;
            Close();
        }

        public static void OpenExternal(string url)
        {
            if (string.IsNullOrEmpty(url) || !(url.StartsWith("https://") || url.StartsWith("http://"))) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { }
        }

        // 记住窗口位置和大小
        string BoundsFile { get { return Path.Combine(Program.DataDir, "window.txt"); } }
        void RestoreBounds_()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(1600, (int)(wa.Width * 0.9)), Math.Min(1000, (int)(wa.Height * 0.9)));
            StartPosition = FormStartPosition.CenterScreen;
            try
            {
                if (selfTestDir != null || !File.Exists(BoundsFile)) return;
                string[] p = File.ReadAllText(BoundsFile).Split(',');
                Rectangle r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
                bool visible = false;
                foreach (Screen sc in Screen.AllScreens) if (sc.WorkingArea.IntersectsWith(r)) visible = true;
                if (!visible || r.Width < 600 || r.Height < 400) return;
                StartPosition = FormStartPosition.Manual;
                Bounds = r;
                if (p.Length > 4 && p[4] == "max") WindowState = FormWindowState.Maximized;
            }
            catch (Exception) { }
        }
        void SaveBounds()
        {
            if (selfTestDir != null) return;
            try
            {
                Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                File.WriteAllText(BoundsFile, r.X + "," + r.Y + "," + r.Width + "," + r.Height + "," + (WindowState == FormWindowState.Maximized ? "max" : "normal"));
            }
            catch (Exception) { }
        }
    }
}
