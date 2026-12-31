using System;
using System.IO;
using System.Text;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Media;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Automation;

namespace Chirp {
public partial class Desk {
    Window w;
    T Get<T>(string name) where T:class{return (T)w.FindName(name);}
    Button B(string n){return Get<Button>(n);}
    TextBlock T(string n){return Get<TextBlock>(n);}
    StackPanel P(string n){return Get<StackPanel>(n);}
    ComboBox C(string n){return Get<ComboBox>(n);}
    TextBox input;
    ScrollViewer log;
    Journal j;
    Session session;
    Topic topic {get{return Topic.For(j.Japanese)[j.Scene];}}
    readonly LocalModel llm=new LocalModel();
    CancellationTokenSource stop=new CancellationTokenSource();
    CancellationTokenSource request;
    Microphone mic;
    SoundPlayer player;
    byte[] lastAudio;
    DispatcherTimer timer;
    int playId;
    bool busy,init=true,closed,playing,loading,preview,recognizing,queuedRecording;
    string notice="", pending="",headline="";
    DateTime expires=DateTime.MinValue;
    double pendingDuration;
    static readonly string[] EnLevels={"A1  入门 · 简单短句","A2  初级 · 生活交流","B1  中级 · 连贯表达","B2  进阶 · 深入讨论"};
    static readonly string[] JaLevels={"入门 · 简单短句","初级 · 日常会话","中级 · 连贯表达","进阶 · 敬语与讨论"};
    static readonly FontFamily JapaneseFont=new FontFamily("Yu Gothic UI, Meiryo, Microsoft YaHei UI");
    string[] Levels(bool ja){return ja?JaLevels:EnLevels;}
    string[] languages{get{return j.Japanese?new[]{"日语优先","中日文自动检测","中文求助"}:new[]{"英语优先","中英文自动检测","中文求助"};}}
    string Target{get{return j.Japanese?"日语":"英语";}}
    void ReadGuide(StackPanel dest,string text,bool ja){
        if(!ja||!j.ShowKana)return;
        string kana=Kana.Guide(text);if(kana.Length==0)return;
        var guide=Text(kana,13,"#167766");guide.FontFamily=JapaneseFont;guide.Margin=M(0,3,0,0);dest.Children.Add(guide);
    }
    void ConfigureLanguage(){
        init=true;
        C("Scenes").ItemsSource=Topic.For(j.Japanese).Select(t=>t.Title).ToArray();
        C("Level").ItemsSource=Levels(j.Japanese);
        C("Scenes").SelectedIndex=j.Scene; C("Level").SelectedIndex=j.Difficulty;
        T("LevelLabel").Text=Target+"水平";
        w.Title="Chirp  ·  "+Target+"口语陪练";
        input.ToolTip="输入"+Target+"或中文，按 Enter 发送";
        input.FontFamily=j.Japanese?JapaneseFont:w.FontFamily;
        T("Greeting").FontFamily=j.Japanese?JapaneseFont:new FontFamily("Georgia, Microsoft YaHei UI");
        Toggle(B("UseEn"),!j.Japanese,"#087764");Toggle(B("UseJa"),j.Japanese,"#087764");
        B(j.Japanese?"UseJa":"UseEn").Foreground=Brushes.White;
        B("KanaButton").Visibility=j.Japanese?Visibility.Visible:Visibility.Collapsed;
        init=false;
    }
    void SwitchTarget(bool ja){
        if(busy||mic!=null||queuedRecording||j.Japanese==ja)return;
        j.Japanese=ja;ConfigureLanguage();Fresh();
    }
    static Brush Paint(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
    static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
    public static TextBlock Text(string text,double size=14,string color="#214844",bool bold=false){
        return new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=Paint(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
    }
    static Button Click(object text,Action action,string bg="Transparent",string fg="#087764"){
        var b=new Button{Content=text,Foreground=Paint(fg),Background=Paint(bg),Padding=M(9,6,9,6),Cursor=Cursors.Hand};
        b.Click+=delegate{action();};return b;
    }
    Button Listen(string en,bool? ja=null){
        var icon=Text("\uE767",16,"#087764");
        icon.FontFamily=new FontFamily("Segoe MDL2 Assets");
        var b=Click(icon,()=>Speak(en,ja),"#EAF6F2");
        b.ToolTip="听示范";AutomationProperties.SetName(b,"听示范");b.VerticalAlignment=VerticalAlignment.Center;
        return b;
    }
    static void Toggle(Button b,bool selected,string color="#E3F3ED"){
        b.Background=Paint(selected?color:"Transparent");
        b.Foreground=Paint(selected?"#086959":"#5F7774");
    }
    public Desk(bool test,bool startJapanese=false) {
        preview=test;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            w=(Window)XamlReader.Load(stream);
        if(!test){
            w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-12);
            w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width-12);
            if(w.Height>SystemParameters.WorkArea.Height||w.Width>SystemParameters.WorkArea.Width)w.WindowState=WindowState.Maximized;
        }
        j=test?new Journal():Journal.Open();
        input=Get<TextBox>("Input");log=Get<ScrollViewer>("ChatLog");
        if(startJapanese)j.Japanese=true;
        ConfigureLanguage();
        B("UseEn").Click+=delegate{SwitchTarget(false);};
        B("UseJa").Click+=delegate{SwitchTarget(true);};
        B("KanaButton").Click+=delegate{j.ShowKana=!j.ShowKana;Render();Save();};
        C("Scenes").SelectionChanged+=delegate{if(!init&&C("Scenes").SelectedIndex>=0){j.Scene=C("Scenes").SelectedIndex;Fresh();}};
        C("Level").SelectionChanged+=delegate{if(!init&&C("Level").SelectedIndex>=0){j.Difficulty=C("Level").SelectedIndex;session.Level=j.Difficulty;Save();}};
        B("Friend").Click+=delegate{Mode(false);};B("Tutor").Click+=delegate{Mode(true);};
        B("NewRound").Click+=delegate{C("Scenes").SelectedIndex=(j.Scene+1)%Topic.For(j.Japanese).Length;};
        B("Settings").Click+=delegate{Settings();};
        B("History").Click+=delegate{History();};
        B("Finish").Click+=delegate{StopAudio();Save();Review(session,true);};
        B("Mic").Click+=delegate{Record();};
        B("PlayOpen").Click+=delegate{Speak(headline);};
        B("Repeat").Click+=delegate{Repeat(headline);};
        B("English").Click+=delegate{j.ShowEn=!j.ShowEn;Render();Save();};
        B("Translate").Click+=delegate{j.ShowZh=!j.ShowZh;Render();Save();};
        B("Keyboard").Click+=delegate{Edit(Get<DockPanel>("Editor").Visibility!=Visibility.Visible);};
        B("Send").Click+=delegate{Submit();};
        B("StopPlay").Click+=delegate{if(playing)StopAudio();else if(request!=null)request.Cancel();};
        B("Replay").Click+=delegate{if(lastAudio!=null)Play(lastAudio,"正在回听");};
        input.PreviewKeyDown+=delegate(object s,KeyEventArgs a){if(a.Key==Key.Enter){a.Handled=true;Submit();}};
        w.PreviewKeyDown+=delegate(object s,KeyEventArgs a){
            if(a.Key==Key.Escape){a.Handled=true;if(mic!=null)Discard();else if(playing)StopAudio();else if(busy&&request!=null)request.Cancel();else Edit(false);}
            if(a.Key==Key.Space&&Keyboard.Modifiers==ModifierKeys.Control&&!a.IsRepeat){a.Handled=true;Record();}
        };
        w.SizeChanged+=delegate{Fit();};
        for(int i=0;i<5;i++)P("Bars").Children.Add(new Border{CornerRadius=new CornerRadius(2),Width=3,Height=new[]{6,14,21,12,6}[i],Background=Paint("#C9F9EB"),VerticalAlignment=VerticalAlignment.Center,Margin=M(1.5,0,1.5,0)});
        w.Loaded+=delegate{Fit();if(!preview)StartUp();};
        w.Closed+=delegate{
            closed=true;timer.Stop();Discard();StopAudio();stop.Cancel();llm.Dispose();
            if(session.Lines.Last().User){
                if(pending.Length>0)session.Lines.Add(new Line{En=pending});
                else session.Lines.RemoveAt(session.Lines.Count-1);
            }
            Save();
        };
        timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(70)};timer.Tick+=delegate{Tick();};
        if(!preview)timer.Start();
        init=false;Fresh();
    }
    void Fit(){
        double h=w.ActualHeight>100?w.ActualHeight:w.Height;
        double width=w.ActualWidth>100?w.ActualWidth:w.Width;
        bool compact=h<710||width<1030;
        Get<Border>("Stage").Height=compact?166:Math.Min(240,Math.Max(196,h*.264));
        bool longLine=j!=null&&j.Japanese?headline.Length>23:headline.Length>62;
        T("Greeting").FontSize=longLine?(compact?16:18):(compact?18:23);
        T("Greeting").LineHeight=T("Greeting").FontSize+5;
        Get<ScrollViewer>("PromptScroll").MaxHeight=Get<Border>("Stage").Height-89;
        B("Mic").Width=compact?183:222;
        T("Status").MaxWidth=compact?223:300;
    }
    void Mode(bool coach){ if(coach==j.Coach||busy||mic!=null)return;j.Coach=coach;Fresh();}
    void Fresh(){
        StopAudio();if(mic!=null)Discard();lastAudio=null;pendingDuration=0;input.Text="";Edit(false);
        session=new Session{TopicId=j.Scene,Coach=j.Coach,Level=j.Difficulty,Japanese=j.Japanese};
        session.Lines.Add(new Line{En=j.Coach?topic.Coach:topic.Friend,Zh=j.Coach?topic.CZh:topic.Zh});
        notice="";Render();Save();
    }
    void Save(){
        if(preview||(!closed&&session!=null&&session.Lines.Last().User))return;
        try{j.Save(session);}catch{Tell("无法保存练习记录，请检查磁盘空间。");}
    }
    void Tell(string s,int seconds=6){notice=s;expires=DateTime.Now.AddSeconds(seconds);Status();}
    void Status(){
        string msg="";
        if(mic!=null)msg="正在听  "+mic.Seconds.ToString("0.0")+" 秒  ·  再点结束";
        else if(playing)msg=playStatus;
        else if(queuedRecording)msg="已录好，等上一轮点评完成…";
        else if(recognizing)msg="正在识别语音…";
        else if(busy)msg=loading?"正在载入模型…":pending.Length==0?"Pip 正在想…":"正在整理反馈，可以接着说";
        else if(notice.Length>0&&DateTime.Now<expires)msg=notice;
        else if(loading)msg="正在载入本地模型…";
        else msg=j.AutoStop?(j.Confirm?"停顿 2 秒后可修改文字":"说完停顿 2 秒自动提交"):"再次点击麦克风结束录音";
        T("Status").Text=msg; T("Status").ToolTip=msg;
        B("StopPlay").Visibility=(playing||(busy&&mic==null&&!queuedRecording&&pending.Length==0))?Visibility.Visible:Visibility.Collapsed;
        B("StopPlay").Content=playing?"停止播放":"取消";
    }
    void Controls(){
        bool free=!busy&&mic==null&&!queuedRecording;
        foreach(var n in new[]{"UseEn","UseJa","Friend","Tutor","History","Settings","Send","Keyboard","NewRound","PlayOpen","Repeat"})B(n).IsEnabled=free;
        B("Replay").IsEnabled=free&&lastAudio!=null;
        B("Finish").IsEnabled=free&&session.Count()>0;
        C("Scenes").IsEnabled=C("Level").IsEnabled=input.IsEnabled=free;
        B("Mic").IsEnabled=!queuedRecording&&(!busy||pending.Length>0||mic!=null);
        B("Mic").Background=Paint(mic==null?"#087764":"#C45234");
        T("MicLabel").Text=mic==null?"点击说话":"结束录音";T("MicSymbol").Text=mic==null?"\uE720":"\uE71A";
        Status();
    }
    async void StartUp(){
        loading=true;Status();
        try{
            bool ja=j.Japanese;
            var warm=Task.Run(()=>{try{if(ja)JapaneseAudio.Names();else Voice.Warmup();}catch{}});
            await Task.Run(()=>llm.Ready(stop.Token));
            await warm;
            if(!closed)Tell("本地就绪  ·  "+llm.Name,4);
        }catch(Exception ex){if(!closed)Tell(ex.Message,25);}
        finally{loading=false;Status();}
    }
    string Previous(){
        if(!j.Remember)return "";
        foreach(var s in j.Sessions.Where(item=>item.Id!=session.Id&&item.TopicId==j.Scene&&item.Japanese==j.Japanese)){
            var line=s.Lines.LastOrDefault(v=>!String.IsNullOrWhiteSpace(v.Better));
            if(line!=null)return line.Better;
        }
        return "";
    }
    void Render(){
        Toggle(B("Friend"),!j.Coach,"White");Toggle(B("Tutor"),j.Coach,"White");
        Toggle(B("English"),j.ShowEn);Toggle(B("Translate"),j.ShowZh);
        var current=session.Lines.Last(v=>!v.User);
        headline=pending.Length>0?pending:current.En;
        Fit();Get<ScrollViewer>("PromptScroll").ScrollToTop();
        T("Greeting").Text=j.ShowEn?headline:(j.Japanese?"先听 Pip 说一遍…":"Listen to Pip…");
        Toggle(B("KanaButton"),j.ShowKana);
        T("Reading").Text=j.Japanese&&j.ShowEn&&j.ShowKana?Kana.Guide(headline):"";
        T("Reading").Visibility=T("Reading").Text.Length>0?Visibility.Visible:Visibility.Collapsed;
        T("GreetZh").Visibility=j.ShowZh?Visibility.Visible:Visibility.Collapsed;
        T("GreetZh").Text=pending.Length>0?"":current.Zh;
        int count=session.Count();
        T("Stats").Text="对话 "+count+" 轮";
        int sec=session.VoiceSeconds();
        T("Time").Text="录音  "+String.Format("{0:00}:{1:00}",sec/60,sec%60);
        string previous=Previous();
        T("TipsTitle").Text=j.Coach?"练习步骤":"随口说一句";
        P("Tips").Children.Clear();
        int step=Math.Min(count,2);
        for(int i=0;i<3;i++) {
            var row=new StackPanel{Margin=M(0,7,0,6)};
            if(j.Coach){
                var title=Text((i+1)+"   "+topic.Tasks[i],14,i==step?"#086C58":"#637C78",i==step);
                title.Margin=M(0,0,0,i==step?7:0);row.Children.Add(title);
            }
            if(!j.Coach||i==step){
                var dock=new DockPanel();
                var play=Listen(topic.Examples[i]);DockPanel.SetDock(play,Dock.Right);dock.Children.Add(play);
                var phrase=Text(topic.Examples[i],16,"#234D48",true);phrase.Margin=M(0,0,6,0);dock.Children.Add(phrase);
                if(j.Japanese)phrase.FontFamily=JapaneseFont;
                row.Children.Add(dock);
                ReadGuide(row,topic.Examples[i],j.Japanese);
                var meaning=Text(topic.Meanings[i],13,"#647B78");meaning.Margin=M(0,1);row.Children.Add(meaning);
            }
            P("Tips").Children.Add(row);
        }
        if(j.Coach&&count>=3)P("Tips").Children.Add(Text("已练习三轮，可以继续聊或复盘。",13,"#087764"));
        P("Recall").Children.Clear();
        if(!String.IsNullOrEmpty(previous)){
            P("Recall").Children.Add(Text("上次的表达",14,"#9F582C",true));
            var r=new DockPanel();var btn=Listen(previous);DockPanel.SetDock(btn,Dock.Right);r.Children.Add(btn);r.Children.Add(Text(previous));P("Recall").Children.Add(r);
        }
        P("Messages").Children.Clear();
        if(count==0){
            var hint=new StackPanel{Margin=M(8,13,5,8)};
            var title=Text(j.Coach?"先试一句，Pip 会帮你调整表达":"轮到你了，想说什么都可以",17,"#214844",true);
            hint.Children.Add(title);
            var info=Text(j.Coach?"每轮先听"+Target+"回复，再看中文点评。卡住时可以用中文求助。":"点麦克风用"+Target+"回答。想先听一遍，就点 Pip 旁边的喇叭。",14,"#647B78");info.Margin=M(0,8,0,15);hint.Children.Add(info);
            var card=new DockPanel();
            string demo=j.Coach?topic.Examples[0]:(j.Japanese?Topic.JaStarter:Topic.Starter)[j.Scene];
            var btn=Listen(demo);DockPanel.SetDock(btn,Dock.Right); card.Children.Add(btn);
            var shadow=Click("跟读",()=>Repeat(demo),"#FCE6C5","#86451E");shadow.VerticalAlignment=VerticalAlignment.Center;shadow.Margin=M(0,0,7,0);DockPanel.SetDock(shadow,Dock.Right);card.Children.Add(shadow);
            var stack=new StackPanel();
            stack.Children.Add(Text(j.Coach?"本轮目标  ·  "+topic.Tasks[0]:"开口示范",13,"#995426",true));
            var example=Text(demo,18,"#513D2D");example.FontFamily=j.Japanese?JapaneseFont:new FontFamily("Georgia");example.Margin=M(0,6,6,0);stack.Children.Add(example);
            ReadGuide(stack,demo,j.Japanese);
            card.Children.Add(stack);
            hint.Children.Add(new Border{CornerRadius=new CornerRadius(13),Background=Paint("#FFF5E6"),Padding=M(16,13,16,13),Child=card});
            P("Messages").Children.Add(hint);
        }else foreach(var v in session.Lines)if(v!=current||pending.Length>0)AddLine(P("Messages"),v,false,session.Japanese);
        Controls();
        if(count>0)log.ScrollToEnd();else log.ScrollToHome();
    }
    void AddLine(StackPanel dest,Line line,bool review,bool ja){
        var col=new StackPanel{Margin=M(4,5,4,12)};
        var dock=new DockPanel();
        if(!line.User){
            var btn=Listen(line.En,ja);DockPanel.SetDock(btn,Dock.Right);dock.Children.Add(btn);
        }
        var text=Text((review||j.ShowEn||line.User)?line.En:"•••",review?16:18,line.User?"#20574D":"#193B38");
        if(ja)text.FontFamily=JapaneseFont;
        text.Margin=M(0,0,9,0);
        dock.Children.Add(text);
        col.Children.Add(Text(line.User?"你":"Pip",13,line.User?"#587770":"#087764",true));
        var bubble=new Border{Background=Paint(line.User?"#E8F6F1":"#F4F7F6"),Padding=M(13,9,13,9),CornerRadius=new CornerRadius(12),Margin=M(0,5,0,0),Child=dock};
        col.Children.Add(bubble);
        if(!line.User&&(review||j.ShowEn))ReadGuide(col,line.En,ja);
        if((review||j.ShowZh)&&!String.IsNullOrEmpty(line.Zh)){
            var zh=Text(line.Zh,14,"#587770");zh.Margin=M(9,6,0,0);col.Children.Add(zh);
        }
        if(!String.IsNullOrWhiteSpace(line.Better)||!String.IsNullOrWhiteSpace(line.Note)){
            var detail=new StackPanel();
            if(!String.IsNullOrWhiteSpace(line.Better)){
                var r=new DockPanel();var btn=Listen(line.Better,ja);DockPanel.SetDock(btn,Dock.Right);r.Children.Add(btn);
                if(!review){var rep=Click("跟读",()=>Repeat(line.Better),"#FCE6C5","#86451E");rep.Margin=M(0,0,7,0);rep.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(rep,Dock.Right);r.Children.Add(rep);}
                r.Children.Add(Text("可以这样说   "+line.Better,15,"#704423",true));
                detail.Children.Add(r);ReadGuide(detail,line.Better,ja);
            }
            if(!String.IsNullOrWhiteSpace(line.Note))detail.Children.Add(Text(line.Note,14,"#775438"));
            col.Children.Add(new Border{Background=Paint("#FFF5E5"),CornerRadius=new CornerRadius(11),Padding=M(13,9,13,9),Margin=M(0,5,0,0),Child=detail});
        }
        dest.Children.Add(col);
    }
    void Edit(bool show){
        Get<DockPanel>("Editor").Visibility=show?Visibility.Visible:Visibility.Collapsed;
        if(show){input.Focus();input.CaretIndex=input.Text.Length;}
    }
    void Submit(){
        if(busy||mic!=null||queuedRecording)return;
        if(String.IsNullOrWhiteSpace(input.Text)){Tell("先输入一句话。");return;}
        string value=input.Text.Trim();input.Clear();Edit(false);
        double duration=pendingDuration;pendingDuration=0;
        Talk(value,duration);
    }
    async void Talk(string value,double duration){
        if(busy||closed)return;
        StopAudio();notice="";busy=true;pending="";
        var lines=new List<Line>(session.Lines);
        var goal=topic.Tasks[Math.Min(session.Count()+1,2)];
        if(session.Count()>=2)goal="自然拓展话题，鼓励用户用完整句表达自己的观点";
        var prompt=LocalModel.Prompt(j.Coach,j.Coach?topic.Role:topic.Title,Levels(j.Japanese)[j.Difficulty],goal,Previous(),j.Japanese);
        string modelInput=j.Japanese?Kana.ForModel(value,j.Scene):value;
        if(j.Japanese&&j.Coach){
            prompt+=" 学生可参考的正确范例："+String.Join(" / ",topic.Examples)+"。不要替学生说出下一步的答案。";
            if(j.Scene==1)prompt+=" 顾客说「一杯」是点一杯饮品。已点饮品时请问「サイズはいかがなさいますか？」；已选尺寸时请问堂食还是外带。";
        }
        var line=new Line{User=true,En=value,Seconds=duration};
        session.Lines.Add(line);
        request=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        var tk=request.Token;
        Render();
        try{
            var ans=await llm.Chat(prompt,lines,modelInput,reply=>{
                w.Dispatcher.Invoke(new Action(delegate{
                    if(tk.IsCancellationRequested||closed)return;
                    pending=reply;Render();if(j.AutoTalk)Speak(reply);
                }));
            },tk,j.Japanese);
            tk.ThrowIfCancellationRequested();
            if(j.Japanese)Kana.CheckFeedback(ans,modelInput,j.Coach);
            line.Better=ans.better;line.Note=ans.note;
            session.Lines.Add(new Line{En=ans.reply,Zh=ans.chinese});
            Save();
        }catch(Exception e){
            session.Lines.Remove(line);
            if(!closed){
                input.Text=value;pendingDuration=duration;Edit(true);
                Tell(tk.IsCancellationRequested?"已取消，原句已保留":(e is HttpRequestException?"连接中断，原句已保留，请重试。":e.Message),16);
            }
        }finally{
            busy=false;pending="";request.Dispose();request=null;
            if(!closed){Render();if(input.Text.Length>0)input.Focus();}
        }
    }
    void Discard(){
        if(mic!=null){mic.Dispose();mic=null;}
        if(!closed){Controls();Tell("已取消录音");}
    }
    async void Record(){
        if(closed||queuedRecording||(busy&&pending.Length==0&&mic==null))return;
        StopAudio();
        if(mic==null){
            try{mic=new Microphone();notice="";Controls();}
            catch(Exception ex){Tell(ex.Message,15);}
            return;
        }
        var device=mic;mic=null;
        try{lastAudio=device.Finish();}
        catch{device.Dispose();Tell("无法结束录音，请再试一次。");Controls();return;}
        if(busy){
            queuedRecording=true;Controls();
            while(busy&&!closed)await Task.Delay(70);
            queuedRecording=false;
            if(closed)return;
        }
        var task=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);request=task;
        busy=recognizing=true;Controls();
        bool submitAfter=false;
        try{
            if(device.Voiced<.1||device.Seconds<.3){Tell("没听清，请靠近麦克风再试一次。");return;}
            var str=await Voice.Listen(lastAudio,j.SpeechLanguage,task.Token);
            task.Token.ThrowIfCancellationRequested();
            if(String.IsNullOrWhiteSpace(str)){Tell("没听清，请用稍长的句子再试一次。");return;}
            bool review=j.Confirm||input.Text.Length>0||str.Length>450;
            input.Text=(input.Text+" "+str).Trim();
            pendingDuration+=device.Seconds;
            Edit(review);
            if(!review)submitAfter=true;
            else Tell("可修改识别结果，按 Enter 发送。");
        }catch(Exception e){if(!closed)Tell(task.IsCancellationRequested?"已取消识别":e.Message,10);}
        finally{
            device.Dispose();busy=recognizing=false;task.Dispose();request=null;Controls();
            if(Get<DockPanel>("Editor").Visibility==Visibility.Visible)input.Focus();
        }
        if(submitAfter)Submit();
    }
    void Tick(){
        if(mic!=null){
            try{
                mic.Poll();
                if(mic.Seconds>=60||(j.AutoStop&&mic.Voiced>.2&&mic.Seconds-mic.LastVoice>=2.0)){Record();return;}
            }catch{Discard();Tell("录音中断，请检查麦克风。");}
        }
        for(int i=0;i<5;i++){
            double v=new[]{6,14,21,12,6}[i];
            if(mic!=null)v=Math.Min(26,4+mic.Peak*330*Math.Abs(Math.Cos(i+mic.Seconds*7)));
            ((Border)P("Bars").Children[i]).Height=v;
        }
        Status();
    }
    string playStatus="";
    void StopAudio(){
        playId++;playing=false;
        if(player!=null){try{player.Stop();player.Dispose();}catch{}player=null;}
        if(!closed)Status();
    }
    async void Speak(string en,bool? japanese=null,int? voiceOverride=null,double? speedOverride=null){
        if(closed||mic!=null||recognizing||queuedRecording)return;
        StopAudio();
        int id=playId;playing=true;playStatus="正在准备朗读…";Status();
        bool ja=japanese??j.Japanese;
        int v=voiceOverride??(ja?j.JaVoice:j.Voice);double speed=speedOverride??(ja?j.JaSpeed:j.Speed);
        try{
            var audio=await Task.Run(()=>Voice.Speak(en,v,speed,ja));
            if(id==playId&&!closed)Play(audio,"Pip 正在说话…");
        }catch{if(id==playId){StopAudio();Tell(ja?"朗读失败，请检查 Windows 日语语音包。":"朗读失败，请检查语音文件。");}}
    }
    async void Play(byte[] audio,string label){
        StopAudio();int id=playId;
        playing=true;playStatus=label;Status();
        try{
            using(var ms=new MemoryStream(audio)){
                player=new SoundPlayer(ms);player.Load();player.Play();
                await Task.Delay((int)((audio.Length-44)*1000L/BitConverter.ToInt32(audio,28))+250);
            }
        }catch{Tell("没有播放声音，请检查扬声器。");}
        finally{if(id==playId)StopAudio();}
    }
}
}
