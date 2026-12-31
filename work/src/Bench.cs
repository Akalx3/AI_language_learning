using System;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using Chirp;
class Bench{
    static void Main(string[] args) {
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        try { Test().GetAwaiter().GetResult(); }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
    }
    static async Task Test(){
        using(var m=new LocalModel()){
            var watch=Stopwatch.StartNew();
            await m.Ready(CancellationToken.None);
            Console.WriteLine("Model "+m.Name+" "+m.Backend+" ready: "+watch.ElapsedMilliseconds);
            for(int i=0;i<2;i++){
                var history=new List<Line>{new Line{En="How was your day?"}};
                var input=i==0?"Yesterday I go to the park with my friend.":"I would like a cup of coffee, please.";
                watch.Restart();
                var a=await m.Chat(LocalModel.Prompt(i==1,i==1?"At the cafe":"Daily life","A2","Choose a drink",""),history,input,
                    r=>Console.WriteLine(watch.ElapsedMilliseconds+"ms "+r),CancellationToken.None);
                Console.WriteLine(watch.ElapsedMilliseconds+"ms "+Json.Dump(a));
                if(String.IsNullOrWhiteSpace(a.chinese)||i==0&&string.IsNullOrWhiteSpace(a.better)) throw new Exception("missing feedback");
            }
        }
    }
}
