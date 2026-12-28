using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;

partial class Retro : Form {
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w,int flag);
 [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int GetFrame(IntPtr w,int key,out RECT v,int len);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr w,int n);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w,int n);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr w,int n);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out RECT r);
 [DllImport("user32.dll")] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w,StringBuilder s,int n);
 [DllImport("user32.dll")] static extern int GetClassName(IntPtr w,StringBuilder s,int n);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w,int key,out int v,int len);
 delegate bool Visitor(IntPtr w,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visitor cb,IntPtr arg);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,int flags);
 struct RECT {public int l,t,r,b;}
 class Item {
  public string name,icon,path; public Action click; public IntPtr hwnd; public uint pid;
  public Item(string n,string i,Action a){name=n;icon=i;click=a;}
 }
 class Hit {public Rectangle box;public Item item;}
 List<Hit> hits=new List<Hit>();
 List<Item> pins=new List<Item>(),tasks=new List<Item>(),menu=new List<Item>();
 Timer timer=new Timer();
 ToolTip tip=new ToolTip();
 Retro owner,popup;
 bool crt=true,preview,large;
 float scale=1;
 int hover=-1,selected=-1;
 IntPtr active;
 DateTime reveal;
 string root=AppDomain.CurrentDomain.BaseDirectory;
 string prefs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CustomOS","display.ini");
 protected override bool ShowWithoutActivation {get{return owner==null;}}
 protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=128;if(owner==null)p.ExStyle|=0x08000000;return p;}}
 Retro(Retro parent,bool test){
  owner=parent;preview=test;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;StartPosition=FormStartPosition.Manual;
  TopMost=!test;Text="CustomOS";ApplyPointer();
  if(parent!=null){
   scale=parent.scale;crt=parent.crt;menu=parent.menu;
   Size=new Size(P(252),P(48+menu.Count*34));
   Location=new Point(parent.Left,parent.Top-Height);
   Deactivate+=delegate{Close();};return;
  }
  if(!test && File.Exists(prefs))try{var s=File.ReadAllText(prefs);large=s.Contains("large");crt=s.Contains("crt");}catch(IOException){}
  if(!test){ReadOptions();LoadStyle();}
  LoadPins();PositionBar();
  timer.Interval=100;timer.Tick+=delegate{if(!LiveTick())RefreshBar();};
  if(!test){Shown+=delegate{DesktopArrow(pixel);LoadNotes(Path.Combine(Path.GetDirectoryName(prefs),"reminders.tsv"));RefreshBar();timer.Start();};}
 }
 void LoadPins(){
  pins.Clear();
  LoadLaunchers();
  pins.Add(new Item("My Files","folder",()=>Files(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))));
  pins.Add(new Item("Web browser","web",()=>Run("https://www.google.com/")));
  pins.Add(new Item("Pixel Paint","paint",PaintBox));
  pins.Add(new Item("Terminal","term",Terminal));
  pins.Add(new Item("Notepad","note",()=>Editor(false)));
  pins.Add(new Item("Calculator","calc",Calculator));
  pins.Add(new Item("Control Panel","gear",ControlPanel));
  string dir=Path.Combine(root,"Pins");
  if(Directory.Exists(dir))foreach(string path in Directory.GetFiles(dir,"*.lnk").OrderBy(x=>x).Take(6)){
   string link=path;pins.Add(new Item(Path.GetFileNameWithoutExtension(link),"app",()=>Run(link)));
  }
  menu=new List<Item>(pins);
  menu.Insert(0,new Item("Desktop","app",()=>ShowDesk(true)));
  menu.Insert(1,new Item("CustomOS apps","calc",ToolsMenu));
  menu.Add(new Item("All applications","app",()=>Process.Start("explorer.exe","shell:AppsFolder")));
  menu.Add(new Item("Documents","folder",()=>Files(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))));
  menu.Add(new Item("Pictures","paint",()=>Files(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures))));
  menu.Add(new Item("Music","music",()=>Files(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic))));
  menu.Add(new Item("Pins folder","folder",()=>{Directory.CreateDirectory(dir);Run(dir);}));
  menu.Add(new Item("Galaxy wallpaper","web",RevealWallpaper));
  menu.Add(new Item("Show Windows bar (10s)","term",ShowNative));
  menu.Add(new Item("Exit CustomOS","exit",Close));
 }
 void Run(string file){Process.Start(new ProcessStartInfo(file){UseShellExecute=true});}
 void ShowNative(){reveal=DateTime.UtcNow.AddSeconds(10);Hide();}
 int P(int n){return (int)Math.Round(n*scale);}
 void PositionBar(){
  if(preview){Bounds=new Rectangle(0,770,1440,40);return;}
  Rectangle b=Screen.PrimaryScreen.Bounds;
  RECT r;int h=0;
  if(GetWindowRect(FindWindow("Shell_TrayWnd",null),out r)&&r.b==b.Bottom&&r.r-r.l>=b.Width-8)h=r.b-r.t;
  using(var g=CreateGraphics())scale=g.DpiX/96f;
  if(h>=P(32)&&h<=P(80))scale=h/40f;
  if(large)scale=Math.Max(scale,2f);
  scale=Math.Min(scale,Math.Min(b.Width/650f,b.Height/(menu.Count*34f+100)));
  Bounds=new Rectangle(b.Left,b.Bottom-P(40),b.Width,P(40));
 }
 DateTime nextList;
 Hit pressedHit;
 static bool Covers(Rectangle r,Rectangle b){
  return r.Left<=b.Left&&r.Top<=b.Top&&r.Right>=b.Right&&r.Bottom>=b.Bottom;
 }
 bool Fullscreen(IntPtr w,IntPtr tray){
  if(w==IntPtr.Zero||w==tray||w==Handle||IsIconic(w)||!IsWindowVisible(w))return false;
  var cls=new StringBuilder(128);GetClassName(w,cls,128);
  if(new[]{"WorkerW","Progman","Windows.UI.Core.CoreWindow","Shell_TrayWnd","Shell_SecondaryTrayWnd"}.Contains(cls.ToString()))return false;
  RECT r;
  if(GetFrame(w,9,out r,16)!=0&&!GetWindowRect(w,out r))return false;
  return Covers(Rectangle.FromLTRB(r.l,r.t,r.r,r.b),Screen.PrimaryScreen.Bounds);
 }
 void RefreshBar(){
  if(pressedHit!=null&&!Capture&&(Control.MouseButtons&MouseButtons.Left)==0)pressedHit=null;
  var now=DateTime.UtcNow;var tray=FindWindow("Shell_TrayWnd",null);
  var fg=GetForegroundWindow();
  if(now<reveal||Fullscreen(fg,tray)){
   DropPreview();Filter(false);
   if(toast!=null){seen.Remove((Reminder)toast.Tag);toast.Close();}
   pressedHit=null;if(Visible)Hide();return;
  }
  bool returning=!Visible;
  if(returning||now>=nextList){
   nextList=now.AddMilliseconds(700);
   if(pressedHit==null&&popup==null){
    PositionBar();CollectWindows();
   }
  }
  if(active!=fg){if(fg!=pendingFront)pendingTask=IntPtr.Zero;active=fg;Invalidate();}
  if(returning)Show();
  Filter(true);AlertTick(DateTime.Now);
  HoverWindow();
  if(popup!=null||pressedHit!=null)return;
  var top=GetAncestor(WindowFromPoint(new Point(Left+Width/2,Bottom-Height/2)),2);
  // Explorer may move its taskbar to the front *after* a game restores.
  if(RaiseBar(returning,top,tray))
   SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x0013);
 }
 static bool Same(Item a,Item b){
  return a.hwnd==b.hwnd&&a.pid==b.pid&&(a.hwnd!=IntPtr.Zero||a.name==b.name);
 }
 static List<Item> Stable(List<Item> old,List<Item> fresh){
  return fresh.OrderBy(i=>{int n=old.FindIndex(o=>Same(o,i));return n<0?int.MaxValue:n;}).ToList();
 }
 [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr w);
 [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr w);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr w,uint msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out UIntPtr result);
 static bool ValidTarget(IntPtr w,uint pid){
  uint current;return GetWindowThreadProcessId(w,out current)!=0&&current==pid&&IsWindowVisible(w);
 }
 bool BringBack(IntPtr w,uint pid){
  if(!ValidTarget(w,pid))return false;
  if(IsIconic(w)){
   // Let the window handle its native Restore command before requesting focus.
   UIntPtr result;
   SendMessageTimeout(w,0x112,new IntPtr(0xf120),IntPtr.Zero,0x23,250,out result);
   if(!ValidTarget(w,pid))return false;
   if(IsIconic(w)){
    // Custom frames may ignore SC_RESTORE. Never schedule a delayed focus retry.
    return requestRestore(w,9);
   }
  }
  if(!IsWindowEnabled(w)){
   IntPtr dialog=GetLastActivePopup(w);
   if(dialog==w||!ValidTarget(dialog,pid)||!IsWindowEnabled(dialog))return false;
   w=dialog;
  }
  return w==GetForegroundWindow()||focusWindow(w);
 }
 Func<IntPtr,bool> focusWindow=SetForegroundWindow;
 Func<IntPtr> foreground=GetForegroundWindow;
 bool MinimizeTask(IntPtr w,uint pid){
  if(!ValidTarget(w,pid)||!IsWindowEnabled(w))return false;
  if(IsIconic(w))return true;
  UIntPtr result;
  SendMessageTimeout(w,0x112,new IntPtr(0xf020),IntPtr.Zero,0x23,200,out result);
  if(!ValidTarget(w,pid))return false;
  return IsIconic(w)||ShowWindowAsync(w,6);
 }
 bool TaskActive(IntPtr w,uint pid){
  var front=foreground();
  if(front==w)return true;
  if(front==IntPtr.Zero||!ValidTarget(front,pid)||(GetWindowLong(front,-20)&0x40000)!=0)return false;
  return GetAncestor(front,3)==w&&GetLastActivePopup(w)==front;
 }
 IntPtr pendingTask,pendingFront;
 uint pendingPid;
 DateTime pendingUntil;
 bool ToggleTask(IntPtr w,uint pid){
  if(!ValidTarget(w,pid))return false;
  var front=foreground();
  bool repeat=front!=IntPtr.Zero&&front==pendingFront&&pendingTask==w&&pendingPid==pid&&DateTime.UtcNow<pendingUntil;
  pendingTask=IntPtr.Zero;
  bool minimized=IsIconic(w);
  if(!minimized&&(TaskActive(w,pid)||repeat)&&IsWindowEnabled(w)){
   if(!MinimizeTask(w,pid))return false;
   Cue("down");return true;
  }
  bool focused=BringBack(w,pid);
  if(front!=IntPtr.Zero&&front!=w&&foreground()==front&&ValidTarget(w,pid)&&IsWindowEnabled(w)&&(!focused||minimized)){
   pendingFront=front;pendingTask=w;pendingPid=pid;pendingUntil=DateTime.UtcNow.AddSeconds(4);
  }
  if(!focused)return false;
  Cue(minimized?"up":"tick");return true;
 }
 Func<IntPtr,int,bool> requestRestore=ShowWindowAsync;
 void MoreTasks(){
  var m=Classic();
  foreach(var task in tasks){
   var entry=task;
   m.Items.Add(task.name.Replace("&","&&"),null,(s,e)=>Fire(entry));
  }
  m.Closed+=(s,e)=>BeginInvoke(new Action(m.Dispose));
  m.Show(this,new Point(Width-P(270),0),ToolStripDropDownDirection.AboveLeft);
 }
 void CollectWindows(){
  var list=new List<Item>();
  EnumWindows(delegate(IntPtr w,IntPtr unused){
   int style=GetWindowLong(w,-20);
   if(!IsWindowVisible(w)||(style&0x08000000)!=0)return true;
   if((style&0x40000)==0&&((style&128)!=0||GetWindow(w,4)!=IntPtr.Zero))return true;
   int cloak;if(DwmGetWindowAttribute(w,14,out cloak,4)==0&&cloak!=0)return true;
   var s=new StringBuilder(260);if(GetWindowText(w,s,260)==0||s.ToString()=="Program Manager")return true;
   uint pid;GetWindowThreadProcessId(w,out pid);if(pid==0)return true;
   var item=new Item(s.ToString(),"",delegate{
    // Never hand the desktop back to Explorer as a side effect of a task click.
    if(!ToggleTask(w,pid)){
     nextList=DateTime.MinValue;
     if(!preview&&Visible&&Bounds.Contains(Cursor.Position))
      tip.Show(pendingTask==w?"Click again to minimize.":"Windows declined the switch.",this,PointToClient(Cursor.Position).X,-30,2300);
    }
   });item.hwnd=w;item.pid=pid;list.Add(item);return true;
  },IntPtr.Zero);
  tasks=Stable(tasks,list);Invalidate();
 }
 void OpenMenu(){
  if(popup!=null){popup.Close();return;}
  LoadPins();PositionBar();popup=new Retro(this,preview);
  popup.FormClosed+=delegate{popup=null;Invalidate();};
  if(!preview){popup.Show(this);SetForegroundWindow(popup.Handle);popup.Activate();}
  Invalidate();
 }
 void Toggle(bool resize){
  if(resize)large=!large;else crt=!crt;
  PositionBar();Invalidate();
  if(!preview)SaveOptions();
 }
 void Fire(Item i){
  if(owner!=null)Close();
  try{
   if(i.hwnd==IntPtr.Zero&&i.name!="Retro sounds")Cue(i.name=="Start"?"menu":"tick");
   i.click();
  }catch(Exception e){MessageBox.Show(e.Message,"CustomOS");}
 }
 protected override void OnKeyDown(KeyEventArgs e){
  if(owner==null)return;
  if(e.KeyCode==Keys.Escape)Close();
  if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){selected=(selected<0?(e.KeyCode==Keys.Up?menu.Count-1:0):(selected+(e.KeyCode==Keys.Down?1:-1)+menu.Count)%menu.Count);hover=-1;Invalidate();}
  if(e.KeyCode==Keys.Enter&&selected>=0)Fire(menu[selected]);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  int i=hits.FindIndex(h=>h.box.Contains(e.Location));
  if(i==hover)return;hover=i;selected=-1;Invalidate();
  if(owner==null)tip.SetToolTip(this,i<0||hits[i].item.hwnd!=IntPtr.Zero?"":hits[i].item.name);
 }
 protected override void OnMouseLeave(EventArgs e){DropPreview();hover=-1;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  DropPreview();
  pressedHit=hits.FirstOrDefault(h=>h.box.Contains(e.Location));
  if(e.Button!=MouseButtons.Left||pressedHit==null||pressedHit.item.hwnd!=pendingTask)pendingTask=IntPtr.Zero;
  if(mixer!=null&&(pressedHit==null||pressedHit.item.name!="Volume mixer"))mixer.Close();
  if(calendar!=null&&(e.Button!=MouseButtons.Left||pressedHit==null||(pressedHit.item.name!="Calendar"&&pressedHit.item.name!="Reminders")))calendar.Close();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  var down=pressedHit;pressedHit=null;
  var hit=hits.FirstOrDefault(h=>h.box.Contains(e.Location));
  if(e.Button==MouseButtons.Right&&owner==null){
   if(hit==null&&down==null){BarMenu(e.Location);return;}
   if(hit==null||down==null||down.box!=hit.box||!Same(down.item,hit.item))return;
   if(hit.item.hwnd!=IntPtr.Zero)TaskMenu(hit.item,e.Location);
   else if(hit.item.path!=null)UnpinMenu(hit.item);
   else if(hit.item.name=="Volume mixer")OpenMixer();
   else BarMenu(e.Location);
   return;
  }
  if(hit!=null&&down!=null&&e.Button==MouseButtons.Left){
   if(down.box==hit.box&&Same(down.item,hit.item))Fire(hit.item);
   else if(down.box!=hit.box)MoveTask(down.item,hit.item);
  }
 }
 protected override void Dispose(bool disposing){if(disposing){DropPreview();foreach(var icon in logos.Values)icon.Dispose();logos.Clear();if(reticle!=null)reticle.Dispose();if(lines!=null)lines.Dispose();timer.Dispose();tip.Dispose();}base.Dispose(disposing);}

 static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
 void Gradient(Graphics g,Rectangle rect,int a,int b){
  using(var brush=new LinearGradientBrush(rect,C(a),C(b),90f))g.FillRectangle(brush,rect);
 }
 void Frame(Graphics g,Rectangle r,bool down){
  int x=r.X,y=r.Y,w=r.Width-1,h=r.Height-1;
  for(int n=0;n<2;n++){
   Pen a=n==0?Pens.White:Pens.Gainsboro,b=n==0?Pens.Black:Pens.DimGray;
   g.DrawLines(down?b:a,new[]{new Point(x,y+h),new Point(x,y),new Point(x+w,y)});
   g.DrawLines(down?a:b,new[]{new Point(x+w,y),new Point(x+w,y+h),new Point(x,y+h)});
   x++;y++;w-=2;h-=2;
  }
 }
 void LabelText(Graphics g,string text,Rectangle rect,int size,bool bold,int color,bool center){
  using(var font=new Font("Tahoma",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(C(color)))
  using(var f=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   g.DrawString(text,font,brush,rect,f);
 }
 void IconArt(Graphics g,string id,int x,int y){
  var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(2,2);
  Action<int,int,int,int,int> box=(a,b,w,h,c)=>{using(var br=new SolidBrush(C(c)))g.FillRectangle(br,a,b,w,h);};
  const int k=0x211c37,wht=0xfffaff,blue=0x3677d9,sky=0x86e7fc,pink=0xf9559e,yellow=0xffcf4b;
  switch(id){
   case "sticky":box(1,1,9,9,k);box(2,2,7,7,yellow);box(3,4,5,1,0xca8840);box(3,6,3,1,0xca8840);box(7,7,2,2,wht);box(5,0,2,3,pink);break;
   case "bin":box(2,2,7,9,k);box(3,3,5,7,wht);box(1,1,9,2,sky);box(4,0,3,1,k);box(4,4,1,5,blue);box(6,4,1,5,blue);break;
   case "meter":box(0,1,11,9,k);box(1,2,9,1,sky);box(2,6,1,3,0x64ff89);box(4,4,1,5,0x64ff89);box(6,5,1,4,yellow);box(8,7,1,2,pink);break;
   case "stars":box(0,1,11,9,k);box(1,2,9,7,0x532298);box(4,2,1,6,wht);box(2,4,5,1,wht);box(7,6,2,1,pink);box(8,3,1,1,yellow);break;
   case "history":box(2,0,7,11,k);box(0,2,11,7,k);box(2,1,7,9,wht);box(1,2,9,7,wht);box(5,2,1,4,blue);box(5,5,3,1,pink);break;
   case "folder":box(0,2,5,8,k);box(0,3,11,7,k);box(1,3,3,1,yellow);box(1,4,9,5,yellow);box(1,4,9,1,wht);box(1,8,9,1,0xe68c23);break;
   case "web":case "gear":
    box(3,0,5,11,k);box(1,1,9,9,k);box(0,3,11,5,k);box(2,2,7,7,blue);box(3,1,5,9,blue);box(1,3,9,5,blue);
    if(id=="web"){box(1,5,9,1,sky);box(5,1,1,9,sky);box(2,2,2,2,wht);box(7,6,2,2,0x55eeac);}
    else{box(3,3,5,5,sky);box(4,4,3,3,k);}break;
   case "paint":
    box(1,2,9,7,k);box(0,4,11,3,k);box(3,1,5,9,k);box(2,3,7,5,wht);box(1,4,9,3,wht);box(3,2,5,7,wht);box(2,4,2,2,pink);box(5,3,2,2,yellow);box(4,6,2,2,blue);box(7,5,2,2,0x40b577);break;
   case "music":box(3,2,1,7,k);box(9,1,1,7,k);box(3,1,7,2,blue);box(0,8,4,2,blue);box(6,7,4,2,blue);break;
   case "exit":box(1,1,9,9,k);box(2,2,7,7,0xcd3158);for(int i=3;i<8;i++){box(i,i,1,1,wht);box(10-i,i,1,1,wht);}break;
   case "note":case "calc":box(1,0,9,11,k);box(2,1,7,9,wht);box(2,1,7,2,blue);for(int j=4;j<10;j+=2)box(3,j,5,1,k);
    if(id=="note")for(int j=0;j<6;j++)box(5+j,8-j,1,2,yellow);else{box(4,4,1,6,wht);box(6,4,1,6,wht);box(7,8,1,1,pink);}break;
   default:box(1,0,9,8,k);box(2,1,7,6,id=="term"?pink:sky);box(3,2,5,4,k);box(4,4,2,1,wht);box(0,8,11,3,k);box(1,9,9,1,0xb4aaca);box(8,9,1,1,pink);break;
  }
  g.Restore(state);
 }
 bool HitBox(Rectangle r,Item i){
  hits.Add(new Hit{box=new Rectangle(P(r.X),P(r.Y),P(r.Width),P(r.Height)),item=i});
  return hover==hits.Count-1;
 }
 void Button(Graphics g,Rectangle r,Item item,string caption,bool pressed){
  bool hot=HitBox(r,item);
  Gradient(g,r,hot?0xffffff:pressed?0xa4b4c6:0xeeeeee,hot?0x9acaee:pressed?0xd4eaff:0x939393);
  Frame(g,r,pressed);
  LabelText(g,caption,r,11,true,caption=="Off"?0x881230:0x141420,true);
 }
 protected override void OnPaint(PaintEventArgs e){Render(e.Graphics);}
 void Render(Graphics g){
  hits.Clear();g.ScaleTransform(scale,scale);
  int width=(int)Math.Ceiling(Width/scale),height=(int)Math.Ceiling(Height/scale);
  Rectangle area=new Rectangle(0,0,width,height);
  if(owner!=null){
   using(var fill=new SolidBrush(C(0xc9c9c9)))g.FillRectangle(fill,area);Frame(g,area,false);
   Gradient(g,new Rectangle(3,3,27,height-6),light,dark);
   var s=g.Save();g.TranslateTransform(3,height-9);g.RotateTransform(-90);
   LabelText(g,"CustomOS  2001",new Rectangle(0,0,200,26),14,true,0xffffff,false);g.Restore(s);
   LabelText(g,preview?"Guest":Environment.UserName,new Rectangle(39,3,203,36),13,true,0x111111,false);
   for(int i=0;i<menu.Count;i++){
    int y=40+i*34;var r=new Rectangle(32,y,216,34);
    if(i==menu.Count-7||i==menu.Count-4||i==menu.Count-2){g.DrawLine(Pens.Gray,33,y,247,y);g.DrawLine(Pens.White,33,y+1,247,y+1);}
    bool on=HitBox(r,menu[i])||selected==i;
    if(on)Gradient(g,r,accent,dark);
    IconArt(g,menu[i].icon,38,y+6);LabelText(g,menu[i].name,new Rectangle(71,y,174,34),13,false,on?0xffffff:0x161616,false);
   }
  }else{
   Gradient(g,area,0xdedede,0x707070);g.DrawLine(Pens.White,0,1,width,1);
   var start=new Rectangle(3,4,83,32);
   bool hot=HitBox(start,new Item("Start","",OpenMenu));
   Gradient(g,start,hot?light:accent,dark);Frame(g,start,popup!=null);
   IconArt(g,"app",10,9);LabelText(g,"Start",new Rectangle(34,4,48,31),15,true,0xffffff,true);
   Button(g,new Rectangle(90,5,45,30),new Item("Desktop","",()=>ShowDesk(true)),"Desk",desk!=null);
   int x=139,end=width-324;
   foreach(var i in pins){
    if(x+36>end-78)break;
    var rr=new Rectangle(x,4,34,32);if(HitBox(rr,i)){Gradient(g,rr,0xffffff,0x9fb6da);Frame(g,rr,false);}
    if(i.path!=null&&logos.ContainsKey(i.path))g.DrawImage(logos[i.path],x+6,9,22,22);
    else IconArt(g,i.icon,x+6,9);x+=36;
   }
   g.DrawLine(Pens.DimGray,x,6,x,34);g.DrawLine(Pens.White,x+1,6,x+1,34);x+=6;
   bool overflow=tasks.Count>(end-x)/65;
   if(overflow){end-=40;Button(g,new Rectangle(end,5,37,30),new Item("All windows","",MoreTasks),">>",false);}
   int count=Math.Min(tasks.Count,Math.Max(0,(end-x)/65));
   if(count>0){
    int step=Math.Min(162,(end-x)/count);
    foreach(var task in tasks.Take(count)){Button(g,new Rectangle(x,5,step-3,30),task,task.name,task.hwnd==active);x+=step;}
   }
   x=width-229;Frame(g,new Rectangle(x-92,4,318,32),true);
   int pending=notes.Count(n=>n.Due<=DateTime.Now);
   var bell=new Rectangle(x-88,7,44,26);
   Button(g,bell,new Item("Reminders","",ToggleCalendar),"",calendar!=null);
   int bx=bell.Left+(pending>0?5:13);
   g.FillRectangle(Brushes.MidnightBlue,bx+7,11,4,3);
   g.FillRectangle(Brushes.MidnightBlue,bx+4,14,10,2);
   g.FillRectangle(Brushes.MidnightBlue,bx+2,16,14,8);
   g.FillRectangle(Brushes.Gold,bx+4,16,10,8);
   g.FillRectangle(Brushes.MidnightBlue,bx,24,18,2);
   g.FillRectangle(Brushes.MidnightBlue,bx+7,26,4,2);
   if(pending>0)LabelText(g,pending>9?"9+":pending.ToString(),new Rectangle(bell.X+23,7,19,26),11,true,0xa00024,true);
   Button(g,new Rectangle(x-42,7,44,26),new Item("Volume mixer","",OpenMixer),"VOL",mixer!=null&&!mixer.IsDisposed);
   Button(g,new Rectangle(x+4,7,32,26),new Item("Large controls","",()=>Toggle(true)),"2x",large);
   Button(g,new Rectangle(x+38,7,42,26),new Item("Scanlines","",()=>Toggle(false)),crt?"• CRT":"CRT",crt);
   Button(g,new Rectangle(x+82,7,42,26),new Item("Retro sounds","",ToggleSounds),"SND",sounds);
   var clock=new Rectangle(x+125,6,63,28);
   if(HitBox(clock,new Item("Calendar","",ToggleCalendar))||calendar!=null){
    Gradient(g,clock,0xeeeeee,0xadc2db);Frame(g,clock,calendar!=null);
   }
   LabelText(g,preview?"11:20 PM":DateTime.Now.ToString("h:mm tt",System.Globalization.CultureInfo.InvariantCulture),clock,11,false,0x111111,true);
   Button(g,new Rectangle(x+189,7,33,26),new Item("Exit CustomOS","",Close),"Off",false);
  }
 }
 [STAThread] static void Main(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();
  if(args.Contains("--preview")){
   using(var bar=new Retro(null,true))
   using(var bg=Image.FromFile(Path.Combine(bar.root,"Galaxy.png")))
   using(var bmp=new Bitmap(1440,810))
   using(var g=Graphics.FromImage(bmp)){
    g.DrawImage(bg,0,0,1440,810);bar.OpenMenu();
    var m=bar.popup;var state=g.Save();g.TranslateTransform(0,m.Top);m.Render(g);g.Restore(state);
    g.TranslateTransform(0,770);bar.Render(g);
    bmp.Save("Preview.png",System.Drawing.Imaging.ImageFormat.Png);
    if(m.hits.Count!=bar.menu.Count||bar.hits.Count<12)throw new Exception("Hit test failed");
    m.Dispose();bar.popup=null;
    bar.Fire(bar.hits.First(h=>h.item.name=="Scanlines").item);
    if(bar.crt)throw new Exception("CRT toggle failed");
    bar.Fire(bar.hits.First(h=>h.item.name=="Large controls").item);
    if(!bar.large)throw new Exception("Size toggle failed");
    bar.OpenMenu();m=bar.popup;
    m.OnKeyDown(new KeyEventArgs(Keys.Down));
    if(m.selected!=0)throw new Exception("Navigation failed");
    m.Dispose();
    bar.CollectWindows();bar.CheckBehavior();
    using(var live=new Retro(null,false)){
     if(live.Height<1||live.Bottom!=Screen.PrimaryScreen.Bounds.Bottom)throw new Exception("Bar position failed");
    }
   }return;
  }
  RunBar(args);
 }
}

