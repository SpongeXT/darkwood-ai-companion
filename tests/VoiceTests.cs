using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using DarkwoodAICompanion;
using UnityEngine;

// These JSON paths are unreachable. No real network or audio service is used.
namespace Newtonsoft.Json { public enum Formatting {None} }
namespace Newtonsoft.Json.Linq {
    class JToken {
        public JToken this[object key] {get=>throw new NotSupportedException(); set=>throw new NotSupportedException();}
        public static implicit operator JToken(string s)=>throw new NotSupportedException();
        public static implicit operator JToken(double d)=>throw new NotSupportedException();
        public static explicit operator string(JToken j)=>throw new NotSupportedException();
    }
    class JObject: JToken {
        public static JObject Parse(string text)=>throw new NotSupportedException();
        public string ToString(Newtonsoft.Json.Formatting f)=>throw new NotSupportedException();
    }
}
namespace UnityEngine {
    public static class Time { public static float unscaledTime=12; }
    public enum KeyCode { V }
    public static class Input {
        public static bool Down;
        public static bool GetKey(KeyCode key) => Down;
        public static bool GetKeyDown(KeyCode key) => Down;
    }
    public static class Mathf {
        public static float Clamp(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));
        public static float Max(float a,float b)=> Math.Max(a,b);
        public static int Max(int a,int b)=> Math.Max(a,b);
        public static float Min(float a,float b)=> Math.Min(a,b);
        public static float Lerp(float a,float b,float k)=> a+(b-a)*k;
    }
    public static class Object {
        public static void DontDestroyOnLoad(object o){}
        public static void Destroy(object o){}
    }
    public class GameObject {
        public GameObject(string name){}
        public T AddComponent<T>() where T:new()=>new T();
    }
    public class AudioClip {
        public int samples=160000;
        public static AudioClip Create(string id,int frames,int channels,int freq,bool stream) => new AudioClip();
        public void GetData(float[] samples,int start){}
        public void SetData(float[] samples,int start){}
    }
    public class AudioSource {
        public bool playOnAwake,loop,isPlaying;
        public float spatialBlend,volume;
        public AudioClip clip;
        public void Stop() => isPlaying=false;
        public void Play() => isPlaying=true;
    }
    public static class Microphone {
        public static int Pos,Starts,Ends;
        public static bool Open;
        public static string[] devices={"simulated"};
        public static AudioClip Start(string name,bool loop,int seconds,int freq){
            Starts++; Open=true; Pos=0; return new AudioClip();
        }
        public static void End(string name){Ends++;Open=false;}
        public static int GetPosition(string name)=>Pos;
    }
}
namespace DarkwoodAICompanion.Brain {
    class CompanionBrain {
        public static CompanionBrain Instance=new CompanionBrain();
        public static int Dispatches;
        public void OnPlayerMessage(string text){Dispatches++;}
    }
    static class ApiChannels {
        public static string ResolveVoiceApiKey()=>"";
        public static string ResolveVoiceBaseUrl()=>throw new InvalidOperationException("offline");
        public static string ResolveVoiceAsrModel()=>"";
        public static bool ResolveVoiceUseProxy()=>false;
    }
}
class Player {public static Player Instance=new Player(); public bool alive=true,dying=false;}
static class Core {public static bool mainMenu=false,loadingGame=false,Paused=false;}
static class ChatWindow {public static bool Visible=false,InputFocused=false; public static void AddLine(string line){}}
static class ModMenu {public static bool Visible=false,NameFocused=false,CapturingKey=false; public static void Toast(string line){}}
static class Loc {public static string T(string zh,string en)=>zh;}
class Plugin {public static Plugin Log=new Plugin();public void LogWarning(string text){}}
class Setting<T>{public T Value; public Setting(T value){Value=value;}}
static class ModConfig {
    public static Setting<bool> VoiceEnabled=new(true),VoicePushToTalk=new(false),VoiceTts=new(true);
    public static Setting<string> VoiceTtsEngine=new("auto"),VoiceKey=new("V"),VoiceLanguage=new("auto"),
        VoiceTtsVoice=new(""),VoiceTtsModel=new(""),VoiceSapiVoice=new("");
    public static Setting<float> VoiceVadThreshold=new(.02f),VoiceMaxRecordSeconds=new(12),VoiceSilenceSeconds=new(1),
        VoiceTtsSpeed=new(1),VoiceVolume=new(1);
    public static Setting<int> VoiceSapiRate=new(0);
    public static KeyCode ParseKey(string key,KeyCode fallback)=>fallback;
    public static string ResolveLanguage()=>"zh";
}
class VoiceTests {
    static int total,errors;
    static void Check(string name,bool ok) {total++;if(!ok){Console.WriteLine("FAIL "+name);errors++;}}
    static FieldInfo Field(string name)=>typeof(VoiceChat).GetField(name,BindingFlags.Static|BindingFlags.NonPublic);
    static void Frame(bool down=false,int samples=0) {
        Input.Down=down;Microphone.Pos+=samples; Time.unscaledTime+=.05f; VoiceChat.Update();
    }
    static int Main(){
        try {return Run();} catch (Exception ex){
            for (;ex!=null;ex=ex.InnerException){
                Console.WriteLine(ex.GetType().FullName);
                try{Console.WriteLine(ex.Message);}catch{}
            }
            return 2;
        }
    }
    static int Run(){
        Frame();
        Check("VAD active",Microphone.Open);
        ModConfig.VoiceEnabled.Value=false;
        Frame();
        Check("both inputs off, TTS on",!Microphone.Open && VoiceChat.Status=="off");
        ModConfig.VoicePushToTalk.Value=true;
        Frame(); Check("PTT idle",!Microphone.Open);
        Frame(true); Check("PTT press",Microphone.Open);
        Frame(true,4800);
        Check("buffer captured",((List<float>)Field("_utterance").GetValue(null)).Count==4800);
        Frame(); Check("PTT release",!Microphone.Open);
        Check("PTT attempted transcription only on release",VoiceChat.LastError=="ASR: no API key");
        Frame(true); Check("PTT immediate re-press",Microphone.Open);
        VoiceChat.LastError="";
        Frame(true,3200); Frame(false,800);
        Check("drain last frame before release",VoiceChat.LastError=="ASR: no API key");
        Frame(true); Frame(true,800); Frame();
        Check("short utterance discarded",!Microphone.Open && ((List<float>)Field("_utterance").GetValue(null)).Count==0);
        ChatWindow.Visible=ChatWindow.InputFocused=true; Frame(true);
        Check("typing V",!Microphone.Open);
        ChatWindow.Visible=ChatWindow.InputFocused=false;
        ModConfig.VoiceEnabled.Value=true;
        Frame(); Check("both on: PTT takes precedence",!Microphone.Open);
        ModConfig.VoicePushToTalk.Value=false; Frame(); Check("return to VAD",Microphone.Open);
        Core.Paused=true; Frame(); Check("paused",!Microphone.Open);
        Core.Paused=false; Frame(); Check("resume",Microphone.Open);
        Core.loadingGame=true; Frame(); Check("loading",!Microphone.Open);
        Core.loadingGame=false; Frame();
        Core.mainMenu=true; Frame(); Check("menu",!Microphone.Open);
        Core.mainMenu=false; Frame();
        Field("_asrBusy").SetValue(null,true);
        int seq=(int)Field("_asrSeq").GetValue(null);
        int failures=VoiceChat.Failures;
        // ResolveVoiceBaseUrl throws before a network request. This queues an old result.
        typeof(VoiceChat).GetMethod("RunAsr",BindingFlags.Static|BindingFlags.NonPublic)
            .Invoke(null,new object[]{new byte[4],seq});
        ModConfig.VoiceEnabled.Value=false; Frame();
        Check("discard late result",VoiceChat.Failures==failures && !VoiceChat.Busy && (int)Field("_asrSeq").GetValue(null)!=seq);
        VoiceChat.LastHeard="profile-A";
        VoiceChat.Shutdown();
        Check("shutdown",!Microphone.Open && Microphone.Starts==Microphone.Ends);
        Check("forget last heard",string.IsNullOrEmpty(VoiceChat.LastHeard));
        Console.WriteLine("voice checks="+total+" failed="+errors);
        return errors==0?0:1;
    }
}
