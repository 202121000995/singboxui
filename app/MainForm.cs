using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SboxUi
{
    public class MainForm : Form
    {
        Core core = new Core();
        bool busy = false;

        Label lblTitle, lblDot, lblStatus;
        Button btnStart, btnStop, btnRestart;
        Panel proxyCard;
        Label lblHttpCap, lblHttpAddr, lblSocksCap, lblSocksAddr, lblCurNode;
        Button btnCopyHttp, btnCopySocks;
        Panel toolbar;
        Button btnImport, btnDelayAll, btnClear, btnSettings;
        Label lblToast;
        NodeListPanel list;
        Panel logPanel;
        Label lblLogCap;
        Button btnClearLog;
        TextBox txtLog;
        Panel statusBar;
        Label lblVer, lblDataDir;
        Timer toastTimer;

        public MainForm()
        {
            Text = "sing-box 本地代理";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Ui.FontRegular(9f, false);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Theme.S(800), Theme.S(640));
            MinimumSize = new Size(Theme.S(720), Theme.S(540));
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            BuildControls();
            LayoutAll();

            core.LogLine += OnCoreLog;
            core.StateChanged += OnCoreStateChanged;

            Load += OnMainLoad;
            FormClosing += OnMainClosing;
        }

        void BuildControls()
        {
            lblTitle = Ui.MakeLabel("sing-box 本地代理", Theme.Text, 12f, true);
            lblDot = new Label();
            lblDot.AutoSize = false;
            lblDot.Size = new Size(Theme.S(18), Theme.S(18));
            lblDot.Text = "●";
            lblDot.TextAlign = ContentAlignment.MiddleCenter;
            lblDot.Font = Ui.FontRegular(11f, false);
            lblDot.ForeColor = Color.FromArgb(0x55, 0x60, 0x6e);
            lblDot.BackColor = Color.Transparent;
            lblStatus = Ui.MakeLabel("已停止", Theme.Muted, 8.5f, false);

            btnStart = Ui.MakeBtn("启动", true, 30);
            btnStop = Ui.MakeBtn("停止", false, 30);
            btnRestart = Ui.MakeBtn("重启", false, 30);
            btnStart.Click += delegate { DoStart(); };
            btnStop.Click += delegate { DoStop(null); };
            btnRestart.Click += delegate { DoRestart(); };

            proxyCard = new Panel();
            proxyCard.BackColor = Theme.Panel;
            proxyCard.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, proxyCard.Width - 1, proxyCard.Height - 1);
            };
            lblHttpCap = Ui.MakeLabel("HTTP 代理", Theme.Muted, 8f, false);
            lblHttpAddr = Ui.MakeLabel("127.0.0.1:28081", Theme.Text, 10.5f, true);
            lblHttpAddr.Font = Ui.FontMono(10.5f);
            lblSocksCap = Ui.MakeLabel("SOCKS5 代理", Theme.Muted, 8f, false);
            lblSocksAddr = Ui.MakeLabel("127.0.0.1:28082", Theme.Text, 10.5f, true);
            lblSocksAddr.Font = Ui.FontMono(10.5f);
            lblCurNode = Ui.MakeLabel("当前节点：-", Theme.Muted, 8.5f, false);
            lblCurNode.AutoSize = false;
            lblCurNode.AutoEllipsis = true;
            btnCopyHttp = Ui.MakeSmallBtn("复制", Theme.Text);
            btnCopySocks = Ui.MakeSmallBtn("复制", Theme.Text);
            btnCopyHttp.Click += delegate { CopyToClipboard(lblHttpAddr.Text); };
            btnCopySocks.Click += delegate { CopyToClipboard(lblSocksAddr.Text); };
            proxyCard.Controls.AddRange(new Control[] { lblHttpCap, lblHttpAddr, btnCopyHttp, lblSocksCap, lblSocksAddr, btnCopySocks, lblCurNode });

            toolbar = new Panel();
            toolbar.BackColor = Theme.Bg;
            btnImport = Ui.MakeBtn("导入节点", true, 30);
            btnDelayAll = Ui.MakeBtn("全部测速", false, 30);
            btnClear = Ui.MakeBtn("清空节点", false, 30);
            btnSettings = Ui.MakeBtn("设置", false, 30);
            lblToast = Ui.MakeLabel("", Theme.Muted, 8.5f, false);
            btnImport.Click += delegate { OpenImport(); };
            btnDelayAll.Click += delegate { TestDelays(null, false, true); };
            btnClear.Click += delegate { ClearAll(); };
            btnSettings.Click += delegate { OpenSettings(); };
            toolbar.Controls.AddRange(new Control[] { btnImport, btnDelayAll, btnClear, btnSettings, lblToast });

            list = new NodeListPanel();
            list.SelectRequested += OnSelectNode;
            list.TestRequested += delegate(string id) { TestDelays(new List<string> { id }, false, false); };
            list.DeleteRequested += OnDeleteNode;

            logPanel = new Panel();
            logPanel.BackColor = Theme.Panel;
            lblLogCap = Ui.MakeLabel("日志", Theme.Muted, 8f, false);
            btnClearLog = Ui.MakeSmallBtn("清空", Theme.Muted);
            btnClearLog.Click += delegate { txtLog.Clear(); };
            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.BackColor = System.Drawing.Color.FromArgb(0x0a, 0x0e, 0x14);
            txtLog.ForeColor = System.Drawing.Color.FromArgb(0xb8, 0xc4, 0xd0);
            txtLog.Font = Ui.FontMono(8.5f);
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.WordWrap = true;
            txtLog.TabStop = false;
            logPanel.Controls.AddRange(new Control[] { lblLogCap, btnClearLog, txtLog });

            statusBar = new Panel();
            statusBar.BackColor = Theme.Bg;
            lblVer = Ui.MakeLabel("sing-box", Theme.Muted, 8f, false);
            lblDataDir = Ui.MakeLabel("", Theme.Muted, 8f, false);
            lblDataDir.AutoSize = false;
            lblDataDir.TextAlign = ContentAlignment.MiddleRight;
            lblDataDir.AutoEllipsis = true;
            statusBar.Controls.AddRange(new Control[] { lblVer, lblDataDir });

            Controls.AddRange(new Control[] { lblTitle, lblDot, lblStatus, btnStart, btnStop, btnRestart,
                proxyCard, toolbar, list, logPanel, statusBar });

            toastTimer = new Timer();
            toastTimer.Interval = 3500;
            toastTimer.Tick += delegate { toastTimer.Stop(); lblToast.Text = ""; };

            Resize += delegate { LayoutAll(); };
        }

        void LayoutAll()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int pad = Theme.S(16);
            int headerH = Theme.S(52);

            int ty = (headerH - lblTitle.Height) / 2;
            lblTitle.Location = new Point(pad, ty);
            int x = lblTitle.Right + Theme.S(16);
            lblDot.Location = new Point(x, (headerH - lblDot.Height) / 2);
            lblStatus.Location = new Point(lblDot.Right, ty + Theme.S(3));

            int bx = W - pad;
            btnRestart.Location = new Point(bx - btnRestart.Width, (headerH - btnRestart.Height) / 2);
            bx -= btnRestart.Width + Theme.S(8);
            btnStop.Location = new Point(bx - btnStop.Width, (headerH - btnStop.Height) / 2);
            bx -= btnStop.Width + Theme.S(8);
            btnStart.Location = new Point(bx - btnStart.Width, (headerH - btnStart.Height) / 2);

            int cardY = headerH;
            int cardH = Theme.S(102);
            proxyCard.Bounds = new Rectangle(0, cardY, W, cardH);
            int innerPad = Theme.S(18);
            int colW = (W - innerPad * 2 - Theme.S(16)) / 2;
            int col1 = innerPad, col2 = innerPad + colW + Theme.S(16);
            lblHttpCap.Location = new Point(col1, Theme.S(14));
            lblHttpAddr.Location = new Point(col1, Theme.S(32));
            btnCopyHttp.Location = new Point(col1 + colW - btnCopyHttp.Width, Theme.S(34));
            lblSocksCap.Location = new Point(col2, Theme.S(14));
            lblSocksAddr.Location = new Point(col2, Theme.S(32));
            btnCopySocks.Location = new Point(col2 + colW - btnCopySocks.Width, Theme.S(34));
            lblCurNode.Location = new Point(innerPad, Theme.S(68));
            lblCurNode.Size = new Size(W - innerPad * 2, Theme.S(20));

            int tbY = cardY + cardH + Theme.S(10);
            int tbH = Theme.S(34);
            toolbar.Bounds = new Rectangle(0, tbY, W, tbH);
            int bty = (tbH - btnImport.Height) / 2;
            int tbx = pad;
            btnImport.Location = new Point(tbx, bty); tbx += btnImport.Width + Theme.S(8);
            btnDelayAll.Location = new Point(tbx, bty); tbx += btnDelayAll.Width + Theme.S(8);
            btnClear.Location = new Point(tbx, bty); tbx += btnClear.Width + Theme.S(14);
            lblToast.Location = new Point(tbx, bty + Theme.S(6));
            btnSettings.Location = new Point(W - pad - btnSettings.Width, bty);

            int sbH = Theme.S(26);
            int logH = Theme.S(132);
            statusBar.Bounds = new Rectangle(0, H - sbH, W, sbH);
            lblVer.Location = new Point(pad, (sbH - lblVer.Height) / 2);
            lblDataDir.Location = new Point(pad + lblVer.Width + Theme.S(16), (sbH - lblDataDir.Height) / 2);
            lblDataDir.Size = new Size(Math.Max(10, W - lblDataDir.Left - pad), lblDataDir.Height);

            logPanel.Bounds = new Rectangle(0, statusBar.Top - logH - Theme.S(8), W, logH);
            lblLogCap.Location = new Point(pad, Theme.S(6));
            btnClearLog.Location = new Point(W - pad - btnClearLog.Width, Theme.S(2));
            txtLog.Bounds = new Rectangle(pad, Theme.S(26), W - pad * 2, Math.Max(10, logH - Theme.S(32)));

            int listY = tbY + tbH + Theme.S(2);
            int listH = Math.Max(0, logPanel.Top - listY - Theme.S(8));
            list.Bounds = new Rectangle(0, listY, W, listH);
        }

        void OnMainLoad(object sender, EventArgs e)
        {
            core.Load();
            UpdateUi();

            // cleanup leftover sing-box (verified), then auto-start if nodes exist
            System.Threading.Tasks.Task.Run(delegate
            {
                core.CleanupOrphan();
                Post(delegate
                {
                    if (core.Nodes.Count > 0) DoStart();
                    else ShowToast("粘贴节点链接或订阅链接开始使用");
                });
            });
        }

        void OnMainClosing(object sender, FormClosingEventArgs e)
        {
            try { core.Stop(); } catch { }
        }

        // ------------------------------------------------------------ posting / logging

        void Post(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); }
            catch { }
        }

        void OnCoreLog(string line)
        {
            Post(delegate { AppendLog(line); });
        }

        void OnCoreStateChanged()
        {
            Post(UpdateUi);
        }

        void AppendLog(string line)
        {
            if (txtLog.IsDisposed) return;
            try
            {
                if (txtLog.TextLength > 180000)
                {
                    txtLog.Text = txtLog.Text.Substring(txtLog.TextLength / 2);
                }
                txtLog.AppendText(line + "\r\n");
                txtLog.SelectionStart = txtLog.TextLength;
                txtLog.ScrollToCaret();
            }
            catch { }
        }

        // ------------------------------------------------------------ ui state

        void UpdateUi()
        {
            if (IsDisposed) return;
            bool running = core.Running;
            lblDot.ForeColor = busy ? Theme.Warn : (running ? Theme.Ok : (core.LastError.Length > 0 ? Theme.Err : Color.FromArgb(0x55, 0x60, 0x6e)));
            string st;
            if (busy) st = "处理中…";
            else if (running) st = "运行中";
            else st = core.LastError.Length > 0 ? "已停止（上次出错）" : "已停止";
            lblStatus.Text = st;

            btnStart.Enabled = !running && !busy;
            btnStop.Enabled = running && !busy;
            btnRestart.Enabled = core.Nodes.Count > 0 && !busy;
            btnImport.Enabled = !busy;
            btnSettings.Enabled = !busy;
            btnClear.Enabled = !busy && core.Nodes.Count > 0;
            btnDelayAll.Enabled = !busy && running;

            lblHttpAddr.Text = core.Settings.Listen + ":" + core.Settings.Ports.Http;
            lblSocksAddr.Text = core.Settings.Listen + ":" + core.Settings.Ports.Socks;

            Node active = null;
            if (!string.IsNullOrEmpty(core.ActiveId))
            {
                active = core.Nodes.Find(delegate(Node n) { return n.Id == core.ActiveId; });
            }
            if (active == null && core.Nodes.Count > 0) active = core.Nodes[0];
            lblCurNode.Text = "当前节点：" + (active != null ? active.Name + "  (" + active.Type + "  " + active.Server + ":" + active.Port + ")" : "未选择");

            list.SetData(core.Nodes, active != null ? active.Id : null, running);

            string ver = core.DbVersion();
            lblVer.Text = "sing-box " + (ver.Length > 0 ? "v" + ver : "未就绪");
            lblDataDir.Text = "数据目录：" + core.DataDir;
        }

        void ShowToast(string text)
        {
            lblToast.Text = text;
            toastTimer.Stop();
            toastTimer.Start();
        }

        void ShowError(string msg)
        {
            MessageBox.Show(this, msg, "出错了", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        void CopyToClipboard(string text)
        {
            try
            {
                Clipboard.SetText(text);
                ShowToast("已复制 " + text);
            }
            catch { ShowToast("复制失败"); }
        }

        // ------------------------------------------------------------ actions

        void DoStart()
        {
            if (busy) return;
            if (core.Nodes.Count == 0) { ShowToast("请先导入节点"); return; }
            busy = true;
            core.LastError = "";
            UpdateUi();
            System.Threading.Tasks.Task.Run(delegate
            {
                string err = null;
                try { core.Start(); }
                catch (Exception ex) { err = ex.Message; core.LastError = ex.Message; core.Log("[app] 启动失败: " + ex.Message); }
                Post(delegate
                {
                    busy = false;
                    UpdateUi();
                    if (err != null) ShowError(err);
                    else
                    {
                        ShowToast("代理已启动");
                        string id = core.ActiveTag();
                        if (id != null) TestDelays(new List<string> { id }, true, false);
                    }
                });
            });
        }

        void DoStop(Action after)
        {
            if (busy) return;
            busy = true;
            UpdateUi();
            System.Threading.Tasks.Task.Run(delegate
            {
                try { core.Stop(); }
                catch { }
                Post(delegate
                {
                    busy = false;
                    UpdateUi();
                    ShowToast("代理已停止");
                    if (after != null) after();
                });
            });
        }

        void DoRestart()
        {
            if (busy) return;
            if (core.Nodes.Count == 0) { ShowToast("请先导入节点"); return; }
            busy = true;
            UpdateUi();
            System.Threading.Tasks.Task.Run(delegate
            {
                string err = null;
                try
                {
                    core.Stop();
                    core.Start();
                }
                catch (Exception ex) { err = ex.Message; core.LastError = ex.Message; core.Log("[app] 重启失败: " + ex.Message); }
                Post(delegate
                {
                    busy = false;
                    UpdateUi();
                    if (err != null) ShowError(err);
                    else
                    {
                        ShowToast("已重启");
                        string id = core.ActiveTag();
                        if (id != null) TestDelays(new List<string> { id }, true, false);
                    }
                });
            });
        }

        void OnSelectNode(string id)
        {
            if (busy) return;
            core.ActiveId = id;
            core.SaveNodes();
            UpdateUi();
            if (!core.Running)
            {
                ShowToast("已选择节点（启动后生效）");
                return;
            }
            ShowToast("正在切换节点…");
            System.Threading.Tasks.Task.Run(delegate
            {
                bool ok = core.SwitchInCore(id);
                Post(delegate
                {
                    if (ok)
                    {
                        ShowToast("已切换节点");
                        TestDelays(new List<string> { id }, true, false);
                    }
                    else DoRestart();
                });
            });
        }

        void OnDeleteNode(string id)
        {
            if (busy) return;
            Node n = core.Nodes.Find(delegate(Node x) { return x.Id == id; });
            if (n == null) return;
            string name = n.Name;
            if (MessageBox.Show(this, "删除节点「" + name + "」？", "确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            bool wasRunning = core.Running;
            Action act = delegate
            {
                core.RemoveNode(id);
                UpdateUi();
                if (wasRunning && core.Nodes.Count > 0) DoStart();
                else ShowToast("节点已删除");
            };
            if (wasRunning) DoStop(act);
            else act();
        }

        void ClearAll()
        {
            if (busy) return;
            if (core.Nodes.Count == 0) return;
            if (MessageBox.Show(this, "确定清空全部 " + core.Nodes.Count + " 个节点？", "确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            bool wasRunning = core.Running;
            Action act = delegate
            {
                core.ClearNodes();
                UpdateUi();
                ShowToast("已清空节点");
            };
            if (wasRunning) DoStop(act);
            else act();
        }

        void OpenImport()
        {
            using (ImportForm f = new ImportForm(core))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    UpdateUi();
                    string msg = "已导入 " + f.Added + " 个节点";
                    if (f.Dup > 0) msg += "，跳过重复 " + f.Dup + " 个";
                    ShowToast(msg);
                    if (f.Added > 0 && core.Nodes.Count > 0)
                    {
                        if (core.Running) DoRestart();
                        else DoStart();
                    }
                }
            }
        }

        void OpenSettings()
        {
            bool wasRunning = core.Running;
            using (SettingsForm f = new SettingsForm(core))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    UpdateUi();
                    if (wasRunning) DoRestart();
                    else ShowToast("设置已保存");
                }
            }
        }

        void TestDelays(List<string> ids, bool silent, bool all)
        {
            if (busy) return;
            if (!core.Running) { ShowToast("请先启动代理"); return; }
            List<string> targets = new List<string>();
            if (ids != null && ids.Count > 0) targets.AddRange(ids);
            else
            {
                foreach (Node n in core.Nodes) targets.Add(n.Id);
            }
            if (targets.Count == 0) return;
            if (!silent) ShowToast("正在测速…");
            Dictionary<string, int?> results = new Dictionary<string, int?>();
            System.Threading.Tasks.Task.Run(delegate
            {
                object rsync = new object();
                System.Threading.Tasks.Parallel.ForEach(targets, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, delegate(string id)
                {
                    int d;
                    string err;
                    core.TestDelay(id, out d, out err);
                    lock (rsync) results[id] = d > 0 ? (int?)d : null;
                });
                Post(delegate
                {
                    foreach (KeyValuePair<string, int?> kv in results)
                    {
                        Node n = core.Nodes.Find(delegate(Node nn) { return nn.Id == kv.Key; });
                        if (n != null) n.Delay = kv.Value;
                    }
                    list.Invalidate();
                    UpdateUi();
                    if (!silent)
                    {
                        int ok = 0;
                        foreach (KeyValuePair<string, int?> kv in results) if (kv.Value.HasValue) ok++;
                        ShowToast("测速完成：" + ok + "/" + results.Count + " 可用");
                    }
                });
            });
        }
    }
}
