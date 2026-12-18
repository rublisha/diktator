using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("Диктатор")]
[assembly:System.Reflection.AssemblyProduct("Диктатор")]
[assembly:System.Reflection.AssemblyDescription("Локальная голосовая диктовка по Caps Lock")]
[assembly:System.Reflection.AssemblyVersion("0.1.1.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.1.1.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("0.1.1")]

class Microphone {
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    struct Format {
        public ushort tag, channels;
        public uint rate, speed;
        public ushort block, bits, extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public IntPtr data;
        public uint size, recorded;
        public IntPtr user;
        public uint flags, loops;
        public IntPtr next, reserved;
    }
    [DllImport("winmm")] static extern int waveInOpen(out IntPtr h,int device,ref Format format,IntPtr callback,IntPtr arg,int flags);
    [DllImport("winmm")] static extern int waveInPrepareHeader(IntPtr h,IntPtr b,int size);
    [DllImport("winmm")] static extern int waveInAddBuffer(IntPtr h,IntPtr b,int size);
    [DllImport("winmm")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm")] static extern int waveInUnprepareHeader(IntPtr h,IntPtr b,int size);
    [DllImport("winmm")] static extern int waveInClose(IntPtr h);
    const int Count=32, Block=1280; // 40 ms per buffer at 16 kHz, mono PCM16
    readonly int size=Marshal.SizeOf(typeof(Header));
    readonly MemoryStream audio=new MemoryStream();
    readonly byte[] chunk=new byte[Block];
    IntPtr h, buf, ptr;
    int prepared, current;
    IntPtr HeaderAt(int i){return IntPtr.Add(ptr,i*size);}
    static void Check(int code) {
        if(code!=0) throw new Exception("Микрофон недоступен. Код WinMM "+code);
    }
    public void Start() {
        var fmt=new Format {tag=1,channels=1,rate=16000,speed=32000,block=2,bits=16};
        Check(waveInOpen(out h,-1,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
        try {
            current=0;
            audio.SetLength(0);
            buf=Marshal.AllocHGlobal(Block*Count);
            ptr=Marshal.AllocHGlobal(size*Count);
            for(int i=0;i<Count;i++){
                var p=HeaderAt(i);
                Marshal.StructureToPtr(new Header{data=IntPtr.Add(buf,i*Block),size=Block},p,false);
                Check(waveInPrepareHeader(h,p,size));
                prepared++;
                Check(waveInAddBuffer(h,p,size));
            }
            Check(waveInStart(h));
        } catch {Stop(); throw;}
    }
    void Drain(Action<double> meter){
        for(int i=0;i<prepared;i++){
            var p=HeaderAt(current);
            var header=(Header)Marshal.PtrToStructure(p,typeof(Header));
            if((header.flags&1)==0)break; // WHDR_DONE
            int n=(int)header.recorded;
            if(n>0){
                Marshal.Copy(header.data,chunk,0,n);
                audio.Write(chunk,0,n);
                if(meter!=null)meter(Wave.Level(chunk,n));
            }
            current=(current+1)%Count;
            if(meter!=null)Check(waveInAddBuffer(h,p,size));
        }
    }
    public void Poll(Action<double> meter){Drain(meter);}
    public byte[] Stop() {
        if(h==IntPtr.Zero) return new byte[0];
        waveInReset(h);
        if(prepared==Count)Drain(null);
        for(int i=0;i<prepared;i++)waveInUnprepareHeader(h,HeaderAt(i),size);
        waveInClose(h);
        Marshal.FreeHGlobal(ptr);
        Marshal.FreeHGlobal(buf);
        h=ptr=buf=IntPtr.Zero;
        prepared=0;
        var result=audio.ToArray();
        Array.Clear(audio.GetBuffer(),0,result.Length);
        audio.SetLength(0);
        return result;
    }
}

class Wave : Control {
    readonly double[] bars=new double[30];
    public string App="Запись", ActionText="Только текст"; public bool EnterOn; public Wave(){DoubleBuffered=true;Dock=DockStyle.Fill;}
    public static double Level(byte[] data,int n){
        double sum=0;
        for(int i=0;i+1<n;i+=2){
            double sample=BitConverter.ToInt16(data,i);
            sum+=sample*sample;
        }
        double rms=Math.Sqrt(sum/Math.Max(1,n/2));
        return Math.Min(1,Math.Max(0,(20*Math.Log10(Math.Max(1,rms)/32768)+58)/44));
    }
    public void Reset(){Array.Clear(bars,0,bars.Length);Invalidate();}
    public void Push(double level){
        Array.Copy(bars,1,bars,0,bars.Length-1);
        bars[bars.Length-1]=level;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int y=Height/2;
        using(var dot=new SolidBrush(Color.Salmon))g.FillEllipse(dot,15,y-4,8,8);
        TextRenderer.DrawText(g,App,Font,new Rectangle(29,0,192,Height),Color.White,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g,ActionText,Font,new Rectangle(Width-157,1,145,28),EnterOn?Color.Gold:Color.Aquamarine,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g,"Esc · отмена",Font,new Rectangle(Width-157,26,145,24),
            Color.LightSteelBlue,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        float step=(Width-392f)/bars.Length;
        using(var pen=new Pen(Color.Aquamarine,Math.Max(2,step*0.57f))){
            pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            for(int i=0;i<bars.Length;i++){
                float x=230+i*step, half=0.5f+(float)bars[i]*Height*0.36f;
                pen.Color=bars[i]<0.04?Color.FromArgb(74,108,116):Color.Aquamarine;
                g.DrawLine(pen,x,y-half,x,y+half);
            }
        }
    }
}
class Phrase {
    public static string Format(string text,bool finalPeriod){
        text=text.TrimEnd();
        var end=text.TrimEnd('»','”','"','’',')',']','}');
        if(end.Length==0)return text;
        if(!finalPeriod && end.EndsWith(".",StringComparison.Ordinal) && !end.EndsWith("..",StringComparison.Ordinal))
            text=text.Remove(end.Length-1,1).TrimEnd();
        else if(finalPeriod && Char.IsLetterOrDigit(end[end.Length-1]))
            text+=".";
        return text.Length==0?"":text+" ";
    }
}
class Caps {
    public bool Down {get;private set;}
    bool consumed;
    public void Press(){
        if(!Down){Down=true;consumed=false;}
    }
    public bool Hold(long ms){
        if(!Down||consumed||ms<300)return false;
        consumed=true;
        return true;
    }
    public bool Chord(){
        if(!Down||consumed)return false;
        consumed=true;
        return true;
    }
    public void Cancel(){consumed=true;}
    public bool Release(long ms){
        bool tap=Down&&!consumed&&ms<300;
        Down=false;
        return tap;
    }
}
internal static class EditInsertion {
    const uint ReplaceSelection=0x00c2;
    const uint AbortIfHung=0x0002, ErrorOnExit=0x0020;
    const int WindowStyle=-16, Password=0x0020, ReadOnly=0x0800;

    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd,StringBuilder name,int capacity);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")]
    static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool IsWindowUnicode(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint message,IntPtr parameter,
        string text,uint flags,uint timeout,out IntPtr result);

    internal static bool IsEditClass(string name) {
        return String.Equals(name,"Edit",StringComparison.OrdinalIgnoreCase) ||
            String.Equals(name,"RichEditD2DPT",StringComparison.OrdinalIgnoreCase) ||
            String.Equals(name,"RichEdit20W",StringComparison.OrdinalIgnoreCase) ||
            String.Equals(name,"RICHEDIT50W",StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Supports(IntPtr hwnd) {
        if(hwnd==IntPtr.Zero || !IsWindowUnicode(hwnd))return false;
        var name=new StringBuilder(128);
        return GetClassName(hwnd,name,name.Capacity)>0 && IsEditClass(name.ToString());
    }
    internal static bool Replace(IntPtr hwnd,string text) {
        if(!Supports(hwnd) || !IsWindowEnabled(hwnd) || (GetWindowLong(hwnd,WindowStyle)&(Password|ReadOnly))!=0)
            return false;
        if(String.IsNullOrEmpty(text) || text.IndexOf('\0')>=0)return false;
        // The native edit control inserts the entire phrase at the caret and can undo it in one step.
        IntPtr result;
        return SendMessageTimeout(hwnd,ReplaceSelection,new IntPtr(1),text,
            AbortIfHung|ErrorOnExit,750,out result)!=IntPtr.Zero;
    }
}

class Dictation : Form {
    delegate IntPtr Keyboard(int code,IntPtr msg,IntPtr info);
    [DllImport("user32")] static extern IntPtr SetWindowsHookEx(int type,Keyboard cb,IntPtr module,uint thread);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr info);
    [DllImport("kernel32")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Sequential)]
    struct Gui {public int size,flags; public IntPtr active,focus,capture,menu,move,caret; public Rectangle rect;}
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread,ref Gui gui);
    static IntPtr FocusHandle(){
        var g=new Gui{size=Marshal.SizeOf(typeof(Gui))};
        return GetGUIThreadInfo(0,ref g)?g.focus:IntPtr.Zero;
    }
    // x64 INPUT contains a 32-byte union starting at offset 8.
    [StructLayout(LayoutKind.Explicit,Size=40)]
    internal struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint flags;
    }
    [DllImport("user32")] static extern uint SendInput(uint count,Input[] input,int size);
    internal static Input[] KeysFor(string text,bool enter) {
        var a=new Input[2*text.Length+(enter?2:0)];
        for(int i=0;i<2*text.Length;i++)
            a[i]=new Input{type=1,key=0,scan=text[i/2],flags=(uint)(4+2*(i%2))};
        if(enter){
            a[a.Length-2]=new Input{type=1,key=13};
            a[a.Length-1]=new Input{type=1,key=13,flags=2};
        }
        return a;
    }
    static void Tap(){
        SendInput(2,new[]{new Input{type=1,key=20},new Input{type=1,key=20,flags=2}},40);
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{
        var p=base.CreateParams; p.ExStyle|=0x08000080;return p;
    }}
    readonly Wave wave=new Wave();
    readonly Label label=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter};
    readonly NotifyIcon tray=new NotifyIcon{Text="Диктатор • Caps Lock"};
    readonly Microphone mic=new Microphone();
    readonly Timer timer=new Timer{Interval=25};
    readonly Stopwatch watch=new Stopwatch();
    NativeAsr engine;
    Keyboard callback;
    IntPtr hook,target,focus;
    readonly Caps caps=new Caps();
    bool recording,busy,cancelled,closing;
    long hideAt;
    string last="";
    Preferences prefs;
    bool shift,ctrl,pressedShift,pressedCtrl,allowInput,enter,editing,moved;
    string app,domain;
    Task<string> lookup;
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    static string AppName(IntPtr window){
        uint pid;
        GetWindowThreadProcessId(window,out pid);
        try{using(var p=Process.GetProcessById((int)pid))return p.ProcessName;}
        catch{return null;}
    }
    bool SameTarget(){
        return !moved && target!=IntPtr.Zero && target==GetForegroundWindow() && focus==FocusHandle();
    }
    void Configure(bool list){
        if(editing||recording||busy)return;
        editing=true;
        try{
            using(var form=new Options(prefs,list)){
                if(form.ShowDialog()==DialogResult.OK)prefs=form.Result;
            }
        }finally{editing=false;}
    }
    void ApplyProfile(string name,string title){
        wave.App=title;
        allowInput=false;enter=false;
        if(name!=null){
            var rule=prefs.Find(name);
            if(rule==null){
                rule=prefs.Remember(name);
                try{prefs.Save(Preferences.FileName);}
                catch{tray.ShowBalloonTip(3000,"Диктатор","Не удалось сохранить профиль",ToolTipIcon.Warning);}
            }
            allowInput=rule.Input;
            enter=prefs.SendEnter(rule,shift,ctrl);
        }
        if(moved){allowInput=false;enter=false;}wave.EnterOn=enter;
        wave.ActionText=!allowInput?"Только в трей":enter?"↵  Авто-Enter":"Только текст";
        wave.Invalidate();
    }
    void StartProfile(){
        shift=pressedShift;ctrl=pressedCtrl;moved=false;cancelled=false;
        domain=null;lookup=null;
        app=AppName(target);
        if(prefs.Sites && global::Site.Browser(app)){
            ApplyProfile(null,app);
            wave.ActionText="Проверка сайта";
            lookup=global::Site.Resolve(target);
        } else ApplyProfile(app,app??"Нет окна");
    }
    void CompleteLookup(){
        domain=lookup.Result;lookup=null;
        ApplyProfile(domain==null?null:app+" / "+domain,domain??app);
    }
    static bool Modifiers(){
        return GetAsyncKeyState(16)<0||GetAsyncKeyState(17)<0||GetAsyncKeyState(18)<0||
            GetAsyncKeyState(91)<0||GetAsyncKeyState(92)<0;
    }
    async Task<bool> Deliver(string result){
        if(!allowInput||!SameTarget())return false;
        for(int i=0;i<80 && Modifiers() && !cancelled && !closing;i++)await Task.Delay(25);
        if(cancelled||closing||Modifiers()||!SameTarget())return false;
        if(domain!=null && await global::Site.Resolve(target)!=domain)return false;
        string text=enter?result.TrimEnd():result;
        if(!CanDeliver())return false;
        if(String.Equals(app,"notepad",StringComparison.OrdinalIgnoreCase) && EditInsertion.Supports(focus)){
            if(!EditInsertion.Replace(focus,text))return false;
            if(!enter)return true;
            if(!CanDeliver())return true; // Text was already delivered. Do not send Enter into another window.
            var enterKeys=KeysFor("",true);
            return SendInput((uint)enterKeys.Length,enterKeys,40)==enterKeys.Length;
        }
        var keys=KeysFor(text,enter);
        return SendInput((uint)keys.Length,keys,40)==keys.Length;
    }
    bool CanDeliver(){
        return !cancelled && !closing && !Modifiers() && SameTarget() && AppName(target)==app;
    }
    void Status(string text,int duration=0) {
        ClientSize=new Size(recording?580:440,52);wave.Visible=recording;label.Visible=!recording;label.Text=text;
        var rect=Screen.FromHandle(GetForegroundWindow()).WorkingArea;
        Location=new Point(rect.Left+(rect.Width-Width)/2,rect.Bottom-Height-36);
        hideAt=duration==0?0:DateTime.UtcNow.Ticks+duration*10000L;
        Show();
    }
    void Tick(object sender,EventArgs e) {
        if(hideAt!=0 && DateTime.UtcNow.Ticks>=hideAt){Hide();hideAt=0;}
        if((recording||busy) && !moved && !SameTarget()){
            moved=true;
            if(recording){wave.ActionText="Только в трей";wave.EnterOn=false;wave.Invalidate();}
        }
        if(caps.Hold(watch.ElapsedMilliseconds)){
            if(editing)return;
            if(busy){Status("Дождитесь окончания распознавания",1400);return;}
            target=GetForegroundWindow();focus=FocusHandle();
            try {StartProfile();mic.Start();wave.Reset();recording=true;Status("");}
            catch(Exception ex){Status(ex.Message,3500);}
        }
        if(recording){
            if(lookup!=null && lookup.IsCompleted)CompleteLookup();
            try {mic.Poll(wave.Push);}
            catch(Exception ex){recording=false;mic.Stop();Status(ex.Message,3500);return;}
            if(watch.ElapsedMilliseconds>=60300) Finish();
        }
    }
    IntPtr Key(int code,IntPtr msg,IntPtr info){
        if(code>=0 && (Marshal.ReadInt32(info,8)&16)==0){
            int key=Marshal.ReadInt32(info);
            bool up=(Marshal.ReadInt32(info,8)&128)!=0;
            if(key==20){
                if(!up && !caps.Down){
                    pressedShift=GetAsyncKeyState(16)<0;pressedCtrl=GetAsyncKeyState(17)<0;caps.Press();watch.Restart();
                } else if(up && caps.Down){

                    if(caps.Release(watch.ElapsedMilliseconds)) Tap();
                    else if(recording) BeginInvoke(new Action(Finish));
                }
                return (IntPtr)1;
            }
            if(!up && key==27 && (caps.Down||busy||recording)){
                caps.Cancel();cancelled=true;
                BeginInvoke(new Action(delegate{
                    if(recording){mic.Stop();recording=false;}
                    Status("Отменено",900);
                }));
                return (IntPtr)1;
            }
            if(!up && key!=160 && key!=161 && key!=162 && key!=163 && watch.ElapsedMilliseconds<300 && caps.Chord())Tap();
        }
        return CallNextHookEx(hook,code,msg,info);
    }
    async void Finish(){
        if(!recording)return;
        recording=false;busy=true;
        var data=mic.Stop();
        if(cancelled){busy=false;Status("Отменено",900);return;}
        Status("Распознаю…");
        try {
            string result=await Task.Run(()=>engine.Decode(data));
            if(closing||cancelled)return;
            if(result.Length==0){Status("Речь не распознана",1600);return;}
            result=Phrase.Format(result,prefs.FinalPeriod);
            if(result.Length==0){Status("Нет текста для ввода",1600);return;}
            last=result;
            if(lookup!=null){await lookup;if(cancelled||closing)return;CompleteLookup();}
            bool delivered=await Deliver(result);
            if(cancelled||closing)return;
            if(!delivered)Status("Текст доступен через меню в трее",3200);
            else Hide();
        } catch {if(!closing) Status("Ошибка tinyasr. Перезапустите программу",4000);}
        finally {busy=false;}
    }
    public Dictation(){
        Text="Диктатор";
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Icon=Icon;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;ClientSize=new Size(400,52);
        BackColor=Color.FromArgb(25,33,45);ForeColor=Color.Aquamarine;
        Font=new Font("Segoe UI",11);Controls.Add(label);Controls.Add(wave);
        var menu=new ContextMenuStrip();
        var settings=menu.Items.Add("Настройки…",null,delegate{Configure(false);});
        var apps=menu.Items.Add("Приложения…",null,delegate{Configure(true);});
        menu.Opening+=delegate{settings.Enabled=apps.Enabled=!recording&&!busy&&!editing;};
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Скопировать последнюю фразу",null,delegate{
            if(last==""){Status("Пока нет текста",1200);return;}
            try{Clipboard.SetText(last);}catch{Status("Буфер обмена занят",1400);}
        });
        menu.Items.Add("Выход",null,delegate{Close();});
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate{Configure(false);};
        timer.Tick+=Tick;
        callback=Key;
    }
    public void Start(){
        try{prefs=Preferences.Load(Preferences.FileName);}catch{throw new InvalidDataException("Проверьте файл настроек "+Preferences.FileName);}
        engine=new NativeAsr(); hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)throw new Exception("Не удалось подключить Caps Lock");
        tray.Visible=true;timer.Start();
        Status("Диктатор готов   ·   Удерживайте Caps Lock",2700);
    }
    void Shutdown(){
        closing=true;timer.Stop();
        if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
        mic.Stop();tray.Dispose();
        if(engine!=null)engine.Dispose();
    }
    [STAThread] static void Main(){
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\TinyAsrCapsTest",out first)){
            if(!first){MessageBox.Show("Диктатор уже работает. Значок находится в трее.");return;}
            Application.EnableVisualStyles();
            using(var app=new Dictation()){
                try{app.Start();Application.Run(app);}
                catch(Exception ex){MessageBox.Show(ex.Message,"Диктатор");}
                finally{app.Shutdown();}
            }
        }
    }
}










