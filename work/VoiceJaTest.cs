using System;
using Chirp;
using System.Threading;
using System.Text;
using System.Threading.Tasks;
class Test {
    [STAThread] static int Main(){
        Console.OutputEncoding=Encoding.UTF8;
        string[] samples={"昨日は友達と公園に行きました。","ホットコーヒーを一杯お願いします。","休みの日はよく映画を見ます。"};
        var names=JapaneseAudio.Names();
        for(int i=0;i<names.Length;i++){
            var sentence=samples[i%3];
            var wav=Task.Run(()=>Voice.Speak(sentence,i,.90,true)).GetAwaiter().GetResult();
            var transcript=Voice.Listen(wav,"ja",CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine(names[i]+" "+wav.Length+" "+BitConverter.ToInt32(wav,24)+"Hz "+sentence+" 识别为 "+transcript+" "+Kana.Compare(sentence,transcript));
            if(String.IsNullOrEmpty(transcript))return 2;
        }
        return 0;
    }
}
