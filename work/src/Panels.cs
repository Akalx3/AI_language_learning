using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
namespace Chirp {
public partial class Desk {
    Window Panel(string title,StackPanel stack,double width=570) {
        var scroll=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=M(25,20,25,25)};
        Window panel=new Window{Title=title+"   ·   Chirp",Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(width,w.ActualWidth-20),Height=Math.Min(680,w.ActualHeight-24),MinWidth=435,MinHeight=385,ShowInTaskbar=false,FontFamily=w.FontFamily,FontSize=14,Foreground=w.Foreground,Resources=w.Resources,Background=Paint("White"),Content=scroll};
        panel.PreviewKeyDown+=delegate(object sender,KeyEventArgs a){if(a.Key==Key.Escape)panel.Close();};
        panel.Closing+=delegate{StopAudio();};return panel;
    }
    void Heading(StackPanel p,string s,string sub){
        p.Children.Add(Text(s,23,"#153F3B",true));var t=Text(sub,13,"#5D7774");t.Margin=M(0,5,0,16);p.Children.Add(t);
    }
    void Settings(){
        StopAudio();
        var p=new StackPanel();var box=Panel("练习设置",p);
        Heading(p,Target+"练习设置",llm.Name+"  ·  "+(llm.Backend.Length==0?"加载中":llm.Backend)+"    /    Whisper Base    /    "+(j.Japanese?"Windows 日语语音":"Kokoro"));
        Action<string,FrameworkElement> add=(title,control)=>{
            var row=new DockPanel{Margin=M(0,4,0,8)};
            var titleText=Text(title,14,"#16423E",true);titleText.Width=114;
            row.Children.Add(titleText); row.Children.Add(control);p.Children.Add(row);
        };
        string[] names=j.Japanese?JapaneseAudio.Names():Voice.Names;
        var rates=new[]{.7,.8,.9,.95,1,1.1,1.2};
        var voice=new ComboBox{ItemsSource=names,SelectedIndex=Math.Min(names.Length-1,Math.Max(0,j.Japanese?j.JaVoice:j.Voice))};
        var speed=new ComboBox{ItemsSource=new[]{"0.70 ×","0.80 ×","0.90 ×","0.95 ×","1.00 ×","1.10 ×","1.20 ×"},SelectedIndex=Array.IndexOf(rates,j.Japanese?j.JaSpeed:j.Speed)};
        var lang=new ComboBox{ItemsSource=languages,SelectedIndex=j.Japanese?j.JaLanguage:j.Language};
        add(Target+"音色",voice);add("朗读速度",speed);add("识别语言",lang);
        var tip=Text("音色、速度和识别语言按语种分别保存。想用中文提问，可选自动检测，也可以直接打字。",13,"#57746F");tip.Margin=M(0,0,0,10);p.Children.Add(tip);
        var cb=new List<CheckBox>();
        Action<string,bool> check=(caption,on)=>{var c=new CheckBox{Content=caption,IsChecked=on};p.Children.Add(c);cb.Add(c);};
        check("自动朗读 Pip 的回复",j.AutoTalk);
        check("停顿两秒后结束录音",j.AutoStop);
        check("发送前先让我修改识别结果",j.Confirm);
        check("显示原文字幕",j.ShowEn);
        check("显示中文翻译",j.ShowZh);
        check("练习时复习同一场景上次的表达",j.Remember);
        var msg=Text("每次最长录音 60 秒。Ctrl + 空格控制录音，Esc 取消。只在本机保存对话文字，录音不会写入练习记录。",13,"#506F6B");msg.Margin=M(0,10,0,16);p.Children.Add(msg);
        var buttons=new DockPanel();
        var ok=Click("保存设置",()=>{
            if(j.Japanese){j.JaVoice=voice.SelectedIndex;j.JaLanguage=lang.SelectedIndex;j.JaSpeed=rates[Math.Max(0,speed.SelectedIndex)];}
            else{j.Voice=voice.SelectedIndex;j.Language=lang.SelectedIndex;j.Speed=rates[Math.Max(0,speed.SelectedIndex)];}
            j.AutoTalk=cb[0].IsChecked==true;j.AutoStop=cb[1].IsChecked==true;j.Confirm=cb[2].IsChecked==true;
            j.ShowEn=cb[3].IsChecked==true;j.ShowZh=cb[4].IsChecked==true;j.Remember=cb[5].IsChecked==true;
            Save();Render();box.Close();
        },"#087764","White");ok.Height=42;ok.Width=160;DockPanel.SetDock(ok,Dock.Right);buttons.Children.Add(ok);
        var test=Click("试听"+Target,()=>{
            Speak(j.Japanese?"こんにちは。今日は何について話しましょうか？":"Hi there! What would you like to talk about today?",j.Japanese,voice.SelectedIndex,rates[Math.Max(0,speed.SelectedIndex)]);
        },"#E7F4F0");test.HorizontalAlignment=HorizontalAlignment.Left;test.Width=115;buttons.Children.Add(test);p.Children.Add(buttons);
        box.ShowDialog();
    }
    void History(){
        StopAudio();
        var p=new StackPanel();var box=Panel("练习记录",p,650);
        Heading(p,"练习记录","保留最近 180 次练习。点击任意一条，重听例句、查看反馈或继续练习。");
        if(j.Sessions.Count==0) p.Children.Add(Text("还没有对话。完成一次问答后，记录就会出现在这里。",15));
        foreach(var item in j.Sessions.ToArray()){
            var s=item;var row=new DockPanel{Margin=M(0,4,0,5)};
            var del=Click("删除",()=>{
                if(MessageBox.Show(box,"删除这一条本地练习记录？","确认删除",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                j.Sessions.Remove(s);if(session.Id==s.Id)Fresh();else{Save();Render();}
                p.Children.Remove(row);
            },"Transparent","#AC513B");
            DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);
            var title=new StackPanel();title.Children.Add(Text(s.Label()+"     "+s.Count()+" 轮",15,"#19554B",true));
            title.Children.Add(Text(s.Date+"    录音 "+s.VoiceSeconds()+" 秒",13,"#5A726D"));
            var detail=Click(title,()=>{box.Close();Review(s,false);},"#F0F6F4");detail.HorizontalContentAlignment=HorizontalAlignment.Left;
            detail.Padding=M(14,12,14,12);row.Children.Add(detail);p.Children.Add(row);
        }
        box.ShowDialog();
    }
    void ResumeSession(Session s){
        StopAudio();session=s;j.Japanese=s.Japanese;j.Coach=s.Coach;j.Scene=s.TopicId;j.Difficulty=s.Level;
        ConfigureLanguage();input.Clear();pendingDuration=0;lastAudio=null;notice="";Edit(false);Render();Save();
    }
    void Review(Session s,bool current){
        var p=new StackPanel();var box=Panel("练习复盘",p,686);
        Heading(p,s.Label(),s.Date+"    /    "+Levels(s.Japanese)[s.Level]+"    /    "+s.Count()+" 轮    /    录音 "+s.VoiceSeconds()+" 秒");
        var row=new DockPanel{Margin=M(0,0,0,16)};
        var again=Click(current?"开始新一轮":"继续这次练习",()=>{
            if(current)Fresh();
            else ResumeSession(s);
            box.Close();
        },"#087764","White");again.Width=158;again.Height=40;DockPanel.SetDock(again,Dock.Right);row.Children.Add(again);
        var back=Click("返回对话",()=>box.Close(),"#E6F2EF");back.HorizontalAlignment=HorizontalAlignment.Left;back.Width=105;row.Children.Add(back);p.Children.Add(row);
        var changes=s.Lines.Where(line=>!String.IsNullOrWhiteSpace(line.Better)).ToList();
        var title=Text(changes.Count>0?"建议再说一遍":"试着跟读这句",16,"#174841",true);title.Margin=M(0,0,0,9);p.Children.Add(title);
        var samples=changes.Count>0?changes.Select(v=>v.Better).Distinct().Take(5):new[]{Topic.For(s.Japanese)[s.TopicId].Examples[1]};
        foreach(string phrase in samples){
            var dock=new DockPanel{Margin=M(0,0,0,8)};var listen=Listen(phrase,s.Japanese);DockPanel.SetDock(listen,Dock.Right);dock.Children.Add(listen);dock.Children.Add(Text(phrase,16,"#955121"));p.Children.Add(dock);
            ReadGuide(p,phrase,s.Japanese);
        }
        var label=Text("完整对话",16,"#174841",true);label.Margin=M(0,14,0,6);p.Children.Add(label);
        foreach(var l in s.Lines)AddLine(p,l,true,s.Japanese);
        box.ShowDialog();
    }
    void Snap(string file,int width,int height){
        var root=(FrameworkElement)w.Content;
        w.Width=width;w.Height=height;
        Fit();root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(w.Background,null,new Rect(0,0,width,height));
            dc.DrawRectangle(new VisualBrush(root){Stretch=Stretch.Fill},null,new Rect(24,0,width-48,height-22));
        }
        var bm=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bm.Render(visual);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bm));
        using(var f=File.Create(file))enc.Save(f);
    }
    public void Preview(string folder){
        Snap(System.IO.Path.Combine(folder,"start.png"),1110,731);
        Mode(true);C("Scenes").SelectedIndex=1;
        session.Lines.Add(new Line{User=true,En="Can I get a latte?",Note="用 could 会更客气。",Better="Could I get a latte, please?"});
        session.Lines.Add(new Line{En="Of course! What size would you like?",Zh="当然！您想要多大杯的？"});
        j.ShowZh=true;Render();
        Snap(System.IO.Path.Combine(folder,"tutor.png"),959,632);
        if(C("Scenes").SelectedIndex!=1||session.Count()!=1||P("Messages").Children.Count!=2)throw new Exception("UI smoke test failed");
        var path=Journal.PathName;
        Journal.PathName=System.IO.Path.Combine(folder,"test-journal.json");
        j.Save(session);j.Save(session);
        var loaded=Journal.Open();
        if(loaded.Sessions.Count!=1||loaded.Sessions[0].Lines.Count!=3||loaded.Sessions[0].TopicId!=1||!loaded.Coach)throw new Exception("Journal test failed");
        Journal.PathName=path;
        Mode(false);if(session.Count()!=0||j.Coach)throw new Exception("Mode test failed");
        SwitchTarget(true);
        if(!session.Japanese||j.SpeechLanguage!="ja"||!headline.Contains("今日"))throw new Exception("Japanese toggle failed");
        Snap(System.IO.Path.Combine(folder,"ja.png"),1110,731);
        Mode(true);C("Scenes").SelectedIndex=1;
        Snap(System.IO.Path.Combine(folder,"ja-tutor.png"),930,628);
        SwitchTarget(false);
        if(session.Japanese||j.Scene!=1||j.SpeechLanguage!="en")throw new Exception("English restore failed");
    }
    [STAThread] static int Main(string[] args){
        bool test=args.Length==2&&args[0]=="--preview";
        try{
            bool first;
            using(var mutex=new Mutex(true,"Local\\ChirpPracticeDesktop"+(test?"Preview":""),out first)){
                if(!first){MessageBox.Show("Chirp 已在运行，请从任务栏切换到已打开的窗口。","Chirp");return 0;}
                var app=new Application();
                var desk=new Desk(test,args.Contains("--japanese"));
                if(test){desk.Preview(args[1]);return 0;}
                return app.Run(desk.w);
            }
        }catch(Exception e){
            if(test){File.WriteAllText(System.IO.Path.Combine(args[1],"ui-error.txt"),e.ToString());return 1;}
            MessageBox.Show(e.GetBaseException().Message,"Chirp 运行提示",MessageBoxButton.OK,MessageBoxImage.Information);return 1;
        }
    }
}
}
