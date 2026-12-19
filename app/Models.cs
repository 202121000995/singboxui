using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace SboxUi
{
    /// <summary>Tiny JSON helper over JavaScriptSerializer (Dictionary&lt;string,object&gt; trees + object[] arrays).</summary>
    public static class Jx
    {
        public static object Parse(string s)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            ser.RecursionLimit = 64;
            return ser.DeserializeObject(s);
        }

        public static string Serialize(object o)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            return ser.Serialize(o);
        }

        public static Dictionary<string, object> Dict(object o)
        {
            if (o == null) return null;
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null) return d;
            return null;
        }

        public static object[] Arr(object o)
        {
            return o as object[];
        }

        public static string Str(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return null;
            string s = v as string;
            if (s != null) return s;
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static bool Has(Dictionary<string, object> d, string key)
        {
            return d != null && d.ContainsKey(key) && d[key] != null;
        }

        public static int Int(Dictionary<string, object> d, string key, int def)
        {
            string s = Str(d, key);
            int v;
            if (s != null && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return def;
        }

        public static long Long(Dictionary<string, object> d, string key, long def)
        {
            string s = Str(d, key);
            long v;
            if (s != null && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return def;
        }

        public static Dictionary<string, object> Obj(params object[] kv)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2)
            {
                string k = (string)kv[i];
                object v = kv[i + 1];
                if (v != null) d[k] = v;
            }
            return d;
        }

        public static Dictionary<string, object> Clone(Dictionary<string, object> d)
        {
            if (d == null) return null;
            return Dict(Jx.Parse(Jx.Serialize(d)));
        }
    }

    public class Node
    {
        public string Id;
        public string Name;
        public string Type;
        public string Link;
        public Dictionary<string, object> Outbound;
        public long AddedAt;
        public int? Delay; // last measured

        public string Server { get { return Outbound != null ? (Jx.Str(Outbound, "server") ?? "") : ""; } }
        public int Port { get { return Outbound != null ? Jx.Int(Outbound, "server_port", 0) : 0; } }
        public string Fields { get { return NodeDescriber.Summarize(Outbound); } }
    }

    public static class NodeDescriber
    {
        public static string Summarize(Dictionary<string, object> ob)
        {
            if (ob == null) return "";
            List<string> parts = new List<string>();
            Dictionary<string, object> tr = Jx.Dict(ob.ContainsKey("transport") ? ob["transport"] : null);
            if (tr != null)
            {
                string tt = Jx.Str(tr, "type");
                if (tt != null) parts.Add(tt);
            }
            Dictionary<string, object> tls = Jx.Dict(ob.ContainsKey("tls") ? ob["tls"] : null);
            if (tls != null && Jx.Str(tls, "enabled") != null)
            {
                string en = Jx.Str(tls, "enabled");
                bool enabled = en != null && en.ToLower() == "true";
                if (enabled)
                {
                    parts.Add(tls.ContainsKey("reality") && tls["reality"] != null ? "reality" : "tls");
                }
            }
            string flow = Jx.Str(ob, "flow");
            if (!string.IsNullOrEmpty(flow)) parts.Add(flow);
            string method = Jx.Str(ob, "method");
            if (!string.IsNullOrEmpty(method)) parts.Add(method);
            return string.Join(" / ", parts.ToArray());
        }
    }

    public class NodeStore
    {
        public List<Node> Nodes = new List<Node>();
        public string ActiveId;
    }
}
