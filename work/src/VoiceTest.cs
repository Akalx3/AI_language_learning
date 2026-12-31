using System;
using System.Diagnostics;
using System.IO;
using Chirp;
class VerifySpeech {
    public static int Main(string[] args){
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        try{
            Console.WriteLine("Input endpoints count (no recording): "+Microphone.waveInGetNumDevs());
            var watch=Stopwatch.StartNew();
            Voice.Warmup();
            Console.WriteLine("TTS ready "+watch.ElapsedMilliseconds);
            for(int i=0;i<4;i++) {
                watch.Restart();
                byte[] voice=Voice.Speak("I'd like a cup of coffee and a sandwich, please.",i,.95);
                Console.WriteLine(Voice.Names[i]+" wav: "+voice.Length+" time "+watch.ElapsedMilliseconds);
                watch.Restart();
                int rate=BitConverter.ToInt32(voice,24);
                byte[] pcm=new byte[(int)((voice.Length-44)/2*16000L/rate)*2];
                for(int j=0;j<pcm.Length;j+=2)Buffer.BlockCopy(voice,44+(int)(j/2*1L*rate/16000)*2,pcm,j,2);
                File.WriteAllBytes("work/test.wav",Voice.Wave(pcm,16000));
                var str=Voice.Listen(Voice.Wave(pcm,16000),"en",System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                Console.WriteLine("ASR "+watch.ElapsedMilliseconds+" ms | "+str);
                if(!str.ToLowerInvariant().Contains("coffee")) return 3;
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 2;}
    }
}
