using System;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Chirp {
public partial class Desk {
    static string[] Words(string s){
        return Regex.Matches(s.ToLowerInvariant().Replace("’","'"),@"[a-z0-9]+(?:'[a-z]+)?").Cast<Match>().Select(m=>m.Value).ToArray();
    }
    static string Compare(string model,string heard){
        var a=Words(model);var b=Words(heard);
        int[,] length=new int[a.Length+1,b.Length+1];
        for(int i=a.Length-1;i>=0;i--)for(int k=b.Length-1;k>=0;k--)
            length[i,k]=a[i]==b[k]?1+length[i+1,k+1]:Math.Max(length[i+1,k],length[i,k+1]);
        bool[] matched=new bool[a.Length];
        int m=0,n=0;
        while(m<a.Length&&n<b.Length){
            if(a[m]==b[n]){matched[m]=true;m++;n++;}
            else if(length[m+1,n]>=length[m,n+1])m++;else n++;
        }
        if(a.Length==b.Length&&length[0,0]==a.Length)return "识别文字与原句一致。试着再听一次，模仿停顿和重音。";
        if(length[0,0]==a.Length)return "原句中的单词都听到了，录音里还识别出了一些额外的词。";
        return "这些词没有按原句顺序识别到，可以再听一遍  ·  "+String.Join(" / ",a.Where((v,i)=>!matched[i]));
    }
    void Repeat(string text){
        if(mic!=null||busy)return;
        StopAudio();
        var p=new StackPanel();
        var win=Panel("跟读练习",p,595);win.Height=Math.Min(494,win.Height);
        Heading(p,"跟读练习","先听示范，再读一遍。这里的录音只用来回听和对照，不会发到对话里。");
        bool ja=j.Japanese;
        var original=Text(text,21,"#18463E");original.FontFamily=ja?JapaneseFont:new System.Windows.Media.FontFamily("Georgia");
        p.Children.Add(new Border{Child=original,Background=Paint("#EAF7F1"),Padding=M(18,15,18,15),CornerRadius=new CornerRadius(14)});
        ReadGuide(p,text,ja);
        var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=M(0,18,0,18)};
        var status=Text("准备好后，点击「开始跟读」。",14,"#547471");
        var result=Text("",17);result.Margin=M(0,12,0,8);
        var feedback=Text("",14,"#965027");
        byte[] clip=null;
        Microphone device=null;bool ended=false;
        var cancel=new CancellationTokenSource();
        var play=Click("听示范",()=>Speak(text),"#E5F3EE");
        var back=Click("听我的录音",()=>{if(clip!=null)Play(clip,"正在回听");},"#E5F3EE");
        var rec=Click("开始跟读",()=>{},"#087764","White");
        foreach(var b in new[]{play,rec,back}){b.Height=42;b.Margin=M(3,0,3,0);row.Children.Add(b);}
        back.IsEnabled=false;
        p.Children.Add(row);p.Children.Add(status);p.Children.Add(result);p.Children.Add(feedback);
        var note=Text("这里只对照识别文字，不能判定音标、口音或语调是否正确。",13,"#687F7B");note.Margin=M(0,22,0,0);p.Children.Add(note);
        var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
        Action finish=async delegate {
            if(device==null)return;
            var recording=device;device=null;clock.Stop();
            try{
                rec.IsEnabled=false;status.Text="正在识别…";
                clip=recording.Finish();
                if(recording.Voiced<.1||recording.Seconds<.3){status.Text="没听清，请再试一次。";return;}
                var transcript=await Voice.Listen(clip,ja?"ja":"en",cancel.Token);
                if(ended)return;
                status.Text="识别结果";result.Text=transcript;
                feedback.Text=String.IsNullOrWhiteSpace(transcript)?"没听清，请稍微大声一点。":(ja?Kana.Compare(text,transcript):Compare(text,transcript));
            }catch(Exception ex){if(!ended)status.Text=ex.Message;}
            finally{recording.Dispose();rec.Content="再读一次";rec.IsEnabled=play.IsEnabled=true;back.IsEnabled=clip!=null;}
        };
        clock.Tick+=delegate{
            if(device==null)return;
            try{
                device.Poll();status.Text="录音中  "+device.Seconds.ToString("0.0")+" 秒  ·  读完请点结束";
                if(device.Seconds>45||(j.AutoStop&&device.Voiced>.2&&device.Seconds-device.LastVoice>=2))finish();
            }catch{finish();}
        };
        rec.Click+=delegate{
            StopAudio();
            if(device!=null){finish();return;}
            try{
                device=new Microphone();play.IsEnabled=back.IsEnabled=false;rec.Content="结束录音";
                clip=null;result.Text=feedback.Text="";clock.Start();
            }catch(Exception e){status.Text=e.Message;}
        };
        win.Closed+=delegate{ended=true;clock.Stop();cancel.Cancel();if(device!=null)device.Dispose();cancel.Dispose();};
        win.ShowDialog();
    }
}
}
