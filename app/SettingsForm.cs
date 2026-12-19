using System;
using System.Drawing;
using System.Windows.Forms;

namespace SboxUi
{
    public class SettingsForm : Form
    {
        Core core;
        TextBox txtHttp, txtSocks, txtClash, txtDns, txtTestUrl;
        ComboBox cmbListen, cmbLevel;
        Button btnOk, btnCancel;
        Label lblNote;
        Label lblHttpCap, lblSocksCap, lblClashCap, lblListen, lblLevel, lblDnsCap, lblTestUrlCap;

        public SettingsForm(Core core)
        {
            this.core = core;
            Text = "设置";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Ui.FontRegular(9f, false);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Theme.S(460), Theme.S(400));

            txtHttp = Ui.MakeTextBox(false, false);
            txtSocks = Ui.MakeTextBox(false, false);
            txtClash = Ui.MakeTextBox(false, false);
            txtDns = Ui.MakeTextBox(false, false);
            txtTestUrl = Ui.MakeTextBox(false, false);

            cmbListen = new ComboBox();
            cmbListen.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbListen.FlatStyle = FlatStyle.Flat;
            cmbListen.BackColor = Color.FromArgb(0x0d, 0x12, 0x19);
            cmbListen.ForeColor = Theme.Text;
            cmbListen.Font = Ui.FontRegular(9f, false);
            cmbListen.Items.AddRange(new object[] { "127.0.0.1（仅本机）", "0.0.0.0（局域网）" });

            cmbLevel = new ComboBox();
            cmbLevel.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbLevel.FlatStyle = FlatStyle.Flat;
            cmbLevel.BackColor = Color.FromArgb(0x0d, 0x12, 0x19);
            cmbLevel.ForeColor = Theme.Text;
            cmbLevel.Font = Ui.FontRegular(9f, false);
            cmbLevel.Items.AddRange(new object[] { "error", "warn", "info", "debug" });

            // load values
            txtHttp.Text = core.Settings.Ports.Http.ToString();
            txtSocks.Text = core.Settings.Ports.Socks.ToString();
            txtClash.Text = core.Settings.Ports.Clash.ToString();
            txtDns.Text = core.Settings.DnsServer;
            txtTestUrl.Text = core.Settings.TestUrl;
            cmbListen.SelectedIndex = core.Settings.Listen == "0.0.0.0" ? 1 : 0;
            int li = cmbLevel.Items.IndexOf(core.Settings.LogLevel ?? "info");
            cmbLevel.SelectedIndex = li >= 0 ? li : 2;

            lblHttpCap = Ui.MakeLabel("HTTP 代理端口", Theme.Muted, 9f, false);
            lblSocksCap = Ui.MakeLabel("SOCKS5 代理端口", Theme.Muted, 9f, false);
            lblClashCap = Ui.MakeLabel("Clash API 端口", Theme.Muted, 9f, false);
            lblListen = Ui.MakeLabel("监听地址", Theme.Muted, 9f, false);
            lblLevel = Ui.MakeLabel("日志等级", Theme.Muted, 9f, false);
            lblDnsCap = Ui.MakeLabel("本地 DNS", Theme.Muted, 9f, false);
            lblTestUrlCap = Ui.MakeLabel("测速 URL", Theme.Muted, 9f, false);
            lblNote = Ui.MakeLabel("运行中保存会自动重启 sing-box 并应用新端口", Theme.Muted, 8f, false);
            btnOk = Ui.MakeBtn("保存", true, 30);
            btnCancel = Ui.MakeBtn("取消", false, 30);
            btnOk.Click += delegate { Save(); };
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = btnOk;
            CancelButton = btnCancel;

            Controls.AddRange(new Control[] { lblHttpCap, txtHttp, lblSocksCap, txtSocks, lblClashCap, txtClash,
                lblListen, cmbListen, lblLevel, cmbLevel, lblDnsCap, txtDns, lblTestUrlCap, txtTestUrl,
                lblNote, btnOk, btnCancel });
            LayoutAll();
            Resize += delegate { LayoutAll(); };
        }

        void LayoutAll()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int pad = Theme.S(18);
            int labelW = Theme.S(110);
            int fieldX = pad + labelW;
            int fieldW = W - fieldX - pad;
            int y = pad;
            int gap = Theme.S(40);

            AddRow(lblHttpCap, txtHttp, y, pad, labelW, fieldX, fieldW); y += gap;
            AddRow(lblSocksCap, txtSocks, y, pad, labelW, fieldX, fieldW); y += gap;
            AddRow(lblClashCap, txtClash, y, pad, labelW, fieldX, fieldW); y += gap;

            lblListen.Location = new Point(pad, y + Theme.S(9));
            cmbListen.SetBounds(fieldX, y + Theme.S(5), fieldW, Theme.S(28)); y += gap;

            lblLevel.Location = new Point(pad, y + Theme.S(9));
            cmbLevel.SetBounds(fieldX, y + Theme.S(5), fieldW, Theme.S(28)); y += gap;

            AddRow(lblDnsCap, txtDns, y, pad, labelW, fieldX, fieldW); y += gap;
            AddRow(lblTestUrlCap, txtTestUrl, y, pad, labelW, fieldX, fieldW); y += gap;

            lblNote.Location = new Point(pad, y + Theme.S(2));
            int by = H - pad - btnOk.Height;
            btnCancel.Location = new Point(W - pad - btnCancel.Width, by);
            btnOk.Location = new Point(btnCancel.Left - Theme.S(8) - btnOk.Width, by);
        }

        void AddRow(Label l, TextBox box, int y, int pad, int labelW, int fieldX, int fieldW)
        {
            l.Location = new Point(pad, y + Theme.S(6));
            box.SetBounds(fieldX, y + Theme.S(2), fieldW, Theme.S(26));
        }

        void Save()
        {
            int http, socks, clash;
            if (!int.TryParse(txtHttp.Text.Trim(), out http) || !int.TryParse(txtSocks.Text.Trim(), out socks) || !int.TryParse(txtClash.Text.Trim(), out clash))
            {
                MessageBox.Show(this, "端口必须是数字", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int[] arr = new int[] { http, socks, clash };
            string[] names = new string[] { "HTTP", "SOCKS5", "Clash API" };
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] < 1 || arr[i] > 65535)
                {
                    MessageBox.Show(this, names[i] + " 端口必须在 1-65535 之间", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            if (http == socks || http == clash || socks == clash)
            {
                MessageBox.Show(this, "端口不能重复", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            core.Settings.Ports.Http = http;
            core.Settings.Ports.Socks = socks;
            core.Settings.Ports.Clash = clash;
            core.Settings.Listen = cmbListen.SelectedIndex == 1 ? "0.0.0.0" : "127.0.0.1";
            core.Settings.LogLevel = cmbLevel.SelectedItem.ToString();
            core.Settings.DnsServer = txtDns.Text.Trim();
            core.Settings.TestUrl = txtTestUrl.Text.Trim();
            core.SaveSettings();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
