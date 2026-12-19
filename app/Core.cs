using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SboxUi
{
    public class Ports
    {
        public int Http = 28081;
        public int Socks = 28082;
        public int Clash = 28083;
    }

    public class Settings
    {
        public Ports Ports = new Ports();
        public string Listen = "127.0.0.1";
        public string LogLevel = "info";
        public string DnsServer = "223.5.5.5";
        public string TestUrl = "https://www.gstatic.com/generate_204";
    }

    public class Core
    {
        public string BaseDir;
        public string DataDir;
        public string BinPath;
        public string ConfigPath;
        public string NodesPath;
        public string SettingsPath;
        public string LogPath;
        public string PidPath;

        public Settings Settings = new Settings();
        public List<Node> Nodes = new List<Node>();
        public string ActiveId;
        public string Version = "";
        public string LastError = "";
        public bool Running;
        public int Pid;

        public event Action<string> LogLine;
        public event Action StateChanged;

        readonly object sync = new object();
        readonly object logSync = new object();
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        Process proc;
        int idCounter;
        bool versionAttempted;

        public Core()
        {
            BaseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!BaseDir.EndsWith("\\")) BaseDir += "\\";
            DataDir = Path.Combine(BaseDir, "data");
            BinPath = Path.Combine(BaseDir, "bin", "sing-box.exe");
            ConfigPath = Path.Combine(DataDir, "config.json");
            NodesPath = Path.Combine(DataDir, "nodes.json");
            SettingsPath = Path.Combine(DataDir, "settings.json");
            LogPath = Path.Combine(DataDir, "singbox.log");
            PidPath = Path.Combine(DataDir, "singbox.pid");
            try { Directory.CreateDirectory(DataDir); }
            catch { }
        }

        // ------------------------------------------------------------ logging

        public void Log(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            try
            {
                lock (logSync)
                {
                    try
                    {
                        if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 5 * 1024 * 1024)
                        {
                            string old = LogPath + ".old";
                            if (File.Exists(old)) File.Delete(old);
                            File.Move(LogPath, old);
                        }
                    }
                    catch { }
                    File.AppendAllText(LogPath, line + Environment.NewLine, Utf8);
                }
            }
            catch { }
            Action<string> h = LogLine;
            if (h != null) h(line);
        }

        void OnStateChanged()
        {
            Action h = StateChanged;
            if (h != null) h();
        }

        // ------------------------------------------------------------ persistence

        public void Load()
        {
            LoadSettings();
            LoadNodes();
            ResolveVersion();
        }

        void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                Dictionary<string, object> j = Jx.Dict(Jx.Parse(File.ReadAllText(SettingsPath, Utf8)));
                if (j == null) return;
                Dictionary<string, object> p = Jx.Dict(j.ContainsKey("ports") ? j["ports"] : null);
                if (p != null)
                {
                    Settings.Ports.Http = Jx.Int(p, "http", Settings.Ports.Http);
                    Settings.Ports.Socks = Jx.Int(p, "socks", Settings.Ports.Socks);
                    Settings.Ports.Clash = Jx.Int(p, "clash", Settings.Ports.Clash);
                }
                string s;
                s = Jx.Str(j, "listen"); if (!string.IsNullOrEmpty(s)) Settings.Listen = s;
                s = Jx.Str(j, "logLevel"); if (!string.IsNullOrEmpty(s)) Settings.LogLevel = s;
                s = Jx.Str(j, "dnsServer"); if (!string.IsNullOrEmpty(s)) Settings.DnsServer = s;
                s = Jx.Str(j, "testUrl"); if (!string.IsNullOrEmpty(s)) Settings.TestUrl = s;
            }
            catch { }
        }

        public void SaveSettings()
        {
            try
            {
                Dictionary<string, object> p = new Dictionary<string, object>();
                p["http"] = Settings.Ports.Http;
                p["socks"] = Settings.Ports.Socks;
                p["clash"] = Settings.Ports.Clash;
                p["web"] = 28080;
                Dictionary<string, object> j = new Dictionary<string, object>();
                j["ports"] = p;
                j["listen"] = Settings.Listen;
                j["logLevel"] = Settings.LogLevel;
                j["dnsServer"] = Settings.DnsServer;
                j["testUrl"] = Settings.TestUrl;
                File.WriteAllText(SettingsPath, Jx.Serialize(j), Utf8);
            }
            catch { }
        }

        void LoadNodes()
        {
            Nodes.Clear();
            ActiveId = null;
            try
            {
                if (!File.Exists(NodesPath)) return;
                Dictionary<string, object> j = Jx.Dict(Jx.Parse(File.ReadAllText(NodesPath, Utf8)));
                if (j == null) return;
                object[] arr = Jx.Arr(j.ContainsKey("nodes") ? j["nodes"] : null);
                if (arr != null)
                {
                    foreach (object o in arr)
                    {
                        Dictionary<string, object> d = Jx.Dict(o);
                        if (d == null) continue;
                        Node n = new Node();
                        n.Id = Jx.Str(d, "id");
                        n.Name = Jx.Str(d, "name");
                        n.Type = Jx.Str(d, "type");
                        n.Link = Jx.Str(d, "link");
                        n.AddedAt = Jx.Long(d, "addedAt", 0);
                        n.Outbound = Jx.Dict(d.ContainsKey("outbound") ? d["outbound"] : null);
                        if (string.IsNullOrEmpty(n.Id) || n.Outbound == null) continue;
                        if (string.IsNullOrEmpty(n.Name)) n.Name = n.Server + ":" + n.Port;
                        Nodes.Add(n);
                    }
                }
                string aid = Jx.Str(j, "activeId");
                if (!string.IsNullOrEmpty(aid) && Nodes.Exists(delegate(Node x) { return x.Id == aid; })) ActiveId = aid;
            }
            catch { }
            if (ActiveId == null && Nodes.Count > 0) ActiveId = Nodes[0].Id;
        }

        public void SaveNodes()
        {
            try
            {
                List<object> arr = new List<object>();
                foreach (Node n in Nodes)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["id"] = n.Id;
                    d["name"] = n.Name;
                    d["type"] = n.Type;
                    d["link"] = n.Link ?? "";
                    d["outbound"] = n.Outbound;
                    d["addedAt"] = n.AddedAt;
                    arr.Add(d);
                }
                Dictionary<string, object> j = new Dictionary<string, object>();
                j["nodes"] = arr.ToArray();
                j["activeId"] = ActiveId;
                File.WriteAllText(NodesPath, Jx.Serialize(j), Utf8);
            }
            catch { }
        }

        // ------------------------------------------------------------ binary

        public bool EnsureBin()
        {
            try
            {
                if (File.Exists(BinPath)) return true;
                string home = Environment.GetEnvironmentVariable("USERPROFILE") ?? Environment.GetEnvironmentVariable("HOME") ?? "";
                List<string> candidates = new List<string>();
                string envBin = Environment.GetEnvironmentVariable("SINGBOX_BIN");
                if (!string.IsNullOrEmpty(envBin)) candidates.Add(envBin);
                candidates.Add(Path.Combine(home, "Downloads", "v2rayN-windows-64", "bin", "sing_box", "sing-box.exe"));
                candidates.Add(Path.Combine(home, "v2rayN", "bin", "sing_box", "sing-box.exe"));
                candidates.Add(Path.Combine(BaseDir, "sing-box.exe"));
                foreach (string c in candidates)
                {
                    try
                    {
                        if (File.Exists(c))
                        {
                            Directory.CreateDirectory(Path.Combine(BaseDir, "bin"));
                            File.Copy(c, BinPath, true);
                            Log("[app] 已从 " + c + " 复制 sing-box 到 bin 目录");
                            return true;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return File.Exists(BinPath);
        }

        void ResolveVersion()
        {
            if (versionAttempted) return;
            Version = "";
            if (!EnsureBin()) return;
            versionAttempted = true;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(BinPath, "version");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    System.Threading.Tasks.Task<string> outTask = p.StandardOutput.ReadToEndAsync();
                    System.Threading.Tasks.Task<string> errTask = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(5000))
                    {
                        try { p.Kill(); } catch { }
                        try { p.WaitForExit(1000); } catch { }
                    }
                    string outText = "";
                    try { outText = outTask.GetAwaiter().GetResult() + errTask.GetAwaiter().GetResult(); } catch { }
                    Match m = Regex.Match(outText, @"sing-box version (\S+)");
                    if (m.Success) Version = m.Groups[1].Value;
                }
            }
            catch { }
        }

        public string DbVersion()
        {
            if (Version.Length > 0) return Version;
            ResolveVersion();
            return Version;
        }

        // ------------------------------------------------------------ orphan cleanup

        /// <summary>If a previous run was force-killed, clean up our leftover sing-box, verifying its command line first.</summary>
        public void CleanupOrphan()
        {
            try
            {
                if (!File.Exists(PidPath)) return;
                string s = File.ReadAllText(PidPath).Trim();
                try { File.Delete(PidPath); }
                catch { }
                int pid;
                if (!int.TryParse(s, out pid) || pid <= 0) return;
                bool alive = false;
                try
                {
                    Process p = Process.GetProcessById(pid);
                    alive = !p.HasExited;
                }
                catch { alive = false; }
                if (!alive) return;

                string cmdLine = GetProcessCommandLine(pid);
                if (cmdLine != null && cmdLine.ToLowerInvariant().Contains(ConfigPath.ToLowerInvariant()))
                {
                    RunTaskkill(pid);
                    Log("[app] 已清理上次残留的 sing-box 进程 (PID=" + pid + ")");
                    Thread.Sleep(400);
                }
            }
            catch { }
        }

        static string GetProcessCommandLine(int pid)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT CommandLine FROM Win32_Process WHERE ProcessId = " + pid))
                {
                    foreach (ManagementBaseObject mo in searcher.Get())
                    {
                        object o = mo["CommandLine"];
                        if (o != null) return o.ToString();
                    }
                }
            }
            catch { }
            return null;
        }

        static void RunTaskkill(int pid)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("taskkill", "/PID " + pid + " /T /F");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi)) { p.WaitForExit(5000); }
            }
            catch { }
        }

        // ------------------------------------------------------------ config

        static bool PortInUse(int port)
        {
            try
            {
                using (TcpClient c = new TcpClient())
                {
                    IAsyncResult ar = c.BeginConnect("127.0.0.1", port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(350)) return false;
                    c.EndConnect(ar);
                    return true;
                }
            }
            catch { return false; }
        }

        public string ValidatePorts()
        {
            int[] arr = new int[] { Settings.Ports.Http, Settings.Ports.Socks, Settings.Ports.Clash };
            string[] names = new string[] { "HTTP", "SOCKS5", "Clash API" };
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] < 1 || arr[i] > 65535) return names[i] + " 端口无效";
            }
            if (arr[0] == arr[1] || arr[0] == arr[2] || arr[1] == arr[2]) return "端口不能重复";
            return null;
        }

        public string ActiveTag()
        {
            if (!string.IsNullOrEmpty(ActiveId) && Nodes.Exists(delegate(Node n) { return n.Id == ActiveId; })) return ActiveId;
            return Nodes.Count > 0 ? Nodes[0].Id : null;
        }

        public void WriteConfig()
        {
            string active = ActiveTag();
            if (active == null) throw new Exception("没有可用节点，请先导入节点");

            List<object> outbounds = new List<object>();
            List<object> nodeTags = new List<object>();
            foreach (Node n in Nodes)
            {
                Dictionary<string, object> ob = Jx.Clone(n.Outbound);
                ob["tag"] = n.Id;
                outbounds.Add(ob);
                nodeTags.Add(n.Id);
            }

            Dictionary<string, object> selector = new Dictionary<string, object>();
            selector["type"] = "selector";
            selector["tag"] = "proxy";
            selector["outbounds"] = nodeTags.ToArray();
            selector["default"] = active;
            selector["interrupt_exist_connections"] = false;

            List<object> allOut = new List<object>();
            allOut.Add(selector);
            allOut.AddRange(outbounds);
            Dictionary<string, object> direct = new Dictionary<string, object>();
            direct["type"] = "direct";
            direct["tag"] = "direct";
            allOut.Add(direct);

            Dictionary<string, object> log = new Dictionary<string, object>();
            log["level"] = string.IsNullOrEmpty(Settings.LogLevel) ? "info" : Settings.LogLevel;
            log["timestamp"] = true;

            Dictionary<string, object> dnsServer = new Dictionary<string, object>();
            dnsServer["type"] = "udp";
            dnsServer["tag"] = "dns-local";
            dnsServer["server"] = string.IsNullOrEmpty(Settings.DnsServer) ? "223.5.5.5" : Settings.DnsServer;
            Dictionary<string, object> dns = new Dictionary<string, object>();
            dns["servers"] = new object[] { dnsServer };

            Dictionary<string, object> inHttp = new Dictionary<string, object>();
            inHttp["type"] = "http";
            inHttp["tag"] = "http-in";
            inHttp["listen"] = Settings.Listen;
            inHttp["listen_port"] = Settings.Ports.Http;
            Dictionary<string, object> inSocks = new Dictionary<string, object>();
            inSocks["type"] = "socks";
            inSocks["tag"] = "socks-in";
            inSocks["listen"] = Settings.Listen;
            inSocks["listen_port"] = Settings.Ports.Socks;

            Dictionary<string, object> route = new Dictionary<string, object>();
            route["final"] = "proxy";
            route["default_domain_resolver"] = "dns-local";
            route["auto_detect_interface"] = false;

            Dictionary<string, object> cache = new Dictionary<string, object>();
            cache["enabled"] = true;
            cache["path"] = Path.Combine(DataDir, "cache.db");
            cache["store_fakeip"] = false;
            Dictionary<string, object> clashApi = new Dictionary<string, object>();
            clashApi["external_controller"] = "127.0.0.1:" + Settings.Ports.Clash;
            Dictionary<string, object> exp = new Dictionary<string, object>();
            exp["cache_file"] = cache;
            exp["clash_api"] = clashApi;

            Dictionary<string, object> cfg = new Dictionary<string, object>();
            cfg["log"] = log;
            cfg["dns"] = dns;
            cfg["inbounds"] = new object[] { inHttp, inSocks };
            cfg["outbounds"] = allOut.ToArray();
            cfg["route"] = route;
            cfg["experimental"] = exp;

            File.WriteAllText(ConfigPath, Jx.Serialize(cfg), Utf8);
        }

        void CheckConfig()
        {
            ProcessStartInfo psi = new ProcessStartInfo(BinPath, "check -c \"" + ConfigPath + "\" -D \"" + DataDir + "\"");
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            StringBuilder sb = new StringBuilder();
            using (Process p = Process.Start(psi))
            {
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) sb.AppendLine(e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) sb.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(15000))
                {
                    try { p.Kill(); } catch { }
                    throw new Exception("配置校验超时");
                }
                p.WaitForExit();
                if (p.ExitCode != 0)
                {
                    string msg = sb.ToString().Trim();
                    if (msg.Length > 1200) msg = msg.Substring(0, 1200);
                    throw new Exception("配置校验失败: " + (msg.Length > 0 ? msg : "sing-box check 失败"));
                }
            }
        }

        // ------------------------------------------------------------ start / stop

        public void Start()
        {
            lock (sync)
            {
                if (Running) return;
                LastError = "";
                if (!EnsureBin()) throw new Exception("未找到 sing-box.exe，请把 sing-box.exe 放到程序目录的 bin 文件夹");
                if (Nodes.Count == 0) throw new Exception("请先导入至少一个节点");

                string portProblem = ValidatePorts();
                if (portProblem != null) throw new Exception(portProblem);

                if (PortInUse(Settings.Ports.Http)) throw new Exception("HTTP 端口 " + Settings.Ports.Http + " 已被占用，请在设置里换一个端口");
                if (PortInUse(Settings.Ports.Socks)) throw new Exception("SOCKS5 端口 " + Settings.Ports.Socks + " 已被占用，请在设置里换一个端口");
                if (PortInUse(Settings.Ports.Clash)) throw new Exception("Clash API 端口 " + Settings.Ports.Clash + " 已被占用，请在设置里换一个端口");

                WriteConfig();
                CheckConfig();

                ProcessStartInfo psi = new ProcessStartInfo(BinPath,
                    "run -c \"" + ConfigPath + "\" -D \"" + DataDir + "\" --disable-color");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardInput = false;
                psi.WorkingDirectory = DataDir;

                Log("[app] 启动 sing-box: " + BinPath);
                Process p = new Process();
                p.StartInfo = psi;
                p.EnableRaisingEvents = true;
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Log(e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Log(e.Data); };
                p.Exited += OnProcExited;
                p.Start();
                proc = p;
                Pid = p.Id;
                try { File.WriteAllText(PidPath, p.Id.ToString()); }
                catch { }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                // give it a moment to fail fast
                Thread.Sleep(350);
                if (p.HasExited)
                {
                    proc = null;
                    Running = false;
                    int code = -1;
                    try { code = p.ExitCode; } catch { }
                    throw new Exception(LastError.Length > 0 ? LastError : ("sing-box 启动后立即退出 (code=" + code + ")，请查看日志"));
                }
                Running = true;

                // wait for clash api
                for (int i = 0; i < 25; i++)
                {
                    if (!Running) break;
                    int status;
                    try
                    {
                        HttpRequest("http://127.0.0.1:" + Settings.Ports.Clash + "/proxies", "GET", null, 1200, out status);
                        if (status == 200) break;
                    }
                    catch { }
                    Thread.Sleep(200);
                }
            }
            OnStateChanged();
        }

        void OnProcExited(object sender, EventArgs e)
        {
            Process p = sender as Process;
            if (p == null) return;
            int code = 0;
            try { code = p.ExitCode; } catch { }
            lock (sync)
            {
                if (!ReferenceEquals(p, proc)) return;
                proc = null;
                Running = false;
                Pid = 0;
                try
                {
                    if (File.Exists(PidPath) && File.ReadAllText(PidPath).Trim() == p.Id.ToString()) File.Delete(PidPath);
                }
                catch { }
                if (code != 0) LastError = "sing-box 退出 code=" + code;
            }
            Log("[app] sing-box 已退出 code=" + code);
            OnStateChanged();
        }

        public void Stop()
        {
            Process p;
            lock (sync)
            {
                p = proc;
                if (p == null)
                {
                    Running = false;
                    return;
                }
                proc = null;
                Running = false;
                Pid = 0;
            }
            try { p.Kill(); }
            catch { }
            try { if (!p.WaitForExit(2500)) RunTaskkill(p.Id); }
            catch { }
            try
            {
                if (File.Exists(PidPath)) File.Delete(PidPath);
            }
            catch { }
            OnStateChanged();
        }

        // ------------------------------------------------------------ clash api

        static string HttpRequest(string url, string method, string body, int timeoutMs, out int status)
        {
            status = 0;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.Proxy = null;
            if (body != null)
            {
                req.ContentType = "application/json";
                byte[] data = Encoding.UTF8.GetBytes(body);
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            }
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    status = (int)resp.StatusCode;
                    return sr.ReadToEnd();
                }
            }
            catch (WebException we)
            {
                HttpWebResponse resp = we.Response as HttpWebResponse;
                if (resp != null)
                {
                    try
                    {
                        using (resp)
                        using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        {
                            status = (int)resp.StatusCode;
                            return sr.ReadToEnd();
                        }
                    }
                    catch { }
                }
                throw;
            }
        }

        public bool SwitchInCore(string id)
        {
            if (!Running) return false;
            try
            {
                int status;
                string body = Jx.Serialize(Jx.Obj("name", id));
                HttpRequest("http://127.0.0.1:" + Settings.Ports.Clash + "/proxies/proxy", "PUT", body, 5000, out status);
                return status >= 200 && status < 300;
            }
            catch { return false; }
        }

        public void TestDelay(string id, out int delay, out string error)
        {
            delay = 0; error = "";
            if (!Running) { error = "sing-box 未运行"; return; }
            try
            {
                string url = Uri.EscapeDataString(Settings.TestUrl ?? "https://www.gstatic.com/generate_204");
                int timeout = 5000;
                int status;
                string resp = HttpRequest("http://127.0.0.1:" + Settings.Ports.Clash + "/proxies/" + Uri.EscapeDataString(id) + "/delay?url=" + url + "&timeout=" + timeout, "GET", null, timeout + 2500, out status);
                if (status == 200)
                {
                    Dictionary<string, object> j = null;
                    try { j = Jx.Dict(Jx.Parse(resp)); }
                    catch { }
                    int d = j != null ? Jx.Int(j, "delay", 0) : 0;
                    if (d > 0) { delay = d; return; }
                }
                string msg = "";
                try
                {
                    Dictionary<string, object> j = Jx.Dict(Jx.Parse(resp));
                    if (j != null) msg = Jx.Str(j, "message");
                }
                catch { }
                error = !string.IsNullOrEmpty(msg) ? msg : ("HTTP " + status);
            }
            catch (Exception e)
            {
                error = e.Message;
            }
        }

        // ------------------------------------------------------------ import

        string NewId()
        {
            idCounter++;
            return "n" + DateTime.UtcNow.Ticks.ToString("x") + idCounter.ToString("x") + Guid.NewGuid().ToString("N").Substring(0, 4);
        }

        public void AddParsed(List<ParsedNode> parsed, out int added, out int dup)
        {
            added = 0; dup = 0;
            HashSet<string> existing = new HashSet<string>();
            foreach (Node n in Nodes) existing.Add(Jx.Serialize(n.Outbound));
            foreach (ParsedNode p in parsed)
            {
                if (p == null || p.Outbound == null) continue;
                string key = Jx.Serialize(p.Outbound);
                if (existing.Contains(key)) { dup++; continue; }
                existing.Add(key);
                Node node = new Node();
                node.Id = NewId();
                node.Name = string.IsNullOrEmpty(p.Name) ? (Jx.Str(p.Outbound, "server") + ":" + Jx.Int(p.Outbound, "server_port", 0)) : p.Name;
                node.Type = !string.IsNullOrEmpty(p.Type) ? p.Type : (Jx.Str(p.Outbound, "type") ?? "");
                node.Link = p.Link ?? "";
                node.Outbound = p.Outbound;
                node.AddedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                Nodes.Add(node);
                added++;
            }
            if (added > 0)
            {
                if (ActiveTag() == null) ActiveId = Nodes.Count > 0 ? Nodes[0].Id : null;
                SaveNodes();
            }
        }

        public string FetchUrl(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.UserAgent = "singbox-ui/2.0 (v2rayN-compatible; clash)";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Proxy = null;
            const int MaxChars = 8 * 1024 * 1024;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
            {
                StringBuilder sb = new StringBuilder();
                char[] buf = new char[8192];
                int n;
                while ((n = sr.Read(buf, 0, buf.Length)) > 0)
                {
                    sb.Append(buf, 0, n);
                    if (sb.Length > MaxChars) throw new Exception("订阅内容过大（超过 8MB）");
                }
                string text = sb.ToString();
                if (!text.Contains("://"))
                {
                    string d = TryB64(text);
                    if (d != null && d.Contains("://")) text = d;
                }
                return text;
            }
        }

        static string TryB64(string s)
        {
            try
            {
                s = (s ?? "").Trim().Replace('-', '+').Replace('_', '/').Replace("\r", "").Replace("\n", "").Replace(" ", "");
                int pad = s.Length % 4;
                if (pad != 0) s += new string('=', 4 - pad);
                byte[] b = Convert.FromBase64String(s);
                return new UTF8Encoding(false, true).GetString(b);
            }
            catch { return null; }
        }

        public bool ImportFromV2rayN(out int added, out int dup, out string error)
        {
            added = 0; dup = 0; error = "";
            string home = Environment.GetEnvironmentVariable("USERPROFILE") ?? Environment.GetEnvironmentVariable("HOME") ?? "";
            string[] candidates = new string[]
            {
                Path.Combine(home, "Downloads", "v2rayN-windows-64", "binConfigs", "config.json"),
                Path.Combine(home, "Downloads", "v2rayN-windows-64", "guiConfigs", "config.json"),
                Path.Combine(home, "v2rayN", "binConfigs", "config.json"),
                Path.Combine(home, "Downloads", "v2rayN", "binConfigs", "config.json"),
            };
            foreach (string f in candidates)
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    Dictionary<string, object> j = Jx.Dict(Jx.Parse(File.ReadAllText(f, Utf8)));
                    if (j == null) continue;
                    object[] obs = Jx.Arr(j.ContainsKey("outbounds") ? j["outbounds"] : null);
                    if (obs == null) continue;
                    List<ParsedNode> list = new List<ParsedNode>();
                    foreach (object o in obs)
                    {
                        Dictionary<string, object> ob = Jx.Dict(o);
                        if (ob == null) continue;
                        string type = Jx.Str(ob, "type");
                        string server = Jx.Str(ob, "server");
                        int port = Jx.Int(ob, "server_port", 0);
                        if (string.IsNullOrEmpty(server) || port <= 0) continue;
                        if (type == "direct" || type == "block" || type == "selector" || type == "urltest") continue;
                        Dictionary<string, object> copy = Jx.Clone(ob);
                        string name = Jx.Str(copy, "tag");
                        if (string.IsNullOrEmpty(name)) name = server + ":" + port;
                        copy.Remove("tag");
                        ParsedNode pn = new ParsedNode();
                        pn.Name = name;
                        pn.Type = type;
                        pn.Link = "";
                        pn.Outbound = copy;
                        list.Add(pn);
                    }
                    if (list.Count == 0) continue;
                    AddParsed(list, out added, out dup);
                    return true;
                }
                catch { }
            }
            error = "未找到 v2rayN 的 sing-box 配置（或其中没有可用节点）";
            return false;
        }

        public void RemoveNode(string id)
        {
            int idx = Nodes.FindIndex(delegate(Node n) { return n.Id == id; });
            if (idx < 0) return;
            Nodes.RemoveAt(idx);
            if (ActiveId == id) ActiveId = Nodes.Count > 0 ? Nodes[0].Id : null;
            SaveNodes();
        }

        public void ClearNodes()
        {
            Nodes.Clear();
            ActiveId = null;
            SaveNodes();
        }
    }
}
