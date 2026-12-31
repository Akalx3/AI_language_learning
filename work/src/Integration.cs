using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Runtime.InteropServices;
namespace Chirp {
public partial class Desk {
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h,uint id,byte[] fmt,IntPtr cb,IntPtr instance,uint flags);
    static string folder;
    static void Log(string line){File.AppendAllText(System.IO.Path.Combine(folder,"integration.log"),line+Environment.NewLine,Encoding.UTF8);}
    static void Assert(bool v,string why){if(!v)throw new Exception(why);}
    public static int RunIntegration(string target){
        folder=target;
        File.WriteAllText(System.IO.Path.Combine(folder,"integration.log"),"");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Journal.PathName=System.IO.Path.Combine(folder,"probe.json");
        var desk=new Desk(true);
        desk.w.ShowInTaskbar=false;desk.w.Opacity=0;desk.w.ShowActivated=false;
        app.DispatcherUnhandledException+=(s,a)=>{Log(a.Exception.ToString());a.Handled=true;desk.llm.Dispose();app.Shutdown(3);};
        desk.w.Loaded+=async delegate{
            int code=0;
            try{await desk.RunChecks();Log("PASS");}catch(Exception e){Log(e.ToString());code=2;}
            finally {desk.w.Close();app.Shutdown(code);}
        };
        return app.Run(desk.w);
    }
    void DialogCheck(Action action){
        string title=null;
        w.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            foreach(Window dialog in Application.Current.Windows){
                if(dialog==w)continue;
                title=dialog.Title;dialog.Close();break;
            }
        }));
        action();Assert(title!=null,"Dialog did not display");Log("Opened "+title);
    }
    async Task RunChecks(){
        await Task.Delay(150);
        IntPtr unused;
        int supported=waveInOpen(out unused,uint.MaxValue,new byte[]{1,0,1,0,128,62,0,0,0,125,0,0,2,0,16,0,0,0},IntPtr.Zero,IntPtr.Zero,1);
        Log("WinMM 16 kHz mono format query only: "+supported+", input count "+Microphone.waveInGetNumDevs());
        Assert(Compare("It's a great day","It’s a great day.").Contains("一致")&&Compare("coffee with milk","coffee milk").Contains("with"),"Comparison failed");
        Assert(Topic.All.All(t=>t.Tasks.Length==3&&t.Examples.Length==3&&t.Meanings.Length==3),"Incomplete topics");
        var watch=Stopwatch.StartNew();
        var warm=Task.Run(()=>Voice.Warmup());
        await Task.Run(()=>llm.Ready(stop.Token));await warm;
        Log("Model warmed "+llm.Name+" "+llm.Backend+" in "+watch.ElapsedMilliseconds+"ms.");
        j.AutoTalk=false;
        foreach(bool tutor in new[]{false,true}){
            Mode(tutor);
            if(tutor)C("Scenes").SelectedIndex=1;
            string utterance=tutor?"I would like a cup of coffee, please.":"Yesterday I go to the park with my friend.";
            byte[] wav=await Task.Run(()=>Voice.Speak(utterance,tutor?1:0,.95));
            int rate=BitConverter.ToInt32(wav,24);
            byte[] samples=new byte[(int)((wav.Length-44)/2*16000L/rate)*2];
            for(int k=0;k<samples.Length;k+=2)Buffer.BlockCopy(wav,44+(int)(k/2*1L*rate/16000)*2,samples,k,2);
            watch.Restart();
            input.Text=await Voice.Listen(Voice.Wave(samples,16000),"en",stop.Token);
            Log("Recognized "+input.Text+" at "+watch.ElapsedMilliseconds+"ms");
            Assert(input.Text.ToLowerInvariant().Contains(tutor?"coffee":"park"),"Speech recognition failed");
            pendingDuration=samples.Length/32000.0;
            Submit();
            bool started=false;Task<byte[]> synth=null;
            while(busy){
                await Task.Delay(50);
                if(!started&&pending!=""){
                    Assert(B("Mic").IsEnabled,"Next turn recording should already be enabled");
                    string text=pending;started=true;
                    Log("Reply at "+watch.ElapsedMilliseconds+"ms: "+text);
                    synth=Task.Run(()=>Voice.Speak(text,0,.95));
                }
                Assert(watch.ElapsedMilliseconds<65000,"Timed out");
            }
            Assert(session.Count()==1&&session.Lines.Count==3&&session.Lines[2].En==headline,"Reply not rendered: "+notice);
            Assert(session.Lines[2].Zh.Length>0,"Missing translation");
            Log("Feedback: "+Json.Dump(session.Lines[1])+" / "+session.Lines[2].Zh);
            if(synth==null)synth=Task.Run(()=>Voice.Speak(headline,0,.95));
            var speech=await synth;Assert(speech.Length>8000,"No audio");
            Log("Reply synthesized "+speech.Length+" bytes. Total "+watch.ElapsedMilliseconds+"ms");
            j.Save(session);
            await Task.Delay(150);
        }
        Assert(Journal.Open().Sessions.Count==2,"Failed history");
        DialogCheck(Settings);DialogCheck(History);DialogCheck(()=>Review(session,true));DialogCheck(()=>Repeat(headline));
        Mode(false);C("Scenes").SelectedIndex=0;Assert(!j.Coach&&session.Count()==0,"Mode failed");
        Log("Memory cue "+Previous());
        Assert(Previous().Contains("went"),"Previous correction missing");
        var english=Journal.Open().Sessions.First(s=>!s.Japanese&&!s.Coach);
        string fixture=Journal.PathName;
        Journal.PathName=System.IO.Path.Combine(folder,"legacy.json");
        File.WriteAllText(Journal.PathName,@"{""Level"":2,""Voice"":3,""Language"":1,""TopicId"":2,""Sessions"":[{""TopicId"":0,""Level"":2,""Lines"":[{""En"":""How are you?""},{""User"":true,""En"":""Fine""}]}]}");
        var old=Journal.Open();
        Assert(!old.Japanese&&!old.Sessions[0].Japanese&&old.Difficulty==2&&old.Sessions[0].Count()==1&&old.Sessions[0].Label().StartsWith("英语"),"Legacy journal load failed");
        Journal.PathName=fixture;
        Log("Legacy English journal passed.");
        SwitchTarget(true);
        Assert(j.Japanese&&j.SpeechLanguage=="ja"&&session.Japanese&&Previous()=="","Cross-language cue leak");
        Assert(Kana.Normal("コーヒーを一杯お願いします。")==Kana.Normal("コーヒーをいっぱいお願いします。"),"Kana equivalence");
        Assert(Kana.Compare("公園に行きました","公園に行きます").Contains("差异"),"Kana difference");
        Assert(T("Reading").Text.Length>0,"Missing reading");
        foreach(bool coach in new[]{false,true}){
            Mode(coach);
            C("Scenes").SelectedIndex=coach?1:0;
            string sample=coach?"ホットコーヒーを一杯お願いします。":"昨日は友達と公園に行きました。";
            var audio=await Task.Run(()=>Voice.Speak(sample,coach?1:0,.9,true));
            watch.Restart();
            string heard=await Voice.Listen(audio,j.SpeechLanguage,stop.Token);
            Log("Japanese ASR: "+heard+" in "+watch.ElapsedMilliseconds+"ms");
            Assert(heard.Contains(coach?"コーヒー":"公園"),"Japanese recognition failed");
            input.Text=heard;pendingDuration=(audio.Length-44)/32000.0;
            Submit();
            bool started=false;
            while(busy){
                await Task.Delay(50);
                if(!started&&pending!=""){started=true;Log("Japanese reply at "+watch.ElapsedMilliseconds+"ms: "+pending);}
                Assert(watch.ElapsedMilliseconds<80000,"JP timeout");
            }
            Assert(session.Count()==1&&session.Lines.Count==3&&session.Lines[2].En==headline,"Japanese reply absent: "+notice);
            Log("Japanese: "+Json.Dump(session.Lines)+" kana "+T("Reading").Text);
            Assert(String.IsNullOrEmpty(session.Lines[1].Better),"Valid Japanese sentence should not be corrected");
            if(coach)Assert(!headline.Contains("大さじ")&&Kana.ChineseNote(session.Lines[1].Note),"Japanese ordering or explanation mismatch");
            Assert(System.Text.RegularExpressions.Regex.IsMatch(headline,@"[ぁ-んァ-ヴ]")&&session.Lines[2].Zh.Length>0,"JP reply / translation");
            var reply=await Task.Run(()=>Voice.Speak(headline,2,.9,true));
            Assert(reply.Length>10000,"Japanese reply audio");
            j.Save(session);
            if(coach){
                input.Text="昨日はパンを食べます。";Submit();
                while(busy)await Task.Delay(60);
                Assert(session.Lines.Count==5,"Second JP turn failed");
                Log("Japanese correction: "+Json.Dump(session.Lines[3])+" / "+headline);
                Assert((session.Lines[3].Better.Contains("食べまし")||session.Lines[3].Better.Contains("食べた"))&&session.Lines[3].Better!=headline&&Kana.ChineseNote(session.Lines[3].Note),"Japanese correction missed");
                j.Save(session);
            }
        }
        var mixed=Journal.Open();
        Assert(mixed.Sessions.Count()==4&&mixed.Sessions.Count(s=>s.Japanese)==2&&mixed.Scene==1&&mixed.Japanese,"JP journal persistence");
        DialogCheck(Settings);DialogCheck(History);DialogCheck(()=>Review(english,false));DialogCheck(()=>Repeat(headline));
        var jp=mixed.Sessions.First(s=>s.Japanese&&s.Coach);
        ResumeSession(english);Assert(!j.Japanese&&j.Scene==0&&headline==english.Lines.Last().En&&j.SpeechLanguage=="en","English resume mismatch");
        ResumeSession(jp);Assert(j.Japanese&&j.Scene==1&&j.Coach&&headline==jp.Lines.Last().En&&j.SpeechLanguage=="ja","Japanese resume mismatch");
        Log("Japanese and English resume, kana and language isolation passed.");
    }
}
public class Probe {
    [STAThread] static int Main(string[] args){return Desk.RunIntegration(args[0]);}
}
}
