# Darkwood AI Companion

Adds an LLM-driven living companion to Darkwood (Steam 1.4.2): he follows you, fights beside you, backs off when he's hurt, understands plain language, remembers what happened between you, and helps like a co-op partner — picking things up, carrying your loot, scavenging containers. He can be sent to a point you click (pathfinding there, fighting or scavenging on arrival), supports always-on voice chat (speech recognition + spoken replies), rebindable hotkeys and an in-world highlight, and the UI is rebuilt in Darkwood's native art style. His knowledge follows your journal: he only knows what he has seen, read or heard — codes in notes you haven't read are unknown to him.

- Form: BepInEx 5 plugin (C# / net471), single-player, runs locally
- Models: any OpenAI-compatible API; F10 → API manages multiple **custom channels**: "＋ New channel" → name / URL / key → "Fetch models" → click chat models to rank 1 / 2 / 3 (primary / fallback / second fallback, click again to clear), single-select a voice model (whisper / asr first) → reasoning effort (auto / off / low / medium / high) and "Use system proxy" → save; switch channels with one click (e.g. Groq: `https://api.groq.com/openai/v1`, `openai/gpt-oss-120b` → `openai/gpt-oss-20b` → `qwen/qwen3.8-27b`, system proxy on, voice `whisper-large-v3-turbo`; Zhipu: `https://open.bigmodel.cn/api/paas/v4`, `glm-4-flash-250414` → `glm-4.7-flash` → `glm-z1-flash`, direct)
- Voice: Zhipu GLM-ASR-2512 or Groq `whisper-large-v3-turbo` speech recognition + spoken replies (GLM-TTS; falls back to the Windows SAPI voice when the key has no TTS quota)
- Language: Chinese / English, auto-follows the game language by default; switch any time in F10 → Language

## Installation

1. Extract the archive into the game root (`Darkwood/`, next to `Darkwood.exe`). The archive bundles BepInEx 5.4.23.6 (x64, MIT, see `THIRD_PARTY_NOTICES.md`) and unpacks `winhttp.dll`, `doorstop_config.ini`, `BepInEx/core/` and `BepInEx/plugins/DarkwoodAICompanion/DarkwoodAICompanion.dll`; if you already have BepInEx 5 installed, just overwrite (your `BepInEx/config/` is not touched).
2. Launch the game once and quit, then edit `Darkwood/BepInEx/config/com.darkwood.aicompanion.cfg`:
   - `[Api] ApiKey`: your Zhipu API key (or set the `DARKWOOD_AI_API_KEY` environment variable — the env var wins, recommended).
   - Leave the rest at defaults (`BaseUrl` defaults to `https://open.bigmodel.cn/api/paas/v4`).
3. Load a save: the companion spawns next to you automatically.

> Voice recognition / TTS reuse the current channel's URL and key (`/audio/transcriptions` and `/audio/speech`). Zhipu channels use `glm-asr-2512`; Groq channels use `whisper-large-v3-turbo` (Groq doesn't accept the `stream` parameter, so the mod only sends it for Zhipu URLs; it also sends `language` (zh / en from the voice language setting, default follows the game language), a Simplified Chinese `prompt` and `temperature=0` so Chinese isn't misheard as Korean). Transient network errors (e.g. `SecureChannelFailure` through a proxy) retry up to 3 times. If the key has no TTS quota, TTS falls back to the Windows SAPI voice automatically.

## Controls

| Input | Action |
| --- | --- |
| `T` (rebindable) | Open the chat box (auto-focuses the input in voice-chat mode; in push-to-talk mode it doesn't steal focus — click the input to type); click the chat log to unfocus; click outside the chat box or press `Esc` to close |
| `H` (rebindable) | Highlight the companion: red ring at his feet + arrow above his head, 10 seconds |
| `G` (rebindable) | GoTo: press `G`, then left-click the ground / a container / an enemy — he pathfinds there (fights / scavenges), right-click cancels |
| `V` (rebindable) | Push-to-talk (works whenever either Voice chat or Push-to-talk is on; if both are off, `V` shows a toast pointing to F10 → Voice) |
| `E` (rebindable) | Revive the downed companion: hold 5 seconds next to him (free) |
| `F10` | Open/close the mod menu (right side, scrollable, draggable title bar) |
| Hover the companion | Native hover: name + talk icon |
| Left-click the companion | Companion menu: open bag / talk / follow / stay / scavenge |
| `Enter` in the chat box | Send (IME supported) |

The F10 menu has two levels: the main page is Status + Hotkeys (chat `T`, highlight `H`, GoTo `G`, voice `V`, revive `E`, each with Rebind — press any key, `Esc` cancels) + Settings; Settings opens sub-pages: Companion, Companion bag, Voice, Language, API, Debug, each with a "← Back" button.

## Voice chat

- **Always-on listening** (default on): the microphone stays open, VAD detects speech → speech recognition (Zhipu GLM-ASR / Groq whisper) → sent to the companion as a chat message → he replies and speaks. Holding the voice key (default `V`) also works while always-on is on.
- **Push-to-talk**: hold the voice key (default `V`) to talk, release to transcribe; works with always-on off (turn only this on if you don't want the mic always open). When both are on, push-to-talk wins and auto-listening pauses; when both are off, pressing `V` shows "Voice is off: F10 → Voice, turn on Push-to-talk or Voice chat".
- **Spoken replies** (default on): prefers Zhipu GLM-TTS (7 voices incl. `tongtong`); if the key has no TTS quota it falls back to the Windows SAPI voice (Huihui / Zira) and logs `using Windows SAPI voice` once.
- Listening pauses while the companion speaks / transcribes so he doesn't record himself; opening the chat box (`T`) does not pause voice input — you can watch the log and talk. Typing in the chat box: `V` is just a character, not push-to-talk; in push-to-talk mode `T` opens the chat box without stealing focus, so holding `V` talks right away — click the input to type. The "Test" button previews TTS.
- A voice status line sits above the chat input: green dot "Voice: listening" / blinking "Voice: hearing you…" / "Voice: transcribing…" / "Voice: speaking…" / "Voice: hold V to talk" / "Voice: off" / "Voice: no microphone". F10 → Voice has a Status section: status, ASR / failure counts, wrapped error text and the last heard line.
- Recognition results that are only punctuation / symbols (e.g. noise transcribed as `#`) are dropped.

## Chat commands

- Actions: `follow me`, `come here`, `stay`, `guard here`, `attack it`, `retreat`, `kill it`, `don't attack`, `go scavenge`, `stop scavenging` (Chinese equivalents also work)
- Distance / quiet: `stay close`, `keep your distance`, `be quiet` (no chatter for 5 minutes; urgent events still speak), `talk again`
- Position: `where are you` → he answers and highlights himself
- Bag: `open bag`, `what's in your bag`, `give me the wood`, `give me a bandage`, `give me one bandage`, `use a bandage`, `stop picking up`, `pick things up` ("give me X" only works if he actually has X, otherwise he says so)
- Drag: `drag this wardrobe away`, `move the wardrobe`, `push this crate aside`, `stop dragging`, `don't move it` (Chinese equivalents also work)
- Doors: `open the door`, `close the door` (prefers the door you're pointing at, else the nearest within 450; locked / blocked / unreachable gets a line)
- Combat: `attack it`, `hit it`, `go on`, `shoot it`, `use your weapon`, etc. (he uses the best melee weapon in his bag)
- Torch: `take out the torch`, `light the torch`; `put away the torch`. He takes a torch from his bag, attaches the game's `torch_light` prefab, burns durability at the player's hotbar rate and says "火把烧完了。" when it burns out; he lights one automatically at night / underground or when you hold a torch / lantern, and puts it away in daylight.
- Flare: `throw a flare`, `fire a flare` (`light it up` prefers a torch first). Spawns the game's `Flare` thrown item with the player's throw physics, lights for 80 seconds and alerts nearby enemies.
- Molotov: `throw a molotov`, `burn it`. Spawns the game's `Molotov` (radius 100, damage 50, fire); refuses if the landing spot is within 130 of you or 120 of him ("太近了，烧着自己人。").
- Automatic item use: at night / underground without a torch and nobody holding a light, he throws a flare near you if he has one (75 s cooldown); throws a Molotov at a hostile 140–340 away from him and at least 170 from you (50 s cooldown). `don't throw` / `save them` mutes automatic throws for 5 minutes; `you can throw` unmutes.
- Rename: `call yourself Old Li from now on`, `rename to Old Li` (default name Steve)
- Memory: `remember: …` / `don't forget…` stores a pinned long-term memory

Standalone commands such as “retreat”, “follow me” and “stay here” run locally. Voice input still needs transcription. Questions and compound requests go to the model. If routing is unavailable, only exact commands trigger actions by default. A failed reply cannot trigger a new action. Enabling `Brain.UseRegexCommands` restores broader keyword matching, which can misinterpret conversation.

For other messages the intent router model (JSON only, up to 4 actions) decides whether the message is a command and executes it immediately; then the speak model turns the result into one line — success confirms naturally, failure states the reason, queued actions say it's on the way. If the speak model times out or fails, a local line is used. `attack it` is refused when no enemy is near, he is badly hurt / downed, or trust is too low; when downed, stuck or unable to move he says so. Local regex shortcuts are used only when `Brain.UseRegexCommands` is on (offline use, default off).

## Companion bag and auto-loot

- The companion carries the game's native `Inventory` component (8 slots, 4–24 configurable); opening it shows the native container UI (your bag on the left, "Steve's bag" on the right) with drag / drop.
- **Auto-loot** (default on): picks up drops within 160 while following / staying / guarding (not within 60 of you); pauses when enemies are near, when downed or busy; skips unreachable targets after 12 seconds; warns when the bag is full.
- Only ordinary drops: quest items, keys, notes, maps, important items and hotbar items are left alone.
- The bag is saved per save profile in PlayerPrefs (`dwai.companion.<profile>.inv`), saved when closing the bag / dismissing the companion / quitting, restored on load; cleared on a new game; switching profiles doesn't overwrite.
- When you're below 35% health, no enemies are nearby, you have no bandage and he has one, he hands you one (30 s cooldown).
- When downed he waits for you by default: hold `E` (rebindable) 5 seconds next to him to revive him (free); `Companion.ReviveOnNextDay` (default on) revives him at dawn; `Companion.AutoReviveByTimer` enables timed self-revive after `DownedDuration` seconds.

## Behaviour

- **Follow**: walks by default (4.125, same as the player), runs only when you run or the gap is over 160 (8.25); keeps ~110 distance (starts following at 140), steps aside if too close; never teleports — only F10 "Summon (debug teleport)" teleports.
- **Stuck**: retries in place with backoff (3→6→12→24→30 s), highlights himself for 15 s and says a line, never teleports.
- **Combat**: engages enemies within 180; melee damage uses the best weapon in his bag (refreshed every 2 s); enemies also target the companion — when an enemy targets you, the companion is in its sight and closer than you (or you're out of sight), it switches to the companion (except enemies flagged `onlyAttackPlayer` / `constantlyAttackPlayer`); he prioritizes enemies attacking you or him; retreats below 25% health, rejoins above 40% or when safe; fights back if cornered while retreating; after a manual retreat he rejoins when safe / healed. He perceives enemies within 500 (the prompt lists what and how far); `attack it` chases enemies within 500.
- **Stay / Guard**: stay only fights back when attacked; guard fights enemies entering 180; enters `guard-idle` when standing (no walking in place).
- **Scavenge**: `go scavenge` / F10 Scavenge — searches nearby containers and drops, picks things up, comes back and reports what he found ("翻完了，就找到这些：绷带 x4、木板 x10。"); nothing nearby → "这附近翻遍了，啥也没有。". Container reach comes from the actual collider size (wardrobes, tractors, crates); corpses within 45 with line of sight; full bag → "我包里没地方了，先腾点出来。" instead of "nothing found"; unreachable → "我过不去，那边的东西没拿到。你看看路。"; the summary is also spoken when returning or giving up.
- **Drag**: when told to drag a draggable piece of furniture (`Item.draggable`), he walks up to it (grabs when his center is within 30 of the collider surface), enters a slow pushing state: speed 2.2, walk animation 0.45×, a `HingeJoint` attaches the closest collider point 8–30 in front of him, pushing it like the player pushes furniture (doesn't snap it to his center). The item is flagged `beingDragged` (the game shows 停止拖拽; clicking it makes him let go). The item word matches the item's real name (wardrobe / cabinet / crate / table / chair / sofa / bed / barrel), so `搬衣柜` picks the wardrobe and not a nearby chair; no item word → nearest draggable to you. Destination: the direction you're pointing (if ≥90 from the object, drags to the pointed spot), else 170 away from you (picks a walkable direction if blocked). On arrival he says "行了，挪到这儿了。"; stuck / timeout lets go with a line (success judged by whether the item actually moved); unreachable / immovable also gets a line. He won't grab what you're dragging: "那个你正拖着呢，先松手。"
- **GoTo**: press `G` (or F10 "GoTo cursor") then left-click the ground / a container / an enemy; he pathfinds there with an amber destination ring and "前往 · Nm" label; fights enemies or scavenges containers / corpses around the destination (anchored there, doesn't run back to you), then walks back. Too far → "太远了，指近一点"; unreachable → "那里过不去"; stuck twice → gives up and returns to follow, never teleports.
- **Scene transitions**: when you enter an underground entrance / bunker that teleports you to a new place, the companion comes along (detects your teleport > 800, he's > 1500 away and not in stay / guard mode → moves him next to you on a walkable spot and says "跟上了。"); same for bunker → surface, bunker part 2 and story teleports. While you dream he stays put; stay / guard modes don't follow.
- **Downed / revive**: lethal damage downs him instead of killing (1 HP, invulnerable, doesn't block, enemies ignore him). Hold `E` 5 seconds next to him (free) or use the downed interaction to revive him; revives at dawn; `Companion.AutoReviveByTimer` enables timed self-revive after `DownedDuration` seconds. Follow / stay / guard / retreat commands given while downed are remembered and applied after revive.
- **Event reactions**: enemies, you hurt, you low health, companion low health, nightfall, dawn, place changes (house / underground / forest / dense forest / old forest / swamp / meadow, each with lines), rain / rain stops, milestone days (2/3/5/7/10/14/21/30), boredom, downed, revived. Ambient events are two-step: a local line instantly, then the model's line if it arrives and isn't a repeat; enemy / hurt / low-health events are local only.
- **Memory**: structured long-term memory (fact / preference / event / promise / opinion) saved per save; old formats migrate on load. At dawn the previous day is summarized into 1–3 facts + 1 opinion; expired ones (hurt 1 day, cold 7 days) are cleared. The prompt carries at most 8 "pinned + recent + relevant" memories. Explicit preferences / promises ("I like…", "I hate…", "I will…", "I promise…") are stored as preference / promise; "remember: …" is pinned. The debug overlay can view and delete memories.
- **Trust & relationship**: 0–1, saved per save; ±0.05 max per message by tone (cold / insult −0.03, thanks / praise +0.03, revived by you +0.05); three stages: Stranger (<0.35, no chatter, won't die for you, refuses desperate orders), Partner (0.35–0.65), Sworn (>0.65).
- **Mood**: calm / scared / angry / happy / tired / curious / sad; changes with the situation and your tone (insulted → angry, praised → happy, enemies near or you badly hurt → scared, badly hurt → tired, asked a question → curious); resets to calm after 90 s without new stimuli.
- **Persona guard rails**: replies containing AI / model / prompt / system / player / game / guide words, too long, or highly repetitive are blocked and replaced with a local line; echoing your question back (repeating it or starting with it) retries once, then falls back to a local line.
- **Latest line first**: 【最近对话】 is background only; the model must answer the newest line in 【对方说】; a new topic unrelated to the previous turn drops the old topic. Only very short lines that clearly continue the previous turn ("and now?", "what else?", "open it again") reference the previous line.
- **Persona & voice**: rewritten from the game's own dialogue (short, rough, no lore-dumping); full design in `docs/PERSONA_AND_BEHAVIOR.md`.
- **Progress-synced knowledge**: 【你知道的事】 / [What you know] is built live from the player's journal — current chapter, notes read (with titles and randomly generated padlock codes), journal entries heard (with titles, the game's own progress hints; `{0}` / `{1}` direction placeholders are converted with the game's `convertToLocationText`), places visited / heard of; unread notes and unvisited places are unknown, and he doesn't invent names or places. Sorted newest-first (notes by pickup time, entries by day): the normal prompt carries 8 notes / 10 entries / 12 places; when asking for a hint, 12 / 20 / 16. Padlock codes are only spoken if the code is in the journal, otherwise he says he doesn't know.
- **Asking for a hint**: "give me a hint", "what should I do next", "where to go", "I'm stuck" — the prompt repeats 【你知道的事】 next to the question (【他在讨主意】) so he reminds you of what the journal says (who to find, what to take, the code); if the journal doesn't say, he says he doesn't know.
- **Language consistency**: the reply language is forced from the resolved setting (auto = game language), no mixed Chinese / English.

## UI

- Rebuilt in Darkwood's native art style: sharp-cornered translucent charcoal panels, bone-white serif (Georgia + SimSun), blood-red accents, 1px hairline borders, grain noise, square toggles, flat beveled buttons.
- Chat box 460×320 bottom-left; amber bar on the left of companion messages, blood-red bar on the right of player messages; click outside or `Esc` to close.
- Subtitles are borderless shadowed text (close to the game's native subtitles); toasts are top-center with a blood-red bar on the left.
- Highlight: world-space red ring (centered on the model's bounds) + downward arrow above the head; if the model's material supports `_selectedBrightness` it also pulses (skipped otherwise).

## Configuration (excerpt)

| Key | Default | Description |
| --- | --- | --- |
| `Api.BaseUrl` | `https://open.bigmodel.cn/api/paas/v4` | OpenAI-compatible base URL (Zhipu BigModel; for Groq use `https://api.groq.com/openai/v1` — add a channel in F10 → API with the URL and key) |
| `Api.ApiKey` | empty | API key; the `DARKWOOD_AI_API_KEY` environment variable also works (and `GROQ_API_KEY` when BaseUrl is groq.com); F10 → API has a key field you can paste into |
| `Api.Model` | `glm-4-flash-250414` | Primary model |
| `Api.FallbackModel` / `FallbackModel2` | `glm-4.7-flash` / `glm-z1-flash` | Fallbacks tried in order when the primary fails |
| `Api.TimeoutSeconds` | `12` | Per-request timeout (seconds) |
| `Api.Reasoning` | `auto` | Reasoning effort: `auto` / `off` / `low` / `medium` / `high` (gpt-oss uses `reasoning_effort`, qwen3 uses `none`/`default`, GLM thinking models get `thinking` disabled); editable in the channel editor |
| `Api.UseSystemProxy` | `false` | Off = direct connection, bypasses the system proxy / VPN |
| `Companion.Name` | `Steve` | Companion name (also changeable in the menu / chat) |
| `Chat.Language` | `auto` | Reply language: `auto` (game language) / `zh` / `en` (F10 → Language) |
| `Companion.Prefab` | `NPC/Doctor_follower` | Appearance (`NPC/Doctor_follower`, `NPC/Wolfman_att`, `Villager`, `Redneck`) |
| `Companion.FollowOffset` | `110` | Distance kept while following |
| `Companion.FollowDistance` | `140` | Starts following beyond this distance |
| `Companion.FollowRunSpeed` / `FollowWalkSpeed` | `8.25` / `4.125` | Follow run / walk speed (AIPath scale, matches the player's sprint / walk by default) |
| `Companion.CollideWithPlayer` | `true` | Whether the companion's collider blocks the player |
| `Companion.ChatterInterval` | `90` | Idle chatter interval (seconds, 0 = off) |
| `Companion.AutoSpawn` | `true` | Spawn automatically on load / new game |
| `Companion.PersistState` | `true` | Persist mode / appearance / trust / bag across sessions |
| `Companion.AutoLoot` | `true` | Auto-loot |
| `Companion.LootRadius` | `160` | Auto-loot search radius |
| `Companion.LootMinPlayerDistance` | `60` | Drops closer than this to the player are left alone |
| `Companion.CompanionSlots` | `8` | Companion bag slots (4–24) |
| `Companion.AutoReviveByTimer` / `DownedDuration` | `false` / `0` | Whether he self-revives after a number of seconds (off by default: wait for the player or dawn) |
| `Companion.ReviveOnNextDay` | `true` | Revive automatically at dawn |
| `Companion.ReviveTime` | `5` | Seconds to hold `E` to revive by hand |
| `Hotkeys.ChatKey` / `HighlightKey` / `GoToKey` / `ReviveKey` | `T` / `H` / `G` / `E` | Chat / highlight / GoTo / revive keys (rebindable on the F10 main page) |
| `Voice.Enabled` | `true` | Always-on voice chat (VAD; holding the voice key also talks) |
| `Voice.PushToTalk` / `Voice.Key` | `false` / `V` | Push-to-talk and voice key (works with always-on off; when both are on, push-to-talk wins) |
| `Voice.Tts` | `true` | Speak the companion's replies |
| `Voice.TtsEngine` | `auto` | `auto` (Zhipu → SAPI fallback) / `zhipu` / `sapi` |
| `Voice.TtsVoice` | `tongtong` | Zhipu GLM-TTS voice (tongtong / xiaochen / chuichui / jam / kazi / douji / luodo) |
| `Voice.SapiVoice` / `SapiRate` | empty / `0` | Windows SAPI voice name (empty = pick by language) and rate (-10..10) |
| `Voice.Volume` | `1.0` | TTS volume (0–1) |
| `Voice.AsrModel` / `TtsModel` | `glm-asr-2512` / `glm-tts` | Speech recognition / TTS models |
| `Voice.MaxRecordSeconds` / `SilenceSeconds` / `VadThreshold` | `12` / `1.0` / `0.02` | Max utterance length, silence cutoff, VAD threshold |

## API channel manager (F10 → API)

- **Channel list**: each row shows `● current` / `○`, channel name, model and domain; buttons "Use" (switch and apply immediately), "Edit", "Delete". Channels are stored in `BepInEx/config/dwai_channels.json`; the current channel's URL / key / model / fallbacks / proxy / reasoning are written back to the cfg `[Api]` section.
- **New**: "＋ New channel" blank form (no presets).
- **Editor**: name, URL, key → "Fetch models" requests `{url}/models`:
  - **Chat models**: click to rank `1` (primary) / `2` (fallback) / `3` (second fallback), click again to clear; when 3 are full, clicking replaces #3.
  - **Voice models**: single select (whisper / asr / audio / speech / tts first), click again to clear.
  - **Reasoning effort** (auto / off / low / medium / high), system proxy toggle, then "Save channel".
- The status section shows call count, failures, last latency, last response model and last error.
- **Model ID prefixes**: some relays (new-api etc.) include a group prefix in the model ID (e.g. `global:hy4.1-flash`) — use exactly what `/models` returns; stripping the prefix may 404 `model_not_found`.
- **Reasoning models**: some models (e.g. `global:hy4.1-flash`) output `reasoning_content` before the content; speak / router requests default to 100 / 128 tokens, so reasoning can eat the budget and leave the content empty (`finish_reason: "length"`). When that happens the model's `max_tokens` is bumped to 1024 and retried once, and the model is remembered so later requests use 1024 directly.

## Troubleshooting

- **Debug overlay**: off by default; F10 → Debug → "Show debug info" (`Debug.ShowOverlay`). Hovering it shows the system cursor and clicks don't leak into the game.
- **No response**: check `BepInEx/LogOutput.log`, search for `Darkwood AI Companion`.
- **API slow / failing**: falls back to `FallbackModel`; if all fail, local lines are used.
- **Groq 403 Forbidden on direct connection**: Groq returns 403 from some regions; edit the channel in F10 → API and turn on "Use system proxy / VPN" (system proxy pointing at Clash etc., e.g. 127.0.0.1:7890).
- **Voice not working**: F10 → Voice → Status; "no microphone" = the mic didn't start; "ASR failed" — see the log error (bad key / quota / network; network handshake failures retry 3 times).
- **No TTS sound**: check `Voice.Tts` is on and system volume; search the log for `using Windows SAPI voice` or `TTS failed`.
- **Black screen / stuck loading**: F10 → "Clear black screen overlay"; switching windows during load / pause can trigger this native quirk; the mod also clears the loading overlay after ~12 seconds.
- **Steam "unable to sync"**: click "Play anyway"; to stop it, right-click Darkwood in Steam → Properties → General → uncheck Steam Cloud.
- **cfg changes not applying**: close the game before editing (BepInEx writes config on exit).

## Compatibility

- Game version: Darkwood 1.4.2 (Steam, Unity 2021.3.30f1, BepInEx 5 x64).
- Only changes runtime objects in memory, doesn't modify game files; uninstall by deleting the plugin DLL and cfg.
- Coexists with the native UI: the mod window is a separate IMGUI window and doesn't take over game input (game input is temporarily blocked while chat / menu is focused).

## Privacy and AI disclosure

- The configured model service receives conversation and relevant context, which can include inventory, nearby enemies, notes you have read, journal entries and companion memories. Transcription sends audio and cloud speech synthesis sends the text to read aloud. The plugin collects no telemetry.
- Push-to-talk opens the microphone only while the key is held. Pausing, loading or disabling both input modes releases the microphone and discards late transcripts. This cannot recall requests already sent.
- TTS uses the offline Windows SAPI voice when Zhipu TTS is unavailable.
- SpongeXT developed the mod with AI assistance for the code and UI. Codex contributed fixes for command recognition, memory and voice input, along with regression tests. An LLM generates dialogue and interprets commands at runtime. The mod is disclosed as AI-Generated Content under the Nexus Mods generative AI policy.

## Development

```bash
GAME_DIR=/path/to/Darkwood bash build.sh   # build with Roslyn csc and deploy to the game's BepInEx/plugins (default game dir in script)
bash package.sh                            # package dist/DarkwoodAICompanion-1.0.0.zip
```

`build.sh` finds the local .NET SDK's Roslyn `csc.dll` (`dotnet` / `~/.dotnet`); `DOTNET` / `CSC` / `GAME_DIR` env vars override. Or use `dotnet build DarkwoodAICompanion/DarkwoodAICompanion.csproj -p:GameDir=...`.

Source layout: `Brain/` (LLM client, prompts `PromptCatalog` / `PromptContext` / `PromptBuilder`, `IntentCatalog`, `ResponseParser`, `MemoryStore`), `Companion/` (spawn, follow, combat, downed, persistence, bag, native interaction, highlight `CompanionHighlight`), `Perception/` (game state snapshot), `Patches/` (Harmony patches), `UI/` (F10 menu, chat box, companion menu, debug overlay, `ModTheme`), `Voice/` (ASR / TTS `VoiceChat`).

Chat pipeline: `CompanionBrain` calls the intent router with `PromptBuilder.BuildRouterSystemPrompt` + `BuildPlanUserPrompt` (`ResponseParser.ParseRouterActions`, up to 4 actions), executes per `IntentCatalog` blocking / waiting rules (actions after blocking ones like drag / door queue until the callback), then calls the speak model with `BuildSpeakSystemPrompt` + `BuildSpeakUserPrompt` to turn the result (success / failure reason / not done yet) into a line, falling back to `IntentCatalog.LocalDone` or failure text. Ambient events (nightfall, rain, place change) use `BuildAmbientSystemPrompt` + `BuildAmbientUserPrompt`: a local line instantly, then the model's line if it isn't a repeat.

Run the 104 offline checks in this repository with PowerShell 7 on Windows. Replace the example path with your Darkwood directory containing BepInEx 5. The script builds the plugin and tests in `tests/out/` without deploying them. Voice tests use simulated devices and require no API key.

```powershell
pwsh -File tests/Verify.ps1 -Repo . -GameDir "D:\Games\Darkwood"
```

The following results refer to a separate test suite used during initial development and omitted from this repository.

Offline regression tests (dev only, not in the release archive): 712 passing, covering parsing, prompts (4 system prompts, context rendering, intent catalog, router parsing, history), keyword intents, OOC guard rails, trust stages, refusals, mood decay, bag serialization / commands, drag commands, door commands, torch / flare / molotov commands, hotkeys / voice config, highlight / marker, knowledge injection.

## License

MIT License (see `LICENSE`). The bundled BepInEx 5.4.23.6 is MIT licensed (see `THIRD_PARTY_NOTICES.md`).
