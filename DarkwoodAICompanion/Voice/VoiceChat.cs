using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DarkwoodAICompanion.Brain;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class VoiceChat {
        public static string Status = "off";
        public static string LastHeard = "";
        public static float LastHeardAt;
        public static int Recognitions;
        public static int Failures;
        public static string LastError = "";
        public static float LastRms;
        public static bool Speaking => _source != null && _source.isPlaying;
        public static bool Busy => _asrBusy || _ttsBusy;
        private const int SampleRate = 16000;
        private const int FrameSamples = 800;
        private const int PreRollFrames = 8;
        private static AudioSource _source;
        private static AudioClip _micClip;
        private static bool _micStarted;
        private static int _micPos;
        private static float _nextMicRetry;
        private static readonly float[] _frame = new float[FrameSamples];
        private static readonly List<float> _utterance = new List<float>(SampleRate * 12);
        private static readonly Queue<float[]> _preRoll = new Queue<float[]>();
        private static bool _inSpeech;
        private static float _lastVoiceAt;
        private static float _speechStartAt;
        private static float _noiseFloor = 0.004f;
        private static bool _pttWasDown;
        private static bool _asrBusy;
        private static bool _ttsBusy;
        private static volatile int _asrSeq;
        private static bool _lastPttMode;
        private static int _ttsSeq;
        private static string _pendingTts;
        private static readonly ConcurrentQueue<Action> _main = new ConcurrentQueue<Action>();
        private static float _nextStatusLog;
        private static string _lastLoggedError;
        private static bool _zhipuTtsBroken;
        private static string _sapiScriptPath;
        public static void Init() {
            try {
                var go = new GameObject("DWAI_Voice");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = false;
                _source.spatialBlend = 0f;
                _source.volume = 1f;
} catch (Exception e) { LastError = "audio init: " + e.Message; }
        }
        public static void Shutdown() { ResetSession(); }
        internal static void ResetSession() {
            CancelInput();
            _nextMicRetry = 0f;
            _pendingTts = null;
            ++_ttsSeq;
            _ttsBusy = false;
            LastHeard = LastError = "";
            LastHeardAt = 0f;
            Status = "off";
            try { if (_source != null) _source.Stop(); } catch { }
        }
        private static void CancelInput() {
            if (_micStarted) StopListening();
            if (_asrBusy) {
                ++_asrSeq;
                _asrBusy = false;
            }
        }
        public static void Speak(string text) {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (ModConfig.VoiceTts == null || !ModConfig.VoiceTts.Value) return;
            string t = text.Trim();
            if (t.Length > 220) t = t.Substring(0, 220);
            _pendingTts = t;
        }
        public static void TestSpeak() { _pendingTts = "能听见吗？我是你的同伴。"; }
        public static bool ListeningActive(bool voiceEnabled, bool pushToTalk) { return voiceEnabled || pushToTalk; }
        public static bool VadActive(bool voiceEnabled, bool pushToTalk) { return voiceEnabled && !pushToTalk; }
        public static bool PushToTalkMode { get { return ModConfig.VoicePushToTalk != null && ModConfig.VoicePushToTalk.Value; } }
        public static string ListeningStatus(bool pttMode, bool pttDown, bool inSpeech) {
            if (pttDown) return "listening (hold)";
            if (inSpeech) return "hearing…";
            if (pttMode) return "push-to-talk";
            return "listening";
        }
        private static KeyCode VoiceKeyCode() {
            return ModConfig.ParseKey(ModConfig.VoiceKey != null ? ModConfig.VoiceKey.Value : "V", KeyCode.V);
        }
        public static void Update() {
            bool voiceOn = ModConfig.VoiceEnabled != null && ModConfig.VoiceEnabled.Value;
            bool pttOn = PushToTalkMode;
            bool listening = ListeningActive(voiceOn, pttOn);
            bool ttsOn = ModConfig.VoiceTts != null && ModConfig.VoiceTts.Value;
            float now = Time.unscaledTime;
            bool inGame = !Core.mainMenu && !Core.loadingGame && !Core.Paused && Player.Instance != null && Player.Instance.alive && !Player.Instance.dying;
            // Invalidate old recognition results before draining the main-thread queue.
            if (!listening || !inGame || pttOn != _lastPttMode) CancelInput();
            _lastPttMode = pttOn;
            while (_main.TryDequeue(out var act)) {
                try { act(); } catch (Exception e) { LastError = e.Message; }
            }
            bool typing = (ChatWindow.Visible && ChatWindow.InputFocused) || (ModMenu.Visible && ModMenu.NameFocused) || ModMenu.CapturingKey;
            if (!listening && inGame && !typing && Input.GetKeyDown(VoiceKeyCode())) {
                ModMenu.Toast(Loc.T("语音已关闭：F10 → 语音，打开「按住说话」或「语音聊天」", "Voice is off: F10 → Voice, turn on \"Push to talk\" or \"Voice chat\""));
            }
            if (listening && inGame) UpdateListening(now);
            else Status = listening ? "paused" : "off";
            if (ttsOn || _pendingTts != null) UpdateTts(now);
            if (now >= _nextStatusLog && !string.IsNullOrEmpty(LastError) && LastError != _lastLoggedError) {
                _nextStatusLog = now + 10f;
                _lastLoggedError = LastError;
                Plugin.Log.LogWarning("[Voice] " + LastError);
            }
        }
        private static string TtsEngine() {
            string e = ModConfig.VoiceTtsEngine != null ? (ModConfig.VoiceTtsEngine.Value ?? "auto").Trim().ToLowerInvariant() : "auto";
            if (e != "zhipu" && e != "sapi") e = "auto";
            return e;
        }
        private static void UpdateTts(float now) {
            if (_pendingTts != null && !_ttsBusy) {
                string text = _pendingTts;
                _pendingTts = null;
                string engine = TtsEngine();
                bool useZhipu = engine == "zhipu" || (engine == "auto" && !_zhipuTtsBroken && !string.IsNullOrEmpty(ApiChannels.ResolveVoiceApiKey()));
                _ttsBusy = true;
                int seq = ++_ttsSeq;
                Task.Run(() => RunTts(text, seq, useZhipu));
            }
        }
        private static void UpdateListening(float now) {
            bool pttMode = PushToTalkMode;
            KeyCode pttKey = VoiceKeyCode();
            bool typing = (ChatWindow.Visible && ChatWindow.InputFocused) || (ModMenu.Visible && ModMenu.NameFocused) || ModMenu.CapturingKey;
            bool pttDown = !typing && Input.GetKey(pttKey);
            bool uiBlocked = ModMenu.Visible && ModMenu.NameFocused;
            bool ttsBusy = _ttsBusy || Speaking || _pendingTts != null;
            if (pttMode && (!pttDown || _asrBusy || ttsBusy)) {
                if (_micStarted) {
                    try {
                        if (_pttWasDown && !typing && !_asrBusy && !ttsBusy) {
                            // Drain the last complete frames before releasing the recording device.
                            ReadMicFrames(now, true, true);
                            if (!_asrBusy) SendUtterance();
                        }
                    } finally { StopListening(); }
                }
                Status = _asrBusy ? "recognizing…" : (ttsBusy ? "speaking…" : "push-to-talk");
                return;
            }
            if (!_micStarted) {
                if (now < _nextMicRetry) { Status = "no mic"; return; }
                _nextMicRetry = now + 5f;
                if (!StartListening()) { Status = "no mic"; return; }
            }
            if (_micClip == null) { Status = "no mic"; return; }
            if (uiBlocked || _asrBusy || ttsBusy) {
                _micPos = Microphone.GetPosition(null);
                _inSpeech = false;
                _utterance.Clear();
                _preRoll.Clear();
                Status = _asrBusy ? "recognizing…" : (ttsBusy ? "speaking…" : "paused");
                _pttWasDown = pttDown;
                return;
            }
            if (!ReadMicFrames(now, pttMode, pttDown)) return;
            if (_pttWasDown && !pttDown) {
                if (_utterance.Count >= SampleRate / 4) SendUtterance();
                else { _utterance.Clear(); _inSpeech = false; }
            }
            _pttWasDown = pttDown;
            Status = _asrBusy ? "recognizing…" : ListeningStatus(pttMode, pttDown, _inSpeech);
        }
        private static bool ReadMicFrames(float now, bool pttMode, bool pttDown) {
            int pos = Microphone.GetPosition(null);
            if (pos < 0) { Status = "no mic"; return false; }
            int total = _micClip.samples;
            int avail = pos - _micPos;
            if (avail < 0) avail += total;
            if (avail > total) avail = total;
            int processed = 0;
            while (!_asrBusy && avail - processed >= FrameSamples) {
                int start = (_micPos + processed) % total;
                if (start + FrameSamples <= total) {
                    _micClip.GetData(_frame, start);
} else {
                    int first = total - start;
                    float[] tmp = new float[FrameSamples];
                    _micClip.GetData(tmp, start);
                    for (int i = 0; i < FrameSamples; i++) _frame[i] = i < first ? tmp[i] : 0f;
                }
                processed += FrameSamples;
                ProcessFrame(now, pttMode, pttDown);
            }
            _micPos = (_micPos + processed) % total;
            return true;
        }
        private static void ProcessFrame(float now, bool pttMode, bool pttDown) {
            double sum = 0;
            for (int i = 0; i < FrameSamples; i++) { float v = _frame[i]; sum += v * v; }
            float rms = (float)Math.Sqrt(sum / FrameSamples);
            LastRms = rms;
            float threshold = Mathf.Max(ModConfig.VoiceVadThreshold != null ? ModConfig.VoiceVadThreshold.Value : 0.02f, _noiseFloor * 3.5f);
            if (pttMode || pttDown) {
                if (pttDown) {
                    if (!_inSpeech) { _inSpeech = true; _speechStartAt = now; _utterance.Clear(); }
                    _utterance.AddRange(_frame);
                    _lastVoiceAt = now;
                    if (_utterance.Count >= (int)(SampleRate * ModConfig.VoiceMaxRecordSeconds.Value)) SendUtterance();
                }
                return;
            }
            bool voiced = rms > threshold;
            if (!_inSpeech) { _noiseFloor = Mathf.Lerp(_noiseFloor, Mathf.Min(rms, 0.05f), 0.03f); }
            if (!_inSpeech) {
                float[] copy = new float[FrameSamples];
                Array.Copy(_frame, copy, FrameSamples);
                _preRoll.Enqueue(copy);
                while (_preRoll.Count > PreRollFrames) _preRoll.Dequeue();
                if (voiced) {
                    _inSpeech = true;
                    _speechStartAt = now;
                    _lastVoiceAt = now;
                    _utterance.Clear();
                    foreach (var f in _preRoll) _utterance.AddRange(f);
                    _utterance.AddRange(_frame);
                    _preRoll.Clear();
                }
                return;
            }
            _utterance.AddRange(_frame);
            if (voiced) _lastVoiceAt = now;
            float silence = ModConfig.VoiceSilenceSeconds != null ? ModConfig.VoiceSilenceSeconds.Value : 1.0f;
            float maxSec = ModConfig.VoiceMaxRecordSeconds != null ? ModConfig.VoiceMaxRecordSeconds.Value : 12f;
            if (now - _lastVoiceAt >= silence || now - _speechStartAt >= maxSec) {
                if (_utterance.Count >= SampleRate / 4) SendUtterance();
                else { _utterance.Clear(); _inSpeech = false; }
            }
        }
        private static bool StartListening() {
            try {
                if (Microphone.devices == null || Microphone.devices.Length == 0) return false;
                _micClip = Microphone.Start(null, true, 10, SampleRate);
                if (_micClip == null) return false;
                _micStarted = true;
                _nextMicRetry = 0f;
                _micPos = 0;
                _inSpeech = false;
                _utterance.Clear();
                _preRoll.Clear();
                return true;
} catch (Exception e) {
                LastError = "mic start: " + e.Message;
                return false;
            }
        }
        private static void StopListening() {
            try { if (_micStarted) Microphone.End(null); } catch { }
            _micStarted = false;
            _pttWasDown = false;
            try { if (_micClip != null) UnityEngine.Object.Destroy(_micClip); } catch { }
            _micClip = null;
            _inSpeech = false;
            _utterance.Clear();
            _preRoll.Clear();
        }
        private static void SendUtterance() {
            var samples = _utterance.ToArray();
            _utterance.Clear();
            _inSpeech = false;
            _preRoll.Clear();
            if (samples.Length < SampleRate / 4) return;
            if (string.IsNullOrEmpty(ApiChannels.ResolveVoiceApiKey())) { LastError = "ASR: no API key"; return; }
            byte[] wav = EncodeWav(samples, SampleRate);
            _asrBusy = true;
            int seq = ++_asrSeq;
            Status = "recognizing…";
            Task.Run(() => RunAsr(wav, seq));
        }
        private static byte[] EncodeWav(float[] samples, int sampleRate) {
            int dataLen = samples.Length * 2;
            byte[] buf = new byte[44 + dataLen];
            using (var ms = new MemoryStream(buf)) using (var bw = new BinaryWriter(ms)) {
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataLen);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataLen);
                for (int i = 0; i < samples.Length; i++) {
                    float v = Mathf.Clamp(samples[i], -1f, 1f);
                    short s = (short)Math.Round(v * 32767f);
                    bw.Write(s);
                }
            }
            return buf;
        }
        private static void RunAsr(byte[] wav, int seq) {
            string err = null;
            string text = "";
            try {
                string baseUrl = ApiChannels.ResolveVoiceBaseUrl();
                string url = baseUrl + "/audio/transcriptions";
                bool zhipu = baseUrl.IndexOf("bigmodel", StringComparison.OrdinalIgnoreCase) >= 0;
                string lang = ModConfig.VoiceLanguage != null ? (ModConfig.VoiceLanguage.Value ?? "auto").Trim().ToLowerInvariant() : "auto";
                if (lang != "zh" && lang != "en") lang = ModConfig.ResolveLanguage();
                string boundary = "----DWAI" + Guid.NewGuid().ToString("N");
                byte[] body;
                using (var ms = new MemoryStream()) {
                    Action<string, string> field = (name, val) => {
                        byte[] b = Encoding.UTF8.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"" + name + "\"\r\n\r\n" + val + "\r\n");
                        ms.Write(b, 0, b.Length);
                    };
                    field("model", ApiChannels.ResolveVoiceAsrModel());
                    if (zhipu) field("stream", "false");
                    else {
                        field("language", lang);
                        field("prompt", lang == "zh" ? "以下是普通话的对话，简体中文。" : "The following is a conversation in English.");
                        field("temperature", "0");
                    }
                    byte[] head = Encoding.UTF8.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"speech.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
                    ms.Write(head, 0, head.Length);
                    ms.Write(wav, 0, wav.Length);
                    byte[] tail = Encoding.UTF8.GetBytes("\r\n--" + boundary + "--\r\n");
                    ms.Write(tail, 0, tail.Length);
                    body = ms.ToArray();
                }
                bool ok = false;
                for (int attempt = 0; attempt < 3 && !ok; attempt++) {
                    if (attempt > 0) Thread.Sleep(350 * attempt);
                    if (seq != _asrSeq) return;
                    err = null;
                    try {
                        var req = (HttpWebRequest)WebRequest.Create(url);
                        req.Method = "POST";
                        req.ContentType = "multipart/form-data; boundary=" + boundary;
                        req.Headers["Authorization"] = "Bearer " + ApiChannels.ResolveVoiceApiKey();
                        req.Timeout = 30000;
                        req.ReadWriteTimeout = 30000;
                        req.KeepAlive = false;
                        req.Proxy = ApiChannels.ResolveVoiceUseProxy() ? WebRequest.GetSystemWebProxy() : null;
                        req.ContentLength = body.Length;
                        using (var s = req.GetRequestStream()) s.Write(body, 0, body.Length);
                        using (var resp = (HttpWebResponse)req.GetResponse()) using (var rs = resp.GetResponseStream()) using (var sr = new StreamReader(rs, Encoding.UTF8)) {
                            string json = sr.ReadToEnd();
                            var jo = JObject.Parse(json);
                            text = (string)jo["text"] ?? "";
                            if (string.IsNullOrEmpty(text) && jo["choices"] != null) {
                                try { text = (string)jo["choices"][0]["message"]["content"] ?? ""; } catch { }
                            }
                            ok = true;
                        }
} catch (WebException we) {
                        err = we.Message;
                        bool httpError = we.Status == WebExceptionStatus.ProtocolError;
                        try {
                            if (we.Response != null) {
                                using (var rs = we.Response.GetResponseStream()) using (var sr = new StreamReader(rs, Encoding.UTF8)) {
                                    string body2 = sr.ReadToEnd();
                                    if (body2.Length > 200) body2 = body2.Substring(0, 200);
                                    err += " " + body2;
                                }
                            }
} catch { }
                        if (httpError) break;
} catch (Exception e) { err = e.Message; }
                }
                if (ok) err = null;
} catch (Exception e) { err = e.Message; }
            _main.Enqueue(() => {
                if (seq != _asrSeq) return;
                _asrBusy = false;
                if (!string.IsNullOrEmpty(err)) {
                    Failures++;
                    LastError = "ASR: " + err;
                    Plugin.Log.LogWarning("[Voice] ASR failed: " + err);
                    return;
                }
                text = (text ?? "").Trim();
                if (text.Length == 0 || !HasSpeechChars(text)) return;
                if (LastError != null && LastError.StartsWith("ASR")) LastError = "";
                Recognitions++;
                LastHeard = text;
                LastHeardAt = Time.unscaledTime;
                try {
                    ChatWindow.AddLine("你: " + text);
                    if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnPlayerMessage(text);
} catch (Exception e) { LastError = "voice dispatch: " + e.Message; }
            });
        }
        private static bool HasSpeechChars(string s) {
            for (int i = 0; i < s.Length; i++) { if (char.IsLetterOrDigit(s[i])) return true; }
            return false;
        }
        private static void RunTts(string text, int seq, bool useZhipu) {
            string err = null;
            byte[] audio = null;
            bool zhipuFailed = false;
            if (useZhipu) {
                try {
                    string baseUrl = ApiChannels.ResolveVoiceBaseUrl();
                    string url = baseUrl + "/audio/speech";
                    string voice = ModConfig.VoiceTtsVoice != null ? ModConfig.VoiceTtsVoice.Value : "tongtong";
                    if (string.IsNullOrEmpty(voice)) voice = "tongtong";
                    var payload = new JObject {
                        ["model"] = ModConfig.VoiceTtsModel != null ? ModConfig.VoiceTtsModel.Value : "glm-tts", ["input"] = text,
                        ["voice"] = voice, ["speed"] = ModConfig.VoiceTtsSpeed != null ? ModConfig.VoiceTtsSpeed.Value : 1.0f, ["volume"] = 1.0, ["response_format"] = "wav"
                    };
                    byte[] data = Encoding.UTF8.GetBytes(payload.ToString(Formatting.None));
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "POST";
                    req.ContentType = "application/json";
                    req.Headers["Authorization"] = "Bearer " + ApiChannels.ResolveVoiceApiKey();
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 30000;
                    req.KeepAlive = false;
                    req.Proxy = ApiChannels.ResolveVoiceUseProxy() ? WebRequest.GetSystemWebProxy() : null;
                    req.ContentLength = data.Length;
                    using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
                    using (var resp = (HttpWebResponse)req.GetResponse()) using (var rs = resp.GetResponseStream()) using (var ms = new MemoryStream()) {
                        rs.CopyTo(ms);
                        audio = ms.ToArray();
                    }
                    if (audio != null && audio.Length > 0 && audio[0] == (byte)'{') {
                        string j = Encoding.UTF8.GetString(audio);
                        if (j.Length > 200) j = j.Substring(0, 200);
                        err = "server: " + j;
                        audio = null;
                        zhipuFailed = true;
                    }
} catch (WebException we) {
                    zhipuFailed = true;
                    err = we.Message;
                    try {
                        if (we.Response != null) {
                            using (var rs = we.Response.GetResponseStream()) using (var sr = new StreamReader(rs, Encoding.UTF8)) {
                                string body = sr.ReadToEnd();
                                if (body.Length > 200) body = body.Substring(0, 200);
                                err += " " + body;
                            }
                        }
} catch { }
} catch (Exception e) { zhipuFailed = true; err = e.Message; }
            }
            if (audio == null && (zhipuFailed || !useZhipu) && TtsEngine() != "zhipu") {
                string sapiErr;
                byte[] sapi = RunSapiTts(text, out sapiErr);
                if (sapi != null && sapi.Length > 44) {
                    if (zhipuFailed && !_zhipuTtsBroken) {
                        _zhipuTtsBroken = true;
                        Plugin.Log.LogWarning("[Voice] Zhipu TTS unavailable (" + err + "), using Windows SAPI voice for this session.");
                    }
                    audio = sapi;
                    err = null;
} else if (!string.IsNullOrEmpty(sapiErr)) { err = (err != null ? err + " | " : "") + "sapi: " + sapiErr; }
            }
            _main.Enqueue(() => {
                if (seq != _ttsSeq) return;
                _ttsBusy = false;
                if (!string.IsNullOrEmpty(err)) {
                    Failures++;
                    LastError = "TTS: " + err;
                    Plugin.Log.LogWarning("[Voice] TTS failed: " + err);
                    return;
                }
                if (audio == null || audio.Length < 44) return;
                if (_pendingTts != null) return;
                if (LastError != null && LastError.StartsWith("TTS")) LastError = "";
                PlayWav(audio);
            });
        }
        private const string SapiScript =
            "param([string]$Out, [string]$B64, [string]$Voice, [int]$Rate, [string]$Lang)\r\n" +
            "Add-Type -AssemblyName System.Speech\r\n" +
            "$t = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($B64))\r\n" +
            "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer\r\n" +
            "if ($Voice) { try { $s.SelectVoice($Voice) } catch {} }\r\n" +
            "else {\r\n" +
            "  $v = $s.GetInstalledVoices() | Where-Object { $_.VoiceInfo.Culture.Name -like ($Lang + '*') } | Select-Object -First 1\r\n" +
            "  if (-not $v) { $v = $s.GetInstalledVoices() | Where-Object { $_.VoiceInfo.Culture.Name -like 'zh*' } | Select-Object -First 1 }\r\n" +
            "  if ($v) { $s.SelectVoice($v.VoiceInfo.Name) }\r\n" +
            "}\r\n" +
            "$s.Rate = $Rate\r\n" +
            "$s.SetOutputToWaveFile($Out)\r\n" +
            "$s.Speak($t)\r\n" +
            "$s.Dispose()\r\n";
        private static byte[] RunSapiTts(string text, out string err) {
            err = null;
            string wavPath = null;
            try {
                string dir = Path.Combine(Path.GetTempPath(), "dwai_tts");
                Directory.CreateDirectory(dir);
                if (_sapiScriptPath == null || !File.Exists(_sapiScriptPath)) {
                    string script = Path.Combine(dir, "sapi.ps1");
                    File.WriteAllText(script, SapiScript, new UTF8Encoding(false));
                    _sapiScriptPath = script;
                }
                wavPath = Path.Combine(dir, "tts_" + Guid.NewGuid().ToString("N") + ".wav");
                string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
                string voice = ModConfig.VoiceSapiVoice != null ? (ModConfig.VoiceSapiVoice.Value ?? "").Trim().Replace("\"", "") : "";
                int rate = ModConfig.VoiceSapiRate != null ? ModConfig.VoiceSapiRate.Value : 0;
                bool hasCjk = false;
                for (int i = 0; i < text.Length; i++) { char c = text[i]; if (c >= 0x4E00 && c <= 0x9FFF) { hasCjk = true; break; } }
                string lang = hasCjk ? "zh" : "en";
                string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + _sapiScriptPath + "\" -Out \"" + wavPath + "\" -B64 " + b64 + " -Voice \"" + voice + "\" -Rate " + rate + " -Lang " + lang;
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", args) {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true
                };
                using (var p = System.Diagnostics.Process.Start(psi)) {
                    bool exited = p.WaitForExit(20000);
                    if (!exited) { try { p.Kill(); } catch { } err = "timeout"; return null; }
                    string stderr = p.StandardError.ReadToEnd();
                    if (p.ExitCode != 0) {
                        err = "exit " + p.ExitCode + " " + (stderr ?? "").Trim();
                        if (err.Length > 160) err = err.Substring(0, 160);
                        return null;
                    }
                }
                if (!File.Exists(wavPath)) { err = "no wav"; return null; }
                byte[] bytes = File.ReadAllBytes(wavPath);
                return bytes;
} catch (Exception e) {
                err = e.Message;
                return null;
} finally {
                if (wavPath != null) { try { if (File.Exists(wavPath)) File.Delete(wavPath); } catch { } }
            }
        }
        private static void PlayWav(byte[] wav) {
            try {
                int freq, channels, bits, dataOffset, dataLen;
                bool isFloat;
                if (!ParseWav(wav, out freq, out channels, out bits, out isFloat, out dataOffset, out dataLen)) { LastError = "TTS: bad wav"; return; }
                int bytesPerSample = bits / 8;
                int sampleCount = dataLen / bytesPerSample;
                int frames = sampleCount / Mathf.Max(1, channels);
                if (frames <= 0) return;
                float[] data = new float[frames * channels];
                for (int i = 0; i < sampleCount; i++) {
                    int o = dataOffset + i * bytesPerSample;
                    float v;
                    if (isFloat && bits == 32) v = BitConverter.ToSingle(wav, o);
                    else if (bits == 16) v = BitConverter.ToInt16(wav, o) / 32768f;
                    else if (bits == 8) v = (wav[o] - 128) / 128f;
                    else if (bits == 24) v = ((wav[o] | (wav[o + 1] << 8) | ((sbyte)wav[o + 2] << 16))) / 8388608f;
                    else if (bits == 32) v = BitConverter.ToInt32(wav, o) / 2147483648f;
                    else v = 0f;
                    data[i] = v;
                }
                var clip = AudioClip.Create("dwai_tts", frames, channels, freq, false);
                clip.SetData(data, 0);
                if (_source == null) Init();
                if (_source == null) return;
                _source.Stop();
                _source.clip = clip;
                _source.volume = ModConfig.VoiceVolume != null ? ModConfig.VoiceVolume.Value : 1f;
                _source.Play();
} catch (Exception e) { LastError = "TTS play: " + e.Message; }
        }
        private static bool ParseWav(byte[] wav, out int freq, out int channels, out int bits, out bool isFloat, out int dataOffset, out int dataLen) {
            freq = 0; channels = 0; bits = 0; isFloat = false; dataOffset = 0; dataLen = 0;
            if (wav == null || wav.Length < 44) return false;
            if (wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F') return false;
            int pos = 12;
            while (pos + 8 <= wav.Length) {
                string id = Encoding.ASCII.GetString(wav, pos, 4);
                int size = BitConverter.ToInt32(wav, pos + 4);
                int body = pos + 8;
                if (id == "fmt ") {
                    int fmt = BitConverter.ToInt16(wav, body);
                    channels = BitConverter.ToInt16(wav, body + 2);
                    freq = BitConverter.ToInt32(wav, body + 4);
                    bits = BitConverter.ToInt16(wav, body + 14);
                    isFloat = fmt == 3;
} else if (id == "data") {
                    dataOffset = body;
                    dataLen = Math.Min(size, wav.Length - body);
                    break;
                }
                if (size < 0) break;
                pos = body + size + (size & 1);
            }
            return freq > 0 && channels > 0 && bits > 0 && dataLen > 0;
        }
    }
}