using System;
class CapsTests {
    static void Check(bool ok){if(!ok)throw new Exception("Caps test failed");}
    [STAThread] static void Main(){
        var p=new Preferences();
        var r=p.Remember("Telegram");
        Check(!p.SendEnter(r,false,false));
        Check(p.SendEnter(r,false,true));
        Check(!p.SendEnter(r,true,true));
        p.Mode=1;
        Check(p.SendEnter(r,false,false)&&!p.SendEnter(r,true,false));
        p.Mode=2;
        Check(!p.SendEnter(r,false,false));
        r.Enter=true;
        Check(p.SendEnter(r,false,false)&&!p.SendEnter(r,true,false));
        var b=p.Remember("powershell");b.Input=false;
        for(int i=0;i<3;i++){p.Mode=i;Check(!p.SendEnter(b,false,true)&&!p.SendEnter(b,false,false));}
        Check(Site.Host("https://Docs.Example.org/path?q=test")=="docs.example.org");
        Check(Site.Host("file:///C:/test")==null);
        Check(Site.Browser("Chrome")&&!Site.Browser("Notepad"));
        Check(p.FinalPeriod);p.FinalPeriod=false;p.Sites=true;
        var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".json");
        p.Save(path);p.Save(path);p=Preferences.Load(path);
        Check(!p.FinalPeriod && p.Mode==2 && p.Sites && !p.Find("PowerShell").Input && p.Find("telegram").Enter);
        Check(p.Remember("telegram")==p.Find("Telegram")&&p.Apps.Count==2);
        var keys=Dictation.KeysFor("Я",true);
        Check(keys.Length==4 && keys[0].scan=='Я' && keys[1].flags==6 && keys[2].key==13 && keys[3].flags==2);
        Check(Dictation.KeysFor("Я",false).Length==2);
        p.Remember("chrome / docs.example.org");
        foreach(bool apps in new[]{true,false}){
            using(var o=new Options(p,apps))
            {Check(o.Controls.Count>=3);}
        }
        Console.WriteLine("Modes, overrides, JSON, domains, keyboard events and forms OK");
        var key=new Caps();
        key.Press();Check(!key.Hold(299));Check(key.Release(299));
        key.Press();Check(key.Hold(300));key.Press();Check(!key.Hold(600));Check(!key.Release(900));
        key.Press();key.Cancel();Check(!key.Hold(350));Check(!key.Release(390));
        key.Press();Check(key.Chord());Check(!key.Release(100));
        key.Press();Check(!key.Release(305));
        key.Press();Check(key.Release(100));
        Check(Phrase.Format("Выглядит.",true)+Phrase.Format("Да!",true)=="Выглядит. Да! ");
        Check(Phrase.Format("Готово",true)=="Готово. ");
        Check(Phrase.Format("Готово",false)=="Готово ");
        Check(Phrase.Format("Раз. Два.",false)=="Раз. Два ");
        Check(Phrase.Format("«Тест.»",false)=="«Тест» ");
        Check(Phrase.Format("3.14.",false)=="3.14 ");
        Check(Phrase.Format(".",false)=="");
        foreach(bool on in new[]{true,false})
            foreach(var text in new[]{"Прикольно...","«Правда?»","Да!","Точно…","Далее:", "Привет,"})
                Check(Phrase.Format(text,on)==text+" ");
        var pcm=new byte[1280];
        Check(Wave.Level(pcm,pcm.Length)==0);
        using(var wave=new Wave())
        using(var image=new System.Drawing.Bitmap(580,52)){
            wave.Size=image.Size;
            wave.App="Telegram";wave.EnterOn=true;wave.ActionText="↵  Авто-Enter";
            wave.Font=new System.Drawing.Font("Segoe UI",11);
            wave.BackColor=System.Drawing.Color.FromArgb(25,33,45);
            foreach(int peak in new[]{0,0,50,300,700,4000,2000,600,200,75,0,0,200,1000,7000,4000,350,120,0,0,100,700,1500,650,300,100,40,0,0,0}){
                for(int i=0;i<640;i++)Buffer.BlockCopy(BitConverter.GetBytes((short)(peak*Math.Sin(i*0.1))),0,pcm,2*i,2);
                double level=Wave.Level(pcm,pcm.Length);
                if(peak==7000)Check(level>0.85);
                wave.Push(level);
            }
            wave.DrawToBitmap(image,new System.Drawing.Rectangle(0,0,580,52));
            image.Save(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"TinyCapsPreview.png"));
        }
        Console.WriteLine("Caps, phrase, RMS and render OK");
    }
}





