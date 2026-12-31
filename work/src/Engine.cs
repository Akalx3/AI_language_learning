using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;

namespace Chirp {
public static class Json {
    public static string Dump(object val) { return new JavaScriptSerializer{MaxJsonLength=16777216}.Serialize(val); }
    public static T Read<T>(string val) { return new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<T>(val); }
}
public sealed class LocalModel : IDisposable {
    Process runner;
    HttpClient http;
    readonly SemaphoreSlim gate = new SemaphoreSlim(1);
    volatile bool closing;
    public string Backend = "";
    public string Name="Qwen3 8B";
    public static string Base=AppDomain.CurrentDomain.BaseDirectory;
    public static string Quote(string s){return "\""+s+"\"";}
    public static ProcessStartInfo Background(string exe,string args) {
        return new ProcessStartInfo(exe,args) { UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Path.GetDirectoryName(exe) };
    }
    string GetModel() {
        string dir=Environment.GetEnvironmentVariable("OLLAMA_MODELS");
        if (String.IsNullOrEmpty(dir)) dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ollama","models");
        foreach (string tag in new[]{"qwen3/8b","qwen2.5/7b"}) {
            string mf=Path.Combine(dir,"manifests/registry.ollama.ai/library",tag);
            if (!File.Exists(mf)) continue;
            dynamic manifest=Json.Read<Dictionary<string,object>>(File.ReadAllText(mf));
            foreach(Dictionary<string,object> layer in manifest["layers"]) {
                if ((string)layer["mediaType"]!="application/vnd.ollama.image.model") continue;
                string digest=(string)layer["digest"];
                if(!Regex.IsMatch(digest,@"^sha256:[a-f0-9]{64}$")) continue;
                string file=Path.Combine(dir,"blobs",digest.Replace(':','-'));
                if(File.Exists(file) && new FileInfo(file).Length==Convert.ToInt64(layer["size"])) {
                    Name=tag.StartsWith("qwen3")?"Qwen3 8B":"Qwen2.5 7B";
                    return file;
                }
            }
        }
        throw new Exception("没找到模型。请确认 Ollama 的 qwen3:8b 已下载，模型目录可访问。");
    }
    public async Task Ready(CancellationToken stop) {
        await gate.WaitAsync(stop).ConfigureAwait(false);
        try {
            if(closing) throw new OperationCanceledException();
            if(runner!=null && !runner.HasExited && Backend.Length>0) return;
            string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs/Ollama/lib/ollama/llama-server.exe");
            if(!File.Exists(exe)) exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"AppData/Local/Programs/Ollama/lib/ollama/llama-server.exe");
            if(!File.Exists(exe)) throw new Exception("未找到本机 Ollama 的 llama-server.exe，请检查 Ollama 安装。");
            string model=GetModel();
            string vk=Path.Combine(Path.GetDirectoryName(exe),"vulkan","ggml-vulkan.dll");
            foreach(bool gpu in new[]{true,false}) {
                if(gpu && (!File.Exists(vk)|| Environment.GetEnvironmentVariable("CHIRP_CPU")=="1")) continue;
                stop.ThrowIfCancellationRequested();
                ShutDown();
                TcpListener temp=new TcpListener(IPAddress.Loopback,0);
                temp.Start();
                int port=((IPEndPoint)temp.LocalEndpoint).Port;
                temp.Stop();
                string key=Guid.NewGuid().ToString("N");
                var si=Background(exe,"-m "+Quote(model)+" --host 127.0.0.1 --port "+port+" --no-webui --reasoning off -c 4096 -np 1 -t 8 -tb 10 --log-disable "+(gpu?"-ngl all":"-ngl 0 -dev none"));
                si.EnvironmentVariables["LLAMA_API_KEY"]=key;
                if(gpu) {
                    si.EnvironmentVariables["GGML_BACKEND_PATH"]=vk;
                    si.EnvironmentVariables["PATH"]=Path.GetDirectoryName(vk)+";"+si.EnvironmentVariables["PATH"];
                } else si.EnvironmentVariables.Remove("GGML_BACKEND_PATH");
                http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}) {BaseAddress=new Uri("http://127.0.0.1:"+port+"/"),Timeout=TimeSpan.FromSeconds(105)};
                http.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
                if(closing) throw new OperationCanceledException();
                runner=Process.Start(si);
                ChildJob.Attach(runner);
                if(closing){ShutDown();throw new OperationCanceledException();}
                for(int i=0;i<175&&!runner.HasExited;i++){
                    await Task.Delay(250,stop).ConfigureAwait(false);
                    try {
                        using(var resp=await http.GetAsync("v1/models",stop).ConfigureAwait(false)) {
                            if(resp.IsSuccessStatusCode){
                                using(var check=await http.GetAsync("health",stop).ConfigureAwait(false)){
                                    if(check.IsSuccessStatusCode){Backend=gpu?"Vulkan":"CPU";return;}
                                }
                            }
                        }
                    } catch(HttpRequestException) { }
                }
            }
            ShutDown();
            throw new Exception("模型启动失败。请关闭占用较多内存的其他软件，再点重试。");
        } finally {gate.Release();}
    }
    public static string Prompt(bool coach,string topic,string level,string goal,string memory,bool japanese=false) {
        if(japanese) return "你是为中文母语者提供日语口语练习的老师。学习者水平："+level+"。话题："+topic+"。"+
            (coach?"和学生分角色演练，作为对话另一方说话。下一步用问题引导学生练习："+goal+"。":
                   "你是对方的日本朋友。回应对方说的具体细节，自然追问，别假设你自己也在场。")+
            "按顺序输出四项 JSON。reply 是你说的简短日语，最多两句，符合角色和礼仪。用户用中文求助时示范日语。"+
            "better 只写学生最后一句话的最小语法修正，不回答、不扩写、不加问题。语法正确时必须填空字符串；中文求助则写对应的日语。尊重原来的礼貌程度，汉字和假名写法差异不算错。"+
            "note 仅使用简体中文给学生解释用法，30字以内，日语词放在引号里。"+(coach?"原句正确时用中文指出一个值得保留的用法。":"正确时填空字符串。")+
            "chinese 为 reply 的完整简体中文翻译。请注意 note 和 chinese 这两个字段一定要使用中文。"+
            "例：学生 昨日、映画を見ます。reply: いいですね。どんな映画を見ましたか？ better: 昨日、映画を見ました。note: 昨天的事用过去式，把「見ます」改成「見ました」。chinese: 真不错。你看了什么电影？"+
            (String.IsNullOrWhiteSpace(memory)?"":"合适时帮用户复习这句日语："+memory);

        return "你是英语口语搭档 Pip。用户的英语水平为 "+level+"。话题："+topic+"。"+(coach?
            "你是循序渐进的英语老师，和学生分角色演练。当前练习目标："+goal+"。学生卡住时先示范一句，让对方试着说。":
            "像好朋友一样，针对对方说的细节自然接话，不要说教。")+
            "输出 JSON。reply 是你自己的英文口语回应，直接说一句简短感想再追问一个相关问题，共不超过24词。不要复述用户的话，不要把用户经历说成自己的。用户用中文求助时请示范英文。"+
            "better 必填，把用户最后一句修正为正确地道的英语，保留原意和人称。仔细检查时态、搭配、冠词，忽略标点和大小写。中文则译成英语。原句正确照抄。note 用简体中文解释修改理由，限30字，不能从文字判断发音。"+
            (coach?"原句正确也给一句中文具体点评。":"无错误则note为空。")+"chinese 只能是 reply 的完整中文翻译。"+
            "示例：用户 Yesterday I go hiking. 对应 reply: That sounds fun! Who went with you? better: Yesterday I went hiking. note: yesterday 表示过去，go 要改成 went。chinese: 听起来真有趣！谁和你一起去的？"+
            (String.IsNullOrEmpty(memory)?"":" Useful expression to revisit when relevant: "+memory);
    }
    public async Task<Answer> Chat(string system,List<Line> lines,string input,Action<string> early,CancellationToken token,bool japanese=false) {
        for(int attempt=0;attempt<2;attempt++){
            var a=await Generate(system,lines,input,reply=>{
                if(!japanese||HasKana(reply))early(reply);
            },token).ConfigureAwait(false);
            if(!japanese||HasKana(a.reply))return a;
            system="重要：reply と better は日本語のひらがなを含む短い文で返してください。"+system;
        }
        throw new Exception("这次没有生成日语回答，原句已保留，请重试。");
    }
    static bool HasKana(string s){return Regex.IsMatch(s??"",@"[ぁ-んァ-ヴ]");}
    async Task<Answer> Generate(string system,List<Line> lines,string input,Action<string> early,CancellationToken token) {
        await Ready(token).ConfigureAwait(false);
        var msgs=new List<object>{new {role="system",content=system}};
        int used=0,from=lines.Count;
        for(int i=lines.Count-1;i>=0&&i>=lines.Count-10;i--) {
            used+=lines[i].En.Length;
            if(used>1850)break;
            from=i;
        }
        for(int i=from;i<lines.Count;i++) msgs.Add(new { role=lines[i].User?"user":"assistant", content=lines[i].En });
        msgs.Add(new {role="user",content=input});
        var s=new {type="string"};
        var schema=new {type="object",properties=new {reply=s,better=s,note=s,chinese=s},required=new[]{"reply","better","note","chinese"},additionalProperties=false};
        var data=new {messages=msgs, max_tokens=245, temperature=0.3,stream=true, cache_prompt=true,chat_template_kwargs=new {enable_thinking=false},
            response_format=new {type="json_schema",json_schema=new {name="turn",strict=true,schema=schema}}};
        var req=new HttpRequestMessage(HttpMethod.Post,"v1/chat/completions");
        req.Content=new StringContent(Json.Dump(data),Encoding.UTF8,"application/json");
        StringBuilder output=new StringBuilder();
        bool spoken=false;
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
            timeout.CancelAfter(TimeSpan.FromSeconds(110));
            using(req)
            using(var response=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)){
                if(!response.IsSuccessStatusCode)throw new Exception("本地模型未完成回复 ("+(int)response.StatusCode+")。请重试或缩短句子。");
                using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using(timeout.Token.Register(stream.Dispose))
                using(var rd=new StreamReader(stream,Encoding.UTF8)){
                    string row;
                    while((row=await rd.ReadLineAsync().ConfigureAwait(false))!=null){
                        if(!row.StartsWith("data:"))continue;
                        string json=row.Substring(5).Trim();
                        if(json=="[DONE]")break;
                        Chunk chunk=Json.Read<Chunk>(json);
                        if(chunk.choices==null||chunk.choices.Length==0||chunk.choices[0].delta==null)continue;
                        string next=chunk.choices[0].delta.content;
                        if(String.IsNullOrEmpty(next))continue;
                        output.Append(next);
                        if(!spoken){
                            var match=Regex.Match(output.ToString(),"\"reply\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\")");
                            if(match.Success) {
                                spoken=true;
                                early(Json.Read<string>(match.Groups[1].Value));
                            }
                        }
                    }
                }
            }
        }
        token.ThrowIfCancellationRequested();
        Answer a;
        try { a=Json.Read<Answer>(output.ToString()); }
        catch { throw new Exception("这次回复不完整，请重试。"); }
        if(a==null||String.IsNullOrWhiteSpace(a.reply))throw new Exception("对方没有回答，请再试一次。");
        if(!spoken)early(a.reply);
        if(String.Equals((a.better??"").Trim().TrimEnd('.'),input.Trim().TrimEnd('.'),StringComparison.OrdinalIgnoreCase)) a.better="";
        return a;
    }
    public class Chunk { public Choice[] choices{get;set;} }
    public class Choice { public Delta delta{get;set;} }
    public class Delta { public string content{get;set;} }
    void ShutDown(){
        Backend="";
        var r=runner;runner=null;
        if(r!=null){try{if(!r.HasExited){r.Kill(); r.WaitForExit(1200);}}catch{} r.Dispose();}
        if(http!=null){http.Dispose();http=null;}
    }
    public void Dispose(){closing=true;ShutDown();}
}
public class Line {
    public bool User;
    public string En="",Zh="",Better="",Note="";
    public double Seconds;
}
public class Answer { public string reply,chinese,better,note; }
public static class ChildJob {
    [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr p,string name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr h,int cls,IntPtr data,uint size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr h,IntPtr proc);
    static readonly IntPtr job=CreateJobObject(IntPtr.Zero,null);
    static ChildJob(){
        IntPtr p=Marshal.AllocHGlobal(144);
        try{Marshal.Copy(new byte[144],0,p,144);Marshal.WriteInt32(p,16,0x2000);SetInformationJobObject(job,9,p,144);}finally{Marshal.FreeHGlobal(p);}
    }
    public static void Attach(Process p){try{AssignProcessToJobObject(job,p.Handle);}catch{}}
}
}
