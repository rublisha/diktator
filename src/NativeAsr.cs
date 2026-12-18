using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

sealed class NativeAsr : IDisposable {
    const string Lib="tinyasr.dll";
    [DllImport(Lib)] static extern IntPtr tinyasr_load(byte[] model,ulong ml,byte[] vad,ulong vl,byte[] err,ulong el);
    [DllImport(Lib)] static extern void tinyasr_free(IntPtr model);
    [DllImport(Lib)] static extern IntPtr tinyasr_file_new(IntPtr model,float[] pcm,ulong n,string lang,uint beam);
    [DllImport(Lib)] static extern IntPtr tinyasr_file_next(IntPtr file);
    [DllImport(Lib)] static extern void tinyasr_file_free(IntPtr file);
    IntPtr model;
    readonly object gate=new object();
    static byte[] Read(string name){
        using(var file=File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine",name)))
        using(var zip=new GZipStream(file,CompressionMode.Decompress))
        using(var output=new MemoryStream()){
            zip.CopyTo(output);
            return output.ToArray();
        }
    }
    public NativeAsr(){
        byte[] m=Read("en-ru-uk.tzf.gz"), v=Read("silero_vad.onnx.gz"), error=new byte[512];
        model=tinyasr_load(m,(ulong)m.Length,v,(ulong)v.Length,error,(ulong)error.Length);
        if(model==IntPtr.Zero) throw new InvalidDataException(Encoding.UTF8.GetString(error).TrimEnd('\0'));
    }
    public sealed class Word {public string text {get;set;} public bool join {get;set;}}
    static string Utf8(IntPtr ptr){
        int n=0;
        while(Marshal.ReadByte(ptr,n)!=0)n++;
        byte[] bytes=new byte[n];
        Marshal.Copy(ptr,bytes,0,n);
        return Encoding.UTF8.GetString(bytes);
    }
    public string Decode(byte[] audio){
        lock(gate){
            if(model==IntPtr.Zero || audio.Length<2)return "";
            float[] samples=new float[audio.Length/2];
            for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(audio,i*2)/32768f;
            IntPtr file=tinyasr_file_new(model,samples,(ulong)samples.Length,"ru",4);
            if(file==IntPtr.Zero)throw new InvalidDataException();
            try{
                var json=new JavaScriptSerializer();
                var result=new StringBuilder();
                IntPtr ptr;
                while((ptr=tinyasr_file_next(file))!=IntPtr.Zero){
                    foreach(var word in json.Deserialize<Word[]>(Utf8(ptr))){
                        if(result.Length>0 && !word.join)result.Append(' ');
                        result.Append(word.text);
                    }
                }
                return result.ToString().Replace("\r"," ").Replace("\n"," ").Trim();
            } finally {tinyasr_file_free(file);}
        }
    }
    public void Dispose(){
        lock(gate){
            if(model!=IntPtr.Zero)tinyasr_free(model);
            model=IntPtr.Zero;
        }
    }
}
