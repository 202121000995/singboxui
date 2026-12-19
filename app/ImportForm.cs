using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SboxUi
{
    public class ImportForm : Form
    {
        Core core;
        public int Added, Dup, Invalid;

        TextBox txtText, txtUrl;
        Button btnOk, btnCancel, btnFetch, btnV2;
        Label lblHint, lblUrlCap, lblResult;
        bool working = false;

        public ImportForm(Core core)
        {
            this.core = core;
            Text = "导入节点";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Ui.FontRegular(9f, false);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Theme.S(660), Theme.S(500));

            lblHint = Ui.MakeLabel("粘贴节点分享链接（vmess / vless / trojan / ss / hysteria2 / tuic / anytls），可多行，也支持整段 base64 订阅或 sing-box 出站 JSON", Theme.Muted, 8.5f, false);
            lblHint.AutoSize = false;
            txtText = Ui.MakeTextBox(true, true);
            txtText.MaxLength = 0;

            lblUrlCap = Ui.MakeLabel("订阅链接", Theme.Muted, 8.5f, false);
            txtUrl = Ui.MakeTextBox(false, false);
            btnFetch = Ui.MakeBtn("抓取订阅", false, 28);
            btnFetch.Click += delegate { FetchSubscription(); };

            lblResult = Ui.MakeLabel("", Theme.Muted, 8.5f, false);
            btnV2 = Ui.MakeBtn("从 v2rayN 当前配置导入", false, 30);
            btnOk = Ui.MakeBtn("导入", true, 30);
            btnCancel = Ui.MakeBtn("取消", false, 30);
            btnV2.Click += delegate { ImportFromV2(); };
            btnOk.Click += delegate { DoImport(txtText.Text); };
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = btnOk;
            CancelButton = btnCancel;
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (working) e.Cancel = true; };

            Controls.AddRange(new Control[] { lblHint, txtText, lblUrlCap, txtUrl, btnFetch, lblResult, btnV2, btnOk, btnCancel });
            LayoutAll();
            Resize += delegate { LayoutAll(); };
        }

        void LayoutAll()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int pad = Theme.S(16);
            lblHint.Location = new Point(pad, Theme.S(12));
            lblHint.Size = new Size(W - pad * 2, Theme.S(36));
            txtText.Bounds = new Rectangle(pad, Theme.S(52), W - pad * 2, Theme.S(268));

            lblUrlCap.Location = new Point(pad, Theme.S(332));
            int fetchW = btnFetch.Width;
            txtUrl.Bounds = new Rectangle(pad, Theme.S(350), W - pad * 2 - fetchW - Theme.S(8), Theme.S(26));
            btnFetch.Location = new Point(W - pad - fetchW, Theme.S(348));

            lblResult.Location = new Point(pad, Theme.S(396));
            lblResult.Size = new Size(W - pad * 2, Theme.S(20));

            int by = H - pad - btnOk.Height;
            btnCancel.Location = new Point(W - pad - btnCancel.Width, by);
            btnOk.Location = new Point(btnCancel.Left - Theme.S(8) - btnOk.Width, by);
            btnV2.Location = new Point(pad, by + Theme.S(2));
        }

        void SetWorking(bool w)
        {
            working = w;
            btnOk.Enabled = !w;
            btnFetch.Enabled = !w;
            btnV2.Enabled = !w;
            btnCancel.Enabled = !w;
            Cursor = w ? Cursors.WaitCursor : Cursors.Default;
        }

        void FetchSubscription()
        {
            if (working) return;
            string url = txtUrl.Text.Trim();
            if (url.Length == 0)
            {
                MessageBox.Show(this, "请输入订阅链接", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SetWorking(true);
            lblResult.Text = "正在抓取订阅…";
            Task.Run(delegate
            {
                string text = null, err = null;
                try { text = core.FetchUrl(url); }
                catch (Exception e) { err = e.Message; }
                Post(delegate
                {
                    SetWorking(false);
                    if (err != null)
                    {
                        lblResult.Text = "";
                        MessageBox.Show(this, "订阅抓取失败：" + err, "出错", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    lblResult.Text = "";
                    txtText.Text = text;
                    DoImport(text);
                });
            });
        }

        void ImportFromV2()
        {
            if (working) return;
            int added, dup;
            string err;
            bool ok = core.ImportFromV2rayN(out added, out dup, out err);
            if (!ok)
            {
                MessageBox.Show(this, err, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Added = added; Dup = dup; Invalid = 0;
            DialogResult = DialogResult.OK;
            Close();
        }

        void DoImport(string text)
        {
            string t = (text ?? "").Trim();
            if (t.Length == 0)
            {
                MessageBox.Show(this, "请先粘贴节点链接，或填写订阅链接后点「抓取订阅」", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ImportResult r = Parser.ImportText(t);
            Invalid = r.Errors.Count;
            if (r.Nodes.Count == 0)
            {
                string sample = r.Errors.Count > 0 ? "\r\n\r\n无法识别示例：" + string.Join("\r\n", r.Errors.GetRange(0, Math.Min(3, r.Errors.Count)).ToArray()) : "";
                MessageBox.Show(this, "未识别到有效节点链接。支持 vmess / vless / trojan / ss / hysteria2 / tuic / anytls 分享链接。" + sample, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int added, dup;
            core.AddParsed(r.Nodes, out added, out dup);
            Added = added; Dup = dup;
            DialogResult = DialogResult.OK;
            Close();
        }

        void Post(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); }
            catch { }
        }
    }
}
