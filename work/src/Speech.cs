using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using SherpaOnnx;

namespace Chirp {
public class Voice {
    static readonly object gate=new object();
    static OfflineTts engine;
    public static int[] Ids={1,6,8,9};
    public static string[] Names={"Bella · 美音女声","Michael · 美音男声","Isabella · 英音女声","George · 英音男声"};
    static void Init() {
        if(engine!=null)return;
        string root=Path.Combine(LocalModel.Base,"kokoro-en-v0_19");
        var cfg=new OfflineTtsConfig();
        cfg.Model.NumThreads=4;
        cfg.Model.Provider="cpu";
        cfg.Model.Kokoro.Model=Path.Combine(root,"model.onnx");
        cfg.Model.Kokoro.Voices=Path.Combine(root,"voices.bin");
        cfg.Model.Kokoro.Tokens=Path.Combine(root,"tokens.txt");
        cfg.Model.Kokoro.DataDir=Path.Combine(root,"espeak-ng-data");
        if(!File.Exists(cfg.Model.Kokoro.Model)||!File.Exists(cfg.Model.Kokoro.Voices)||!File.Exists(cfg.Model.Kokoro.Tokens)||!Directory.Exists(cfg.Model.Kokoro.DataDir))throw new Exception("缺少 Kokoro 语音包");
        engine=new OfflineTts(cfg);
    }
    public static void Warmup(){lock(gate)Init();}
    static string last;
    static byte[] cached;
    public static byte[] Speak(string text,int voice,double speed,bool japanese=false){
        if(japanese)return JapaneseAudio.Speak(text,voice,speed);
        lock(gate){
            string key=voice+"|"+speed+"|"+text;
            if(last==key)return cached;
            Init();
            text=Regex.Replace(text,@"[*_#]","").Trim();
            if(!Regex.IsMatch(text,@"[a-zA-Z0-9]"))throw new Exception("请选择英语句子。");
            var result=engine.Generate(text,(float)speed,Ids[voice]);
            try {
                if(result.NumSamples<1)throw new Exception("没有生成语音。");
                var samples=result.Samples;
                byte[] bytes=new byte[samples.Length*2];
                for(int i=0;i<samples.Length;i++){
                    short v=(short)Math.Max(-32767,Math.Min(32767,samples[i]*32767));
                    bytes[i*2]=(byte)v; bytes[i*2+1]=(byte)(v>>8);
                }
                cached=Wave(bytes,result.SampleRate);last=key;
                return cached;
            } finally{result.Dispose();}
        }
    }
    public static byte[] Wave(byte[] data,int sampleRate){
        using(var ms=new MemoryStream())
        using(var w=new BinaryWriter(ms)){
            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+data.Length);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);
            w.Write((short)1); w.Write(sampleRate);w.Write(2*sampleRate);
            w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(data.Length);w.Write(data);return ms.ToArray();
        }
    }
    public static async Task<string> Listen(byte[] bytes,string lang,CancellationToken token){
        string exe=Path.Combine(LocalModel.Base,@"speech\whisper-cli.exe");
        if(lang!="en"&&lang!="ja"&&lang!="zh"&&lang!="auto")throw new ArgumentException("未知的语音语言");
        var si=LocalModel.Background(exe,"-m ggml-base.bin -l "+lang+" -t 6 -bs 3 -bo 2 -nt -np -of unused -f -");
        si.RedirectStandardInput=si.RedirectStandardOutput=si.RedirectStandardError=true;
        si.StandardOutputEncoding=si.StandardErrorEncoding=Encoding.UTF8;
        using(var p=Process.Start(si))
        using(var cancel=CancellationTokenSource.CreateLinkedTokenSource(token)){
            ChildJob.Attach(p);
            cancel.CancelAfter(55000);
            using(cancel.Token.Register(delegate{try{if(!p.HasExited)p.Kill();}catch{}})){
                var err=p.StandardError.ReadToEndAsync();
                var output=p.StandardOutput.ReadToEndAsync();
                try {await p.StandardInput.BaseStream.WriteAsync(bytes,0,bytes.Length,cancel.Token).ConfigureAwait(false);}catch(IOException){}
                p.StandardInput.Close();
                string value=(await output.ConfigureAwait(false)).Trim();
                string details=await err.ConfigureAwait(false);
                p.WaitForExit();token.ThrowIfCancellationRequested();
                if(p.ExitCode!=0)throw new Exception("语音识别失败。请确认 speech 文件夹完整。"+details.Substring(0,Math.Min(90,details.Length)));
                value=Regex.Replace(value,@"\[(?:BLANK_AUDIO|Music|Silence|INAUDIBLE)\]|\((?:music|silence)\)","",RegexOptions.IgnoreCase).Trim();
                return Regex.Replace(value,@"\s+"," ");
            }
        }
    }
}
// PCM capture is polled from the dispatcher. The driver owns each header until WHDR_DONE or reset.
public sealed class Microphone : IDisposable {
    [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format {
        public ushort tag,channels;public uint rate,bytes;public ushort align,bits,extra;
    }
    [StructLayout(LayoutKind.Sequential)] struct Header {
        public IntPtr data;public uint length,recorded;public UIntPtr user;public uint flags,loops;public IntPtr next,reserved;
    }
    [DllImport("winmm.dll")] public static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h,uint id,ref Format fmt,IntPtr cb,IntPtr instance,uint flags);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
    IntPtr handle;
    readonly int size=Marshal.SizeOf(typeof(Header));
    readonly List<IntPtr> headers=new List<IntPtr>();
    readonly MemoryStream audio=new MemoryStream();
    int at;
    public double Peak,LastVoice,Voiced;
    public double Seconds {get{return audio.Length/32000.0;}}
    static void Check(int n){if(n!=0)throw new Exception("无法打开麦克风。请在 Windows 隐私设置中允许桌面应用使用麦克风，并检查默认输入设备。");}
    public Microphone(){
        Format fmt=new Format{tag=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};
        try {
            Check(waveInOpen(out handle,UInt32.MaxValue,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
            for(int i=0;i<36;i++){
                IntPtr p=Marshal.AllocHGlobal(size);
                Marshal.StructureToPtr(new Header{length=1600,data=Marshal.AllocHGlobal(1600)},p,false);
                headers.Add(p);
                Check(waveInPrepareHeader(handle,p,size));
                Check(waveInAddBuffer(handle,p,size));
            }
            Check(waveInStart(handle));
        }catch{Dispose();throw;}
    }
    public void Poll(bool finish=false){
        for(int i=0;i<headers.Count;i++){
            var p=headers[at];
            Header head=(Header)Marshal.PtrToStructure(p,typeof(Header));
            if((head.flags&1)==0)break;
            if(head.recorded>0){
                byte[] b=new byte[head.recorded]; Marshal.Copy(head.data,b,0,b.Length);
                audio.Write(b,0,b.Length);
                double v=0;
                for(int j=0;j+1<b.Length;j+=2){
                    int sample=(short)(b[j]|(b[j+1]<<8));v+=sample*sample;
                }
                Peak=Math.Sqrt(v*2/b.Length)/32768.0;
                if(Peak>0.007){LastVoice=Seconds;Voiced+=b.Length/32000.0;}
            }
            if(!finish){Marshal.WriteInt32(p,IntPtr.Size+4,0);Check(waveInAddBuffer(handle,p,size));}
            at=(at+1)%headers.Count;
        }
    }
    public byte[] Finish(){
        waveInReset(handle); Poll(true);byte[] wav=Voice.Wave(audio.ToArray(),16000);Dispose();return wav;
    }
    public void Dispose(){
        if(handle==IntPtr.Zero)return;
        waveInReset(handle);
        foreach(var p in headers){
            waveInUnprepareHeader(handle,p,size); Marshal.FreeHGlobal(Marshal.ReadIntPtr(p)); Marshal.FreeHGlobal(p);
        }
        headers.Clear();waveInClose(handle);handle=IntPtr.Zero;
    }
}
}
