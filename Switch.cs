using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;
partial class Retro {
 readonly List<Form> docs=new List<Form>();
 void WatchDocument(Form f){docs.Add(f);f.FormClosed+=delegate{docs.Remove(f);};}
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(e.CloseReason==CloseReason.UserClosing)foreach(var f in docs.ToArray()){
   if(f.IsDisposed)continue;
   f.Close();if(!f.IsDisposed){e.Cancel=true;break;}
  }
  base.OnFormClosing(e);
 }
 readonly Dictionary<string,Bitmap> logos=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
 static string LaunchPath(uint pid){
  if(pid==System.Diagnostics.Process.GetCurrentProcess().Id)return null;
  var p=OpenProcess(0x1000,false,pid);
  if(p==IntPtr.Zero)return null;
  try{
   int len=2048;var s=new System.Text.StringBuilder(len);
   if(!QueryFullProcessImageName(p,0,s,ref len))return null;
   string path=s.ToString();
   if(path.StartsWith(@"\\")||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||path.IndexOf(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)>=0)return null;
   return path;
  }finally{CloseHandle(p);}
 }
 void LoadLaunchers(){
  foreach(var bmp in logos.Values)bmp.Dispose();logos.Clear();
  foreach(string entry in ReadData("pins.txt").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Take(6)){
   string path=entry;
   if(!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||path.StartsWith(@"\\")||!Path.IsPathRooted(path))continue;
   pins.Add(new Item(Path.GetFileNameWithoutExtension(path),"app",()=>Run(path)){path=path});
   try{using(var icon=Icon.ExtractAssociatedIcon(path))if(icon!=null)logos[path]=icon.ToBitmap();}catch(Exception){}
  }
 }
 void PinAction(ContextMenuStrip m,string path){
  var files=pins.Where(p=>p.path!=null).Select(p=>p.path).ToList();
  bool pinned=files.Contains(path,StringComparer.OrdinalIgnoreCase);
  m.Items.Add(pinned?"Unpin from taskbar":"Pin to taskbar",null,(s,e)=>{
   if(pinned)files.RemoveAll(x=>string.Equals(x,path,StringComparison.OrdinalIgnoreCase));else files.Insert(0,path);
   try{Store("pins.txt",string.Join("\n",files));LoadPins();PositionBar();Invalidate();}
   catch(Exception ex){MessageBox.Show(ex.Message,"CustomOS");}
  }).Enabled=pinned||files.Count<6;
 }
 void UnpinMenu(Item i){var m=Classic();PinAction(m,i.path);Pop(m,Cursor.Position);}
 void MoveTask(Item a,Item b){
  if(a.hwnd==IntPtr.Zero||b.hwnd==IntPtr.Zero)return;
  int i=tasks.FindIndex(t=>Same(a,t)),j=tasks.FindIndex(t=>Same(b,t));
  if(i<0||j<0||i==j)return;
  var task=tasks[i];tasks.RemoveAt(i);tasks.Insert(j,task);Invalidate();
 }
 [StructLayout(LayoutKind.Sequential)]struct ThumbProps{
  public uint flags;public RECT dest,source;public byte opacity;public int visible,client;
 }
 [DllImport("dwmapi.dll")]static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr thumb);
 [DllImport("dwmapi.dll")]static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref ThumbProps props);
 [DllImport("dwmapi.dll")]static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out Size size);
 [DllImport("dwmapi.dll")]static extern int DwmUnregisterThumbnail(IntPtr thumb);
 class HoverBox:Form{
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
  protected override bool ShowWithoutActivation{get{return true;}}
  IntPtr handle;
  public bool Attach(Item i,int x,int bottom){
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
   BackColor=Color.Silver;TopMost=true;
   if(DwmRegisterThumbnail(Handle,i.hwnd,out handle)!=0)return false;
   Size size;
   if(DwmQueryThumbnailSourceSize(handle,out size)!=0||size.Width<=0||size.Height<=0)return false;
   double ratio=Math.Min(285.0/size.Width,175.0/size.Height);
   int w=Math.Max(1,(int)(size.Width*ratio)),h=Math.Max(1,(int)(size.Height*ratio));
   Bounds=new Rectangle(Math.Max(0,Math.Min(x-w/2,Screen.PrimaryScreen.Bounds.Right-w-8)),bottom-h-34,w+8,h+32);
   Controls.Add(new Label{Text=i.name,UseMnemonic=false,AutoEllipsis=true,Bounds=new Rectangle(4,4,w,20),BackColor=Color.Navy,ForeColor=Color.White});
   var p=new ThumbProps{flags=13,dest=new RECT{l=4,t=28,r=w+4,b=h+28},opacity=255,visible=1};
   return DwmUpdateThumbnailProperties(handle,ref p)==0;
  }
  protected override void Dispose(bool disposing){
   if(handle!=IntPtr.Zero){DwmUnregisterThumbnail(handle);handle=IntPtr.Zero;}
   base.Dispose(disposing);
  }
 }
 HoverBox box;
 Item watch;
 DateTime dwell;
 void DropPreview(){if(box!=null){box.Dispose();box=null;}watch=null;}
 void HoverWindow(){
  if(preview)return;
  Point cursor=PointToClient(Cursor.Position);
  var hit=hits.FirstOrDefault(h=>h.box.Contains(cursor)&&h.item.hwnd!=IntPtr.Zero);
  if(hit==null||pressedHit!=null||popup!=null||mixer!=null||calendar!=null||!ValidTarget(hit.item.hwnd,hit.item.pid)){DropPreview();return;}
  if(watch==null||!Same(watch,hit.item)){DropPreview();watch=hit.item;dwell=DateTime.UtcNow.AddMilliseconds(450);return;}
  if(box!=null||DateTime.UtcNow<dwell)return;
  dwell=DateTime.MaxValue;
  box=new HoverBox();
  if(box.Attach(watch,Left+hit.box.Left+hit.box.Width/2,Top))box.Show(this);
  else{box.Dispose();box=null;}
 }
}
