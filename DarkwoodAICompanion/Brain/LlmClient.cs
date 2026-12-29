using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace DarkwoodAICompanion.Brain {
    public class LlmRequest {
        public string SystemPrompt;
        public string UserPrompt;
        public Action<LlmResult> OnDone;
        public string Tag;
        public float BudgetSeconds;
        public float? Temperature;
        public int? MaxTokens;
        public bool? JsonMode;
    }
    public class LlmResult {
        public bool Ok;
        public string Content;
        public string Error;
        public string Model;
        public int StatusCode;
        public float Latency;
    }
    internal class LlmClient {
        private class Completed {
            public int Id;
            public bool Ok;
            public string Content;
            public string Error;
            public string Model;
            public int Code;
            public float Latency;
        }
        private class RawResponse {
            public bool Ok;
            public string Content;
            public string Error;
            public int Code;
            public bool Retryable;
        }
        private class Options {
            public string Url;
            public string Key;
            public float Temperature;
            public int MaxTokens;
            public int TimeoutMs;
            public int BudgetMs;
            public bool UseProxy;
            public string[] Chain;
        }
        private readonly ConcurrentQueue<Completed> _done = new ConcurrentQueue<Completed>();
        private LlmRequest _current;
        private int _requestId;
        private float _startedAt;
        private float _deadline;
        private volatile string _currentModel = "";
        private CancellationTokenSource _cts;
        private volatile HttpWebRequest _activeRequest;
        public bool Busy => _current != null;
        public string CurrentTag => _current != null ? _current.Tag : null;
        public float CurrentAge => _current != null ? Time.realtimeSinceStartup - _startedAt : 0f;
        public string LastError = "";
        public float LastLatency;
        public string LastModel = "";
        public int Calls;
        public int Failures;
        public bool Send(LlmRequest req) {
            if (_current != null) return false;
            _current = req;
            _requestId++;
            _startedAt = Time.realtimeSinceStartup;
            float timeout = Mathf.Clamp(ModConfig.TimeoutSeconds.Value, 5f, 300f);
            float budget = req.BudgetSeconds > 0f ? req.BudgetSeconds : timeout * 2f + 5f;
            _deadline = _startedAt + budget;
            Options opt = SnapshotOptions(timeout, budget);
            _currentModel = opt.Chain[0];
            if (ModConfig.LogPrompts != null && ModConfig.LogPrompts.Value) {
                try {
                    Plugin.Log.LogInfo("[Prompt] tag=" + req.Tag + " model=" + opt.Chain[0] + "\n--- system ---\n" + req.SystemPrompt + "\n--- user ---\n" + req.UserPrompt);
} catch { }
            }
            int id = _requestId;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            Task.Run(() => Run(req, opt, id, token));
            return true;
        }
        private static Options SnapshotOptions(float timeout, float budget) {
            string baseUrl = (ModConfig.BaseUrl.Value ?? "").Trim().TrimEnd('/');
            if (!baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) baseUrl = baseUrl + "/chat/completions";
            return new Options {
                Url = baseUrl, Key = (ModConfig.ResolveApiKey() ?? "").Trim(),
                Temperature = Mathf.Clamp(ModConfig.Temperature.Value, 0f, 1f), MaxTokens = Mathf.Clamp(ModConfig.MaxTokens.Value, 32, 2048),
                TimeoutMs = (int)(timeout * 1000f), BudgetMs = (int)(budget * 1000f), UseProxy = ModConfig.UseSystemProxy.Value, Chain = BuildChain()
            };
        }
        private static string[] BuildChain() {
            var list = new System.Collections.Generic.List<string>();
            AddModel(list, ModConfig.Model.Value);
            AddModel(list, ModConfig.FallbackModel.Value);
            AddModel(list, ModConfig.FallbackModel2.Value);
            if (list.Count == 0) list.Add("glm-4-flash-250414");
            return list.ToArray();
        }
        private static void AddModel(System.Collections.Generic.List<string> list, string m) {
            if (m == null) return;
            m = m.Trim();
            if (m.Length > 0 && !list.Contains(m)) list.Add(m);
        }
        private void Run(LlmRequest req, Options opt, int id, CancellationToken token) {
            var sw = Stopwatch.StartNew();
            string lastError = "unknown";
            int lastCode = 0;
            string lastModel = opt.Chain[0];
            try {
                bool ambient = opt.BudgetMs <= 12000;
                int maxAttempts = 8;
                for (int attempt = 0; attempt < maxAttempts; attempt++) {
                    for (int i = 0; i < opt.Chain.Length; i++) {
                        if (token.IsCancellationRequested) return;
                        int remaining = opt.BudgetMs - (int)sw.ElapsedMilliseconds;
                        if (remaining < 500) {
                            _done.Enqueue(new Completed {
                                Id = id, Ok = false, Error = lastError, Model = lastModel, Code = lastCode, Latency = (float)sw.Elapsed.TotalSeconds
                            });
                            return;
                        }
                        string model = opt.Chain[i];
                        if (ambient && IsSlowGlm(model)) continue;
                        lastModel = model;
                        _currentModel = model;
                        int modelTimeout = IsSlowGlm(model) ? Math.Max(opt.TimeoutMs, 20000) : opt.TimeoutMs;
                        RawResponse r = Post(req, opt, model, Math.Min(modelTimeout, remaining), token);
                        if (token.IsCancellationRequested) return;
                        if (r.Ok) {
                            _done.Enqueue(new Completed {
                                Id = id, Ok = true, Content = r.Content, Model = model, Code = r.Code, Latency = (float)sw.Elapsed.TotalSeconds
                            });
                            return;
                        }
                        lastError = r.Error;
                        lastCode = r.Code;
                        if (!r.Retryable) {
                            _done.Enqueue(new Completed {
                                Id = id, Ok = false, Error = r.Error, Model = model, Code = r.Code, Latency = (float)sw.Elapsed.TotalSeconds
                            });
                            return;
                        }
                    }
                    if (attempt < maxAttempts - 1) {
                        if (lastCode != 0 && attempt >= 2) break;
                        int waitMs = lastCode == 0 ? 150 * (attempt + 1) : 1500 * (attempt + 1);
                        int left = opt.BudgetMs - (int)sw.ElapsedMilliseconds;
                        if (left <= waitMs + 500) break;
                        if (token.WaitHandle.WaitOne(waitMs)) return;
                    }
                }
                _done.Enqueue(new Completed {
                    Id = id, Ok = false, Error = lastError, Model = lastModel, Code = lastCode, Latency = (float)sw.Elapsed.TotalSeconds
                });
} catch (Exception e) {
                _done.Enqueue(new Completed {
                    Id = id, Ok = false, Error = "net: " + e.Message, Model = lastModel, Code = 0, Latency = (float)sw.Elapsed.TotalSeconds
                });
            }
        }
        private static readonly System.Collections.Generic.HashSet<string> _reasoningModels = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private RawResponse Post(LlmRequest req, Options opt, string model, int timeoutMs, CancellationToken token, int? maxTokensOverride = null) {
            HttpWebRequest request = null;
            try {
                Uri uri;
                if (!Uri.TryCreate(opt.Url, UriKind.Absolute, out uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
                    return new RawResponse { Ok = false, Error = "bad base url: " + opt.Url, Code = -1, Retryable = false };
                int maxTokens = maxTokensOverride ?? (req.MaxTokens.HasValue ? Mathf.Clamp(req.MaxTokens.Value, 16, 2048) : opt.MaxTokens);
                if (maxTokensOverride == null && model != null && _reasoningModels.Contains(model)) maxTokens = Math.Max(maxTokens, 1024);
                float temp = req.Temperature.HasValue ? Mathf.Clamp(req.Temperature.Value, 0f, 1.5f) : opt.Temperature;
                string reasoning = (ModConfig.Reasoning != null ? (ModConfig.Reasoning.Value ?? "auto") : "auto").Trim().ToLowerInvariant();
                bool gptOss = model != null && model.IndexOf("gpt-oss", StringComparison.OrdinalIgnoreCase) >= 0;
                bool qwen3 = model != null && model.IndexOf("qwen3", StringComparison.OrdinalIgnoreCase) >= 0;
                if (model != null && model.StartsWith("glm-z1", StringComparison.OrdinalIgnoreCase)) maxTokens = Math.Max(maxTokens, 1024);
                if (gptOss) maxTokens = Math.Max(maxTokens, 1024);
                var body = new JObject {
                    ["model"] = model, ["messages"] = new JArray( new JObject { ["role"] = "system", ["content"] = req.SystemPrompt }, new JObject { ["role"] = "user", ["content"] = req.UserPrompt }
                    ), ["temperature"] = temp, ["max_tokens"] = maxTokens, ["stream"] = false
                };
                if (IsGlmThinkingModel(model)) {
                    if (reasoning == "auto" || reasoning == "off" || reasoning == "low") body["thinking"] = new JObject { ["type"] = "disabled" };
                }
                bool wantJson = req.JsonMode.HasValue
                    ? req.JsonMode.Value
                    : (model != null && (model.StartsWith("glm-", StringComparison.OrdinalIgnoreCase) || model.StartsWith("gpt-", StringComparison.OrdinalIgnoreCase)));
                if (wantJson && model != null && (model.StartsWith("glm-", StringComparison.OrdinalIgnoreCase) || model.StartsWith("gpt-", StringComparison.OrdinalIgnoreCase))) {
                    body["response_format"] = new JObject { ["type"] = "json_object" };
                }
                if (gptOss) {
                    string eff = (reasoning == "medium" || reasoning == "high") ? reasoning : "low";
                    body["reasoning_effort"] = eff;
} else if (qwen3) {
                    if (reasoning == "off") body["reasoning_effort"] = "none";
                    else if (reasoning == "low" || reasoning == "medium" || reasoning == "high") body["reasoning_effort"] = "default";
                }
                byte[] payload = Encoding.UTF8.GetBytes(body.ToString(Formatting.None));
                request = (HttpWebRequest)WebRequest.Create(uri);
                _activeRequest = request;
                request.Method = "POST";
                request.ContentType = "application/json";
                request.ContentLength = payload.Length;
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.KeepAlive = false;
                request.AllowAutoRedirect = false;
                request.UserAgent = "DarkwoodAICompanion/" + Plugin.PluginVersion;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                request.Proxy = opt.UseProxy ? WebRequest.GetSystemWebProxy() : null;
                try { request.ServicePoint.Expect100Continue = false; } catch { }
                if (!string.IsNullOrEmpty(opt.Key)) request.Headers["Authorization"] = "Bearer " + opt.Key;
                using (token.Register(() => { try { request.Abort(); } catch { } })) {
                    using (Stream s = request.GetRequestStream()) s.Write(payload, 0, payload.Length);
                    using (var resp = (HttpWebResponse)request.GetResponse()) using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) {
                        string text = reader.ReadToEnd();
                        int code = (int)resp.StatusCode;
                        string content = ExtractContent(text);
                        if (content == null) {
                            if (maxTokensOverride == null && IsReasoningOverflow(text)) {
                                if (model != null) _reasoningModels.Add(model);
                                int bumped = Math.Max(maxTokens, 1024);
                                if (bumped > maxTokens) return Post(req, opt, model, timeoutMs, token, bumped);
                            }
                            return new RawResponse { Ok = false, Error = "bad response: " + Truncate(text, 240), Code = code, Retryable = true };
                        }
                        return new RawResponse { Ok = true, Content = content, Code = code };
                    }
                }
} catch (WebException we) {
                var resp = we.Response as HttpWebResponse;
                if (resp != null) {
                    int code = (int)resp.StatusCode;
                    string text = "";
                    try {
                        using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) text = reader.ReadToEnd();
} catch { }
                    try { resp.Close(); } catch { }
                    bool retryable = IsRetryableStatus(code, text);
                    return new RawResponse { Ok = false, Error = "http " + code + ": " + Truncate(text, 240), Code = code, Retryable = retryable };
                }
                try { if (we.Response != null) we.Response.Close(); } catch { }
                return new RawResponse { Ok = false, Error = "net: " + we.Status + " " + we.Message, Code = 0, Retryable = true };
} catch (Exception e) {
                return new RawResponse { Ok = false, Error = "net: " + e.Message, Code = 0, Retryable = true };
} finally { if (ReferenceEquals(_activeRequest, request)) _activeRequest = null; }
        }
        public void Update() {
            Completed c;
            while (_done.TryDequeue(out c)) {
                if (_current == null || c.Id != _requestId) continue;
                Finish(c);
            }
            if (_current != null && Time.realtimeSinceStartup > _deadline) {
                CancelActive();
                Finish(new Completed {
                    Id = _requestId, Ok = false, Error = "timeout", Model = _currentModel, Code = 0, Latency = Time.realtimeSinceStartup - _startedAt
                });
            }
        }
        public void CancelSilent() {
            if (_current == null) return;
            _current = null;
            _requestId++;
            CancelActive();
            try { if (_cts != null) { _cts.Dispose(); _cts = null; } } catch { }
        }
        private void CancelActive() {
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { var r = _activeRequest; if (r != null) r.Abort(); } catch { }
        }
        private void Finish(Completed c) {
            var req = _current;
            _current = null;
            try { if (_cts != null) { _cts.Dispose(); _cts = null; } } catch { }
            Calls++;
            LastLatency = c.Latency;
            LastModel = c.Model;
            if (!c.Ok) {
                Failures++;
                LastError = c.Error ?? "unknown";
                Plugin.Log.LogWarning("LLM failed (" + c.Model + "): " + LastError);
} else { LastError = ""; }
            try {
                req.OnDone?.Invoke(new LlmResult {
                    Ok = c.Ok, Content = c.Content, Error = c.Error, Model = c.Model,
                    StatusCode = c.Code, Latency = c.Latency
                });
} catch (Exception e) { Plugin.Log.LogError("LLM callback error: " + e); }
        }
        private static bool IsGlmThinkingModel(string model) {
            if (string.IsNullOrEmpty(model)) return false;
            string m = model.Trim().ToLowerInvariant();
            return m.StartsWith("glm-4.7") || m.StartsWith("glm-4.6") || m.StartsWith("glm-4.5");
        }
        private static bool IsSlowGlm(string model) {
            if (string.IsNullOrEmpty(model)) return false;
            string m = model.Trim().ToLowerInvariant();
            return m.StartsWith("glm-4.7") || m.StartsWith("glm-4.6") || m.StartsWith("glm-4.5") || m.StartsWith("glm-z1");
        }
        private static int ParseErrorCode(string body) {
            try {
                if (string.IsNullOrEmpty(body)) return 0;
                var jo = JObject.Parse(body);
                var err = jo["error"];
                if (err == null) return 0;
                var codeTok = err["code"];
                if (codeTok == null) return 0;
                int c;
                if (int.TryParse(codeTok.ToString(), out c)) return c;
                return 0;
} catch { return 0; }
        }
        private static bool IsRetryableStatus(int code, string body) {
            if (code == 408 || code == 503 || code >= 500) return true;
            int ec = ParseErrorCode(body);
            if (code == 429) {
                if (ec == 1113 || ec == 1309 || ec == 1311 || ec == 1314 || ec == 1315) return false;
                return true;
            }
            if (code == 404) return true;
            if (code == 400) {
                if (ec == 1211 || ec == 1221 || ec == 1222) return true;
                return false;
            }
            return false;
        }
        internal static bool IsReasoningOverflow(string text) {
            try {
                var jo = JObject.Parse(text);
                var choices = jo["choices"] as JArray;
                if (choices == null || choices.Count == 0) return false;
                var ch = choices[0];
                var msg = ch["message"];
                if (msg == null) return false;
                string reasoning = (string)msg["reasoning_content"] ?? (string)msg["reasoning"];
                if (!string.IsNullOrEmpty(reasoning)) return true;
                string finish = (string)ch["finish_reason"];
                return string.Equals(finish, "length", StringComparison.OrdinalIgnoreCase);
} catch { return false; }
        }
        private static string ExtractContent(string text) {
            try {
                var jo = JObject.Parse(text);
                var choices = jo["choices"] as JArray;
                if (choices == null || choices.Count == 0) return null;
                var msg = choices[0]["message"];
                if (msg == null) return null;
                var contentToken = msg["content"];
                string content = null;
                if (contentToken != null) {
                    if (contentToken.Type == JTokenType.Array) {
                        var sb = new StringBuilder();
                        foreach (var part in (JArray)contentToken) sb.Append((string)part["text"] ?? "");
                        content = sb.ToString();
} else { content = (string)contentToken; }
                }
                if (string.IsNullOrWhiteSpace(content)) return null;
                content = Regex.Replace(content, @"<think\b[^>]*>[\s\S]*?</think>", "", RegexOptions.IgnoreCase);
                int open = content.IndexOf("<think", StringComparison.OrdinalIgnoreCase);
                if (open >= 0) content = content.Substring(0, open);
                content = Regex.Replace(content, @"^\s*</think>", "", RegexOptions.IgnoreCase);
                content = content.Trim();
                if (content.Length == 0) return null;
                return content;
} catch { return null; }
        }
        private static string Truncate(string s, int n) {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= n ? s : s.Substring(0, n) + "...";
        }
    }
}