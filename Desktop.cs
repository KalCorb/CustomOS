using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

partial class Retro {
 static bool sounds,pixel;
 static int chipLevel=15;
 static int chipRate=11025;
 static readonly Dictionary<string,System.Media.SoundPlayer> effects=new Dictionary<string,System.Media.SoundPlayer>();
 static byte[] Effect(string id){
  int[] tones=id=="tick"?new[]{1720,955}:id=="menu"?new[]{750,1120,1500}:id=="up"?new[]{475,636,845,1130}:new[]{1020,760,568,426};
  int rate=chipRate,step=rate*(id=="tick"?12:id=="menu"?39:25)/1000,n=step*tones.Length;
  if(n%2!=0)n++;
  using(var ms=new MemoryStream())
  using(var b=new BinaryWriter(ms)){
   b.Write(0x46464952);b.Write(36+n);b.Write(0x45564157);b.Write(0x20746d66);b.Write(16);
   b.Write((short)1);b.Write((short)1);b.Write(rate);b.Write(rate);b.Write((short)1);b.Write((short)8);
   b.Write(0x61746164);b.Write(n);
   double phase=0;int noise=0x5a31;
   for(int i=0;i<n;i++){
    int part=Math.Min(i/step,tones.Length-1),age=i%step;
    phase=(phase+tones[part]*(pack==1?.72:pack==2?1.32:1)/(double)rate)%1.0;
    double duty=id=="down"?.5:.25;
    double wave=pack==1?.7*(1-4*Math.Abs(phase-.5)):phase<duty?1:-duty/(1-duty);
    if(id=="tick"){
     noise=(noise>>1)|(((noise^(noise>>1))&1)<<14);
     wave=.55*wave+((noise&1)==0?.45:-.45);
    }
    double envelope=Math.Min(1,age/8.0)*Math.Min(1,(step-age)/24.0)*Math.Min(1,(n-1-i)/28.0);
    envelope*=1-(double)i/n*(id=="tick"?.92:.55);
    b.Write((byte)(128+(int)Math.Round(chipLevel*wave*envelope)));
   }
   return ms.ToArray();
  }
 }
 static void PlayEffect(string id){
  System.Media.SoundPlayer player;
  if(!effects.TryGetValue(id,out player)){
   player=new System.Media.SoundPlayer(new MemoryStream(Effect(id)));player.Load();effects.Add(id,player);
  }
  player.Play();
 }
 Action<string> playCue=PlayEffect;
 void Cue(string id){
  if(!sounds||preview)return;
  try{playCue(id);}catch(Exception){/* Audio output must never block window commands. */}
 }
 void ToggleSounds(){
  sounds=!sounds;Invalidate();
  if(!preview){Cue("menu");SaveOptions();}
 }
 static int palette;
 static int light {get{return new[]{0x6fd9ff,0xffaed8,0x68ece1}[palette];}}
 static int dark {get{return new[]{0x063d9a,0x511561,0x00454f}[palette];}}
 static int accent {get{return new[]{0x367acc,0xb04698,0x008980}[palette];}}
 static Cursor arrow;
 void ApplyPointer(){
  if(pixel&&arrow==null)arrow=MakePointer();
  Cursor=pixel?arrow:Cursors.Default;
 }
 void ReadOptions(){
  try{
   if(File.Exists(prefs)){
    var p=File.ReadAllText(prefs).Split(' ');
    sounds=p.Contains("chip-on");pixel=p.Contains("pixel");
    crosshair=p.Contains("crosshair");crt=!p.Contains("crt-off");
    palette=p.Contains("orchid")?1:p.Contains("jade")?2:0;ApplyPointer();
   }
  }catch(Exception){pixel=false;}
 }
 void SaveOptions(){
  Directory.CreateDirectory(Path.GetDirectoryName(prefs));
  File.WriteAllText(prefs,(large?"large":"normal")+(crt?" crt":" crt-off")+(sounds?" chip-on":" muted")+(pixel?" pixel":"")+(crosshair?" crosshair":"")+" "+new[]{"ocean","orchid","jade"}[palette]);
 }
 ContextMenuStrip Classic(){
  return new ContextMenuStrip{Font=new Font("Tahoma",10),BackColor=C(0xd4d0c8),RenderMode=ToolStripRenderMode.System,ShowImageMargin=false};
 }
 void BarMenu(Point pt){
  var m=Classic();
  m.Items.Add("My Files",null,(s,e)=>Fire(Tools()[0]));
  m.Items.Add("CustomOS apps",null,(s,e)=>ToolsMenu());
  m.Items.Add("Desktop themes",null,(s,e)=>StyleMenu(Cursor.Position));
  if(desk!=null)m.Items.Add("Return to Windows desktop",null,(s,e)=>HideDesk());
  m.Items.Add("Control Panel",null,(s,e)=>ControlPanel());
  m.Items.Add("Volume mixer",null,(s,e)=>OpenMixer());
  m.Items.Add("Windows Settings",null,(s,e)=>Run("ms-settings:"));
  m.Items.Add("Wi-Fi",null,(s,e)=>Run("ms-settings:network-wifi"));
  m.Items.Add("Bluetooth",null,(s,e)=>Run("ms-settings:bluetooth"));
  m.Items.Add("Reminder history",null,(s,e)=>History());
  var power=SystemInformation.PowerStatus;
  if(power.BatteryLifePercent>=0&&power.BatteryLifePercent<=1)
   m.Items.Add("Battery   "+power.BatteryLifePercent.ToString("P0"),null,(s,e)=>Run("ms-settings:batterysaver"));
  m.Items.Add(new ToolStripSeparator());
  m.Items.Add("Show Windows taskbar for 10s",null,(s,e)=>ShowNative());
  m.Items.Add("Exit CustomOS",null,(s,e)=>Close());
  m.Closed+=(s,e)=>BeginInvoke(new Action(m.Dispose));
  m.Show(this,pt,ToolStripDropDownDirection.AboveRight);
 }
 [DllImport("user32.dll")] static extern bool ReleaseCapture();
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr handle,int msg,IntPtr wp,IntPtr lp);
 static Button Key(Control f,string title,int x,int y,int w,Action action){
  var button=new Button{Text=title,Bounds=new Rectangle(x,y,w,28),FlatStyle=FlatStyle.Standard,UseVisualStyleBackColor=false,BackColor=C(0xd4d0c8)};
  button.Click+=delegate{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"CustomOS");}};f.Controls.Add(button);return button;
 }
 class Sample : Form {
  protected override bool ShowWithoutActivation {get{return true;}}
  protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
 }
 Form Window(string title,int w,int h){
  Form f=preview?new Sample():new Form();
  f.Text=title;f.FormBorderStyle=FormBorderStyle.None;f.ClientSize=new Size(w,h);f.StartPosition=FormStartPosition.CenterScreen;f.BackColor=C(0xd4d0c8);f.Font=new Font("Tahoma",9);f.Cursor=Cursor;f.AutoScaleMode=AutoScaleMode.None;
  var cap=new Panel{Bounds=new Rectangle(4,4,w-8,30)};
  cap.Paint+=delegate(object o,PaintEventArgs e){
   Gradient(e.Graphics,cap.ClientRectangle,dark,accent);
   LabelText(e.Graphics,title,new Rectangle(8,0,w-90,30),14,true,0xffffff,false);
  };
  cap.MouseDown+=(o,e)=>{if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(f.Handle,161,new IntPtr(2),IntPtr.Zero);}};
  f.Controls.Add(cap);
  Key(cap,"_",w-68,1,28,()=>f.WindowState=FormWindowState.Minimized);
  Key(cap,"X",w-38,1,28,f.Close);
  f.Paint+=(o,e)=>Frame(e.Graphics,f.ClientRectangle,false);
  return f;
 }
 void Present(Form f){
  using(var g=CreateGraphics()){
   var b=Screen.PrimaryScreen.WorkingArea;
   float z=Math.Min(g.DpiX/96f,Math.Min((b.Width-20f)/f.Width,(b.Height-40f)/f.Height));
   if(z!=1){f.Scale(new SizeF(z,z));f.Font=new Font("Tahoma",9*z);}
  }
  if(!preview&&SystemInformation.IsMenuAnimationEnabled){
   f.Opacity=.5;var fade=new Timer{Interval=20};
   fade.Tick+=delegate{f.Opacity=Math.Min(1,f.Opacity+.125);if(f.Opacity>=.999)fade.Stop();};
   f.Disposed+=delegate{fade.Dispose();};fade.Start();
  }
  f.Show();f.Activate();
 }
 Form settings;
 string ShortcutPath(){
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"CustomOS 2001.lnk");
 }
 void Shortcut(){
  string path=ShortcutPath();
  Type type=Type.GetTypeFromProgID("WScript.Shell");
  dynamic shell=Activator.CreateInstance(type);
  dynamic link=shell.CreateShortcut(path);
  try{
   if(File.Exists(path)){
    if(!String.Equals((string)link.TargetPath,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)){
     MessageBox.Show("This shortcut points to a different copy. Remove that shortcut from Start first.");return;
    }
    File.Delete(path);
   }else{
    link.TargetPath=Application.ExecutablePath;link.WorkingDirectory=root;link.Save();
   }
  }finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
 }
 void ControlPanel(){
  if(settings!=null&&!settings.IsDisposed){settings.WindowState=FormWindowState.Normal;settings.Activate();return;}
  settings=BuildPanel();Present(settings);
 }
 Form BuildPanel(){
  var f=Window("Control Panel   /   Appearance",426,344);
  f.Controls.Add(new Label{Text="Color scheme",Bounds=new Rectangle(20,50,126,24)});
  var colors=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(148,46,256,26)};
  colors.Items.AddRange(new[]{"Ocean blue","Orchid pink","Jade green"});colors.SelectedIndex=palette;f.Controls.Add(colors);
  var swatch=new Panel{Bounds=new Rectangle(20,82,384,44)};
  swatch.Paint+=(s,e)=>{
   int old=palette;palette=colors.SelectedIndex;
   try{Gradient(e.Graphics,swatch.ClientRectangle,dark,accent);LabelText(e.Graphics,"CustomOS   /   2001",new Rectangle(12,0,290,44),16,true,0xffffff,false);}
   finally{palette=old;}
  };
  colors.SelectedIndexChanged+=delegate{swatch.Invalidate();};f.Controls.Add(swatch);
  var checks=new List<CheckBox>();int y=134;
  foreach(string label in new[]{"CRT scanlines across the desktop","Large controls","Pixel cursors across Windows","8-bit sound effects","Center crosshair on the primary display"}){
   var c=new CheckBox{Bounds=new Rectangle(20,y,380,20),Text=label,Checked=new[]{crt,large,pixel,sounds,crosshair}[checks.Count]};
   checks.Add(c);f.Controls.Add(c);y+=21;
  }
  Key(f,"Windows Settings",20,245,146,()=>Run("ms-settings:"));
  Button install=null;
  Func<string> caption=()=>File.Exists(ShortcutPath())?"Remove Start shortcut":"Add Start shortcut";
  install=Key(f,caption(),174,245,230,()=>{Shortcut();install.Text=caption();});
  Key(f,"Reset",20,295,88,()=>{colors.SelectedIndex=0;foreach(var c in checks)c.Checked=false;checks[0].Checked=true;});
  Key(f,"Cancel",213,295,92,f.Close);
  Key(f,"Apply",313,295,92,()=>{
   palette=colors.SelectedIndex;crt=checks[0].Checked;large=checks[1].Checked;pixel=checks[2].Checked;sounds=checks[3].Checked;
   crosshair=checks[4].Checked;
   ApplyPointer();if(!preview)DesktopArrow(pixel);PositionBar();Invalidate();SaveOptions();
   foreach(Form open in Application.OpenForms){open.Cursor=Cursor;open.Invalidate(true);}
   f.Close();
  });return f;
 }

 void Files(string path){Present(BuildFiles(path));}
 Form BuildFiles(string initial){
  var f=Window("My Files",700,450);
  var address=new TextBox{Bounds=new Rectangle(16,87,602,26)};
  var list=new ListView{Bounds=new Rectangle(16,153,668,252),View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
  var tabs=new TabControl{Bounds=new Rectangle(16,120,576,31),SizeMode=TabSizeMode.Fixed,ItemSize=new Size(110,24)};
  f.Controls.Add(tabs);
  list.Columns.Add("Name  ^",310);list.Columns.Add("Type",125);list.Columns.Add("Modified",199);
  int sort=0;bool descending=false;
  var status=new Label{Bounds=new Rectangle(16,414,668,24),BorderStyle=BorderStyle.Fixed3D,TextAlign=ContentAlignment.MiddleLeft};
  f.Controls.AddRange(new Control[]{address,list,status});
  var images=new ImageList{ImageSize=new Size(22,22),ColorDepth=ColorDepth.Depth32Bit};
  foreach(string type in new[]{"folder","note"}){
   var bmp=new Bitmap(22,22);using(var g=Graphics.FromImage(bmp))IconArt(g,type,0,0);images.Images.Add(bmp);
  }
  list.SmallImageList=images;f.Disposed+=delegate{images.Dispose();};
  var history=new Stack<string>();string current=null;
  var stacks=new Dictionary<TabPage,Stack<string>>();
  Action<string,bool> go=(path,remember)=>{
   try{
    var dir=new DirectoryInfo(path);
    var items=SortedEntries(dir,sort,descending).Take(2001).ToArray();
    var rows=items.Take(2000).Select(a=>new ListViewItem(new[]{a.Name,a is DirectoryInfo?"Folder":a.Extension,a.LastWriteTime.ToString("g")},a is DirectoryInfo?0:1){Tag=a.FullName}).ToArray();
    if(remember&&current!=null&&current!=dir.FullName)history.Push(current);
    current=dir.FullName;address.Text=current;
    tabs.SelectedTab.Text=dir.Name;tabs.SelectedTab.Tag=current;
    list.BeginUpdate();list.Items.Clear();list.Items.AddRange(rows);list.EndUpdate();
    status.Text=items.Length>2000?"  First 2,000 entries shown. Use Explorer for all entries.":"  "+rows.Length+" items";
   }catch(Exception ex){status.Text="  "+ex.Message;address.Text=current??"";}
  };
  list.ColumnClick+=(s,e)=>{
   descending=sort==e.Column?!descending:e.Column==2;sort=e.Column;
   for(int j=0;j<3;j++)list.Columns[j].Text=new[]{"Name","Type","Modified"}[j]+(j==sort?(descending?"  v":"  ^"):"");
   if(current!=null)go(current,false);
  };
  Action open=()=>{
   if(list.SelectedItems.Count!=1)return;
   string path=(string)list.SelectedItems[0].Tag;
   try{if(Directory.Exists(path))go(path,true);else Run(path);}catch(Exception ex){status.Text=ex.Message;}
  };
  Key(f,"< Back",16,45,75,()=>{if(history.Count>0)go(history.Pop(),false);});
  Key(f,"Up",97,45,52,()=>{if(current!=null){var p=Directory.GetParent(current);if(p!=null)go(p.FullName,true);}});
  Key(f,"Home",155,45,82,()=>go(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),true));
  Key(f,"Documents",243,45,106,()=>go(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),true));
  Key(f,"Refresh",355,45,82,()=>{if(current!=null)go(current,false);});
  Key(f,"Open in Explorer",524,45,160,()=>Run(current??"explorer.exe"));
  Key(f,"Go",624,84,60,()=>go(address.Text,true));
  address.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;go(address.Text,true);}};
  list.ItemActivate+=delegate{open();};
  var menu=Classic();menu.Items.Add("Open",null,(s,e)=>open());
  menu.Items.Add("Copy full path",null,(s,e)=>{if(list.SelectedItems.Count==1)try{Clipboard.SetText((string)list.SelectedItems[0].Tag);}catch(Exception ex){status.Text=ex.Message;}});
  menu.Items.Add("Refresh",null,(s,e)=>{if(current!=null)go(current,false);});
  tabs.SelectedIndexChanged+=delegate{
   var page=tabs.SelectedTab;if(page==null)return;
   current=null;history=stacks[page];list.Items.Clear();go((string)page.Tag,false);
  };
  Action newTab=()=>{
   var page=new TabPage("Files"){Tag=current??initial};stacks[page]=new Stack<string>();
   tabs.TabPages.Add(page);tabs.SelectedTab=page;
   if(current==null){history=stacks[page];go(initial,false);}
  };
  Key(f,"+",598,117,40,newTab);
  Key(f,"X",644,117,40,()=>{
   if(tabs.TabCount<2)return;
   var page=tabs.SelectedTab;tabs.TabPages.Remove(page);stacks.Remove(page);page.Dispose();
  });
  Key(f,"Icons",443,45,75,()=>{list.LargeImageList=images;list.View=list.View==View.Details?View.LargeIcon:View.Details;});
  list.AllowDrop=!preview;
  list.DragEnter+=(s,e)=>{if(current!=null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  list.DragDrop+=async (s,e)=>{
   var paths=e.Data.GetData(DataFormats.FileDrop) as string[];string destination=current;
   if(destination==null||paths==null||paths.Length==0)return;
   if(MessageBox.Show(f,"Copy "+paths.Length+" selected entries into "+destination+"? Folders and existing files will be skipped.","My Files",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
   list.AllowDrop=false;status.Text="  Copying files...";
   int copied=await System.Threading.Tasks.Task.Run(()=>CopyFiles(paths,destination));
   if(f.IsDisposed)return;
   list.AllowDrop=true;if(current==destination)go(current,false);
   status.Text="  Copied "+copied+" of "+paths.Length+" files to "+destination;
  };
  list.ContextMenuStrip=menu;f.Disposed+=delegate{menu.Dispose();};newTab();
  return f;
 }
 static IEnumerable<FileSystemInfo> SortedEntries(DirectoryInfo dir,int column,bool reverse){
  var all=dir.EnumerateFileSystemInfos().Where(a=>(a.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0);
  var names=StringComparer.CurrentCultureIgnoreCase;
  if(column==2)return (reverse?all.OrderByDescending(a=>a.LastWriteTimeUtc):all.OrderBy(a=>a.LastWriteTimeUtc)).ThenBy(a=>a.Name,names);
  var grouped=all.OrderBy(a=>a is DirectoryInfo?0:1);
  if(column==1)return (reverse?grouped.ThenByDescending(a=>a.Extension,names):grouped.ThenBy(a=>a.Extension,names)).ThenBy(a=>a.Name,names);
  return reverse?grouped.ThenByDescending(a=>a.Name,names):grouped.ThenBy(a=>a.Name,names);
 }
 static int CopyFiles(string[] paths,string destination){
  int count=0;
  foreach(var path in paths)try{
   if(!File.Exists(path))continue;
   File.Copy(path,Path.Combine(destination,Path.GetFileName(path)),false);count++;
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
  return count;
 }
 static bool RaiseBar(bool returning,IntPtr top,IntPtr tray){
  return returning||(tray!=IntPtr.Zero&&top==tray);
 }
 void CheckBehavior(){
  int n=0;var a=new Item("Editor","",()=>n++){hwnd=new IntPtr(1),pid=12};
  var b=new Item("Game","",()=>n+=100){hwnd=new IntPtr(2),pid=23};
  if(Stable(new List<Item>{a,b},new List<Item>{b,a})[0]!=a)throw new Exception("Window order");
  var pt=new MouseEventArgs(MouseButtons.Left,1,6,6,0);
  hits.Clear();hits.Add(new Hit{box=new Rectangle(0,0,30,30),item=a});
  OnMouseUp(pt);OnMouseDown(pt);hits[0]=new Hit{box=hits[0].box,item=b};OnMouseUp(pt);
  if(n!=0)throw new Exception("Unmatched click");
  hits[0].item=a;OnMouseDown(pt);OnMouseUp(pt);if(n!=1)throw new Exception("Click dispatch");
  var screen=new Rectangle(0,0,3840,2160);
  if(!Covers(screen,screen)||Covers(new Rectangle(0,0,3840,2080),screen))throw new Exception("Fullscreen bounds");
  if(!RaiseBar(true,a.hwnd,b.hwnd)||!RaiseBar(false,b.hwnd,b.hwnd)||RaiseBar(false,a.hwnd,b.hwnd))throw new Exception("Taskbar recovery");
  using(var c=MakePointer()){if(c.Handle==IntPtr.Zero)throw new Exception("Cursor");}
  crt=true;large=false;
  using(var files=BuildFiles(root))
  using(var panel=BuildPanel())
  using(var pic=new Bitmap(1440,810))
  using(var g=Graphics.FromImage(pic))
  using(var bg=Image.FromFile(Path.Combine(root,"Galaxy.png"))){
   g.DrawImage(bg,0,0,1440,810);
   foreach(Form f in new[]{files,panel}){
    f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-27000,-27000);f.ShowInTaskbar=false;
    f.Show();f.Update();
   }
   files.Controls.OfType<TextBox>().First().Text=@"CustomOS 2001";
   files.DrawToBitmap(pic,new Rectangle(125,115,700,450));
   panel.DrawToBitmap(pic,new Rectangle(866,170,426,344));
   g.TranslateTransform(0,770);tasks=new List<Item>{new Item("My Files","",()=>{}),new Item("Control Panel","",()=>{})};crt=true;large=false;Render(g);
   pic.Save("Desktop.png",System.Drawing.Imaging.ImageFormat.Png);
  }
 }
}


