using System;
using System.Collections.Generic;
using System.Text;

namespace SboxUi
{
    public class ParsedNode
    {
        public string Name;
        public string Type;
        public string Link;
        public Dictionary<string, object> Outbound;
    }

    public class ImportResult
    {
        public List<ParsedNode> Nodes = new List<ParsedNode>();
        public List<string> Errors = new List<string>();
    }

    /// <summary>Share-link / subscription parser -> sing-box 1.12+ outbound structures.</summary>
    public static class Parser
    {
        // ------------------------------------------------------------ helpers

        static string SafeB64(string s)
        {
            try
            {
                s = (s ?? "").Trim().Replace('-', '+').Replace('_', '/');
                s = s.Replace("\r", "").Replace("\n", "").Replace(" ", "").Replace("\t", "");
                int pad = s.Length % 4;
                if (pad != 0) s += new string('=', 4 - pad);
                byte[] b = Convert.FromBase64String(s);
                UTF8Encoding enc = new UTF8Encoding(false, true);
                return enc.GetString(b);
            }
            catch { return null; }
        }

        static bool IsTrue(string v)
        {
            if (v == null) return false;
            string s = v.Trim().ToLowerInvariant();
            return s == "1" || s == "true" || s == "yes" || s == "on";
        }

        static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { return Uri.UnescapeDataString(s); }
            catch { return s; }
        }

        static void SplitHostPort(string hp, out string host, out int port)
        {
            host = ""; port = 0;
            hp = (hp ?? "").Trim().TrimEnd('/');
            if (hp.StartsWith("["))
            {
                int i = hp.IndexOf(']');
                if (i < 0) { host = hp; return; }
                host = hp.Substring(1, i - 1);
                if (hp.Length > i + 1 && hp[i + 1] == ':') int.TryParse(hp.Substring(i + 2), out port);
                return;
            }
            int c = hp.LastIndexOf(':');
            if (c < 0) { host = hp; return; }
            host = hp.Substring(0, c);
            int.TryParse(hp.Substring(c + 1), out port);
        }

        static Dictionary<string, string> ParseQuery(string query)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(query)) return d;
            if (query.StartsWith("?")) query = query.Substring(1);
            foreach (string part in query.Split('&'))
            {
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                string k = eq >= 0 ? part.Substring(0, eq) : part;
                string v = eq >= 0 ? part.Substring(eq + 1) : "";
                k = Unesc(k.Replace('+', ' '));
                v = Unesc(v.Replace('+', ' '));
                if (k.Length > 0) d[k] = v;
            }
            return d;
        }

        static string Q(Dictionary<string, string> q, string key)
        {
            string v;
            if (q != null && q.TryGetValue(key, out v)) return v;
            return null;
        }

        static object[] SplitAlpn(string v)
        {
            if (string.IsNullOrEmpty(v)) return null;
            List<object> arr = new List<object>();
            foreach (string p in v.Split(','))
            {
                string t = p.Trim();
                if (t.Length > 0) arr.Add(t);
            }
            return arr.Count > 0 ? arr.ToArray() : null;
        }

        static void Put(Dictionary<string, object> d, string k, object v)
        {
            if (v != null) d[k] = v;
        }

        static Dictionary<string, object> BuildTls(string sni, string alpn, string fingerprint, bool insecure, string realityPbk, string realitySid)
        {
            Dictionary<string, object> tls = new Dictionary<string, object>();
            tls["enabled"] = true;
            if (!string.IsNullOrEmpty(sni)) tls["server_name"] = sni;
            if (insecure) tls["insecure"] = true;
            object[] a = SplitAlpn(alpn);
            if (a != null) tls["alpn"] = a;
            if (!string.IsNullOrEmpty(realityPbk))
            {
                Dictionary<string, object> utls = new Dictionary<string, object>();
                utls["enabled"] = true;
                utls["fingerprint"] = string.IsNullOrEmpty(fingerprint) ? "chrome" : fingerprint;
                tls["utls"] = utls;
                Dictionary<string, object> reality = new Dictionary<string, object>();
                reality["enabled"] = true;
                reality["public_key"] = realityPbk;
                reality["short_id"] = realitySid ?? "";
                tls["reality"] = reality;
            }
            else if (!string.IsNullOrEmpty(fingerprint))
            {
                Dictionary<string, object> utls = new Dictionary<string, object>();
                utls["enabled"] = true;
                utls["fingerprint"] = fingerprint;
                tls["utls"] = utls;
            }
            return tls;
        }

        // returns transport dict; sets unsupported=true for transports sing-box cannot do
        static Dictionary<string, object> BuildTransport(string net, string path, string host, string serviceName, string earlyData, out bool unsupported)
        {
            unsupported = false;
            net = (net ?? "tcp").Trim().ToLowerInvariant();
            if (net.Length == 0 || net == "tcp" || net == "none") return null;
            string p = string.IsNullOrEmpty(path) ? "/" : path;
            if (net == "ws" || net == "websocket")
            {
                Dictionary<string, object> t = new Dictionary<string, object>();
                t["type"] = "ws";
                t["path"] = p;
                if (!string.IsNullOrEmpty(host))
                {
                    Dictionary<string, object> h = new Dictionary<string, object>();
                    h["Host"] = host;
                    t["headers"] = h;
                }
                int ed;
                if (!string.IsNullOrEmpty(earlyData) && int.TryParse(earlyData, out ed) && ed > 0)
                {
                    t["max_early_data"] = ed;
                    t["early_data_header_name"] = "Sec-WebSocket-Protocol";
                }
                return t;
            }
            if (net == "grpc" || net == "gun")
            {
                Dictionary<string, object> t = new Dictionary<string, object>();
                t["type"] = "grpc";
                t["service_name"] = !string.IsNullOrEmpty(serviceName) ? serviceName : (path ?? "");
                return t;
            }
            if (net == "http" || net == "h2")
            {
                Dictionary<string, object> t = new Dictionary<string, object>();
                t["type"] = "http";
                t["path"] = p;
                if (!string.IsNullOrEmpty(host)) t["host"] = new object[] { host };
                return t;
            }
            if (net == "httpupgrade")
            {
                Dictionary<string, object> t = new Dictionary<string, object>();
                t["type"] = "httpupgrade";
                t["path"] = p;
                if (!string.IsNullOrEmpty(host)) t["host"] = host;
                return t;
            }
            unsupported = true;
            return null;
        }

        // Splits "scheme://userinfo@host:port?query#frag" without System.Uri quirks
        static bool SplitUri(string line, out string scheme, out string userinfo, out string host, out int port, out string query, out string fragment)
        {
            scheme = ""; userinfo = ""; host = ""; port = 0; query = ""; fragment = "";
            if (string.IsNullOrEmpty(line)) return false;
            int idx = line.IndexOf("://", StringComparison.Ordinal);
            if (idx <= 0) return false;
            scheme = line.Substring(0, idx).ToLowerInvariant();
            string rest = line.Substring(idx + 3);

            int hash = rest.IndexOf('#');
            if (hash >= 0)
            {
                fragment = Unesc(rest.Substring(hash + 1));
                rest = rest.Substring(0, hash);
            }
            int qm = rest.IndexOf('?');
            if (qm >= 0)
            {
                query = rest.Substring(qm + 1);
                rest = rest.Substring(0, qm);
            }
            rest = rest.TrimEnd('/');
            int at = rest.LastIndexOf('@');
            string hostport;
            if (at >= 0)
            {
                userinfo = rest.Substring(0, at);
                hostport = rest.Substring(at + 1);
            }
            else
            {
                hostport = rest;
            }
            SplitHostPort(hostport, out host, out port);
            return host.Length > 0;
        }

        // ------------------------------------------------------------ protocols

        static ParsedNode ParseVmess(string line)
        {
            string body = line.Substring(8);
            string name = "";
            string raw = body;
            int h = body.IndexOf('#');
            if (h >= 0)
            {
                name = Unesc(body.Substring(h + 1));
                raw = body.Substring(0, h);
            }
            string text = null;
            if (raw.TrimStart().StartsWith("{")) text = raw.Trim();
            else text = SafeB64(raw);
            if (text == null) return null;
            Dictionary<string, object> j;
            try { j = Jx.Dict(Jx.Parse(text)); }
            catch { return null; }
            if (j == null) return null;
            string add = Jx.Str(j, "add");
            string id = Jx.Str(j, "id");
            int port = Jx.Int(j, "port", 0);
            if (string.IsNullOrEmpty(add) || port <= 0 || string.IsNullOrEmpty(id)) return null;
            add = add.Trim('[', ']');

            Dictionary<string, object> ob = new Dictionary<string, object>();
            ob["type"] = "vmess";
            ob["server"] = add;
            ob["server_port"] = port;
            ob["uuid"] = id;
            string scy = Jx.Str(j, "scy");
            ob["security"] = string.IsNullOrEmpty(scy) ? "auto" : scy;
            ob["alter_id"] = Jx.Int(j, "aid", 0);

            string net = Jx.Str(j, "net") ?? "tcp";
            bool unsupported;
            Dictionary<string, object> tr = BuildTransport(net, Jx.Str(j, "path"), Jx.Str(j, "host"), Jx.Str(j, "path"), null, out unsupported);
            if (unsupported) return null;
            if (tr != null) ob["transport"] = tr;

            string tlsMode = (Jx.Str(j, "tls") ?? "").ToLowerInvariant();
            if (tlsMode == "tls")
            {
                string sni = Jx.Str(j, "sni");
                if (string.IsNullOrEmpty(sni)) sni = Jx.Str(j, "host");
                if (string.IsNullOrEmpty(sni)) sni = add;
                ob["tls"] = BuildTls(sni, Jx.Str(j, "alpn"), Jx.Str(j, "fp"),
                    IsTrue(Jx.Str(j, "insecure")) || IsTrue(Jx.Str(j, "allowInsecure")), null, null);
            }
            ParsedNode pn = new ParsedNode();
            pn.Name = !string.IsNullOrEmpty(name) ? name : (Jx.Str(j, "ps") ?? (add + ":" + port));
            pn.Type = "vmess";
            pn.Link = line;
            pn.Outbound = ob;
            return pn;
        }

        static ParsedNode ParseVless(string line)
        {
            string scheme, userinfo, host, query, fragment;
            int port;
            if (!SplitUri(line, out scheme, out userinfo, out host, out port, out query, out fragment)) return null;
            string uuid = Unesc(userinfo);
            if (string.IsNullOrEmpty(uuid)) return null;
            if (port <= 0) port = 443;
            Dictionary<string, string> p = ParseQuery(query);

            Dictionary<string, object> ob = new Dictionary<string, object>();
            ob["type"] = "vless";
            ob["server"] = host;
            ob["server_port"] = port;
            ob["uuid"] = uuid;
            string flow = Q(p, "flow");
            if (!string.IsNullOrEmpty(flow)) ob["flow"] = flow;

            string sec = (Q(p, "security") ?? "none").ToLowerInvariant();
            if (sec == "tls" || sec == "reality")
            {
                string sni = Q(p, "sni");
                if (string.IsNullOrEmpty(sni)) sni = Q(p, "peer");
                if (string.IsNullOrEmpty(sni)) sni = host;
                string fp = Q(p, "fp");
                if (string.IsNullOrEmpty(fp) && sec == "reality") fp = "chrome";
                string pbk = null, sid = "";
                if (sec == "reality")
                {
                    pbk = Q(p, "pbk");
                    if (string.IsNullOrEmpty(pbk)) return null;
                    sid = Q(p, "sid") ?? "";
                }
                bool insecure = IsTrue(Q(p, "allowInsecure")) || IsTrue(Q(p, "insecure"));
                ob["tls"] = BuildTls(sni, Q(p, "alpn"), fp, insecure, pbk, sid);
            }
            bool unsupported;
            Dictionary<string, object> tr = BuildTransport(Q(p, "type") ?? "tcp", Q(p, "path"), Q(p, "host"), Q(p, "serviceName"), Q(p, "ed"), out unsupported);
            if (unsupported) return null;
            if (tr != null) ob["transport"] = tr;

            ParsedNode pn = new ParsedNode();
            pn.Name = !string.IsNullOrEmpty(fragment) ? fragment : (host + ":" + port);
            pn.Type = "vless";
            pn.Link = line;
            pn.Outbound = ob;
            return pn;
        }

        static ParsedNode ParseTrojan(string line)
        {
            string scheme, userinfo, host, query, fragment;
            int port;
            if (!SplitUri(line, out scheme, out userinfo, out host, out port, out query, out fragment)) return null;
            string password = Unesc(userinfo);
            if (string.IsNullOrEmpty(password)) return null;
            if (port <= 0) port = 443;
            Dictionary<string, string> p = ParseQuery(query);

            Dictionary<string, object> ob = new Dictionary<string, object>();
            ob["type"] = "trojan";
            ob["server"] = host;
            ob["server_port"] = port;
            ob["password"] = password;

            string sec = (Q(p, "security") ?? "tls").ToLowerInvariant();
            if (sec != "none")
            {
                string sni = Q(p, "sni");
                if (string.IsNullOrEmpty(sni)) sni = Q(p, "peer");
                if (string.IsNullOrEmpty(sni)) sni = host;
                string fp = Q(p, "fp");
                string pbk = null, sid = "";
                if (sec == "reality")
                {
                    pbk = Q(p, "pbk");
                    sid = Q(p, "sid") ?? "";
                    if (!string.IsNullOrEmpty(pbk) && string.IsNullOrEmpty(fp)) fp = "chrome";
                }
                bool insecure = IsTrue(Q(p, "allowInsecure")) || IsTrue(Q(p, "insecure"));
                ob["tls"] = BuildTls(sni, Q(p, "alpn"), fp, insecure, pbk, sid);
            }
            bool unsupported;
            Dictionary<string, object> tr = BuildTransport(Q(p, "type") ?? "tcp", Q(p, "path"), Q(p, "host"), Q(p, "serviceName"), null, out unsupported);
            if (unsupported) return null;
            if (tr != null) ob["transport"] = tr;

            ParsedNode pn = new ParsedNode();
            pn.Name = !string.IsNullOrEmpty(fragment) ? fragment : (host + ":" + port);
            pn.Type = "trojan";
            pn.Link = line;
            pn.Outbound = ob;
            return pn;
        }

        static ParsedNode ParseSS(string line)
        {
            int start = line.IndexOf("://", StringComparison.Ordinal);
            if (start < 0) return null;
            string rest = line.Substring(start + 3);
            string name = "";
            int h = rest.IndexOf('#');
            if (h >= 0)
            {
                name = Unesc(rest.Substring(h + 1));
                rest = rest.Substring(0, h);
            }
            string query = "";
            int q = rest.IndexOf('?');
            if (q >= 0)
            {
                query = rest.Substring(q + 1);
                rest = rest.Substring(0, q);
            }
            string method = "", password = "", host = "";
            int port = 0;
            if (rest.Contains("@"))
            {
                int at = rest.LastIndexOf('@');
                string userinfo = rest.Substring(0, at);
                string hp = rest.Substring(at + 1).TrimEnd('/');
                try { userinfo = Uri.UnescapeDataString(userinfo); }
                catch { }
                if (!userinfo.Contains(":"))
                {
                    string d = SafeB64(userinfo);
                    if (d == null || !d.Contains(":")) return null;
                    userinfo = d;
                }
                int ci = userinfo.IndexOf(':');
                method = userinfo.Substring(0, ci);
                password = userinfo.Substring(ci + 1);
                SplitHostPort(hp, out host, out port);
            }
            else
            {
                string d = SafeB64(rest);
                if (d == null) return null;
                int at = d.LastIndexOf('@');
                if (at < 0) return null;
                string up = d.Substring(0, at);
                string hp = d.Substring(at + 1);
                int ci = up.IndexOf(':');
                if (ci < 0) return null;
                method = up.Substring(0, ci);
                password = up.Substring(ci + 1);
                SplitHostPort(hp, out host, out port);
            }
            if (method.Length == 0 || password.Length == 0 || host.Length == 0 || port <= 0) return null;
            host = host.Trim('[', ']');

            Dictionary<string, object> ob = new Dictionary<string, object>();
            ob["type"] = "shadowsocks";
            ob["server"] = host;
            ob["server_port"] = port;
            ob["method"] = method;
            ob["password"] = password;

            if (!string.IsNullOrEmpty(query))
            {
                Dictionary<string, string> sp = ParseQuery(query);
                string pluginRaw = Q(sp, "plugin");
                if (!string.IsNullOrEmpty(pluginRaw))
                {
                    string[] parts = pluginRaw.Split(';');
                    string pname = parts[0].Trim();
                    if (pname == "simple-obfs") pname = "obfs-local";
                    if (pname != "obfs-local" && pname != "v2ray-plugin") return null;
                    ob["plugin"] = pname;
                    if (parts.Length > 1)
                    {
                        List<string> opts = new List<string>();
                        for (int i = 1; i < parts.Length; i++) opts.Add(parts[i]);
                        ob["plugin_opts"] = string.Join(";", opts.ToArray());
                    }
                }
            }
            ParsedNode pn = new ParsedNode();
            pn.Name = !string.IsNullOrEmpty(name) ? name : (host + ":" + port);
            pn.Type = "shadowsocks";
            pn.Link = line;
            pn.Outbound = ob;
            return pn;
        }

        static ParsedNode ParseHysteria2(string line)
        {
            string scheme, userinfo, host, query, fragment;
            int port;
            if (!SplitUri(line, out scheme, out userinfo, out host, out port, out query, out fragment)) return null;
            if (port <= 0) port = 443;
            string password;
            int colon = userinfo.IndexOf(':');
            if (colon >= 0) password = Unesc(userinfo.Substring(0, colon)) + ":" + Unesc(userinfo.Substring(colon + 1));
            else password = Unesc(userinfo);
            Dictionary<string, string> p = ParseQuery(query);

            Dictionary<string, object> ob = new Dictionary<string, object>();
            ob["type"] = "hysteria2";
            ob["server"] = host;
            ob["server_port"] = port;
            ob["password"] = password ?? "";

            string obfs = Q(p, "obfs");
            if (!string.IsNullOrEmpty(obfs) && obfs != "none")
            {
                Dictionary<string, object> o = new Dictionary<string, object>();
                o["type"] = obfs;
                o["password"] = Q(p, "obfs-password") ?? Q(p, "obfs_password") ?? "";
                ob["obfs"] = o;
            }
            string sni = Q(p, "sni");
            if (string.IsNullOrEmpty(sni)) sni = Q(p, "peer");
            if (string.IsNullOrEmpty(sni)) sni = host;
            bool insecure = IsTrue(Q(p, "insecure")) || IsTrue(Q(p, "allowInsecure"));
            ob["tls"] = BuildTls(sni, Q(p, "alpn"), Q(p, "fp"), insecure, null, null);

            string mport = Q(p, "mport");
            if (!string.IsNullOrEmpty(mport))
            {
                List<object> ports = new List<object>();
                foreach (string part in mport.Split(','))
                {
                    string t = part.Trim().Replace('-', ':');
                    if (t.Length > 0) ports.Add(t);
                }
                if (ports.Count > 0) ob["server_ports"] = ports.ToArray();
            }
            ParsedNode pn = new ParsedNode();
            pn.Name = !string.IsNullOrEmpty(fragment) ? fragment : (host + ":" + port);
            pn.Type = "hysteria2";
            pn.Link = line;
            pn.Outbound = ob;
            return pn;
        }

        static ParsedNode ParseTuic(string line)
        {
            string scheme, userinfo, host, query, fragment;
            int port;
            if (!SplitUri(line, out scheme, out userinfo, out host, out port, out query, out fragment)) return null;
            if (port <= 0) port = 443;
            int colon = userinfo.IndexOf(':');
            if (colon < 0) return null;
            string uuid = Unesc(userinfo.Substring(0, colon));
            string password = Unesc(userinfo.Substring(colon + 1));
            if (uuid.Length == 0) return null;
            Dictionary<string, string> p = ParseQuery(query);

            Dictionary<string, object> ob = new Dictionary<string, object>();
            ob["type"] = "tuic";
            ob["server"] = host;
            ob["server_port"] = port;
            ob["uuid"] = uuid;
            ob["password"] = password;
            string cc = Q(p, "congestion_control") ?? Q(p, "congestion-control");
            if (!string.IsNullOrEmpty(cc)) ob["congestion_control"] = cc;
            string urm = Q(p, "udp_relay_mode") ?? Q(p, "udp-relay-mode");
            if (!string.IsNullOrEmpty(urm)) ob["udp_relay_mode"] = urm;
            if (IsTrue(Q(p, "disable_sni"))) ob["disable_sni"] = true;
            string sni = Q(p, "sni");
            if (string.IsNullOrEmpty(sni)) sni = host;
            string alpn = Q(p, "alpn");
            if (string.IsNullOrEmpty(alpn)) alpn = "h3";
            bool insecure = IsTrue(Q(p, "allow_insecure")) || IsTrue(Q(p, "insecure")) || IsTrue(Q(p, "allowInsecure"));
            ob["tls"] = BuildTls(sni, alpn, Q(p, "fp"), insecure, null, null);

            ParsedNode pn = new ParsedNode();
            pn.Name = !string.IsNullOrEmpty(fragment) ? fragment : (host + ":" + port);
            pn.Type = "tuic";
            pn.Link = line;
            pn.Outbound = ob;
            return pn;
        }

        static ParsedNode ParseAnyTls(string line)
        {
            string scheme, userinfo, host, query, fragment;
            int port;
            if (!SplitUri(line, out scheme, out userinfo, out host, out port, out query, out fragment)) return null;
            if (port <= 0) port = 443;
            string password = Unesc(userinfo);
            if (password.Length == 0) return null;
            Dictionary<string, string> p = ParseQuery(query);

            Dictionary<string, object> ob = new Dictionary<string, object>();
            ob["type"] = "anytls";
            ob["server"] = host;
            ob["server_port"] = port;
            ob["password"] = password;
            string sni = Q(p, "sni");
            if (string.IsNullOrEmpty(sni)) sni = host;
            bool insecure = IsTrue(Q(p, "insecure")) || IsTrue(Q(p, "allowInsecure")) || IsTrue(Q(p, "allow_insecure"));
            ob["tls"] = BuildTls(sni, Q(p, "alpn"), Q(p, "fp"), insecure, null, null);

            ParsedNode pn = new ParsedNode();
            pn.Name = !string.IsNullOrEmpty(fragment) ? fragment : (host + ":" + port);
            pn.Type = "anytls";
            pn.Link = line;
            pn.Outbound = ob;
            return pn;
        }

        // ------------------------------------------------------------ public api

        public static ParsedNode ParseLink(string line)
        {
            line = (line ?? "").Trim();
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) return null;
            int idx = line.IndexOf("://", StringComparison.Ordinal);
            if (idx <= 0) return null;
            string scheme = line.Substring(0, idx).ToLowerInvariant();
            try
            {
                switch (scheme)
                {
                    case "vmess": return ParseVmess(line);
                    case "vless": return ParseVless(line);
                    case "trojan": return ParseTrojan(line);
                    case "ss": return ParseSS(line);
                    case "hysteria2":
                    case "hy2": return ParseHysteria2(line);
                    case "tuic": return ParseTuic(line);
                    case "anytls": return ParseAnyTls(line);
                    default: return null;
                }
            }
            catch { return null; }
        }

        static List<ParsedNode> ParseOutboundJson(string text)
        {
            List<ParsedNode> res = new List<ParsedNode>();
            object parsed;
            try { parsed = Jx.Parse(text); }
            catch { return res; }
            List<object> arr = new List<object>();
            Dictionary<string, object> one = Jx.Dict(parsed);
            if (one != null)
            {
                object obsObj;
                if (one.TryGetValue("outbounds", out obsObj) && Jx.Arr(obsObj) != null)
                {
                    arr.AddRange(Jx.Arr(obsObj));
                }
                else arr.Add(one);
            }
            else if (Jx.Arr(parsed) != null)
            {
                arr.AddRange(Jx.Arr(parsed));
            }
            foreach (object o in arr)
            {
                Dictionary<string, object> ob = Jx.Dict(o);
                if (ob == null) continue;
                string type = Jx.Str(ob, "type");
                string server = Jx.Str(ob, "server");
                int port = Jx.Int(ob, "server_port", 0);
                if (string.IsNullOrEmpty(type) || string.IsNullOrEmpty(server) || port <= 0) continue;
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
                res.Add(pn);
            }
            return res;
        }

        public static ImportResult ImportText(string text)
        {
            ImportResult result = new ImportResult();
            if (string.IsNullOrEmpty(text)) return result;
            string t = text.Trim();
            if (t.Length == 0) return result;

            // whole blob may be a base64 subscription
            if (!t.Contains("://") && !t.StartsWith("{") && !t.StartsWith("["))
            {
                bool looksB64 = true;
                foreach (char c in t)
                {
                    if (!(char.IsLetterOrDigit(c) || c == '+' || c == '/' || c == '=' || c == '-' || c == '_' || char.IsWhiteSpace(c))) { looksB64 = false; break; }
                }
                if (looksB64)
                {
                    string d = SafeB64(t);
                    if (d != null && d.Contains("://")) t = d.Trim();
                }
            }

            // raw sing-box outbound json
            if (t.StartsWith("{") || t.StartsWith("["))
            {
                List<ParsedNode> jsNodes = ParseOutboundJson(t);
                if (jsNodes.Count > 0)
                {
                    result.Nodes.AddRange(jsNodes);
                    return result;
                }
            }

            foreach (string rawLine in t.Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#")) continue;
                if (!line.Contains("://"))
                {
                    string d = SafeB64(line);
                    if (d != null && d.Contains("://"))
                    {
                        foreach (string sub in d.Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
                        {
                            string s = sub.Trim();
                            if (s.Length == 0) continue;
                            ParsedNode n1 = ParseLink(s);
                            if (n1 != null) result.Nodes.Add(n1);
                            else result.Errors.Add(Trunc(s, 60));
                        }
                        continue;
                    }
                    result.Errors.Add(Trunc(line, 60));
                    continue;
                }
                ParsedNode n = ParseLink(line);
                if (n != null) result.Nodes.Add(n);
                else result.Errors.Add(Trunc(line, 60));
            }
            return result;
        }

        static string Trunc(string s, int max)
        {
            if (s == null) return "";
            return s.Length <= max ? s : s.Substring(0, max);
        }
    }
}
