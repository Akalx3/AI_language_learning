using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;

namespace Chirp {
public class Topic {
    public static string[] Starter={
        "I had a busy day, but I finally got some time to relax.",
        "I usually order an iced latte with oat milk.",
        "I’d love to visit New Zealand and go hiking.",
        "A quiet room and a comfortable bed make a big difference.",
        "I had some amazing noodles on Sunday.",
        "I’d love a job where I can use my creativity.",
        "I’m thinking of meeting a friend for lunch.",
        "I want to feel more confident when I travel."
    };
    public static readonly string[] JaStarter={
        "今日は仕事のあとで、少し散歩しました。","いつもカフェラテを頼みます。","次は北海道に行ってみたいです。",
        "静かで駅に近いホテルが好きです。","昨日、おいしいラーメンを食べました。","人と話す仕事がしたいです。",
        "土曜日に友達と映画を見に行きます。","日本を旅行するときに、地元の人と話したいです。"
    };
    public string Title,Role,Friend,Zh,Coach,CZh;
    public string[] Tasks,Examples,Meanings;
    Topic(string title,string role,string greeting,string zh,string coach,string czh,string tasks,string ex,string means){
        Title=title;Role=role;Friend=greeting;Zh=zh;Coach=coach;CZh=czh;
        Tasks=tasks.Split('|');Examples=ex.Split('|');Meanings=means.Split('|');
    }
    public static readonly Topic[] All={
        new Topic("日常闲聊","Everyday life","Hey! How was your day?","嗨！今天过得怎么样？","Tell me one thing you did today.","说一件你今天做过的事。",
            "用过去时说一件事|补充一个细节|说说你的感受","I went for a walk today.|On my way back, I saw…|It made me feel…","我今天去散步了。|回来的路上，我看见了……|这让我觉得……"),
        new Topic("咖啡店点单","At a café. You are the barista, learner is the customer.","What’s your go-to coffee order?","你平时最常点哪种咖啡？","Welcome! What can I get you?","欢迎光临！想喝点什么？",
            "礼貌地选一杯饮品|说清尺寸和偏好|确认价格并结账","Could I get a latte, please?|A small one with oat milk.|How much is that?","请给我一杯拿铁，好吗？|小杯，加燕麦奶。|一共多少钱？"),
        new Topic("旅行与问路","Travel. You are a local helping a visitor.","Where would you love to travel next?","下次你最想去哪里旅行？","Hi! Are you looking for something?","你好！在找什么地方吗？",
            "问清目的地方向|追问路程或时间|复述路线并感谢","How do I get to the station?|Is it within walking distance?|So I turn left here, right?","去车站怎么走？|走路能到吗？|所以我在这里左转，对吗？"),
        new Topic("酒店入住","Hotel check-in. You are the receptionist.","What makes a hotel feel like home?","什么样的酒店让你有家的感觉？","Good evening! Do you have a booking?","晚上好！您有预订吗？",
            "报出预订姓名|询问房间或早餐|确认退房时间","I have a booking under Lee.|Is breakfast included?|What time is checkout?","我用 Lee 这个名字预订了。|包含早餐吗？|几点退房？"),
        new Topic("餐厅用餐","Dining out. You are the waiter.","What’s the best meal you’ve had lately?","你最近吃过最好吃的一顿饭是什么？","Hi there! Are you ready to order?","你好！现在可以点餐了吗？",
            "请对方推荐菜品|说明饮食偏好|礼貌地买单","What would you recommend?|Could you make it less spicy?|Could we have the bill?","你推荐哪道菜？|可以少放点辣吗？|麻烦结账好吗？"),
        new Topic("工作面试","Job interview. You are an interviewer.","What would your ideal job be like?","你的理想工作是什么样的？","Could you tell me about yourself?","可以做个简单的自我介绍吗？",
            "简短介绍自己|用实例展示能力|反问一个岗位问题","I have experience in…|One challenge I faced was…|What does a typical day look like?","我有……方面的经验。|我遇到过的一个挑战是……|典型的一天是什么样的？"),
        new Topic("朋友邀约","Weekend plans with a friend.","Anything fun planned for the weekend?","周末有什么好玩的计划吗？","Let’s meet up! What should we do?","我们见个面吧！你想做点什么？",
            "提出一项活动|协商合适的时间|确认地点和计划","How about going hiking?|Does Saturday work for you?|Let’s meet at the entrance.","去徒步怎么样？|周六你方便吗？|我们在入口见吧。"),
        new Topic("表达观点","Discuss learning English, ask about reasons and examples.","What keeps you motivated to learn English?","什么让你一直有动力学英语？","Is it better to study alone or with friends?","独自学习还是和朋友一起学习更好？",
            "给出明确观点|举例支持观点|补充另一种可能","I prefer studying with friends.|For example, last week…|On the other hand,…","我更喜欢和朋友一起学习。|比如，上周……|另一方面，……")
    };
    public static readonly Topic[] Ja={
        new Topic("日常闲聊","你是朋友，和对方聊今天的经历。","今日はどんな一日だった？","你今天过得怎么样？","今日は何をしましたか？","你今天做了什么？",
            "用过去式说一件事|补充地点或同行的人|说说感受","今日は散歩しました。|友達と公園に行きました。|とても楽しかったです。","我今天散步了。|我和朋友去了公园。|非常开心。"),
        new Topic("咖啡店点单","你是日本咖啡店店员，用户是顾客，你用服务业礼貌日语接单。","カフェでは何をよく頼む？","在咖啡店你常点什么？","いらっしゃいませ。ご注文はお決まりですか？","欢迎光临。您想好点什么了吗？",
            "礼貌地说出饮品和数量|选择大小或冷热|确认堂食还是外带","コーヒーを一杯お願いします。|ホットのＭサイズでお願いします。|持ち帰りでお願いします。","请给我一杯咖啡。|请给我中杯热的。|请帮我打包带走。"),
        new Topic("旅行与问路","你是日本当地居民，用户是想问路的旅客。","次はどこに旅行したい？","下次你想去哪里旅行？","どちらまで行きたいですか？","您想去哪里？",
            "礼貌地问路|问步行时间|复述方向并致谢","すみません、駅はどこですか？|歩いて何分ぐらいですか？|ここを右ですね。ありがとうございます。","请问车站在哪里？|步行大约要几分钟？|这里右转，对吗？谢谢您。"),
        new Topic("酒店入住","你是日本酒店的前台，用户是刚到酒店的客人。","どんなホテルに泊まりたい？","你想住什么样的酒店？","いらっしゃいませ。ご予約のお名前をお願いします。","欢迎光临。请问预订时用的姓名是？",
            "报出预订姓名|询问早餐|确认退房时间","予約した田中です。|朝食は付いていますか？|チェックアウトは何時ですか？","我是预订了房间的田中。|含早餐吗？|几点退房？"),
        new Topic("餐厅用餐","你是日本餐厅服务员，接待前来用餐的顾客。","最近、何かおいしいものを食べた？","最近吃过什么好吃的吗？","いらっしゃいませ。何名様ですか？","欢迎光临。请问几位？",
            "说明用餐人数|询问推荐菜|点一道菜","二人です。|おすすめは何ですか？|では、それを一つください。","两位。|推荐什么菜呢？|那请给我一份那个。"),
        new Topic("工作面试","你是面试官，用户是应聘者，请用自然礼貌的面试用语。","どんな仕事をしてみたい？","你想尝试什么样的工作？","まず、簡単に自己紹介をお願いします。","首先，请做一个简短的自我介绍。",
            "礼貌地自我介绍|介绍一段工作经历|提出岗位相关问题","田中と申します。よろしくお願いいたします。|営業の仕事を三年していました。|一日の流れを教えていただけますか？","我叫田中，请多关照。|我做过三年销售。|能介绍一下一天的工作安排吗？"),
        new Topic("朋友邀约","你是朋友，和对方用自然的口语商量周末计划。","週末は何か予定がある？","周末有什么安排吗？","今度の週末、一緒に何かしない？","这个周末要不要一起做点什么？",
            "用邀请句提出活动|商量时间|确认碰面地点","映画を見に行かない？|土曜日の午後はどう？|じゃあ、駅の前で会おう。","要不要去看电影？|星期六下午怎么样？|那就在车站前碰面吧。"),
        new Topic("表达观点","你是语言交换伙伴，鼓励对方给出观点、原因和例子。","どうして日本語を勉強しているの？","你为什么学习日语？","一人で勉強するのと、友達と勉強するのと、どちらが好きですか？","你喜欢独自学习，还是和朋友一起学习？",
            "表达个人偏好|说明一个理由|补充具体例子","一人で勉強するほうが好きです。|自分のペースでできるからです。|例えば、朝は発音の練習をします。","我更喜欢独自学习。|因为可以按自己的节奏来。|比如，我会在早晨练发音。")
    };
    public static Topic[] For(bool japanese){return japanese?Ja:All;}
}
public class Session {
    public string Id=Guid.NewGuid().ToString("N");
    public string Date=DateTime.Now.ToString("yyyy-MM-dd HH:mm");
    public bool Coach,Japanese;
    public int TopicId,Level;
    public List<Line> Lines=new List<Line>();
    public int Count(){return Lines.Count(v=>v.User);}
    public int VoiceSeconds(){return (int)Math.Round(Lines.Sum(v=>v.Seconds));}
    public string Label(){return (Japanese?"日语":"英语")+" · "+Topic.For(Japanese)[TopicId].Title+" · "+(Coach?"外教":"朋友");}
}
public class Journal {
    public int Voice=0,Level=1,TopicId=0;
    public bool AutoTalk=true,Confirm=false,ShowZh=false,AutoStop=true,Coach=false,ShowEn=true,Remember=true;
    public double Speed=0.95;
    public int Language=0;
    // Keep the original English fields and JSON keys so version 1 journals open unchanged.
    public bool Japanese,ShowKana=true;
    public int JaLevel=0,JaVoice=0,JaTopic=0,JaLanguage=0;
    public double JaSpeed=0.90;
    [System.Web.Script.Serialization.ScriptIgnore]
    public int Difficulty{get{return Japanese?JaLevel:Level;} set{if(Japanese)JaLevel=value;else Level=value;}}
    [System.Web.Script.Serialization.ScriptIgnore]
    public int Scene{get{return Japanese?JaTopic:TopicId;} set{if(Japanese)JaTopic=value;else TopicId=value;}}
    [System.Web.Script.Serialization.ScriptIgnore]
    public string SpeechLanguage{get{return new[]{Japanese?"ja":"en","auto","zh"}[Japanese?JaLanguage:Language];}}
    public List<Session> Sessions=new List<Session>();
    public static readonly string DirectoryName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ChirpPractice");
    public static string PathName=Path.Combine(DirectoryName,"journal.json");
    public static Journal Open(){
        if(!File.Exists(PathName))return new Journal();
        try {
            var data=Json.Read<Journal>(File.ReadAllText(PathName));
            if(data.Level<0||data.Level>3||data.Voice<0||data.Voice>3||data.TopicId<0||data.TopicId>=Topic.All.Length||data.Language<0||data.Language>2||data.Speed<0.6||data.Speed>1.4||data.Sessions==null)throw new Exception();
            if(data.JaLevel<0||data.JaLevel>3)data.JaLevel=0;
            if(data.JaLanguage<0||data.JaLanguage>2)data.JaLanguage=0;
            if(data.JaTopic<0||data.JaTopic>=Topic.Ja.Length)data.JaTopic=0;
            if(data.JaSpeed<.6||data.JaSpeed>1.4)data.JaSpeed=.90;
            return data;
        }catch{
            File.Move(PathName,PathName+".invalid-"+DateTime.Now.Ticks);
            return new Journal();
        }
    }
    public void Save(Session s){
        if(s!=null && s.Count()>0){
            Sessions.RemoveAll(item=>item.Id==s.Id);
            Sessions.Insert(0,s);
            if(Sessions.Count>180)Sessions.RemoveRange(180,Sessions.Count-180);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(PathName));
        File.WriteAllText(PathName+".new",Json.Dump(this),new UTF8Encoding(false));
        if(File.Exists(PathName))File.Replace(PathName+".new",PathName,null);
        else File.Move(PathName+".new",PathName);
    }
}
}
