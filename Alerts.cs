using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text;
using System.Globalization;

partial class Retro {
 class Lines:Form {
  readonly bool aim;
  public Lines(Rectangle area,bool mark=false){
   aim=mark;
   FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
   StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;
   BackColor=Color.Magenta;TransparencyKey=BackColor;Opacity=aim?.94:.105;
   Text=aim?"CustomOS Crosshair":"CustomOS CRT";Bounds=area;
  }
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
  protected override void WndProc(ref Message m){
   if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
   if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
   base.WndProc(ref m);
  }
  protected override void OnPaint(PaintEventArgs e){
   if(aim){
    int x=Width/2,y=Height/2;
    foreach(int sign in new[]{-1,1}){
     int a=sign<0?-5:2;
     e.Graphics.FillRectangle(Brushes.Black,x+a-1,y-1,6,3);
     e.Graphics.FillRectangle(Brushes.Black,x-1,y+a-1,3,6);
     e.Graphics.FillRectangle(Brushes.Cyan,x+a,y,4,1);
     e.Graphics.FillRectangle(Brushes.Cyan,x,y+a,1,4);
    }
    return;
   }
   int step=Height>=1800?4:3;
   for(int y=0;y<Height;y+=step)e.Graphics.DrawLine(Pens.Black,0,y,Width,y);
  }
 }
 Lines lines,reticle;
 bool crosshair;
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr CopyImage(IntPtr h,uint type,int width,int height,uint flags);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetSystemCursor(IntPtr h,uint id);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr LoadCursor(IntPtr h,IntPtr id);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool DestroyCursor(IntPtr h);
 void Filter(bool active){
  if(preview)return;
  var area=Screen.PrimaryScreen.Bounds;
  int size=15;
  var target=new Rectangle(area.Left+(area.Width-size+1)/2,area.Top+(area.Height-size+1)/2,size,size);
  if(reticle!=null&&(!crosshair||reticle.Bounds!=target)){reticle.Dispose();reticle=null;}
  if(active&&crosshair&&reticle==null){reticle=new Lines(target,true);reticle.Show();}
  if(!active||!crt){
   if(lines!=null){lines.Dispose();lines=null;}
   return;
  }
  if(lines!=null&&lines.Bounds==area)return;
  if(lines!=null)lines.Dispose();
  lines=new Lines(area){Opacity=intensity};lines.Show();
 }
 class Reminder {
  public DateTime At,Later;public int Every;public string Title;
  public DateTime Due {get{return Later>At?Later:At;}}
  public override string ToString(){
   return (Due<=DateTime.Now?"! ":"")+Due.ToString("dd MMM  HH:mm",CultureInfo.InvariantCulture)
    +(Every==1?"  daily":Every==7?"  weekly":"")+"   "+Title;
  }
  public Reminder Repeat(DateTime now){
   if(Every==0)return null;
   var d=At.AddDays(Math.Max(0,(now.Date-At.Date).Days/Every)*Every);
   if(d<=now||d==At)d=d.AddDays(Every);
   return new Reminder{At=d,Every=Every,Title=Title};
  }
 }
 List<Reminder> notes=new List<Reminder>();
 string notePath,loadError;
 void LoadNotes(string path){
  notePath=path;
  var items=new List<Reminder>();
  try{
   if(File.Exists(path))foreach(var line in File.ReadAllLines(path)){
    var p=line.Split('\t');
    var item=new Reminder{At=new DateTime(long.Parse(p[0])),Later=new DateTime(long.Parse(p[1])),
     Every=int.Parse(p[2]),Title=Encoding.UTF8.GetString(Convert.FromBase64String(p[3]))};
    if(item.Every!=0&&item.Every!=1&&item.Every!=7)throw new FormatException();
    items.Add(item);
   }
   notes=items;loadError=null;
  }catch(Exception){loadError="Cannot read reminders. Existing file preserved.";}
 }
 void UpdateNote(Reminder old,Reminder item){
  if(loadError!=null)throw new IOException(loadError);
  var copy=new List<Reminder>(notes);
  if(old!=null&&!copy.Remove(old))throw new InvalidOperationException("Reminder already updated.");
  if(item!=null)copy.Add(item);
  if(notePath==null)throw new IOException("Storage unavailable.");
  Directory.CreateDirectory(Path.GetDirectoryName(notePath));
  var tmp=notePath+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllLines(tmp,copy.Select(n=>n.At.Ticks+"\t"+n.Later.Ticks+"\t"+n.Every+"\t"+Convert.ToBase64String(Encoding.UTF8.GetBytes(n.Title))));
   if(File.Exists(notePath))File.Replace(tmp,notePath,null);else File.Move(tmp,notePath);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
  notes=copy;
  if(old!=null)seen.Remove(old);
  if(toast!=null&&toast.Tag==old)toast.Close();
  Invalidate();
 }
 void Respond(Reminder n,bool snooze,DateTime now){
  UpdateNote(n,snooze?new Reminder{At=n.At,Later=now.AddMinutes(10),Every=n.Every,Title=n.Title}:n.Repeat(now));
 }
 class Notice:Form{
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
 }
 Form toast;
 HashSet<Reminder> seen=new HashSet<Reminder>();
 DateTime nextAlert,expires;
 void AlertTick(DateTime now){
  if(toast!=null){
   if(now>=expires)toast.Close();
   return;
  }
  if(now<nextAlert||calendar!=null||popup!=null||mixer!=null||ready!=null)return;
  nextAlert=now.AddSeconds(1);
  var due=notes.Where(n=>n.Due<=now&&!seen.Contains(n)).OrderBy(n=>n.Due).FirstOrDefault();
  if(due==null)return;
  var f=new Notice{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,TopMost=!preview,
   StartPosition=FormStartPosition.Manual,BackColor=C(0xd4d0c8),AutoScaleMode=AutoScaleMode.None,
   ClientSize=new Size(342,144),Font=new Font("Tahoma",9),Text="CustomOS reminder",Tag=due};
  f.Paint+=(s,e)=>Frame(e.Graphics,f.ClientRectangle,false);
  var title=Caption(f,"  Reminder    "+due.Due.ToString("ddd d MMM   HH:mm"),4,4,334,28);
  title.BackColor=C(dark);title.ForeColor=Color.White;title.Font=new Font("Tahoma",10,FontStyle.Bold);
  Caption(f,due.Title,12,35,316,61).Font=new Font("Tahoma",11,FontStyle.Bold);
  Key(f,"Snooze 10 min",10,105,124,()=>Respond(due,true,DateTime.Now));
  Key(f,"Dismiss",140,105,92,()=>Respond(due,false,DateTime.Now));
  Key(f,"Hide",238,105,92,f.Close);
  f.FormClosed+=delegate{toast=null;Invalidate();};
  float z=Math.Min(scale,(Width-12f)/342);
  if(z!=1){f.Scale(new SizeF(z,z));f.Font=new Font("Tahoma",9*z);}
  f.Location=new Point(Right-f.Width-4,Top-f.Height-4);
  toast=f;expires=now.AddSeconds(20);seen.Add(due);LogNotice(due.Title);f.Show(this);Cue("menu");Invalidate();
 }
}

