using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
partial class Retro {
 string Data(string name){return Path.Combine(Path.GetDirectoryName(prefs),name);}
 void Store(string name,string content){
  if(preview)return;
  var path=Data(name);Directory.CreateDirectory(Path.GetDirectoryName(path));
  string temp=path+".writing";File.WriteAllText(temp,content);
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
 string ReadData(string name){
  try{if(!preview&&File.Exists(Data(name)))return File.ReadAllText(Data(name));}catch(IOException){}
  return "";
 }
 static string[] styles={"Classic 98","Y2K","Frutiger Aero"};
 int skin=1;
 static int pack;
 double intensity=.105;
 bool stars=true,buddy=true,widgets=true;
 int page;
 DeskSurface desk;
 void LoadStyle(){
  var values=ReadData("desktop.ini").Trim().Split(' ');
  if(values.Length<6)return;
  int i;
  if(int.TryParse(values[0],out i)&&i>=0&&i<3)skin=i;
  stars=values[1]=="1";buddy=values[2]=="1";widgets=values[3]=="1";
  if(int.TryParse(values[4],out i)&&i>=0&&i<3)pack=i;
  if(values.Length>6&&int.TryParse(values[6],out i)&&i>=40&&i<=200)intensity=i/1000.0;
  if(values[5]=="1")Shown+=delegate{ShowDesk(false);};
 }
 void StyleSave(){
  Store("desktop.ini",skin+" "+(stars?1:0)+" "+(buddy?1:0)+" "+(widgets?1:0)+" "+pack+" "+(desk!=null?1:0)+" "+(int)Math.Round(intensity*1000));
  if(desk!=null)desk.RefreshTheme();
  Invalidate();
 }
 List<Item> Tools(){
  return new List<Item>{
   new Item("My Files","folder",()=>Files(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))),
   new Item("Notepad","note",()=>Editor(false)),
   new Item("Pixel Paint","paint",PaintBox),
   new Item("Music player","music",Player),
   new Item("Sticky note","sticky",()=>Editor(true)),
   new Item("Terminal","term",Terminal),
   new Item("Task manager","meter",Monitor),
   new Item("Calculator","calc",Calculator),
   new Item("Web browser","web",()=>Run("https://www.google.com/")),
   new Item("Recycle Bin","bin",()=>Process.Start("explorer.exe","shell:RecycleBinFolder")),
   new Item("Settings","gear",ControlPanel),
   new Item("Screensaver","stars",Saver),
   new Item("History","history",History)
  };
 }
 void ToolsMenu(){
  var m=Classic();
  foreach(var t in Tools()){var item=t;m.Items.Add(item.name,null,(s,e)=>Fire(item));}
  m.Items.Add(new ToolStripSeparator());
  m.Items.Add("Desktop themes",null,(s,e)=>StyleMenu(Cursor.Position));
  m.Items.Add("Window switcher",null,(s,e)=>MoreTasks());
  Pop(m,new Point(Left+4,Top));
 }
 void Pop(ContextMenuStrip m,Point pos){
  m.Closed+=(s,e)=>{if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(m.Dispose));};
  m.Show(pos);
 }
 void StyleMenu(Point pt){
  var m=Classic();
  Action<string,bool,Action> option=(title,on,action)=>{
   var i=(ToolStripMenuItem)m.Items.Add(title,null,(s,e)=>{action();StyleSave();});i.Checked=on;
  };
  m.ShowCheckMargin=true;
  for(int j=0;j<3;j++){int k=j;option(styles[j],skin==j,()=>{skin=k;palette=k==1?1:k==2?2:0;SaveOptions();});}
  m.Items.Add(new ToolStripSeparator());
  option("Animated stars",stars,()=>stars=!stars);
  option("Desktop cat",buddy,()=>buddy=!buddy);
  option("Clock and memory",widgets,()=>widgets=!widgets);
  foreach(double level in new[]{.05,.105,.17}){
   double value=level;
   option("CRT "+value.ToString("P1"),value==intensity,()=>{intensity=value;if(lines!=null)lines.Opacity=value;});
  }
  m.Items.Add(new ToolStripSeparator());
  for(int j=0;j<3;j++){int k=j;option("Sound: "+new[]{"Arcade","Soft","Bright"}[j],pack==j,()=>{pack=k;foreach(var player in effects.Values)player.Dispose();effects.Clear();});}
  Pop(m,pt);
 }
 void ShowDesk(bool raise){
  if(desk==null||desk.IsDisposed){
   desk=new DeskSurface(this);desk.FormClosed+=delegate{desk=null;Invalidate();};
   desk.Show();
   if(raise){desk.Activate();SetForegroundWindow(desk.Handle);}
   if(!raise)SetWindowPos(desk.Handle,new IntPtr(1),0,0,0,0,19);
   StyleSave();
  }else if(raise&&GetForegroundWindow()==desk.Handle){
   SetWindowPos(desk.Handle,new IntPtr(1),0,0,0,0,3);
  }else{desk.Show();desk.Activate();SetForegroundWindow(desk.Handle);}
 }
 void HideDesk(){
  if(desk!=null)desk.Close();
  desk=null;StyleSave();
 }
 class DeskSurface:Form{
  readonly Retro bar;
  readonly Timer tick=new Timer();
  public readonly List<Item> items;
  readonly List<Point> pos=new List<Point>();
  int pick=-1,frame;
  Point offset,down;
  bool drag;
  Bitmap paper;
  Dictionary<int,Bitmap> art=new Dictionary<int,Bitmap>();
  string meter="";
  float z;
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=128;return p;}}
  protected override bool ShowWithoutActivation{get{return true;}}
  public DeskSurface(Retro b){
   bar=b;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;DoubleBuffered=true;
   StartPosition=FormStartPosition.Manual;Text="CustomOS Desktop";AutoScaleMode=AutoScaleMode.None;
   Bounds=new Rectangle(b.Left,b.preview?0:Screen.PrimaryScreen.Bounds.Top,b.Width,b.preview?770:b.Top-Screen.PrimaryScreen.Bounds.Top);
   z=Math.Min(b.scale,Height/560f);
   items=b.Tools();
   if(!b.preview)foreach(var dir in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
    try{
     foreach(var file in Directory.EnumerateFileSystemEntries(Environment.GetFolderPath(dir)).Where(x=>(File.GetAttributes(x)&(FileAttributes.Hidden|FileAttributes.System))==0).OrderBy(x=>x).Take(100)){
      string path=file;
      string label=Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(path):Path.GetFileName(path);
      if(items.Any(i=>i.name==label))continue;
      if(!Directory.Exists(path))try{
       using(var icon=Icon.ExtractAssociatedIcon(path))if(icon!=null)art[items.Count]=icon.ToBitmap();
      }catch(Exception){}
      items.Add(new Item(label,Directory.Exists(path)?"folder":"app",()=>b.Run(path)));
     }
    }catch(Exception){}
   }
   LayoutIcons();RefreshTheme();
   tick.Interval=100;tick.Tick+=delegate{
    if(WindowState==FormWindowState.Minimized)return;
    var fg=GetForegroundWindow();RECT r;
    if(fg!=Handle&&GetWindowRect(fg,out r)&&r.l<=Left&&r.t<=Top&&r.r>=Right&&r.b>=Bottom)return;
    frame=(frame+1)%10000000;if(frame%20==1)meter=Ram();
    if(bar.stars||bar.buddy||frame%10==0)Invalidate();
   };if(!b.preview)tick.Start();
  }
  string LayoutName(){return "layout-"+bar.page+".txt";}
  int W{get{return (int)(Width/z);}} int H{get{return (int)(Height/z);}}
  Point Clamp(Point p){return new Point(Math.Max(0,Math.Min(W-96,p.X)),Math.Max(0,Math.Min(H-74,p.Y)));}
  public void LayoutIcons(){
   pos.Clear();pick=-1;var saved=new Dictionary<string,Point>();
   foreach(string s in bar.ReadData(LayoutName()).Split('\n')){
    var v=s.Split('\t');int x,y;if(v.Length==3&&int.TryParse(v[1],out x)&&int.TryParse(v[2],out y))saved[v[0]]=new Point(x,y);
   }
   int count=Math.Max(1,(H-24)/80);
   for(int i=0;i<items.Count;i++){
    Point p;if(!saved.TryGetValue(items[i].name,out p))p=new Point(4+i/count*97,12+i%count*80);
    pos.Add(Clamp(p));
   }
   Invalidate();
  }
  public void RefreshTheme(){
   if(paper!=null)paper.Dispose();
   paper=new Bitmap(Width,Height);
   using(var g=Graphics.FromImage(paper)){
    if(bar.skin==0)g.Clear(C(0x008080));
    else if(bar.skin==1){
     using(var bg=Wallpaper(bar.root))g.DrawImage(bg,0,0,Width,Height);
    }else{
     bar.Gradient(g,ClientRectangle,0x0981cc,0xe1fff7);
     using(var grass=new LinearGradientBrush(ClientRectangle,C(0xdeff52),C(0x30973d),90f))g.FillEllipse(grass,-Width/3,Height*2/3,Width*2,Height);
     for(int i=0;i<14;i++){
      int x=(i*317)%Width,y=(i*181)%Height,r=22+i*5;
      using(var pen=new Pen(Color.FromArgb(95,Color.White),2))g.DrawEllipse(pen,x,y,r,r);
      g.FillEllipse(Brushes.White,x+r/4,y+5,r/4,4);
     }
    }
   }
   Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.DrawImageUnscaled(paper,0,0);g.ScaleTransform(z,z);
   if(bar.stars)for(int j=1;j<=85;j++){
    int x=(j*311+frame/(1+j%4))%W,y=(j*137)%H;
    g.FillRectangle(Brushes.White,x,y,j%4==0?2:1,1);
   }
   for(int i=0;i<items.Count;i++){
    var p=pos[i];int x=p.X,y=p.Y;
    if(i==pick){using(var br=new SolidBrush(Color.FromArgb(130,C(dark))))g.FillRectangle(br,x,y,96,74);g.DrawRectangle(Pens.White,x,y,95,73);}
    if(art.ContainsKey(i))g.DrawImage(art[i],x+31,y+4,32,32);
    else{var state=g.Save();g.TranslateTransform(x+31,y+4);g.ScaleTransform(1.5f,1.5f);bar.IconArt(g,items[i].icon,0,0);g.Restore(state);}
    bar.LabelText(g,items[i].name,new Rectangle(x+1,y+40,95,32),12,true,0x132035,true);
    bar.LabelText(g,items[i].name,new Rectangle(x,y+39,95,32),12,true,0xffffff,true);
   }
   if(bar.widgets){
    int x=W-230;bar.Gradient(g,new Rectangle(x,20,210,110),0xe2e4ec,0xb6b8bd);bar.Frame(g,new Rectangle(x,20,210,110),false);
    bar.Gradient(g,new Rectangle(x+4,24,202,23),dark,accent);
    bar.LabelText(g,styles[bar.skin]+"    /    Desk "+(bar.page+1),new Rectangle(x+10,23,195,23),12,true,0xffffff,false);
    bar.LabelText(g,DateTime.Now.ToString("HH:mm:ss"),new Rectangle(x+4,48,202,39),26,true,0x122336,true);
    bar.LabelText(g,DateTime.Today.ToString("ddd, d MMM")+"    "+meter,new Rectangle(x+4,86,202,30),12,false,0x112237,true);
   }
   if(bar.buddy){
    int limit=Math.Max(1,W-70),a=frame*3%(limit*2),x=10+Math.Min(a,limit*2-a),y=H-35;
    var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(3,3);
    string[] cat={" #    #"," ##  ##      #"," ######     ##"," #w##w#     #"," ##pp#######","  ##########","  ##########",frame%6<3?"  ##  #  ##":"   # ##   ##"};
    for(int j=0;j<cat.Length;j++)for(int k=0;k<cat[j].Length;k++){char c=cat[j][k];if(c!=' ')g.FillRectangle(c=='w'?Brushes.White:c=='p'?Brushes.Pink:Brushes.Black,k,j,1,1);}
    g.Restore(state);
   }
  }
  Point Logical(MouseEventArgs e){return new Point((int)(e.X/z),(int)(e.Y/z));}
  int At(Point p){return pos.FindLastIndex(a=>new Rectangle(a,new Size(96,74)).Contains(p));}
  protected override void OnMouseDown(MouseEventArgs e){
   down=Logical(e);pick=At(down);drag=false;
   if(pick>=0)offset=new Point(down.X-pos[pick].X,down.Y-pos[pick].Y);
   Invalidate();
  }
  protected override void OnMouseMove(MouseEventArgs e){
   if(e.Button!=MouseButtons.Left||pick<0)return;
   var p=Logical(e);if(!drag&&Math.Abs(down.X-p.X)+Math.Abs(down.Y-p.Y)<6)return;
   drag=true;pos[pick]=Clamp(new Point(p.X-offset.X,p.Y-offset.Y));Invalidate();
  }
  protected override void OnMouseDoubleClick(MouseEventArgs e){
   if(e.Button==MouseButtons.Left&&pick>=0)bar.Fire(items[pick]);
  }
  protected override void OnMouseUp(MouseEventArgs e){
   if(drag){bar.Store(LayoutName(),String.Join("\n",items.Select((it,i)=>it.name+"\t"+pos[i].X+"\t"+pos[i].Y)));drag=false;return;}
   if(e.Button!=MouseButtons.Right)return;
   var m=bar.Classic();
   if(pick>=0){var item=items[pick];m.Items.Add("Open "+item.name,null,(s,a)=>bar.Fire(item));}
   m.Items.Add("Desktop themes",null,(s,a)=>bar.StyleMenu(Cursor.Position));
   m.Items.Add("Sticky note",null,(s,a)=>bar.Editor(true));
   m.Items.Add("Switch layout",null,(s,a)=>{bar.page=1-bar.page;LayoutIcons();});
   m.Items.Add("Arrange icons",null,(s,a)=>{bar.Store(LayoutName(),"");LayoutIcons();});
   m.Items.Add("Refresh",null,(s,a)=>{bar.HideDesk();bar.ShowDesk(true);});
   m.Items.Add("Return to Windows desktop",null,(s,a)=>bar.HideDesk());
   bar.Pop(m,PointToScreen(e.Location));
  }
  protected override void OnKeyDown(KeyEventArgs e){
   if(e.KeyCode==Keys.Escape)bar.HideDesk();
   if(e.KeyCode==Keys.Enter&&pick>=0)bar.Fire(items[pick]);
  }
  protected override void Dispose(bool disposing){if(disposing){foreach(var image in art.Values)image.Dispose();art.Clear();tick.Dispose();if(paper!=null)paper.Dispose();}base.Dispose(disposing);}
 }
}
