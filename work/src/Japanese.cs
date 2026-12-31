using System;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Windows.Globalization;
using Windows.Media.SpeechSynthesis;
namespace Chirp {
public static class JapaneseAudio {
    static VoiceInformation[] Voices(){
        return SpeechSynthesizer.AllVoices
            .Where(v=>String.Equals(v.Language,"ja-JP",StringComparison.OrdinalIgnoreCase))
            .OrderBy(v=>v.DisplayName,StringComparer.Ordinal).ToArray();
    }
    public static string[] Names(){
        var names=Voices().Select(v=>v.DisplayName.Replace("Microsoft ","")+" · "+(v.Gender==VoiceGender.Male?"日语男声":"日语女声")).ToArray();
        return names.Length>0?names:new[]{"未安装 Windows 日语音色"};
    }
    public static byte[] Speak(string text,int voice,double rate){
        var names=Voices();
        if(names.Length==0)throw new InvalidOperationException("请在 Windows 语音设置中安装日语语音包。");
        using(var ss=new SpeechSynthesizer()){
            ss.Voice=names[voice>=0&&voice<names.Length?voice:0];
            ss.Options.SpeakingRate=rate;
            using(var wave=ss.SynthesizeTextToStreamAsync(text).AsTask().GetAwaiter().GetResult())
            using(var data=wave.AsStreamForRead())
            using(var br=new BinaryReader(data)){
                // Windows includes extra format fields. Normalize PCM for the player and Whisper.
                if(br.ReadUInt32()!=0x46464952)throw new InvalidDataException();
                br.ReadUInt32();
                if(br.ReadUInt32()!=0x45564157)throw new InvalidDataException();
                int hz=0;
                while(data.Position+8<=data.Length){
                    uint id=br.ReadUInt32();int len=br.ReadInt32();long at=data.Position;
                    if(len<0||at+len>data.Length)throw new InvalidDataException();
                    if(id==0x20746D66){
                        if(len<16||br.ReadUInt16()!=1||br.ReadUInt16()!=1)throw new InvalidDataException();
                        hz=br.ReadInt32();br.ReadUInt32();br.ReadUInt16();
                        if(br.ReadUInt16()!=16)throw new InvalidDataException();
                    }else if(id==0x61746164&&hz>0&&len>0){
                        return Voice.Wave(br.ReadBytes(len),hz);
                    }
                    data.Position=at+len+(len&1);
                }
                throw new InvalidDataException("没有生成日语语音。");
            }
        }
    }
}
public static class Kana {
    // Windows' Japanese analyzer needs an STA. All lookups happen on the WPF dispatcher.
    static readonly Dictionary<string,string> cache=new Dictionary<string,string>();
    public static string Read(string text){
        if(String.IsNullOrWhiteSpace(text))return "";
        string result;
        if(cache.TryGetValue(text,out result))return result;
        try {
            var words=JapanesePhoneticAnalyzer.GetWords(text,false);
            result=String.Concat(words.Select(w=>String.IsNullOrWhiteSpace(w.YomiText)?w.DisplayText:w.YomiText));
        } catch {return text;}
        if(cache.Count>=512)cache.Clear();
        cache[text]=result;
        return result;
    }
    public static string Guide(string text){
        if(String.IsNullOrEmpty(text)||!Regex.IsMatch(text,@"[\u3400-\u9fff]"))return "";
        var r=Read(text);return r==text?"":r;
    }
    public static string Normal(string text){
        var sb=new StringBuilder();
        foreach(char ch in Read((text??"").Normalize(NormalizationForm.FormKC)).ToLowerInvariant()){
            char c=ch>='\u30a1'&&ch<='\u30f6'?(char)(ch-0x60):ch;
            if(Char.IsLetterOrDigit(c)||c=='ー')sb.Append(c);
        }
        return sb.ToString();
    }
    public static string ForModel(string text,int scene){
        // In beverage orders, Whisper often returns いっぱい for the counter 一杯.
        if(scene==1||scene==4)text=Regex.Replace(text,@"(コーヒー|ラテ|紅茶|お茶|水|ジュース|ビール|ミルク)(を)?いっぱい(?=を?お願い|ください|下さい|です|[。！]|$)","$1$2一杯");
        return text;
    }
    public static bool ChineseNote(string note){
        if(String.IsNullOrWhiteSpace(note))return false;
        string body=Regex.Replace(note,@"「[^」]*」|『[^』]*』","").Trim();
        return Regex.IsMatch(body,@"[\u4e00-\u9fff]")&&!Regex.IsMatch(body,@"(です|ます|しょう|ですね|ました|ません|ください|ましょう|だよ)[。！!？?]?$|[ぁ-ん]{5,}");
    }
    public static void CheckFeedback(Answer answer,string text,bool coach){
        string suggestion=(answer.better??"").Trim();
        bool jp=Regex.IsMatch(text,@"[ぁ-んァ-ヴ]");
        if(suggestion==answer.reply&&jp)suggestion="";
        if(jp&&suggestion.Length>0){
            if(!text.Contains("？")&&!text.Contains("?")&&Regex.IsMatch(suggestion,@"[?？]")){
                int split=suggestion.IndexOf('。');
                suggestion=split>0?suggestion.Substring(0,split+1):"";
            }
            if(suggestion.Length>text.Length*2+6||Normal(text)==Normal(suggestion))suggestion="";
        }
        answer.better=suggestion;
        if(!coach&&suggestion==""){answer.note="";return;}
        if(ChineseNote(answer.note))return;
        string s=suggestion.Length>0?suggestion:text;
        if(text.Contains("ます")&&suggestion.Contains("ました"))answer.note="谈论已经发生的事，用过去式「ました」。";
        else if(s.Contains("お願いします"))answer.note="「お願いします」可用来礼貌地提出请求。";
        else if(s.Contains("ください"))answer.note="「ください」可用来提出具体请求。";
        else if(s.Contains("ました"))answer.note="「ました」是动词礼貌体的过去式。";
        else if(s.Contains("ですか"))answer.note="「ですか」是礼貌的疑问句结尾。";
        else if(s.Contains("です"))answer.note="「です」能让陈述听起来更礼貌。";
        else answer.note="";
    }
    public static string Compare(string model,string heard){
        string a=Normal(model),b=Normal(heard);
        if(a.Length==0||b.Length==0)return "没听清日语，请再试一次。";
        if(a==b)return "识别出的读音与原句一致。再听一遍，留意长音、促音和停顿。";
        int start=0;
        while(start<a.Length&&start<b.Length&&a[start]==b[start])start++;
        int end=0;
        while(end<a.Length-start&&end<b.Length-start&&a[a.Length-end-1]==b[b.Length-end-1])end++;
        string original=a.Substring(start,a.Length-end-start),actual=b.Substring(start,b.Length-end-start);
        if(original.Length==0)return "识别结果中多了「"+actual+"」。可以对照原声再读一次。";
        if(actual.Length==0)return "识别结果中没有听到「"+original+"」。请再听一次示范。";
        return "这段读音有差异。原句是「"+original+"」，识别为「"+actual+"」。请回听确认。";
    }
}
}
