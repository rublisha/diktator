using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public class Rule {
    public string Name {get;set;}
    public bool Input {get;set;}
    public bool Enter {get;set;}
    public Rule(){Input=true;}
}
public class Preferences {
    public bool FinalPeriod {get;set;}
    public int Mode {get;set;}
    public bool Sites {get;set;}
    public List<Rule> Apps {get;set;}
    public Preferences(){FinalPeriod=true;Apps=new List<Rule>();}
    public Rule Find(string name){
        return Apps.Find(x=>String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase));
    }
    public Rule Remember(string name){
        var r=Find(name);
        if(r==null){r=new Rule{Name=name};Apps.Add(r);}
        return r;
    }
    public bool SendEnter(Rule rule,bool shift,bool ctrl){
        return rule.Input && !shift && (ctrl || Mode==1 || (Mode==2 && rule.Enter));
    }
    public static readonly string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CapsDictation","settings.json");
    public static Preferences Load(string path){
        if(!File.Exists(path))return new Preferences();
        var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(path));
        if(p==null||p.Apps==null||p.Mode<0||p.Mode>2||p.Apps.Any(r=>r==null||String.IsNullOrWhiteSpace(r.Name)))throw new InvalidDataException();
        return p;
    }
    public void Save(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var tmp=path+".tmp";
        File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
        if(File.Exists(path))File.Replace(tmp,path,null);
        else File.Move(tmp,path);
    }
}
static class Site {
    public static bool Browser(string name){
        return new[]{"chrome","msedge","firefox","brave","vivaldi","opera","browser"}.Contains(name,StringComparer.OrdinalIgnoreCase);
    }
    public static string Host(string address){
        Uri u;
        if(!Uri.TryCreate(address,UriKind.Absolute,out u) || (u.Scheme!="https" && u.Scheme!="http"))return null;
        return u.IdnHost.ToLowerInvariant();
    }
    // Only the visible top-level document. Never inspect input fields or tab captions.
    static string Read(IntPtr window){
        try {
            var root=AutomationElement.FromHandle(window);
            var condition=new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
            var doc=root.FindFirst(TreeScope.Descendants,condition);
            object pattern;
            if(doc!=null && doc.TryGetCurrentPattern(ValuePattern.Pattern,out pattern))
                return Host(((ValuePattern)pattern).Current.Value);
        } catch {}
        return null;
    }
    public static async Task<string> Resolve(IntPtr window){
        var task=Task.Run(()=>Read(window));
        return await Task.WhenAny(task,Task.Delay(900))==task ? await task : null;
    }
}

class Options : Form {
    readonly DataGridView grid=new DataGridView();
    readonly ComboBox mode=new ComboBox();
    readonly CheckBox sites=new CheckBox();
    readonly Label hint=new Label();
    public Preferences Result {get;private set;}
    public Options(Preferences current,bool apps){
        Text="Диктатор   ·   Настройки"; Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Options).Assembly.Location);
        Font=new Font("Segoe UI",10);
        BackColor=Color.White;StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        ClientSize=new Size(604,498);
        var tabs=new TabControl{Bounds=new Rectangle(16,16,572,416)};
        var main=new TabPage("Настройки"){BackColor=Color.White};
        var list=new TabPage("Приложения"){BackColor=Color.White};
        tabs.TabPages.AddRange(new[]{main,list});
        Controls.Add(tabs);
        var bold=new Font(Font,FontStyle.Bold);
        main.Controls.Add(new Label{Text="Enter после ввода текста",Bounds=new Rectangle(20,19,250,26),Font=bold});
        mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Bounds=new Rectangle(286,15,254,30);
        mode.Items.AddRange(new[]{"Никогда","Всегда","По приложениям"});
        mode.SelectedIndex=current.Mode;
        main.Controls.Add(mode);
        main.Controls.Add(new Label{Bounds=new Rectangle(20,52,520,42),ForeColor=Color.DimGray,Text="Enter может отправить сообщение или выполнить команду. Если автоввод отключён, текст останется в трее."});
        var period=new CheckBox{Bounds=new Rectangle(20,103,520,26),Text="Ставить точку в конце последнего предложения",Checked=current.FinalPeriod};
        main.Controls.Add(period);
        main.Controls.Add(new Label{Bounds=new Rectangle(40,132,500,24),ForeColor=Color.DimGray,Text="Вопросы, восклицания и многоточия сохраняются."});
        sites.Text="Отдельные профили для сайтов в браузере";sites.Checked=current.Sites;
        sites.Bounds=new Rectangle(20,164,520,26);main.Controls.Add(sites);
        main.Controls.Add(new Label{Bounds=new Rectangle(40,193,500,44),ForeColor=Color.DimGray,Text="Сохраняются только домен и имя браузера. Если адрес недоступен, текст останется в трее."});
        main.Controls.Add(new Panel{Bounds=new Rectangle(20,244,520,1),BackColor=Color.Gainsboro});
        main.Controls.Add(new Label{Text="На одну диктовку",Bounds=new Rectangle(20,256,520,24),Font=bold});
        var keys=new[]{"Shift + Caps Lock","Ctrl + Caps Lock","Esc"};
        var actions=new[]{"Ввести без Enter","Ввести и нажать Enter","Отменить диктовку"};
        for(int i=0;i<keys.Length;i++){
            int y=285+i*31;
            main.Controls.Add(new Label{Text=keys[i],Bounds=new Rectangle(20,y,162,26),BackColor=Color.FromArgb(237,242,248),ForeColor=Color.FromArgb(31,53,80),TextAlign=ContentAlignment.MiddleCenter});
            main.Controls.Add(new Label{Text=actions[i],Bounds=new Rectangle(200,y,340,26),TextAlign=ContentAlignment.MiddleLeft});
        }
        hint.Bounds=new Rectangle(12,10,540,49);list.Controls.Add(hint);
        grid.Bounds=new Rectangle(12,62,540,265);
        grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;grid.RowHeadersVisible=false;
        grid.AllowUserToResizeRows=false;grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect=false;grid.BackgroundColor=Color.White;grid.RowTemplate.Height=30;
        grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Приложение / сайт",ReadOnly=true,AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill});
        grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Автоввод",Width=96});
        grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Авто-Enter",Width=106});
        foreach(var r in current.Apps.OrderBy(a=>a.Name))grid.Rows.Add(r.Name,r.Input,r.Enter);
        list.Controls.Add(grid);
        var forget=new Button{Text="Забыть выбранное",Bounds=new Rectangle(12,337,170,34)};
        forget.Click+=delegate{if(grid.CurrentRow!=null)grid.Rows.Remove(grid.CurrentRow);};
        list.Controls.Add(forget);
        mode.SelectedIndexChanged+=delegate{RefreshHint();};RefreshHint();
        var save=new Button{Text="Сохранить",Bounds=new Rectangle(334,446,124,36)};
        var cancel=new Button{Text="Отмена",Bounds=new Rectangle(466,446,120,36),DialogResult=DialogResult.Cancel};
        Controls.Add(save);Controls.Add(cancel);CancelButton=cancel;
        save.Click+=delegate{
            grid.EndEdit();
            var p=new Preferences{Mode=mode.SelectedIndex,Sites=sites.Checked,FinalPeriod=period.Checked};
            foreach(DataGridViewRow row in grid.Rows)
                p.Apps.Add(new Rule{Name=(string)row.Cells[0].Value,Input=(bool)row.Cells[1].Value,Enter=(bool)row.Cells[2].Value});
            try{p.Save(Preferences.FileName);Result=p;DialogResult=DialogResult.OK;}
            catch(Exception e){MessageBox.Show(this,e.Message,"Не удалось сохранить");}
        };
        tabs.SelectedIndex=apps?1:0;
    }
    void RefreshHint(){
        hint.Text="Приложения появятся здесь после первой диктовки.\r\n"+
            (mode.SelectedIndex==2?"Авто-Enter работает только при включённом автовводе.":"Для галочек «Авто-Enter» выберите режим «По приложениям».");
    }
}



