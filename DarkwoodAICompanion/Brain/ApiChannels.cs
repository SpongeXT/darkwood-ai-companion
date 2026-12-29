using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace DarkwoodAICompanion {
    public class ApiChannel {
        public string Name = "";
        public string BaseUrl = "";
        public string ApiKey = "";
        public string Model = "";
        public string FallbackModel = "";
        public string FallbackModel2 = "";
        public string Reasoning = "auto";
        public bool UseProxy = false;
        public string AsrModel = "";
    }
    internal static class ApiChannels {
        public static readonly List<ApiChannel> List = new List<ApiChannel>();
        public static string ActiveName = "";
        public static string ActiveVoiceName = "";
        private static readonly ConcurrentQueue<Action> _main = new ConcurrentQueue<Action>();
        public static bool Fetching;
        public static string FetchError = "";
        public static List<string> FetchedModels = new List<string>();
        public static string FetchedFor = "";
        public static void Update() {
            Action a;
            while (_main.TryDequeue(out a)) { try { a(); } catch { } }
        }
        public static ApiChannel Active {
            get {
                for (int i = 0; i < List.Count; i++) if (List[i].Name == ActiveName) return List[i];
                return List.Count > 0 ? List[0] : null;
            }
        }
        public static ApiChannel ActiveVoice {
            get {
                if (!string.IsNullOrEmpty(ActiveVoiceName)) { for (int i = 0; i < List.Count; i++) if (List[i].Name == ActiveVoiceName) return List[i]; }
                return Active;
            }
        }
        public static string ResolveVoiceBaseUrl() {
            var vc = ActiveVoice;
            if (vc != null && !string.IsNullOrEmpty(vc.BaseUrl)) return vc.BaseUrl.TrimEnd('/');
            return (ModConfig.BaseUrl.Value ?? "").TrimEnd('/');
        }
        public static string ResolveVoiceApiKey() {
            var vc = ActiveVoice;
            if (vc != null && !string.IsNullOrEmpty(vc.ApiKey)) return vc.ApiKey.Trim();
            return ModConfig.ResolveApiKey();
        }
        public static bool ResolveVoiceUseProxy() {
            var vc = ActiveVoice;
            if (vc != null) return vc.UseProxy;
            return ModConfig.UseSystemProxy.Value;
        }
        public static string ResolveVoiceAsrModel() {
            var vc = ActiveVoice;
            if (vc != null && !string.IsNullOrEmpty(vc.AsrModel)) return vc.AsrModel.Trim();
            return ModConfig.VoiceAsrModel != null && !string.IsNullOrEmpty(ModConfig.VoiceAsrModel.Value) ? ModConfig.VoiceAsrModel.Value : "glm-asr-2512";
        }
        public static string FilePath {
            get {
                try { return Path.Combine(BepInEx.Paths.ConfigPath, "dwai_channels.json"); } catch { return ""; }
            }
        }
        public static void Init() {
            List.Clear();
            ActiveName = "";
            ActiveVoiceName = "";
            try {
                string fp = FilePath;
                if (!string.IsNullOrEmpty(fp) && File.Exists(fp)) {
                    var root = JObject.Parse(File.ReadAllText(fp));
                    ActiveName = (string)root["active"] ?? "";
                    ActiveVoiceName = (string)root["activeVoice"] ?? "";
                    var arr = root["channels"] as JArray;
                    if (arr != null) {
                        foreach (var t in arr) {
                            var c = new ApiChannel();
                            c.Name = (string)t["name"] ?? "";
                            c.BaseUrl = (string)t["baseUrl"] ?? "";
                            c.ApiKey = (string)t["apiKey"] ?? "";
                            c.Model = (string)t["model"] ?? "";
                            c.FallbackModel = (string)t["fallback"] ?? "";
                            c.FallbackModel2 = (string)t["fallback2"] ?? "";
                            c.Reasoning = (string)t["reasoning"] ?? "auto";
                            c.UseProxy = t["proxy"] != null && (bool)t["proxy"];
                            c.AsrModel = (string)t["asr"] ?? "";
                            if (!string.IsNullOrEmpty(c.Name)) List.Add(c);
                        }
                    }
                }
} catch { }
            if (List.Count == 0) {
                var c = new ApiChannel {
                    Name = DefaultNameFor(ModConfig.BaseUrl.Value), BaseUrl = ModConfig.BaseUrl.Value ?? "", ApiKey = ModConfig.ApiKey.Value ?? "", Model = ModConfig.Model.Value ?? "",
                    FallbackModel = ModConfig.FallbackModel.Value ?? "", FallbackModel2 = ModConfig.FallbackModel2.Value ?? "",
                    Reasoning = ModConfig.Reasoning != null ? (ModConfig.Reasoning.Value ?? "auto") : "auto", UseProxy = ModConfig.UseSystemProxy.Value,
                    AsrModel = ModConfig.VoiceAsrModel != null ? (ModConfig.VoiceAsrModel.Value ?? "") : ""
                };
                List.Add(c);
                ActiveName = c.Name;
                Save();
            }
            if (Active == null) ActiveName = List[0].Name;
            if (string.IsNullOrEmpty(ActiveVoiceName) || !List.Exists(x => x.Name == ActiveVoiceName)) ActiveVoiceName = ActiveName;
            Apply(Active);
        }
        public static string DefaultNameFor(string baseUrl) {
            string u = (baseUrl ?? "").ToLowerInvariant();
            if (u.Contains("groq.com")) return "Groq";
            if (u.Contains("bigmodel.cn")) return "智谱";
            if (u.Contains("openai.com")) return "OpenAI";
            if (u.Contains("deepseek.com")) return "DeepSeek";
            if (u.Contains("siliconflow")) return "SiliconFlow";
            if (u.Contains("openrouter")) return "OpenRouter";
            try { var h = new Uri(u).Host; if (!string.IsNullOrEmpty(h)) return h; } catch { }
            return "渠道";
        }
        public static void Save() {
            try {
                var arr = new JArray();
                foreach (var c in List) {
                    arr.Add(new JObject {
                        ["name"] = c.Name, ["baseUrl"] = c.BaseUrl, ["apiKey"] = c.ApiKey, ["model"] = c.Model,
                        ["fallback"] = c.FallbackModel, ["fallback2"] = c.FallbackModel2, ["reasoning"] = c.Reasoning, ["proxy"] = c.UseProxy,
                        ["asr"] = c.AsrModel
                    });
                }
                var root = new JObject { ["active"] = ActiveName ?? "", ["activeVoice"] = ActiveVoiceName ?? ActiveName ?? "", ["channels"] = arr };
                string fp = FilePath;
                if (!string.IsNullOrEmpty(fp)) File.WriteAllText(fp, root.ToString(Formatting.Indented));
} catch { }
            Plugin.SaveConfig();
        }
        public static void Apply(ApiChannel c) {
            if (c == null) return;
            ActiveName = c.Name;
            ModConfig.BaseUrl.Value = c.BaseUrl ?? "";
            ModConfig.ApiKey.Value = c.ApiKey ?? "";
            ModConfig.Model.Value = c.Model ?? "";
            ModConfig.FallbackModel.Value = c.FallbackModel ?? "";
            ModConfig.FallbackModel2.Value = c.FallbackModel2 ?? "";
            if (ModConfig.Reasoning != null) ModConfig.Reasoning.Value = string.IsNullOrEmpty(c.Reasoning) ? "auto" : c.Reasoning;
            ModConfig.UseSystemProxy.Value = c.UseProxy;
            Save();
        }
        public static void ApplyVoice(ApiChannel c) {
            if (c == null) return;
            ActiveVoiceName = c.Name;
            if (ModConfig.VoiceAsrModel != null && !string.IsNullOrEmpty(c.AsrModel)) ModConfig.VoiceAsrModel.Value = c.AsrModel;
            Save();
        }
        public static void Activate(string name) {
            for (int i = 0; i < List.Count; i++) {
                if (List[i].Name == name) { Apply(List[i]); return; }
            }
        }
        public static void ActivateVoice(string name) {
            for (int i = 0; i < List.Count; i++) {
                if (List[i].Name == name) { ApplyVoice(List[i]); return; }
            }
        }
        public static string UniqueName(string baseName) {
            string n = string.IsNullOrWhiteSpace(baseName) ? "渠道" : baseName.Trim();
            string candidate = n;
            int k = 2;
            while (List.Exists(x => x.Name == candidate)) { candidate = n + " " + k; k++; }
            return candidate;
        }
        public static ApiChannel Clone(ApiChannel c) {
            if (c == null) return new ApiChannel();
            return new ApiChannel {
                Name = c.Name, BaseUrl = c.BaseUrl, ApiKey = c.ApiKey, Model = c.Model,
                FallbackModel = c.FallbackModel, FallbackModel2 = c.FallbackModel2, Reasoning = c.Reasoning, UseProxy = c.UseProxy,
                AsrModel = c.AsrModel
            };
        }
        public static void FetchModels(ApiChannel c) {
            if (c == null || Fetching) return;
            Fetching = true;
            FetchError = "";
            FetchedModels = new List<string>();
            FetchedFor = c.Name;
            string baseUrl = (c.BaseUrl ?? "").Trim().TrimEnd('/');
            string key = (c.ApiKey ?? "").Trim();
            bool proxy = c.UseProxy;
            Task.Run(() => {
                string err = null;
                var ids = new List<string>();
                try {
                    string url = baseUrl;
                    if (!url.EndsWith("/models", StringComparison.OrdinalIgnoreCase)) url = url + "/models";
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Timeout = 15000;
                    req.ReadWriteTimeout = 15000;
                    req.UserAgent = "DarkwoodAICompanion/1.0.0";
                    req.Accept = "application/json";
                    req.Proxy = proxy ? WebRequest.GetSystemWebProxy() : null;
                    if (!string.IsNullOrEmpty(key)) req.Headers["Authorization"] = "Bearer " + key;
                    using (var resp = (HttpWebResponse)req.GetResponse()) using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) {
                        string text = reader.ReadToEnd();
                        var jo = JObject.Parse(text);
                        var data = jo["data"] as JArray;
                        if (data != null) {
                            foreach (var m in data) {
                                string id = (string)m["id"];
                                if (!string.IsNullOrEmpty(id)) ids.Add(id);
                            }
} else if (jo["models"] is JArray) {
                            foreach (var m in (JArray)jo["models"]) {
                                string id = (string)m["id"] ?? (string)m["name"];
                                if (!string.IsNullOrEmpty(id)) ids.Add(id);
                            }
                        }
                    }
                    ids.Sort(StringComparer.OrdinalIgnoreCase);
} catch (WebException we) {
                    err = we.Message;
                    try {
                        if (we.Response != null) {
                            using (var rs = we.Response.GetResponseStream()) using (var sr = new StreamReader(rs, Encoding.UTF8)) {
                                string body = sr.ReadToEnd();
                                if (body.Length > 160) body = body.Substring(0, 160);
                                err += " " + body;
                            }
                        }
} catch { }
} catch (Exception e) { err = e.Message; }
                _main.Enqueue(() => {
                    Fetching = false;
                    FetchError = err ?? "";
                    FetchedModels = ids;
                    if (err != null) Plugin.Log.LogWarning("[Api] fetch models failed: " + err);
                });
            });
        }
    }
}