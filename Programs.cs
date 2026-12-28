using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
partial class Retro {
 [StructLayout(LayoutKind.Sequential)]struct MemoryInfo{
  public uint length,percent;public ulong total,available,page,freePage,virt,freeVirt,extra;
 }
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref MemoryInfo m);
 static string Ram(){
  var m=new MemoryInfo();m.length=(uint)Marshal.SizeOf(m);
  return GlobalMemoryStatusEx(ref m)?"RAM "+m.percent+"%":"";
 }
 Form stickyWindow;
 void Editor(bool sticky){
  if(sticky&&stickyWindow!=null&&!stickyWindow.IsDisposed){stickyWindow.WindowState=FormWindowState.Normal;stickyWindow.Activate();return;}
  var f=Window(sticky?"Sticky note":"Notepad",sticky?330:620,sticky?302:435);
  string path=null;
  var area=new TextBox{Multiline=true,AcceptsTab=true,ScrollBars=ScrollBars.Vertical,Font=new Font(sticky?"Tahoma":"Consolas",12),
   Bounds=new Rectangle(10,sticky?44:80,f.Width-20,f.Height-(sticky?88:120)),BackColor=sticky?C(0xfff1a3):Color.White,MaxLength=8000000};
  var status=Caption(f,sticky?"Saved on this PC":"Untitled",12,f.Height-36,f.Width-24,28);
  f.Controls.Add(area);
  if(sticky){
   stickyWindow=f;
   area.Text=ReadData("note.txt");
   area.TextChanged+=delegate{try{Store("note.txt",area.Text);status.Text="Saved on this PC";}catch(Exception e){status.Text=e.Message;}};
   Key(f,"Pin",f.Width-79,f.Height-36,66,()=>{f.TopMost=!f.TopMost;status.Text=f.TopMost?"Always on top":"Saved on this PC";});
   f.Controls[f.Controls.Count-1].BringToFront();
  }else{
   bool edited=false;
   area.TextChanged+=delegate{edited=true;status.Text="Unsaved   "+(path??"Untitled");};
   Func<bool> save=()=>{
    using(var d=new SaveFileDialog{Filter="Text files|*.txt|All files|*.*",FileName=path??"Note.txt",OverwritePrompt=true}){
     if(d.ShowDialog(f)!=DialogResult.OK)return false;
     File.WriteAllText(d.FileName,area.Text,new UTF8Encoding(false));path=d.FileName;edited=false;status.Text=path;return true;
    }
   };
   Func<bool> leave=()=>{
    if(!edited)return true;
    var answer=MessageBox.Show(f,"Save your changes?","Notepad",MessageBoxButtons.YesNoCancel);
    if(answer==DialogResult.No)return true;
    if(answer!=DialogResult.Yes)return false;
    try{return save();}catch(Exception ex){MessageBox.Show(ex.Message);return false;}
   };
   Key(f,"Open",10,43,78,()=>{
    if(!leave())return;
    using(var d=new OpenFileDialog{Filter="Text files|*.txt;*.md;*.log;*.cs;*.json|All files|*.*"}){
     if(d.ShowDialog(f)!=DialogResult.OK)return;
     if(new FileInfo(d.FileName).Length>7000000)throw new IOException("Choose a text file smaller than 7 MB.");
     area.Text=File.ReadAllText(d.FileName);path=d.FileName;edited=false;status.Text=path;
    }
   });
   Key(f,"Save as",94,43,84,()=>save());
   Key(f,"Font",184,43,72,()=>{using(var d=new FontDialog{Font=area.Font})if(d.ShowDialog(f)==DialogResult.OK)area.Font=d.Font;});
   var wrap=new CheckBox{Bounds=new Rectangle(275,45,140,26),Text="Word wrap",Checked=true};
   wrap.CheckedChanged+=delegate{area.WordWrap=wrap.Checked;};f.Controls.Add(wrap);
   f.FormClosing+=(s,e)=>{if(!leave())e.Cancel=true;};
  }
  WatchDocument(f);Present(f);area.Focus();
 }
 class Sketch:Control{
  public Bitmap pixels=new Bitmap(32,32);
  public Color ink=Color.Black;
  public bool dirty;
  public Sketch(){DoubleBuffered=true;using(var g=Graphics.FromImage(pixels))g.Clear(Color.White);}
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
   e.Graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
   e.Graphics.DrawImage(pixels,ClientRectangle);
   using(var p=new Pen(Color.FromArgb(32,Color.Black)))for(int i=1;i<32;i++){
    e.Graphics.DrawLine(p,i*Width/32,0,i*Width/32,Height);e.Graphics.DrawLine(p,0,i*Height/32,Width,i*Height/32);
   }
  }
  Point last;
  public void Dot(Point p,bool erase){
   pixels.SetPixel(p.X,p.Y,erase?Color.White:ink);dirty=true;Invalidate();
  }
  void Stroke(MouseEventArgs e,bool start){
   if(!ClientRectangle.Contains(e.Location)||e.Button==MouseButtons.None)return;
   var p=new Point(e.X*32/Width,e.Y*32/Height);if(start)last=p;
   int n=Math.Max(1,Math.Max(Math.Abs(p.X-last.X),Math.Abs(p.Y-last.Y)));
   for(int k=1;k<=n;k++)Dot(new Point(last.X+(p.X-last.X)*k/n,last.Y+(p.Y-last.Y)*k/n),e.Button==MouseButtons.Right);
   last=p;
  }
  protected override void OnMouseDown(MouseEventArgs e){Stroke(e,true);}
  protected override void OnMouseMove(MouseEventArgs e){if(Capture)Stroke(e,false);}
  protected override void Dispose(bool disposing){if(disposing)pixels.Dispose();base.Dispose(disposing);}
 }
 void PaintBox(){
  var f=Window("Pixel Paint   /   32 x 32",518,468);
  var pad=new Sketch{Bounds=new Rectangle(12,48,384,384)};f.Controls.Add(pad);
  int i=0;
  foreach(int rgb in new[]{0x101225,0xffffff,0xfc6060,0xffac20,0xffed52,0x6fd170,0x18b6af,0x3e7dff,0xa84bff,0xff83be,0x925b3a,0x969da8}){
   var c=C(rgb);var b=Key(f,"",408+i%2*47,48+i/2*34,44,()=>pad.ink=c);b.BackColor=c;i++;
  }
  Key(f,"Color...",408,264,91,()=>{using(var d=new ColorDialog{Color=pad.ink})if(d.ShowDialog(f)==DialogResult.OK)pad.ink=d.Color;});
  Key(f,"Save PNG",408,303,91,()=>{using(var d=new SaveFileDialog{Filter="PNG image|*.png",FileName="Pixels.png"})if(d.ShowDialog(f)==DialogResult.OK){pad.pixels.Save(d.FileName,ImageFormat.Png);pad.dirty=false;}});
  Caption(f,"Left click to draw    /    Right click to erase",12,435,460,24);
  f.FormClosing+=(s,e)=>{if(pad.dirty&&MessageBox.Show(f,"Discard your unsaved drawing?","Pixel Paint",MessageBoxButtons.YesNo)!=DialogResult.Yes)e.Cancel=true;};
  WatchDocument(f);Present(f);
 }
 [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern int mciSendString(string command,StringBuilder reply,int size,IntPtr callback);
 void Player(){
  var f=Window("CustomOS   /   Stereo",458,235);
  string id="local"+Guid.NewGuid().ToString("N");bool loaded=false;
  var title=Caption(f,"   OPEN A LOCAL AUDIO FILE",13,48,431,46);
  title.BackColor=C(0x0b191f);title.ForeColor=C(0x75ffd0);title.Font=new Font("Consolas",11,FontStyle.Bold);
  var seek=new TrackBar{Bounds=new Rectangle(10,100,434,40),Minimum=0,Maximum=1000,TickFrequency=50};f.Controls.Add(seek);
  var info=Caption(f,"Ready",16,184,425,35);
  Func<string,string> send=cmd=>{
   var sb=new StringBuilder(128);
   int err=mciSendString(cmd,sb,128,IntPtr.Zero);
   if(err!=0){info.Text="Playback unavailable ("+err+"). Try a PCM WAV or MP3.";return "";}return sb.ToString();
  };
  Action close=()=>{if(loaded)send("close "+id);loaded=false;};
  Key(f,"Open",12,148,94,()=>{
   using(var d=new OpenFileDialog{Filter="Audio|*.mp3;*.wav;*.wma"}){
    if(d.ShowDialog(f)!=DialogResult.OK)return;close();
    if(mciSendString("open \""+d.FileName+"\" alias "+id,null,0,IntPtr.Zero)!=0){info.Text="Cannot open this file.";return;}
    loaded=true;title.Text="  "+Path.GetFileName(d.FileName);send("set "+id+" time format milliseconds");send("play "+id);
   }
  });
  Key(f,"Play",113,148,98,()=>{if(loaded)send("play "+id);});
  Key(f,"Pause",218,148,98,()=>{if(loaded)send("pause "+id);});
  Key(f,"Stop",323,148,119,()=>{if(loaded){send("stop "+id);send("seek "+id+" to start");}});
  int length=0;
  seek.Scroll+=delegate{if(loaded){send("seek "+id+" to "+((long)length*seek.Value/1000));send("play "+id);}};
  var timer=new Timer{Interval=300};
  timer.Tick+=delegate{
   if(!loaded)return;
   int pos;
   if(!int.TryParse(send("status "+id+" length"),out length)||length==0||!int.TryParse(send("status "+id+" position"),out pos))return;
   if(!seek.Capture)seek.Value=(int)Math.Min(1000,(long)pos*1000/length);
   info.Text=send("status "+id+" mode")+"      "+TimeSpan.FromMilliseconds(pos).ToString(@"mm\:ss")+" / "+TimeSpan.FromMilliseconds(length).ToString(@"mm\:ss");
  };
  f.Disposed+=delegate{timer.Dispose();close();};timer.Start();Present(f);
 }
 void Terminal(){Process.Start(new ProcessStartInfo("cmd.exe","/d /k \"color 0a & title CustomOS Terminal\""){UseShellExecute=true,WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)});}
 void Monitor(){
  var f=Window("Task manager   /   Memory",530,465);
  var label=Caption(f,"",14,44,500,30);
  var table=new ListView{View=View.Details,FullRowSelect=true,Bounds=new Rectangle(12,81,506,325)};
  table.Columns.Add("Application",255);table.Columns.Add("PID",80);table.Columns.Add("RAM (MB)",130);f.Controls.Add(table);
  Action update=()=>{
   var entries=new List<Tuple<string,int,long>>();
   foreach(var proc in Process.GetProcesses())using(proc)try{entries.Add(Tuple.Create(proc.ProcessName,proc.Id,proc.WorkingSet64));}catch(Exception){}
   int y=table.Items.Count==0||table.TopItem==null?0:table.TopItem.Index;
   table.BeginUpdate();table.Items.Clear();
   foreach(var p in entries.OrderByDescending(x=>x.Item3))table.Items.Add(new ListViewItem(new[]{p.Item1,p.Item2.ToString(),(p.Item3/1048576).ToString()}));
   if(table.Items.Count>y)table.TopItem=table.Items[y];table.EndUpdate();
   label.Text=Ram()+"    /    "+entries.Count+" processes    /    "+Environment.ProcessorCount+" logical CPUs";
  };
  Key(f,"Windows Task Manager",12,422,210,()=>Run("taskmgr.exe"));
  var t=new Timer{Interval=3000};t.Tick+=delegate{update();};f.Disposed+=delegate{t.Dispose();};Present(f);update();t.Start();
 }
 void LogNotice(string text){
  if(preview||!string.Equals(notePath,Data("reminders.tsv"),StringComparison.OrdinalIgnoreCase))return;
  try{Store("history.txt",DateTime.Now.ToString("g")+"   "+text+"\n"+String.Join("\n",ReadData("history.txt").Split('\n').Take(99)));}catch(IOException){}
 }
 void History(){
  var f=Window("Reminder history",480,356);
  var area=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(12,48,456,255),Text=ReadData("history.txt").Replace("\n",Environment.NewLine)};
  f.Controls.Add(area);
  Key(f,"Clear history",12,315,140,()=>{if(MessageBox.Show(f,"Clear reminder history?","History",MessageBoxButtons.YesNo)==DialogResult.Yes){Store("history.txt","");area.Clear();}});
  Present(f);
 }
 void Saver(){
  var f=new Form{Text="Starfield",FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=Screen.PrimaryScreen.Bounds,BackColor=Color.Black,TopMost=true};
  var t=new Timer{Interval=40};int step=0;
  var surface=new Panel{Dock=DockStyle.Fill};f.Controls.Add(surface);
  surface.Paint+=(s,e)=>{
   for(int i=0;i<320;i++){
    double d=1.0/((i*149+8000-step%8000)%8000+140);
    int x=f.Width/2+(int)((i*317%2001-1000)*d*f.Width),y=f.Height/2+(int)((i*571%2001-1000)*d*f.Height);
    int size=Math.Max(1,(int)(13000*d));e.Graphics.FillRectangle(Brushes.White,x,y,size,size);
   }
  };
  t.Tick+=delegate{step+=32;surface.Invalidate();};surface.Click+=delegate{f.Close();};f.KeyDown+=delegate{f.Close();};f.Disposed+=delegate{t.Dispose();};f.Show();t.Start();
 }
}
