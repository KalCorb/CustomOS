using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Linq;

partial class Retro {
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr w);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr w,uint msg,IntPtr wp,IntPtr lp);
 sealed class MixerFlyout:Form {
  public bool SampleMode;
  protected override bool ShowWithoutActivation{get{return SampleMode;}}
  protected override CreateParams CreateParams{
   get{var p=base.CreateParams;p.ExStyle=(p.ExStyle&~0x40000)|0x80;if(SampleMode)p.ExStyle|=0x08000000;return p;}
  }
  protected override void OnDeactivate(EventArgs e){
   base.OnDeactivate(e);
   if(Visible&&!IsDisposed&&!Disposing)Close();
  }
  protected override bool ProcessCmdKey(ref Message message,Keys keys){
   if(keys==Keys.Escape&&!Controls.OfType<ComboBox>().Any(c=>c.DroppedDown)){Close();return true;}
   return base.ProcessCmdKey(ref message,keys);
  }
 }
 Form mixer;
 Action<uint> revealApp;
 Action<ContextMenuStrip> inspectMenu=null;
 void TaskMenu(Item i,Point pt){
  IntPtr w=i.hwnd;if(!ValidTarget(w,i.pid))return;
  var m=Classic();var title=i.name.Length>40?i.name.Substring(0,37)+"...":i.name;
  m.Items.Add(title.Replace("&","&&")).Enabled=false;
  m.Items.Add(new ToolStripSeparator());
  bool min=IsIconic(w),max=IsZoomed(w);int style=GetWindowLong(w,-16);
  Action<string,bool,Func<bool>> add=(name,enabled,run)=>{
   var command=m.Items.Add(name,null,(s,e)=>{
    if(!ValidTarget(w,i.pid))return;
    if(!run())tip.Show("Windows declined this command.",this,10,-30,1800);
   });
   command.Enabled=enabled;
  };
  add("Switch to",true,()=>BringBack(w,i.pid));
  add("Restore",min||max,()=>PostMessage(w,0x112,new IntPtr(0xf120),IntPtr.Zero));
  add("Minimize",!min&&IsWindowEnabled(w),()=>MinimizeTask(w,i.pid));
  add("Maximize",!max&&(style&0x10000)!=0,()=>PostMessage(w,0x112,new IntPtr(0xf030),IntPtr.Zero));
  m.Items.Add(new ToolStripSeparator());
  m.Items.Add("Volume mixer",null,(s,e)=>OpenMixer(i.pid));
  string exe=LaunchPath(i.pid);
  if(exe!=null)PinAction(m,exe);
  m.Items.Add(new ToolStripSeparator());
  add("Close window",true,()=>PostMessage(w,16,IntPtr.Zero,IntPtr.Zero));
  if(inspectMenu!=null){inspectMenu(m);return;}
  m.Closed+=(s,e)=>{if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(m.Dispose));};
  m.Show(this,pt,pt.X>Width-300?ToolStripDropDownDirection.AboveLeft:ToolStripDropDownDirection.AboveRight);
 }
 void OpenMixer(){
  if(mixer!=null&&!mixer.IsDisposed){mixer.Close();return;}
  OpenMixer(0);
 }
 void OpenMixer(uint pid){
  if(mixer!=null&&!mixer.IsDisposed){
   mixer.Activate();revealApp(pid);return;
  }
  mixer=BuildMixer(Audio.Read,Audio.SetDefault);
  mixer.FormClosed+=delegate{mixer=null;revealApp=null;Invalidate();};
  var b=Screen.PrimaryScreen.Bounds;
  float z=Math.Min(scale,Math.Min((Width-12f)/mixer.Width,(b.Height-Height-12f)/mixer.Height));
  if(z!=1){mixer.Scale(new SizeF(z,z));mixer.Font=new Font("Tahoma",9*z);}
  mixer.Location=new Point(Right-mixer.Width-4,Top-mixer.Height-3);
  mixer.Show(this);
  revealApp(pid);Invalidate();
 }
 static Label Caption(Control c,string text,int x,int y,int w,int h){
  var label=new Label{Text=text,UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(x,y,w,h)};
  c.Controls.Add(label);return label;
 }
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr process,uint flags,System.Text.StringBuilder path,ref int length);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 static Bitmap AppLogo(uint pid){
  if(pid==0)return null;
  var process=OpenProcess(0x1000,false,pid);
  if(process==IntPtr.Zero)return null;
  try{
   int length=1024;
   var path=new System.Text.StringBuilder(length);
   if(!QueryFullProcessImageName(process,0,path,ref length)||path.ToString().StartsWith(@"\\"))return null;
   using(var icon=Icon.ExtractAssociatedIcon(path.ToString()))return icon==null?null:icon.ToBitmap();
  }catch(Exception){return null;}finally{CloseHandle(process);}
 }
 static void AddLogo(Panel panel,Audio.Row row){
  Bitmap image=null;
  foreach(uint pid in row.Pids){image=AppLogo(pid);if(image!=null)break;}
  if(image==null){
   image=new Bitmap(32,32);
   using(var g=Graphics.FromImage(image))
   using(var font=new Font("Tahoma",17,FontStyle.Bold,GraphicsUnit.Pixel))
   using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
    g.Clear(C(dark));
    g.DrawString(row.Name.Length>0?row.Name.Substring(0,1).ToUpperInvariant():"?",font,Brushes.White,new RectangleF(0,0,32,32),format);
   }
  }
  var logo=new PictureBox{Bounds=new Rectangle(7,11,32,32),SizeMode=PictureBoxSizeMode.Zoom,Image=image,AccessibleName=row.Name+" icon"};
  logo.Disposed+=delegate{image.Dispose();};
  panel.Controls.Add(logo);
 }
 Panel Channel(Audio.Row row,Action<string> error){
  var panel=new Panel{Size=new Size(504,54),BackColor=row.Port!=null?C(0xe4e4e0):C(0xf7f7f5),Tag=row};
  int left=row.Port==null?46:8;
  if(row.Port==null)AddLogo(panel,row);
  Caption(panel,row.Name,left,2,187-left,23).Font=new Font("Tahoma",9,FontStyle.Bold);
  Caption(panel,row.Detail,left,25,187-left,23).ForeColor=C(0x505054);
  var slider=new TrackBar{Minimum=0,Maximum=100,TickFrequency=10,LargeChange=5,AutoSize=false,Bounds=new Rectangle(190,8,184,39),AccessibleName=row.Name+" level"};
  panel.Controls.Add(slider);
  var amount=Caption(panel,"",375,9,47,32);
  Button mute=null;
  Action read=()=>{
   slider.Value=Math.Max(0,Math.Min(100,(int)Math.Round(row.Read()*100)));
   amount.Text=slider.Value+"%";mute.Text=row.Muted()?"Unmute":"Mute";
  };
  mute=Key(panel,"Mute",425,12,72,()=>{try{row.Mute(!row.Muted());read();}catch(Exception ex){error(ex.Message);}});
  mute.AccessibleName="Toggle mute for "+row.Name;
  slider.Scroll+=delegate{
   try{row.Set(slider.Value/100f);amount.Text=slider.Value+"%";}
   catch(Exception ex){error(ex.Message);}
  };
  try{read();}catch(Exception){panel.Enabled=false;amount.Text="--";}
  return panel;
 }
 Form BuildMixer(Func<Audio.Snapshot> scan,Action<Audio.Port> apply){
  var f=new MixerFlyout{SampleMode=preview,Text="Audio controls",ShowInTaskbar=false,
   FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,
   AutoScaleMode=AutoScaleMode.None,BackColor=C(0xd4d0c8),Font=new Font("Tahoma",9),
   Cursor=Cursor,TopMost=TopMost,ClientSize=new Size(560,500)};
  f.Paint+=(s,e)=>Frame(e.Graphics,f.ClientRectangle,false);
  var picks=new ComboBox[2];var keys=new Button[2];
  var status=Caption(f,"",14,430,532,23);
  var rows=new Panel{AutoScroll=true,BorderStyle=BorderStyle.Fixed3D,BackColor=C(0xababab),Bounds=new Rectangle(14,118,532,310)};
  f.Controls.Add(rows);
  var filter=new TextBox{Bounds=new Rectangle(299,86,247,26),AccessibleName="Filter applications"};
  f.Controls.Add(filter);
  Caption(f,"Volume mixer",14,82,245,30).Font=new Font("Tahoma",10,FontStyle.Bold);
  Caption(f,"Find",258,82,40,30);
  Audio.Snapshot data=null;
  var poll=new Timer{Interval=4000};
  Action<string> error=msg=>{status.Text=msg;status.ForeColor=C(0x871637);};
  Action refresh=null;
  for(int j=0;j<2;j++){
   int flow=j;int y=12+flow*34;
   Caption(f,flow==0?"Output":"Input",14,y,65,25);
   var pick=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(82,y,360,26),DropDownWidth=490,AccessibleName=flow==0?"Output device":"Input device"};
   picks[j]=pick;f.Controls.Add(pick);
   keys[j]=Key(f,"Set default",450,y-2,96,()=>{
    var port=pick.SelectedItem as Audio.Port;
    if(port==null||port.Default)return;
    try{apply(port);refresh();}
    catch(Exception){refresh();error("Device change failed. Check the defaults in Windows Sound.");}
   });
   pick.SelectedIndexChanged+=delegate{var p=pick.SelectedItem as Audio.Port;keys[flow].Enabled=p!=null&&!p.Default;};
  }
  Action draw=()=>{
   if(data==null)return;
   int offset=-rows.AutoScrollPosition.Y;
   rows.SuspendLayout();
   try{
    rows.AutoScrollPosition=Point.Empty;
    while(rows.Controls.Count>0)rows.Controls[0].Dispose();
    int y=0;
    foreach(var row in data.Rows){
     if(filter.Text.Length>0&&row.Name.IndexOf(filter.Text,StringComparison.CurrentCultureIgnoreCase)<0)continue;
     var line=Channel(row,error);float z=rows.Width/532f;
     if(z!=1)line.Scale(new SizeF(z,z));
     line.Location=new Point(2,y+2);rows.Controls.Add(line);y+=line.Height+2;
    }
    if(y==0)Caption(rows,"No matching sessions. Start playback, then refresh.",9,4,rows.Width-30,50);
   }finally{rows.ResumeLayout(true);}
   rows.AutoScrollPosition=new Point(0,offset);
  };
  filter.TextChanged+=delegate{draw();};
  refresh=()=>{
   if(f.IsDisposed)return;
   try{
    var next=scan();var old=data;data=next;data.Rows=Audio.GroupApps(data.Rows);
    for(int k=0;k<2;k++){
     var pick=picks[k];pick.Items.Clear();
     foreach(var p in data.Ports.Where(p=>p.Flow==k)){pick.Items.Add(p);if(p.Default)pick.SelectedItem=p;}
     pick.Enabled=pick.Items.Count>0;keys[k].Enabled=false;
    }
    status.ForeColor=Color.Black;
    int count=data.Rows.Count(r=>r.Port==null);
    status.Text=data.Errors>0?"Some audio controls are unavailable. Try Windows Mixer.":count+(count==1?" app":" apps")+"   /   Each slider controls all sessions for that app.";
    try{draw();}finally{if(old!=null)old.Dispose();}
   }catch(Exception ex){error(ex.Message);}
  };
  revealApp=pid=>{
   filter.Clear();
   if(pid==0)return;
   var line=rows.Controls.OfType<Panel>().FirstOrDefault(c=>((Audio.Row)c.Tag).Pids.Contains(pid));
   if(line==null){status.Text="No matching audio session for this window. Showing all sessions.";return;}
   rows.ScrollControlIntoView(line);line.BackColor=C(0xbde2ff);
  };
  Key(f,"Refresh",14,460,90,()=>refresh());
  Key(f,"Windows Mixer",111,460,136,()=>Run("ms-settings:apps-volume"));
  Key(f,"Windows Sound",254,460,136,()=>Run("ms-settings:sound"));
  Key(f,"Done",456,460,90,f.Close);
  poll.Tick+=delegate{
   if(f.WindowState==FormWindowState.Minimized||rows.ContainsFocus||rows.ClientRectangle.Contains(rows.PointToClient(Cursor.Position))||picks.Any(p=>p.DroppedDown)||keys.Any(k=>k.Enabled))return;
   refresh();
  };
  f.Disposed+=delegate{poll.Dispose();if(data!=null)data.Dispose();};
  refresh();if(!preview)poll.Start();
  return f;
 }
}
