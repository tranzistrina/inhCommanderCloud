using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Collections.Generic;

[assembly: System.Reflection.AssemblyVersion("1.0.1.0")]
public class Settings {
 public string url="https://limitdeckai.ru/v1", model="", secret="", face="Consolas";
 public float size=12;
 public bool dark=true, append=true, wrap=true, status=true;
}
public class Catalog {public Model[] data;}
public class Model {public string id;}
public class Reply {public Choice[] choices;}
public class Choice {public Msg message;}
public class Msg {public string content;}
class Api {
 public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=16000000};}
 public static string Url(string s){
  Uri u;
  if(!Uri.TryCreate(s.Trim(),UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo+u.Query+u.Fragment!="")throw new Exception("Укажите базовый HTTPS-адрес без параметров.");
  return u.AbsoluteUri.TrimEnd(new char[] { '/' });
 }
 public static string[] Models(string s){return Json().Deserialize<Catalog>(s).data.Where(x=>x!=null&&!String.IsNullOrWhiteSpace(x.id)).Select(x=>x.id).Distinct().OrderBy(x=>x).ToArray();}
 public static string Answer(string s){
  var c=Json().Deserialize<Reply>(s).choices;
  if(c==null||c.Length==0||c[0].message==null||String.IsNullOrWhiteSpace(c[0].message.content))throw new Exception("Модель не вернула текст.");
  return c[0].message.content;
 }
 public static async Task<string> Request(string url,string key,string model,string prompt,CancellationToken cancel){
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
   client.Timeout=TimeSpan.FromMinutes(3);
   client.MaxResponseContentBufferSize=16000000;
   if(key!="")client.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
   string root=Url(url);
   using(var res=prompt==null?await client.GetAsync(root+"/models",cancel):await client.PostAsync(root+"/chat/completions",new StringContent(Json().Serialize(new{model,messages=new[]{new{role="user",content=prompt}},stream=false}),Encoding.UTF8,"application/json"),cancel)){
    int n=(int)res.StatusCode;
    if(!res.IsSuccessStatusCode)throw new Exception("HTTP "+n+" — "+(n==401||n==403?"проверьте ключ и права доступа":n==429?"превышен лимит запросов":"проверьте адрес, модель и баланс"));
    return await res.Content.ReadAsStringAsync();
   }
  }
 }
}
class Sheet:RichTextBox {
 public string path="",nl="\r\n";
 public Encoding enc=new UTF8Encoding(false);
 public bool dirty;
 public long version;
 public ToolStripButton tab;
 public string Title {get{return (dirty?"●  ":"")+(path==""?"Без имени":Path.GetFileName(path));}}
 public void Plain(){if(Clipboard.ContainsText())SelectedText=Clipboard.GetText();}
 protected override void WndProc(ref Message m){if(m.Msg==0x302){Plain();return;}base.WndProc(ref m);}
}
class Palette:ProfessionalColorTable {
 public Color bg,hover;
 public override Color ToolStripDropDownBackground{get{return bg;}}
 public override Color ImageMarginGradientBegin{get{return bg;}}
 public override Color ImageMarginGradientMiddle{get{return bg;}}
 public override Color ImageMarginGradientEnd{get{return bg;}}
 public override Color MenuItemSelected{get{return hover;}}
 public override Color MenuItemSelectedGradientBegin{get{return hover;}}
 public override Color MenuItemSelectedGradientEnd{get{return hover;}}
 public override Color MenuItemPressedGradientBegin{get{return hover;}}
 public override Color MenuItemPressedGradientEnd{get{return hover;}}
 public override Color MenuItemBorder{get{return hover;}}
 public override Color MenuBorder{get{return hover;}}
}
class Note:Form {
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int v,int len);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [STAThread] static void Main(string[] args){
  if(Environment.OSVersion.Platform==PlatformID.Win32NT)SetProcessDPIAware();
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  Application.EnableVisualStyles();
  Application.Run(new Note(args));
 }
 Settings cfg=new Settings();
 string file=Path.Combine(Application.StartupPath,"Slate.settings.json"),key="",query="",replacement="";
 bool match;
 MenuStrip menu=new MenuStrip();
 ToolStrip tabs=new ToolStrip{GripStyle=ToolStripGripStyle.Hidden,Padding=new Padding(8,5,8,2)};
 Label info=new Label{Dock=DockStyle.Bottom,Height=30,TextAlign=ContentAlignment.MiddleLeft};
 Panel area=new Panel{Dock=DockStyle.Fill,Padding=new Padding(18,14,10,6)};
 List<Sheet> docs=new List<Sheet>();
 Sheet ed;
 CancellationTokenSource pending;
 Color bg,fg,paper;
 float zoom=1;
 ToolStripMenuItem wrap,dark,status;
 void Warn(string s){MessageBox.Show(this,s,"Slate",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 void Run(Action a){try{a();}catch(Exception e){Warn(e.Message);}}
 ToolStripMenuItem Group(string name){var m=new ToolStripMenuItem(name);menu.Items.Add(m);return m;}
 ToolStripMenuItem Item(ToolStripMenuItem m,string name,Action a,Keys k=Keys.None){
  var i=new ToolStripMenuItem(name);i.ShortcutKeys=k;i.Click+=(s,e)=>Run(a);m.DropDownItems.Add(i);return i;
 }
 const Keys C=Keys.Control,S=Keys.Shift;
 Note(string[] args){
  Text="Slate";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  Font=new Font("Segoe UI",10);Size=new Size(960,660);MinimumSize=new Size(510,330);StartPosition=FormStartPosition.CenterScreen;
  if(File.Exists(file))Run(()=>{cfg=Api.Json().Deserialize<Settings>(File.ReadAllText(file))??new Settings();
   if(cfg.secret!="")try{key=Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(cfg.secret),null,DataProtectionScope.CurrentUser));}catch{Warn("Введите ключ заново для этой учётной записи Windows.");}});
  Controls.AddRange(new Control[]{area,info,menu,tabs});MainMenuStrip=menu;
  tabs.Items.Add("+",null,(s,e)=>New());tabs.Items.Add("×",null,(s,e)=>Run(CloseTab));
  var f=Group("Файл");
  Item(f,"Новая вкладка",New,C|Keys.N);Item(f,"Открыть…",Open,C|Keys.O);
  Item(f,"Сохранить",()=>Save(ed,false),C|Keys.S);Item(f,"Сохранить как…",()=>Save(ed,true),C|S|Keys.S);
  Item(f,"Сохранить все",()=>{foreach(var d in docs.Where(x=>x.dirty))if(!Save(d,false))break;});
  Item(f,"Печать…",Print,C|Keys.P);Item(f,"Закрыть вкладку",CloseTab,C|Keys.W);Item(f,"Выход",Close);
  var e1=Group("Правка");
  Item(e1,"Отменить",()=>ed.Undo(),C|Keys.Z);Item(e1,"Повторить",()=>ed.Redo(),C|Keys.Y);
  Item(e1,"Вырезать",()=>ed.Cut(),C|Keys.X);Item(e1,"Копировать",()=>ed.Copy(),C|Keys.C);Item(e1,"Вставить",()=>ed.Plain(),C|Keys.V);
  Item(e1,"Найти…",()=>Search(false),C|Keys.F);Item(e1,"Найти далее",()=>FindNext(),Keys.F3);
  Item(e1,"Заменить…",()=>Search(true),C|Keys.H);Item(e1,"Перейти к строке…",GotoLine,C|Keys.G);
  Item(e1,"Выделить всё",()=>ed.SelectAll(),C|Keys.A);Item(e1,"Время и дата",()=>ed.SelectedText=DateTime.Now.ToShortTimeString()+" "+DateTime.Now.ToShortDateString(),Keys.F5);
  var v=Group("Вид");
  Item(v,"Увеличить",()=>Zoom(.1f),C|Keys.Oemplus);Item(v,"Уменьшить",()=>Zoom(-.1f),C|Keys.OemMinus);Item(v,"Исходный масштаб",()=>Zoom(0),C|Keys.D0);
  wrap=Item(v,"Перенос по словам",()=>{cfg.wrap=!cfg.wrap;Apply();Persist();});
  status=Item(v,"Строка состояния",()=>{cfg.status=!cfg.status;Apply();Persist();});
  dark=Item(v,"Тёмная тема",()=>{cfg.dark=!cfg.dark;Apply();Persist();});
  Item(v,"Шрифт…",()=>{using(var dlg=new FontDialog{Font=ed.Font,MinSize=6,MaxSize=72})if(dlg.ShowDialog()==DialogResult.OK){cfg.face=dlg.Font.Name;cfg.size=dlg.Font.Size;Apply();Persist();}});
  Item(v,"Настройки…",Options);
  AllowDrop=true;DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(s,e)=>LoadFiles((string[])e.Data.GetData(DataFormats.FileDrop));
  FormClosing+=(s,e)=>{e.Cancel=true;try{foreach(var d in docs.ToArray())if(!Confirm(d))return;if(pending!=null)pending.Cancel();e.Cancel=false;}catch(Exception ex){Warn(ex.Message);}};
  Apply();New();Shown+=(s,e)=>{LoadFiles(args);ed.Focus();};
 }
 void Persist(){
  try{
   cfg.secret=key==""?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));
   File.WriteAllText(file,Api.Json().Serialize(cfg));
  }catch(Exception ex){Warn("Настройки действуют до выхода. "+ex.Message);}
 }
 void Theme(Form f){
  f.BackColor=bg;f.ForeColor=fg;
  if(Environment.OSVersion.Platform==PlatformID.Win32NT){int n=cfg.dark?1:0;DwmSetWindowAttribute(f.Handle,20,ref n,4);}
 }
 void Apply(){
  bg=cfg.dark?Color.FromArgb(32,32,32):Color.FromArgb(242,243,245);
  fg=cfg.dark?Color.WhiteSmoke:Color.FromArgb(30,30,30);
  paper=cfg.dark?Color.FromArgb(40,40,40):Color.White;
  Theme(this);area.BackColor=paper;
  var r=new ToolStripProfessionalRenderer(new Palette{bg=bg,hover=cfg.dark?Color.FromArgb(65,65,65):Color.LightBlue}){RoundedEdges=false};
  menu.Renderer=tabs.Renderer=r;menu.BackColor=tabs.BackColor=bg;menu.ForeColor=tabs.ForeColor=fg;
  foreach(ToolStripMenuItem m in menu.Items){m.DropDown.Renderer=r;foreach(ToolStripItem i in m.DropDownItems)i.ForeColor=fg;}
  wrap.Checked=cfg.wrap;dark.Checked=cfg.dark;info.Visible=status.Checked=cfg.status;
  foreach(var d in docs)StyleSheet(d);UpdateInfo();
 }
 void StyleSheet(Sheet d){
  d.BackColor=paper;d.ForeColor=fg;d.WordWrap=cfg.wrap;d.Font=new Font(cfg.face,cfg.size);d.ZoomFactor=zoom;
  d.tab.ForeColor=d==ed?(cfg.dark?Color.FromArgb(114,211,255):Color.RoyalBlue):fg;
 }
 void Zoom(float step){zoom=step==0?1:Math.Min(5,Math.Max(.2f,zoom+step));foreach(var d in docs)d.ZoomFactor=zoom;UpdateInfo();}
 void UpdateInfo(){
  if(ed==null)return;
  Text=ed.Title+" — Slate";
  int p=ed.SelectionStart,line=ed.GetLineFromCharIndex(p);
  info.Text=pending!=null?"     Ожидание ответа…     Esc для отмены":"     Стр "+(line+1)+", стлб "+(p-ed.GetFirstCharIndexFromLine(line)+1)+"     |     "+ed.TextLength+" симв."+(ed.SelectionLength>0?"   Выделено "+ed.SelectionLength:"")+"      |      "+Math.Round(zoom*100)+"%      |      "+(ed.nl=="\r\n"?"CRLF":ed.nl=="\n"?"LF":"CR")+"      |      "+ed.enc.WebName;
 }
 void ActivateDoc(Sheet d){
  if(ed!=null){ed.Visible=false;ed.tab.ForeColor=fg;}
  ed=d;ed.Visible=true;ed.BringToFront();ed.Focus();ed.tab.ForeColor=cfg.dark?Color.SkyBlue:Color.RoyalBlue;UpdateInfo();
 }
 void New(){
  var d=new Sheet{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,AcceptsTab=true,DetectUrls=false,HideSelection=false,MaxLength=int.MaxValue,ScrollBars=RichTextBoxScrollBars.Both};
  d.tab=new ToolStripButton(d.Title){Padding=new Padding(10,4,10,4)};
  d.tab.Click+=(s,e)=>ActivateDoc(d);tabs.Items.Insert(docs.Count,d.tab);docs.Add(d);area.Controls.Add(d);StyleSheet(d);
  d.TextChanged+=(s,e)=>{d.version++;d.dirty=true;d.tab.Text=d.Title;UpdateInfo();};
  d.SelectionChanged+=(s,e)=>UpdateInfo();
  var ctx=new ContextMenuStrip();
  ctx.Opening+=(s,e)=>{ctx.Renderer=menu.Renderer;ctx.ForeColor=fg;};
  ctx.Items.Add("Вырезать",null,(s,e)=>d.Cut());ctx.Items.Add("Копировать",null,(s,e)=>d.Copy());ctx.Items.Add("Вставить",null,(s,e)=>Run(d.Plain));ctx.Items.Add("Выделить всё",null,(s,e)=>d.SelectAll());d.ContextMenuStrip=ctx;
  ActivateDoc(d);
 }
 bool Confirm(Sheet d){
  if(!d.dirty)return true;ActivateDoc(d);
  var a=MessageBox.Show(this,"Сохранить изменения в «"+d.Title+"»?","Slate",MessageBoxButtons.YesNoCancel);
  return a==DialogResult.No||(a==DialogResult.Yes&&Save(d,false));
 }
 void CloseTab(){if(!Confirm(ed))return;var d=ed;ed=null;docs.Remove(d);d.tab.Dispose();d.Dispose();if(docs.Count==0)New();else ActivateDoc(docs.Last());}
 const string Filter="Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*";
 void Open(){using(var dlg=new OpenFileDialog{Multiselect=true,Filter=Filter})if(dlg.ShowDialog()==DialogResult.OK)LoadFiles(dlg.FileNames);}
 void LoadFiles(string[] paths){
  foreach(string path in paths)Run(()=>{
   var old=docs.FirstOrDefault(x=>String.Equals(x.path,path,StringComparison.OrdinalIgnoreCase));if(old!=null){ActivateDoc(old);return;}
   byte[] b=File.ReadAllBytes(path);Encoding enc=new UTF8Encoding(false,true);int skip=0;
   foreach(var x in new Encoding[]{new UTF32Encoding(false,true,true),new UTF32Encoding(true,true,true),new UTF8Encoding(true,true),new UnicodeEncoding(false,true,true),new UnicodeEncoding(true,true,true)}){
    var pre=x.GetPreamble();if(b.Take(pre.Length).SequenceEqual(pre)){enc=x;skip=pre.Length;break;}
   }
   string t;try{t=enc.GetString(b,skip,b.Length-skip);}catch(DecoderFallbackException){if(skip!=0||MessageBox.Show("Открыть в Windows-1251?","Slate",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;enc=Encoding.GetEncoding(1251,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);t=enc.GetString(b);}
   if(t.Contains("\0"))throw new Exception("Файл содержит двоичные данные.");
   if(ed.path!=""||ed.dirty)New();ed.path=path;ed.enc=enc;ed.nl=t.Contains("\r\n")?"\r\n":t.Contains("\n")?"\n":t.Contains("\r")?"\r":"\r\n";
   ed.Text=Normalize(t);ed.ClearUndo();ed.dirty=false;ed.tab.Text=ed.Title;UpdateInfo();
  });
 }
 static string Normalize(string s){return s.Replace("\r\n","\n").Replace("\r","\n");}
 bool Save(Sheet d,bool ask){
  string path=d.path;Encoding enc=d.enc;
  if(ask||path=="")using(var dlg=new SaveFileDialog{FileName=path,Filter=Filter,DefaultExt="txt",Title="Сохранить как (UTF-8)"}){if(dlg.ShowDialog()!=DialogResult.OK)return false;path=dlg.FileName;enc=new UTF8Encoding(false,true);}
  if(docs.Any(x=>x!=d&&String.Equals(x.path,path,StringComparison.OrdinalIgnoreCase)))throw new Exception("Файл открыт в другой вкладке.");
  var bytes=enc.GetPreamble().Concat(enc.GetBytes(Normalize(d.Text).Replace("\n",d.nl))).ToArray();
  string tmp=path+"."+Guid.NewGuid()+".tmp";
  try{File.WriteAllBytes(tmp,bytes);if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}finally{if(File.Exists(tmp))File.Delete(tmp);}
  d.path=path;d.enc=enc;d.dirty=false;d.tab.Text=d.Title;UpdateInfo();return true;
 }
 Form Dialog(string title,int h){
  var f=new Form{Text=title,ClientSize=new Size(520,h),Font=Font,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,KeyPreview=true};
  Theme(f);f.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)f.Close();};return f;
 }
 T Put<T>(Form f,T c,int x,int y,int w,int h=30) where T:Control{
  c.SetBounds(x,y,w,h);c.ForeColor=fg;c.BackColor=c is Label||c is CheckBox?bg:paper;f.Controls.Add(c);return c;
 }
 void Caption(Form f,string t,int y){Put(f,new Label{Text=t},20,y,480,24);}
 Button Btn(Form f,string t,int x,int y,int w,Action a){
  var b=Put(f,new Button{Text=t,FlatStyle=FlatStyle.Flat},x,y,w,34);
  b.FlatAppearance.BorderColor=Color.Gray;b.Click+=(s,e)=>Run(a);return b;
 }
 void Options(){
  using(var f=Dialog("Вид  /  Настройки",410))
  using(var ct=new CancellationTokenSource()){
   Caption(f,"Адрес API (OpenAI)",18);
   var url=Put(f,new TextBox{Text=cfg.url},20,45,480);
   Caption(f,"Ключ API · защищён учётной записью Windows",85);
   var token=Put(f,new TextBox{Text=key,UseSystemPasswordChar=true},20,112,480);
   Caption(f,"Модель · выберите из списка или введите ID",155);
   var model=Put(f,new ComboBox{Text=cfg.model,FlatStyle=FlatStyle.Flat,DropDownWidth=475},20,185,322);
   var load=Btn(f,"Загрузить",355,181,145,()=>{});
   var append=Put(f,new CheckBox{Checked=cfg.append,Text="Вставлять ответ после выделения с новой строки"},20,235,480);
   Caption(f,"Если флажок снят, ответ заменит выделенный текст.",268);
   Caption(f,"Ctrl+I отправляет выделение сервису. Esc отменяет запрос.",302);
   url.TextChanged+=(s,e)=>{token.Clear();model.Items.Clear();model.Text="";};
   load.Click+=async(s,e)=>{
    load.Enabled=url.Enabled=token.Enabled=model.Enabled=false;load.Text="Загрузка…";
    try{
     var ids=Api.Models(await Api.Request(url.Text,token.Text.Trim(),null,null,ct.Token));
     if(f.IsDisposed)return;
     if(ids.Length==0)throw new Exception("Список моделей пуст.");
     model.Items.Clear();model.Items.AddRange(ids);if(!ids.Contains(model.Text))model.SelectedIndex=0;
     model.Enabled=true;model.Focus();model.DroppedDown=true;
    }catch(Exception ex){if(!f.IsDisposed)MessageBox.Show(f,ex.Message,"Список моделей");}
    finally{if(!f.IsDisposed){load.Enabled=url.Enabled=token.Enabled=model.Enabled=true;load.Text="Загрузить";}}
   };
   Btn(f,"Отмена",220,353,125,f.Close);
   Btn(f,"Сохранить",355,353,145,()=>{
    if(!load.Enabled)return;
    cfg.url=Api.Url(url.Text);cfg.model=model.Text.Trim();key=token.Text.Trim();cfg.append=append.Checked;Persist();f.Close();
   });
   f.FormClosed+=(s,e)=>ct.Cancel();f.ShowDialog(this);
  }
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys k){
  if(k==(C|Keys.I)){Ask();return true;}
  if(k==Keys.Escape&&pending!=null){pending.Cancel();return true;}
  if(k==(C|Keys.Tab)){ActivateDoc(docs[(docs.IndexOf(ed)+1)%docs.Count]);return true;}
  return base.ProcessCmdKey(ref msg,k);
 }
 async void Ask(){
  if(pending!=null)return;
  var d=ed;int start=d.SelectionStart,len=d.SelectionLength;long version=d.version;string prompt=d.SelectedText;
  if(String.IsNullOrWhiteSpace(prompt)){Warn("Сначала выделите текст запроса.");return;}
  if(cfg.model==""){Run(Options);if(cfg.model=="")return;}
  bool append=cfg.append;
  pending=new CancellationTokenSource();UpdateInfo();
  try{
   string raw=await Api.Request(cfg.url,key,cfg.model,prompt,pending.Token);
   pending.Token.ThrowIfCancellationRequested();
   string answer=Normalize(Api.Answer(raw));
   if(d.IsDisposed||version!=d.version||ed!=d){
    using(var f=Dialog("Документ изменён или закрыт · ответ модели",400)){
     Put(f,new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=answer.Replace("\n","\r\n")},20,20,480,300);
     Btn(f,"Копировать",340,340,160,()=>Clipboard.SetText(answer));f.ShowDialog(this);
    }
    return;
   }
   d.Select(append?start+len:start,append?0:len);
   d.SelectedText=(append?"\n":"")+answer;d.ScrollToCaret();
  }catch(OperationCanceledException){if(!pending.IsCancellationRequested)Warn("Время ожидания истекло.");}
  catch(Exception ex){if(!IsDisposed)Warn(ex.Message);}
  finally{pending.Dispose();pending=null;if(!IsDisposed)UpdateInfo();}
 }
 StringComparison Comparison{get{return match?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;}}
 bool FindNext(){
  if(query==""){Search(false);return false;}
  string t=ed.Text;int p=t.IndexOf(query,ed.SelectionStart+ed.SelectionLength,Comparison);
  if(p<0)p=t.IndexOf(query,Comparison);
  if(p<0){Warn("Совпадений нет.");return false;}
  ed.Select(p,query.Length);ed.ScrollToCaret();return true;
 }
 void Search(bool replace){
  using(var f=Dialog(replace?"Замена":"Поиск",replace?230:180)){
   var q=Put(f,new TextBox{Text=ed.SelectionLength>0?ed.SelectedText:query},20,20,480);
   var r=Put(f,new TextBox{Text=replacement},20,65,480);r.Visible=replace;
   int y=replace?110:60;
   var check=Put(f,new CheckBox{Text="Учитывать регистр",Checked=match},20,y,400);
   Func<bool> read=()=>{query=q.Text;replacement=r.Text;match=check.Checked;return query!="";};
   f.AcceptButton=Btn(f,"Далее",20,y+48,145,()=>{if(read())FindNext();});
   if(replace){
    Btn(f,"Заменить",175,y+48,140,()=>{if(!read())return;if(String.Equals(ed.SelectedText,query,Comparison))ed.SelectedText=replacement;FindNext();});
    Btn(f,"Заменить всё",315,y+48,185,()=>{
     if(!read())return;string t=ed.Text;int p=0,i,count=0;var b=new StringBuilder();
     while((i=t.IndexOf(query,p,Comparison))>=0){b.Append(t,p,i-p).Append(replacement);p=i+query.Length;count++;}
     if(count>0){ed.SelectAll();ed.SelectedText=b.Append(t.Substring(p)).ToString();}f.Text="Заменено — "+count;
    });
   }
   f.ShowDialog(this);
  }
 }
 void GotoLine(){
  using(var f=Dialog("Номер строки",85)){
   var n=Put(f,new TextBox{Text="1"},20,23,290);
   f.AcceptButton=Btn(f,"Перейти",330,20,165,()=>{
    int num,p=0;string t=ed.Text;
    if(!int.TryParse(n.Text,out num)||num<1)return;
    while(--num>0){p=t.IndexOf('\n',p)+1;if(p==0){Warn("Такой строки нет.");return;}}
    ed.Select(p,0);ed.ScrollToCaret();f.Close();
   });f.ShowDialog(this);
  }
 }
 void Print(){
  using(var doc=new PrintDocument())using(var dlg=new PrintDialog{Document=doc,UseEXDialog=true}){
   string t=ed.Text;doc.DocumentName=ed.Title;
   doc.PrintPage+=(s,e)=>{
    int chars,lines;var fmt=StringFormat.GenericTypographic;fmt.FormatFlags|=StringFormatFlags.LineLimit;
    e.Graphics.MeasureString(t,ed.Font,e.MarginBounds.Size,fmt,out chars,out lines);
    if(chars==0){e.Cancel=true;return;}
    e.Graphics.DrawString(t.Substring(0,chars),ed.Font,Brushes.Black,e.MarginBounds,fmt);t=t.Substring(chars);e.HasMorePages=t.Length>0;
   };
   if(dlg.ShowDialog()==DialogResult.OK)doc.Print();
  }
 }
}
