using System;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class ModConfig {
        public static ConfigEntry<string> BaseUrl;
        public static ConfigEntry<string> ApiKey;
        public static ConfigEntry<string> Model;
        public static ConfigEntry<string> FallbackModel;
        public static ConfigEntry<string> FallbackModel2;
        public static ConfigEntry<float> Temperature;
        public static ConfigEntry<int> MaxTokens;
        public static ConfigEntry<int> TimeoutSeconds;
        public static ConfigEntry<bool> UseSystemProxy;
        public static ConfigEntry<string> Reasoning;
        public static ConfigEntry<bool> BrainEnabled;
        public static ConfigEntry<bool> UseRegexCommands;
        public static ConfigEntry<string> CompanionPrefab;
        public static ConfigEntry<string> CompanionName;
        public static ConfigEntry<float> FollowDistance;
        public static ConfigEntry<float> FollowOffset;
        public static ConfigEntry<bool> CollideWithPlayer;
        public static ConfigEntry<float> FollowRunSpeed;
        public static ConfigEntry<float> FollowWalkSpeed;
        public static ConfigEntry<float> DamageScale;
        public static ConfigEntry<bool> AutoLoot;
        public static ConfigEntry<bool> AutoTorch;
        public static ConfigEntry<bool> AutoFlare;
        public static ConfigEntry<bool> AutoMolotov;
        public static ConfigEntry<float> LootRadius;
        public static ConfigEntry<float> LootMinPlayerDistance;
        public static ConfigEntry<int> CompanionSlots;
        public static ConfigEntry<float> EngageRange;
        public static ConfigEntry<float> RetreatHealthRatio;
        public static ConfigEntry<float> AutoBandageHealthRatio;
        public static ConfigEntry<float> ChatterInterval;
        public static ConfigEntry<bool> AutoSpawn;
        public static ConfigEntry<float> RespawnDelay;
        public static ConfigEntry<bool> RespawnOnNextDay;
        public static ConfigEntry<bool> PersistState;
        public static ConfigEntry<bool> AutoReviveByTimer;
        public static ConfigEntry<float> DownedDuration;
        public static ConfigEntry<bool> ReviveOnNextDay;
        public static ConfigEntry<string> ReviveCostItem;
        public static ConfigEntry<int> ReviveCostAmount;
        public static ConfigEntry<float> ReviveTime;
        public static ConfigEntry<string> Language;
        public static ConfigEntry<int> ChatFontSize;
        public static ConfigEntry<int> SubtitleFontSize;
        public static ConfigEntry<bool> ShowOverlay;
        public static ConfigEntry<bool> SelfTest;
        public static ConfigEntry<bool> LogPrompts;
        public static ConfigEntry<string> ChatKey;
        public static ConfigEntry<string> HighlightKey;
        public static ConfigEntry<string> GoToKey;
        public static ConfigEntry<string> ReviveKey;
        public static ConfigEntry<bool> VoiceEnabled;
        public static ConfigEntry<bool> VoicePushToTalk;
        public static ConfigEntry<string> VoiceKey;
        public static ConfigEntry<string> VoiceLanguage;
        public static ConfigEntry<bool> VoiceTts;
        public static ConfigEntry<string> VoiceTtsEngine;
        public static ConfigEntry<string> VoiceSapiVoice;
        public static ConfigEntry<int> VoiceSapiRate;
        public static ConfigEntry<string> VoiceTtsVoice;
        public static ConfigEntry<float> VoiceTtsSpeed;
        public static ConfigEntry<float> VoiceVolume;
        public static ConfigEntry<string> VoiceAsrModel;
        public static ConfigEntry<string> VoiceTtsModel;
        public static ConfigEntry<float> VoiceMaxRecordSeconds;
        public static ConfigEntry<float> VoiceSilenceSeconds;
        public static ConfigEntry<float> VoiceVadThreshold;
        public static void Init(ConfigFile cfg) {
            string envBase = Environment.GetEnvironmentVariable("DARKWOOD_AI_BASE_URL") ?? "";
            string envModel = Environment.GetEnvironmentVariable("DARKWOOD_AI_MODEL") ?? "";
            BaseUrl = cfg.Bind("Api", "BaseUrl", string.IsNullOrEmpty(envBase) ? "https://open.bigmodel.cn/api/paas/v4" : envBase,
                "OpenAI-compatible base URL. Zhipu (BigModel) free models: https://open.bigmodel.cn/api/paas/v4");
            ApiKey = cfg.Bind("Api", "ApiKey", "", "API key. Prefer the DARKWOOD_AI_API_KEY environment variable; this value is only used when the env var is empty.");
            Model = cfg.Bind("Api", "Model", string.IsNullOrEmpty(envModel) ? "glm-4-flash-250414" : envModel,
                "Primary model name. Zhipu free models: glm-4-flash-250414 (fast), glm-4.7-flash (smart, slow on free tier), glm-z1-flash.");
            FallbackModel = cfg.Bind("Api", "FallbackModel", "glm-4.7-flash", "Fallback model used when the primary model returns 404/429/503.");
            FallbackModel2 = cfg.Bind("Api", "FallbackModel2", "glm-z1-flash", "Second fallback model used when the first fallback is also unavailable (stay within Zhipu free models).");
            Temperature = cfg.Bind("Api", "Temperature", 0.85f, "Sampling temperature.");
            MaxTokens = cfg.Bind("Api", "MaxTokens", 512, "Max tokens per reply.");
            TimeoutSeconds = cfg.Bind("Api", "TimeoutSeconds", 12, new ConfigDescription("HTTP timeout in seconds.", new AcceptableValueRange<int>(5, 300)));
            UseSystemProxy = cfg.Bind("Api", "UseSystemProxy", false, "Send API requests through the Windows system proxy (VPN). Off = direct connection, bypasses 127.0.0.1 proxy.");
            Reasoning = cfg.Bind("Api", "Reasoning", "auto", "Thinking / reasoning effort: auto / off / low / medium / high. Applied to gpt-oss (reasoning_effort), qwen3 (none/default) and GLM thinking models (thinking disabled).");
            BrainEnabled = cfg.Bind("Brain", "Enabled", true, "Enable LLM calls. When off, the companion uses local fallback lines and keyword commands.");
            UseRegexCommands = cfg.Bind("Brain", "UseRegexCommands", false, "Enable broader local keyword matching for offline play. Exact retreat, follow and stay orders always run locally. Leave off to avoid acting on ambiguous phrases.");
            CompanionPrefab = cfg.Bind("Companion", "Prefab", "NPC/Doctor_follower", "Character prefab under Resources/Prefabs/Characters/ (NPC/Doctor_follower, NPC/Wolfman_att, Villager, ...).");
            CompanionName = cfg.Bind("Companion", "Name", "Steve", "Companion display name.");
            FollowDistance = cfg.Bind("Companion", "FollowDistance", 140f, "Distance at which the companion starts following.");
            FollowOffset = cfg.Bind("Companion", "FollowOffset", 110f, "Distance the companion keeps from the player when following (stops here instead of walking into the player).");
            CollideWithPlayer = cfg.Bind("Companion", "CollideWithPlayer", true, "If true the companion's collider blocks the player (default on). Off = walk through the companion (toggle in the F10 menu).");
            FollowRunSpeed = cfg.Bind("Companion", "RunSpeed", 8.25f, "Companion run speed in AIPath scale (default 8.25 matches the player's sprint speed).");
            FollowWalkSpeed = cfg.Bind("Companion", "WalkSpeed", 4.125f, "Companion walk speed in AIPath scale (default 4.125 matches the player's walk speed).");
            if (Math.Abs(FollowRunSpeed.Value - 5.8f) < 0.01f) FollowRunSpeed.Value = 8.25f;
            if (Math.Abs(FollowWalkSpeed.Value - 3.2f) < 0.01f) FollowWalkSpeed.Value = 4.125f;
            DamageScale = cfg.Bind("Companion", "DamageScale", 1f, new ConfigDescription("Companion melee damage multiplier applied to the player's unarmed (fists) damage read from the game data.", new AcceptableValueRange<float>(0.25f, 3f)));
            AutoLoot = cfg.Bind("Companion", "AutoLoot", true, "Companion automatically picks up dropped items it walks past (toggle in the F10 menu or with chat: 别捡了 / 捡东西).");
            AutoTorch = cfg.Bind("Companion", "AutoTorch", true, "Companion takes out a torch from its bag on its own at night / underground / when the player holds a light, and puts it away in daylight.");
            AutoFlare = cfg.Bind("Companion", "AutoFlare", true, "Companion throws a signal flare near the player at night / underground when nobody has a light and it has a flare in its bag (75 s cooldown).");
            AutoMolotov = cfg.Bind("Companion", "AutoMolotov", true, "Companion throws a Molotov at a tough or clustered hostile 140-340 away from it and at least 170 away from the player (50 s cooldown).");
            LootRadius = cfg.Bind("Companion", "LootRadius", 160f, new ConfigDescription("Radius in which the companion looks for dropped items to pick up.", new AcceptableValueRange<float>(40f, 400f)));
            LootMinPlayerDistance = cfg.Bind("Companion", "LootMinPlayerDistance", 60f, new ConfigDescription("Do not pick up items closer than this to the player (so it doesn't steal what you're about to grab).", new AcceptableValueRange<float>(0f, 200f)));
            CompanionSlots = cfg.Bind("Companion", "CompanionSlots", 8, new ConfigDescription("Number of inventory slots the companion carries.", new AcceptableValueRange<int>(4, 24)));
            EngageRange = cfg.Bind("Companion", "EngageRange", 180f, "Range at which the companion engages hostile characters.");
            RetreatHealthRatio = cfg.Bind("Companion", "RetreatHealthRatio", 0.25f, "Companion retreats when health ratio drops below this.");
            AutoBandageHealthRatio = cfg.Bind("Companion", "AutoBandageHealthRatio", 0.40f, "Companion automatically uses a bandage when health ratio drops below this (0 disables).");
            ChatterInterval = cfg.Bind("Companion", "ChatterInterval", 90f, "Seconds between idle chatter lines (0 disables).");
            AutoSpawn = cfg.Bind("Companion", "AutoSpawn", true, "Auto-spawn the companion when a save loads / the player gains control (new game, load, chapter change).");
            RespawnDelay = cfg.Bind("Companion", "RespawnDelay", 30f, new ConfigDescription("Seconds after companion death before auto-respawn. 0 = manual only (F8 / menu).", new AcceptableValueRange<float>(0f, 600f)));
            RespawnOnNextDay = cfg.Bind("Companion", "RespawnOnNextDay", true, "Also respawn a dead companion at the start of the next in-game day.");
            PersistState = cfg.Bind("Companion", "PersistState", true, "Persist companion mode / prefab / trust across sessions (PlayerPrefs, per save profile).");
            AutoReviveByTimer = cfg.Bind("Companion", "AutoReviveByTimer", false, "Allow a downed companion to automatically revive after DownedDuration seconds. Off by default so he waits for you to revive him.");
            DownedDuration = cfg.Bind("Companion", "DownedDuration", 0f, new ConfigDescription("Seconds a downed companion waits before getting back up on its own when AutoReviveByTimer is enabled (0 = only manual revive / dawn).", new AcceptableValueRange<float>(0f, 600f)));
            ReviveOnNextDay = cfg.Bind("Companion", "ReviveOnNextDay", true, "Revive a downed companion at the start of the next in-game day.");
            ReviveCostItem = cfg.Bind("Companion", "ReviveCostItem", "", "Unused: reviving a downed companion by hand is free (kept for old config files).");
            ReviveCostAmount = cfg.Bind("Companion", "ReviveCostAmount", 0, new ConfigDescription("Unused: reviving a downed companion by hand is free (kept for old config files).", new AcceptableValueRange<int>(0, 10)));
            ReviveTime = cfg.Bind("Companion", "ReviveTime", 5f, new ConfigDescription("Seconds to hold the revive key (E) next to a downed companion to pull them up.", new AcceptableValueRange<float>(0.2f, 10f)));
            Language = cfg.Bind("Chat", "Language", "auto", "auto / zh / en. auto follows the game language and the player's message language.");
            ChatFontSize = cfg.Bind("UI", "ChatFontSize", 22, new ConfigDescription("Chat bubble text size in pixels (11-28). Adjustable in the F10 menu.", new AcceptableValueRange<int>(11, 28)));
            SubtitleFontSize = cfg.Bind("UI", "SubtitleFontSize", 22, new ConfigDescription("Subtitle text size in pixels (11-36). Adjustable in the F10 menu.", new AcceptableValueRange<int>(11, 36)));
            if (ChatFontSize.Value == 15) ChatFontSize.Value = 22;
            if (SubtitleFontSize.Value == 15) SubtitleFontSize.Value = 22;
            ChatKey = cfg.Bind("Hotkeys", "ChatKey", "T", "Key that opens the chat box (rebindable in the F10 menu).");
            HighlightKey = cfg.Bind("Hotkeys", "HighlightKey", "H", "Key that highlights the companion's position in the world (rebindable in the F10 menu).");
            GoToKey = cfg.Bind("Hotkeys", "GoToKey", "G", "Key that sends the companion to the mouse cursor position (pathfinding; it fights or scavenges there, then comes back). Rebindable in the F10 menu.");
            ReviveKey = cfg.Bind("Hotkeys", "ReviveKey", "E", "Key to revive the downed companion when standing nearby. Rebindable in the F10 menu.");
            VoiceEnabled = cfg.Bind("Voice", "Enabled", true, "Voice chat: keep the microphone open and detect speech automatically (VAD). Holding the VoiceKey also talks. Toggle in the F10 menu.");
            VoicePushToTalk = cfg.Bind("Voice", "PushToTalk", false, "If true, hold the VoiceKey to talk (works even when always-listening is off). If false, the mic stays open and speech is detected automatically (VAD).");
            VoiceKey = cfg.Bind("Voice", "Key", "V", "Push-to-talk key (hold while speaking).");
            VoiceLanguage = cfg.Bind("Voice", "Language", "auto", "auto / zh / en. Language hint for speech recognition and TTS voice.");
            VoiceTts = cfg.Bind("Voice", "Tts", true, "Speak the companion's replies out loud.");
            VoiceTtsEngine = cfg.Bind("Voice", "TtsEngine", "auto", "auto / zhipu / sapi. auto tries Zhipu GLM-TTS and falls back to the Windows voice (SAPI) when the key has no TTS quota.");
            VoiceSapiVoice = cfg.Bind("Voice", "SapiVoice", "", "Windows SAPI voice name (empty = pick a Chinese voice for Chinese text, English voice otherwise).");
            VoiceSapiRate = cfg.Bind("Voice", "SapiRate", 0, new ConfigDescription("Windows SAPI speaking rate (-10..10).", new AcceptableValueRange<int>(-10, 10)));
            VoiceTtsVoice = cfg.Bind("Voice", "TtsVoice", "tongtong", "TTS voice id (Zhipu GLM-TTS: tongtong / xiaochen / chuichui / jam / kazi / douji / luodo).");
            VoiceTtsSpeed = cfg.Bind("Voice", "TtsSpeed", 1.0f, new ConfigDescription("TTS speaking speed.", new AcceptableValueRange<float>(0.5f, 2f)));
            VoiceVolume = cfg.Bind("Voice", "Volume", 1.0f, new ConfigDescription("Voice playback volume.", new AcceptableValueRange<float>(0f, 1f)));
            VoiceAsrModel = cfg.Bind("Voice", "AsrModel", "glm-asr-2512", "Speech recognition model (Zhipu /audio/transcriptions).");
            VoiceTtsModel = cfg.Bind("Voice", "TtsModel", "glm-tts", "Text-to-speech model (Zhipu /audio/speech).");
            VoiceMaxRecordSeconds = cfg.Bind("Voice", "MaxRecordSeconds", 12f, new ConfigDescription("Maximum length of one spoken utterance.", new AcceptableValueRange<float>(2f, 30f)));
            VoiceSilenceSeconds = cfg.Bind("Voice", "SilenceSeconds", 1.0f, new ConfigDescription("Silence after speech before the utterance is sent.", new AcceptableValueRange<float>(0.3f, 4f)));
            VoiceVadThreshold = cfg.Bind("Voice", "VadThreshold", 0.02f, new ConfigDescription("Microphone RMS level above which speech is detected (lower = more sensitive).", new AcceptableValueRange<float>(0.002f, 0.2f)));
            ShowOverlay = cfg.Bind("Debug", "ShowOverlay", false, "Show the debug overlay.");
            SelfTest = cfg.Bind("Debug", "SelfTest", false, "Run the in-game self-test on startup: auto-loads the first active save, checks spawn/modes/chat/downed/revive/follow/LLM, writes BepInEx/selftest-results.txt and quits. Also enabled by the -dwai-selftest command-line flag or DWAI_SELFTEST=1.");
            LogPrompts = cfg.Bind("Debug", "LogPrompts", false, "Log the full system + user prompt of every LLM request to the BepInEx log (for prompt tuning).");
            try { ApiChannels.Init(); } catch { }
        }
        public static string ResolveApiKey() {
            string env = Environment.GetEnvironmentVariable("DARKWOOD_AI_API_KEY");
            if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
            string key = (ApiKey.Value ?? "").Trim();
            string baseUrl = (BaseUrl.Value ?? "").ToLowerInvariant();
            if (baseUrl.Contains("groq.com")) {
                if (key.StartsWith("gsk_", StringComparison.OrdinalIgnoreCase)) return key;
                string groq = Environment.GetEnvironmentVariable("GROQ_API_KEY");
                if (!string.IsNullOrWhiteSpace(groq)) return groq.Trim();
                try {
                    string p = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "groq.key");
                    if (System.IO.File.Exists(p)) {
                        string fk = System.IO.File.ReadAllText(p).Trim();
                        if (fk.Length > 0) return fk;
                    }
} catch { }
                return key;
            }
            return key;
        }
        public static KeyCode ParseKey(string name, KeyCode fallback) {
            string s = (name ?? "").Trim();
            if (s.Length == 0) return fallback;
            try {
                KeyCode k;
                if (System.Enum.TryParse<KeyCode>(s, true, out k) && k != KeyCode.None) return k;
} catch { }
            if (s.Length == 1) {
                char c = char.ToUpperInvariant(s[0]);
                if (c >= 'A' && c <= 'Z') return (KeyCode)((int)KeyCode.A + (c - 'A'));
                if (c >= '0' && c <= '9') return (KeyCode)((int)KeyCode.Alpha0 + (c - '0'));
            }
            return fallback;
        }
        public static string KeyName(KeyCode k) {
            if (k >= KeyCode.A && k <= KeyCode.Z) return ((char)('A' + (k - KeyCode.A))).ToString();
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((char)('0' + (k - KeyCode.Alpha0))).ToString();
            return k.ToString();
        }
        public static string ConfiguredLanguage() {
            string lang = ((Language != null ? Language.Value : null) ?? "auto").Trim().ToLowerInvariant();
            if (lang == "zh" || lang == "en") return lang;
            return "auto";
        }
        public static string ResolveLanguage() {
            string lang = ConfiguredLanguage();
            if (lang != "auto") return lang;
            try {
                var code = global::Language.CurrentLanguage();
                if (code == LanguageCode.ZH || code == LanguageCode.ZH_CN || code == LanguageCode.ZH_TW || code == LanguageCode.ZH_HK || code == LanguageCode.ZH_SG) return "zh";
} catch { }
            try { if (IsSystemChinese()) return "zh"; } catch { }
            return "en";
        }
        [MethodImpl(MethodImplOptions.NoInlining)] private static bool IsSystemChinese() {
            var sys = Application.systemLanguage;
            return sys == SystemLanguage.Chinese || sys == SystemLanguage.ChineseSimplified || sys == SystemLanguage.ChineseTraditional;
        }
    }
}