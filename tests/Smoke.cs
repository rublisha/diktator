using System;
using System.IO;
using System.Diagnostics;
class Smoke {
    static void Main(){
        var bytes=Convert.FromBase64String(Console.ReadLine());
        using(var model=new NativeAsr()){
            for(int i=0;i<3;i++){
                var t=Stopwatch.StartNew();
                string result=model.Decode(bytes);
                Console.WriteLine("{0} ms   {1}",t.ElapsedMilliseconds,result);
                if(!result.StartsWith("Привет"))throw new Exception("Unexpected text");
            }
            if(model.Decode(new byte[32000])!="")throw new Exception("Expected silence");
        }
    }
}
