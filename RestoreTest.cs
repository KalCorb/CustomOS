// Build.cmd includes this harness in the test build only.
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Linq;
using System.IO;
class RestoreTest {
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string n,IntPtr d,IntPtr m,int flags,uint access,IntPtr a);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetThreadDesktop(IntPtr d);
 [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
 static int Main(){
  IntPtr desk=CreateDesktop("CustomOS_Test_"+Guid.NewGuid().ToString("N"),IntPtr.Zero,IntPtr.Zero,0,0xc3,IntPtr.Zero);
  if(desk==IntPtr.Zero)Console.WriteLine("Using offscreen nonactivating test window");
  int code=1;
  var t=new Thread(new ThreadStart(delegate{
   try{
    Bind(desk);
    Retro.CheckRestore(desk);code=0;
   }catch(Exception e){Console.WriteLine(e);}
  }));
  t.SetApartmentState(ApartmentState.STA);t.Start();t.Join();if(desk!=IntPtr.Zero)CloseDesktop(desk);return code;
 }
 public static void Bind(IntPtr desk){if(desk!=IntPtr.Zero&&!SetThreadDesktop(desk))throw new Exception("Fixture desktop unavailable");}
}
partial class Retro {
 static void TestChanges(){
  Func<string,string> calc=keys=>{var model=new Calc();foreach(string key in keys.Split(' '))model.Press(key);return model.text;};
  if(calc("2 0 0 + 1 0 % =")!="220"||calc("3 . 5 * 2 =")!="7"||calc("4 / 0 =")!="Error"||calc("9 Back 8 - 1 1 =")!="-3"||calc("7 +/- + 8 =")!="1")throw new Exception("Calculator arithmetic");
  using(var b=new Retro(null,true))
  using(var calcForm=b.BuildCalculator())
  using(var boot=new Boot())
  using(var picture=new Bitmap(1440,40)){
   if(calcForm.Controls.OfType<Button>().Count()!=20)throw new Exception("Calculator buttons");
   calcForm.StartPosition=FormStartPosition.Manual;calcForm.Location=new Point(-27000,-27000);calcForm.Show();calcForm.Update();
   foreach(string key in new[]{"9","/","3","="})calcForm.Controls.OfType<Button>().Single(x=>x.Text==key).PerformClick();
   if(!calcForm.Controls.OfType<Label>().Any(l=>l.Text=="3"))throw new Exception("Calculator button routing");
   for(int k=0;k<3;k++){
    b.skin=k;using(var g=Graphics.FromImage(picture))b.Render(g);
    var c=picture.GetPixel(920,18);if(c.R!=c.G||Math.Abs(c.B-c.G)>8||Math.Abs(c.R-picture.GetPixel(920,17).R)>8)throw new Exception("Taskbar color or seam "+c+" vs "+picture.GetPixel(920,17));
   }
   if(File.Exists("AllTest.exe"))foreach(Form window in new Form[]{calcForm,boot})using(var img=new Bitmap(window.Width,window.Height)){
    window.DrawToBitmap(img,window.ClientRectangle);img.Save(window==boot?"Boot.png":"Calc.png",System.Drawing.Imaging.ImageFormat.Png);
   }
  }
  var temp=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N")));
  var names=new[]{"c.txt","a.zip","b.bmp"};
  try{
   for(int i=0;i<3;i++){var path=Path.Combine(temp.FullName,names[i]);File.WriteAllText(path,"");File.SetLastWriteTimeUtc(path,new DateTime(2023+i,1,1,0,0,0,DateTimeKind.Utc));}
   Func<int,bool,string> order=(n,reverse)=>string.Join(",",SortedEntries(temp,n,reverse).Select(x=>x.Name));
   if(order(0,false)!="a.zip,b.bmp,c.txt"||order(0,true)!="c.txt,b.bmp,a.zip"||order(1,false)!="b.bmp,c.txt,a.zip"||order(1,true)!="a.zip,c.txt,b.bmp"||order(2,true)!="b.bmp,a.zip,c.txt"||order(2,false)!="c.txt,a.zip,b.bmp")throw new Exception("File ordering");
   if(File.Exists("Candidate.exe")&&File.Exists("release.txt")){
    string data=File.ReadAllText("release.txt"),hash;
    var v=VerifyManifest(data,out hash);
    bool rejected=false;try{string dummy;VerifyManifest("9"+data,out dummy);}catch(InvalidDataException){rejected=true;}
    if(!rejected)throw new Exception("Forged metadata accepted");
    string dest=Path.Combine(temp.FullName,"CustomOS.exe");File.WriteAllText(dest,"old");
    try{Stage(dest,new byte[]{1,2},hash,v);throw new Exception("Corrupt download accepted");}catch(InvalidDataException){}
    if(File.ReadAllText(dest)!="old")throw new Exception("Damaged installation");
    Stage(dest,File.ReadAllBytes("Candidate.exe"),hash,v);
    if(Digest(dest)!=hash||File.ReadAllText(dest+".previous")!="old"||!Published(temp.FullName,"old"))throw new Exception("Stage failed");
    Console.WriteLine("PASS signed release, tamper rejection, atomic replacement and backup");
   }
  }finally{foreach(var name in names.Concat(new[]{"CustomOS.exe","CustomOS.exe.previous","build.ready"}))File.Delete(Path.Combine(temp.FullName,name));temp.Delete();}
  Console.WriteLine("PASS all silver themes, calculator operations and 20 controls, all six sort orders");
 }
 class OwnedApp : Form {
  public static volatile bool ignoreRestore;
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr w,int cmd);
  protected override bool ShowWithoutActivation {get{return true;}}
  protected override void WndProc(ref Message msg){
   if(msg.Msg==0x112&&msg.WParam.ToInt64()==0xf120){
    if(!ignoreRestore){Thread.Sleep(45);ShowWindow(Handle,4);}return;
   }
   base.WndProc(ref msg);
  }
  protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x40000;return p;}}
 }
 static void TestMixer(){
  uint child=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
  float childLevel=.13f;bool childMuted=false;
  using(var icon=AppLogo(child)){
   if(icon==null||icon.Width==0)throw new Exception("Local icon extraction failed");
  }
  int writes=0,devices=0;float level=.25f;bool quiet=false;
  Func<Audio.Snapshot> scan=()=>{
   var data=new Audio.Snapshot();
   for(int k=0;k<2;k++){
    data.Ports.Add(new Audio.Port{Id="A"+k,Name=k==0?"Speakers":"Mic",Flow=k,Default=true});
    data.Ports.Add(new Audio.Port{Id="B"+k,Name=k==0?"Headphones":"USB mic",Flow=k});
   }
   data.Rows.Add(new Audio.Row{Name="Test player",Pid=51,Detail="Speakers",Read=()=>level,Set=v=>{writes++;level=v;},Muted=()=>quiet,Mute=v=>quiet=v});
   data.Rows.Add(new Audio.Row{Name="TEST PLAYER",Pid=child,Detail="Speakers",Read=()=>childLevel,Set=v=>childLevel=v,Muted=()=>childMuted,Mute=v=>childMuted=v});
   data.Rows.Add(new Audio.Row{Name="Second player",Pid=52,Detail="Headphones",Read=()=>.77f,Set=v=>{throw new Exception();},Muted=()=>false,Mute=v=>{throw new Exception();}});
   return data;
  };
  using(var owner=new Retro(null,true))
  using(var f=owner.BuildMixer(scan,p=>{if(p.Id=="B"+p.Flow)devices|=1<<p.Flow;})){
   f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-27000,-26000);f.ShowInTaskbar=false;f.Show();f.Update();
   var panel=f.Controls.OfType<Panel>().Single(c=>c.AutoScroll);
   var line=panel.Controls.OfType<Panel>().Single(c=>((Audio.Row)c.Tag).Pid==51);
   if(panel.Controls.Count!=2||panel.Controls.OfType<Panel>().Any(p=>p.Controls.OfType<PictureBox>().Single().Image==null))
    throw new Exception("Grouped rows or app logos missing");
   var slider=line.Controls.OfType<TrackBar>().Single();
   if(writes!=0||quiet||devices!=0||slider.Value!=25)throw new Exception("Mixer initialization");
   slider.Value=47;
   typeof(TrackBar).GetMethod("OnScroll",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(slider,new object[]{EventArgs.Empty});
   line.Controls.OfType<Button>().Single().PerformClick();
   if(!quiet||!childMuted||writes!=1||Math.Abs(level-.47f)>.001f||Math.Abs(childLevel-.47f)>.001f)throw new Exception("Grouped channel edits");
   line.Controls.OfType<Button>().Single().PerformClick();
   if(quiet||childMuted)throw new Exception("Grouped unmute");
   var boxes=f.Controls.OfType<ComboBox>().OrderBy(c=>c.Top).ToArray();
   var buttons=f.Controls.OfType<Button>().Where(c=>c.Text=="Set default").OrderBy(c=>c.Top).ToArray();
   for(int j=0;j<2;j++){
    int before=devices;boxes[j].SelectedIndex=1;
    if(devices!=before)throw new Exception("Early device write");
    buttons[j].PerformClick();
   }
   if(devices!=3||writes!=1)throw new Exception("Device handlers");
   f.Controls.OfType<TextBox>().Single().Text="Second";
   if(panel.Controls.Count!=1||((Audio.Row)panel.Controls[0].Tag).Pid!=52)throw new Exception("Filter failed");
   owner.revealApp(child);
   if(!panel.Controls.OfType<Panel>().Any(p=>((Audio.Row)p.Tag).Pid==51&&p.BackColor==C(0xbde2ff)))throw new Exception("Group lookup by child PID");
   Console.WriteLine("PASS duplicate sessions merged, both volumes and mute states updated, icon extraction and fallback");
   using(var pic=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(pic,f.ClientRectangle);pic.Save("MixerTest.png",System.Drawing.Imaging.ImageFormat.Png);}
   Console.WriteLine("PASS simulated per-app volume, mute, filter, explicit playback and recording selection");
  }
 }
 static void TestAlerts(){
  string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N")+".tsv");
  try{
   using(var bar=new Retro(null,true)){
    bar.Location=new Point(-27000,-26000);bar.Show();bar.LoadNotes(path);
    bar.ToggleCalendar();var cal=bar.calendar;
    cal.selected=DateTime.Today.AddDays(1);
    cal.Controls.OfType<TextBox>().Single().Text="Meet Alex";
    cal.Controls.OfType<DateTimePicker>().Single().Value=DateTime.Today.AddHours(11);
    cal.Controls.OfType<ComboBox>().Single().SelectedIndex=1;
    cal.Controls.OfType<Button>().Single(b=>b.Text=="Add").PerformClick();
    cal.Close();bar.LoadNotes(path);bar.ToggleCalendar();cal=bar.calendar;
    if(bar.notes.Count!=1||bar.notes[0].Every!=1||bar.notes[0].At!=DateTime.Today.AddDays(1).AddHours(11))throw new Exception("Save failed");
    cal.Controls.OfType<ListBox>().Single().SelectedIndex=0;
    cal.Controls.OfType<TextBox>().Single().Text="Lunch with Alex";
    cal.Controls.OfType<Button>().Single(b=>b.Text=="Save").PerformClick();
    cal.Close();bar.LoadNotes(path);
    var n=bar.notes.Single();var when=n.At;
    if(n.Title!="Lunch with Alex")throw new Exception("Edit failed");
    bar.AlertTick(when.AddSeconds(-10));if(bar.toast!=null)throw new Exception("Early toast");
    var before=GetForegroundWindow();bar.AlertTick(when);
    if(bar.toast==null||!bar.toast.Visible||GetForegroundWindow()!=before)throw new Exception("Toast stole focus or did not show");
    using(var pic=new Bitmap(bar.toast.Width,bar.toast.Height)){
     bar.toast.DrawToBitmap(pic,bar.toast.ClientRectangle);pic.Save("NoticeTest.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    bar.Respond(n,true,when);bar.LoadNotes(path);
    if(bar.notes.Single().Due!=when.AddMinutes(10)||bar.toast!=null)throw new Exception("Snooze failed");
    bar.AlertTick(when.AddMinutes(10));if(bar.toast==null)throw new Exception("No snooze notification");
    bar.toast.Controls.OfType<Button>().Single(b=>b.Text=="Hide").PerformClick();
    bar.AlertTick(when.AddMinutes(11));if(bar.toast!=null)throw new Exception("Duplicate toast");
    bar.Respond(bar.notes.Single(),false,when.AddMinutes(11));
    if(bar.notes.Single().Due!=when.AddDays(1))throw new Exception("Daily drift");
    if(new Reminder{At=when,Every=7}.Repeat(when.AddDays(17)).At!=when.AddDays(21))throw new Exception("Weekly catchup");
    bar.UpdateNote(bar.notes.Single(),null);bar.LoadNotes(path);
    if(bar.notes.Count!=0)throw new Exception("Delete failed");
    var once=new Reminder{Title="Once",At=when};bar.UpdateNote(null,once);bar.Respond(once,false,when);
    if(bar.notes.Count!=0)throw new Exception("Dismiss failed");
    Console.WriteLine("PASS calendar add/edit, persistence, no-focus toast, snooze, dismiss, daily and weekly catch-up, delete");
    using(var overlay=new Lines(new Rectangle(-25000,-25000,320,180))){
     overlay.Show();overlay.Update();
     if((GetWindowLong(overlay.Handle,-20)&0x080800A0)!=0x080800A0||GetForegroundWindow()!=before)throw new Exception("CRT window flags or focus");
     if(SendMessage(overlay.Handle,0x84,IntPtr.Zero,IntPtr.Zero).ToInt32()!=-1)throw new Exception("CRT hit test");
     using(var pic=new Bitmap(320,180)){
      overlay.DrawToBitmap(pic,overlay.ClientRectangle);
      if(pic.GetPixel(10,6).ToArgb()!=Color.Black.ToArgb()||pic.GetPixel(10,7).ToArgb()!=Color.Magenta.ToArgb())throw new Exception("Scanline pattern");
     }
    }
    using(var cross=new Lines(new Rectangle(-25000,-25000,31,31),true))
    using(var pic=new Bitmap(31,31)){
     cross.Show();cross.Update();cross.DrawToBitmap(pic,cross.ClientRectangle);
     if(pic.GetPixel(15,11).ToArgb()!=Color.Cyan.ToArgb()||pic.GetPixel(15,15).ToArgb()!=Color.Magenta.ToArgb()
        ||SendMessage(cross.Handle,0x84,IntPtr.Zero,IntPtr.Zero).ToInt32()!=-1)throw new Exception("Reticle pattern or click-through");
    }
    Console.WriteLine("PASS CRT and crosshair transparency, click-through hit test, focus and patterns");
   }
  }finally{if(System.IO.File.Exists(path))System.IO.File.Delete(path);}
 }
 static void TestPointers(){
  using(var sheet=new Bitmap(512,512))
  using(var g=Graphics.FromImage(sheet))
  using(var bar=new Retro(null,true)){
   g.Clear(Color.SlateGray);
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
   g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
   int k=0;
   foreach(uint role in roles)using(var c=MakePointer(role))
   using(var tile=new Bitmap(32,32)){
    using(var dst=Graphics.FromImage(tile)){dst.Clear(Color.SlateGray);c.Draw(dst,new Rectangle(0,0,32,32));}
    if(c.HotSpot.X<0||c.HotSpot.X>=32||c.HotSpot.Y<0||c.HotSpot.Y>=32)throw new Exception("Invalid hotspot");
    g.DrawImage(tile,new Rectangle(128*(k%4),128*(k/4),128,128));k++;
   }
   sheet.Save("PointerTest.png",System.Drawing.Imaging.ImageFormat.Png);
   var applied=new System.Collections.Generic.List<uint>();
   bar.installCursor=(h,id)=>{applied.Add(id);DestroyCursor(h);return true;};
   bar.DesktopArrow(true);bar.DesktopArrow(true);
   int count=applied.Count;
   if(count<13||count!=applied.Distinct().Count())throw new Exception("Cursor setup failed");
   bar.DesktopArrow(false);
   if(bar.originals.Count!=0||!applied.Take(count).OrderBy(n=>n).SequenceEqual(applied.Skip(count).OrderBy(n=>n)))throw new Exception("Cursor restore mismatch");
   Console.WriteLine("PASS cursor render and simulated install/restore for "+count+" roles");
  }
 }
 public static void CheckRestore(IntPtr desk){
  TestChanges();
  using(var b=new Retro(null,true)){
   using(var d=new DeskSurface(b))
   using(var pic=new Bitmap(d.Width,d.Height)){
    if(d.items.Count<13)throw new Exception("Missing desktop tools");
    var colors=new System.Collections.Generic.HashSet<int>();
    for(int k=0;k<3;k++){
     b.skin=k;d.RefreshTheme();d.DrawToBitmap(pic,d.ClientRectangle);
     colors.Add(pic.GetPixel(740,420).ToArgb());
     if(k==1&&System.IO.File.Exists("AllTest.exe"))pic.Save("DeskTest.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    if(colors.Count!=3)throw new Exception("Wallpaper render");
   }
   using(var pad=new Sketch()){
    var p=new Point(8,9);pad.Dot(p,false);
    if(!pad.dirty||pad.pixels.GetPixel(8,9).ToArgb()!=Color.Black.ToArgb())throw new Exception("Paint");
    pad.Dot(p,true);if(pad.pixels.GetPixel(8,9).ToArgb()!=Color.White.ToArgb())throw new Exception("Erase");
   }
   var soundsTest=Enumerable.Range(0,3).Select(k=>{pack=k;return Convert.ToBase64String(Effect("tick"));}).Distinct().Count();
   pack=0;if(soundsTest!=3)throw new Exception("Sound profiles");
   int fires=0;
   for(int k=0;k<2;k++){
    var it=new Item("Task "+k,"",()=>fires++){hwnd=new IntPtr(k+1),pid=444};
    b.tasks.Add(it);b.hits.Add(new Hit{item=it,box=new Rectangle(k*60,0,55,30)});
   }
   b.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,7,10,0));
   b.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,67,10,0));
   if(fires!=0||b.tasks[0].name!="Task 1")throw new Exception("Reorder");
   using(var files=b.BuildFiles(b.root)){
    if(files.Controls.OfType<TabControl>().Single().TabCount!=1)throw new Exception("Tabs");
   }
   string temp=System.IO.Path.Combine(b.root,Guid.NewGuid().ToString("N"));
   System.IO.Directory.CreateDirectory(temp);
   string file=System.IO.Path.Combine(temp,"Galaxy.png");
   try{
    var paths=new[]{System.IO.Path.Combine(b.root,"Galaxy.png")};
    if(CopyFiles(paths,temp)!=1||CopyFiles(paths,temp)!=0)throw new Exception("Copy overwrite");
   }finally{System.IO.File.Delete(file);System.IO.Directory.Delete(temp);}
   Console.WriteLine("PASS 3 desktop themes, paint and erase, 3 sound profiles, task drag without activation, initial tab and copy without overwrite");
  }
  TestPointers();
  TestAlerts();
  TestMixer();
  var ready=new ManualResetEvent(false);
  IntPtr target=IntPtr.Zero;
  var worker=new Thread(new ThreadStart(delegate{
   RestoreTest.Bind(desk);
   using(var parent=new Form())
   using(var f=new OwnedApp()){
    f.Owner=parent;f.Text="CustomOS fixture";f.ShowInTaskbar=true;
    f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-27000,-27000);
    f.Shown+=delegate{target=f.Handle;OwnedApp.ShowWindow(target,7);ready.Set();};
    Application.Run(f);
   }
  }));
  worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
  if(!ready.WaitOne(4000)||!IsIconic(target))throw new Exception("Fixture did not minimize");
  using(var bar=new Retro(null,true)){
   // Use real task-click behavior without starting the live positioning timer.
   bar.Location=new Point(-27000,-26000);
   bar.Show();
   using(var b=new Bitmap(bar.Width,bar.Height))
   using(var g=Graphics.FromImage(b))bar.Render(g);
   var clock=bar.hits.Single(h=>h.item.name=="Calendar").box;
   var mouse=new MouseEventArgs(MouseButtons.Left,1,clock.Left+clock.Width/2,clock.Top+clock.Height/2,0);
   Action clickClock=()=>{bar.OnMouseDown(mouse);bar.OnMouseUp(mouse);};
   clickClock();
   var cal=bar.calendar;
   if(cal==null||!cal.Visible||!bar.Visible||cal.Bottom>bar.Top||bar.reveal>DateTime.UtcNow)throw new Exception("Clock visibility");
   cal.selected=new DateTime(2026,12,28);cal.Choose(43);
   if(cal.selected!=new DateTime(2027,1,28)||cal.First()!=new DateTime(2026,12,28))throw new Exception("Year rollover");
   cal.selected=new DateTime(2024,2,1);cal.Choose(31);
   if(cal.selected!=new DateTime(2024,2,29))throw new Exception("Leap day");
   cal.Choose(44);
   if(cal.selected!=DateTime.Today)throw new Exception("Today");
   using(var b=new Bitmap(cal.Width,cal.Height)){cal.DrawToBitmap(b,cal.ClientRectangle);b.Save("CalendarTest.png",System.Drawing.Imaging.ImageFormat.Png);}
   clickClock();
   if(bar.calendar!=null||!bar.Visible||bar.reveal>DateTime.UtcNow)throw new Exception("Clock dismissal");
   Console.WriteLine("PASS clock toggles calendar without hiding bar, year rollover, leap day and Today");
   var vol=bar.hits.Single(h=>h.item.name=="Volume mixer").box;
   var tap=new MouseEventArgs(MouseButtons.Left,1,vol.Left+5,vol.Top+5,0);
   Action toggle=()=>{bar.OnMouseDown(tap);bar.OnMouseUp(tap);};
   toggle();
   var fly=bar.mixer;
   if(fly==null||!fly.Visible||fly.ShowInTaskbar||fly.Owner!=bar||fly.Bottom>bar.Top||fly.FormBorderStyle!=FormBorderStyle.None)
    throw new Exception("Mixer flyout positioning or owner");
   bar.CollectWindows();
   if(bar.tasks.Any(t=>t.hwnd==fly.Handle))throw new Exception("Mixer leaked into task list");
   toggle();
   if(bar.mixer!=null||!bar.Visible)throw new Exception("Second VOL click failed");
   toggle();
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   typeof(MixerFlyout).GetMethod("ProcessCmdKey",flags).Invoke(bar.mixer,new object[]{new Message(),Keys.Escape});
   if(bar.mixer!=null)throw new Exception("Mixer escape failed");
   toggle();
   typeof(MixerFlyout).GetMethod("OnDeactivate",flags).Invoke(bar.mixer,new object[]{EventArgs.Empty});
   if(bar.mixer!=null||!bar.Visible)throw new Exception("Mixer deactivation failed");
   Console.WriteLine("PASS VOL opens anchored panel without task button, closes on repeat, Escape and deactivation");
   bar.preview=false;
   if(!bar.Visible)throw new Exception("Test bar is hidden at startup");
   bar.CollectWindows();
   var item=bar.tasks.First(i=>i.hwnd==target);
   bar.tasks.Clear();bar.tasks.Add(item);
   bool requested=false;
   var cues=new System.Collections.Generic.List<string>();
   bar.playCue=cues.Add;sounds=true;
   bar.foreground=()=>IntPtr.Zero;
   bar.focusWindow=w=>{requested=w==target&&!IsIconic(w);return true;};
   if(bar.BringBack(target,item.pid+1)||!IsIconic(target))throw new Exception("Stale target accepted");
   Console.WriteLine("PASS minimized owned app discovered and stale PID rejected");
   using(var bmp=new Bitmap(bar.Width,bar.Height))
   using(var g=Graphics.FromImage(bmp))bar.Render(g);
   var hit=bar.hits.First(h=>h.item.hwnd==target);
   var click=new MouseEventArgs(MouseButtons.Left,1,hit.box.Left+4,hit.box.Top+4,0);
   var right=new MouseEventArgs(MouseButtons.Right,1,click.X,click.Y,0);
   ContextMenuStrip menu=null;
   bar.inspectMenu=m=>menu=m;
   Action<string> command=name=>{
    menu=null;bar.OnMouseDown(right);bar.OnMouseUp(right);
    if(menu==null)throw new Exception("No task menu");
    using(menu){
     var entry=menu.Items.Cast<ToolStripItem>().Single(t=>t.Text==name);
     if(!entry.Enabled)throw new Exception(name+" disabled");
     entry.PerformClick();
    }
   };
   bar.OnMouseDown(right);bar.OnMouseUp(right);
   if(menu==null||!menu.Items.Cast<ToolStripItem>().Any(t=>t.Text=="Volume mixer")||!IsIconic(target))throw new Exception("Right click failed");
   menu.Dispose();
   Console.WriteLine("PASS window right-click menu opens without restoring minimized test app");
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   for(int i=0;i<50&&IsIconic(target);i++)Thread.Sleep(10);
   if(IsIconic(target)||!IsWindowVisible(target))throw new Exception("Restore failed");
   if(!requested)throw new Exception("Focus requested before restore completed");
   Console.WriteLine("PASS minimized window restored by task button before focus request");
   bar.foreground=()=>target;
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   for(int i=0;i<60&&!IsIconic(target);i++)Thread.Sleep(10);
   if(!IsIconic(target))throw new Exception("Active click failed to minimize");
   bar.foreground=()=>IntPtr.Zero;
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   if(IsIconic(target)||!bar.Visible)throw new Exception("Third click failed to restore");
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   if(IsIconic(target)||string.Join(",",cues)!="up,down,up,tick")throw new Exception("Inactive click or sound routing");
   bar.Cue("menu");sounds=false;bar.Cue("tick");
   if(cues.Count!=5||cues.Last()!="menu")throw new Exception("Mute failed");
   Console.WriteLine("PASS restore, active minimize, restore, inactive focus and mute");
   foreach(string id in cues.Distinct()){
    var data=Effect(id);int peak=0;
    if(BitConverter.ToInt16(data,34)!=8||BitConverter.ToInt32(data,40)!=data.Length-44)throw new Exception("Expected unsigned 8-bit PCM");
    for(int i=44;i<data.Length;i++)peak=Math.Max(peak,Math.Abs(data[i]-128));
    if(peak<3||peak>28||data[data.Length-1]!=128)throw new Exception("Bad audio level");
    using(var player=new System.Media.SoundPlayer(new System.IO.MemoryStream(data)))player.Load();
    Console.WriteLine("PASS "+id+" PCM peak "+peak);
   }
   int denials=0;
   bar.focusWindow=w=>{denials++;return false;};
   for(int i=0;i<5;i++){
    bar.OnMouseDown(click);bar.OnMouseUp(click);
    if(!bar.Visible||bar.reveal>DateTime.UtcNow)throw new Exception("Denied focus hid CustomOS or scheduled native taskbar");
   }
   if(denials!=5)throw new Exception("Denied-focus path was skipped");
   Console.WriteLine("PASS five denied focus requests keep the bar visible");
   int retryDenials=0;
   bar.focusWindow=w=>{retryDenials++;return false;};
   bar.foreground=()=>bar.Handle;
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   if(IsIconic(target))throw new Exception("First inactive click minimized");
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   if(!IsIconic(target))throw new Exception("Focus refusal repeat minimize");
   bar.foreground=()=>IntPtr.Zero;
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   if(IsIconic(target)||retryDenials!=2)throw new Exception("Focus refusal repeat restore");
   bar.focusWindow=w=>{denials++;return false;};
   Console.WriteLine("PASS repeat click minimizes with focus retained by another window");
   command("Minimize");
   for(int i=0;i<60&&!IsIconic(target);i++)Thread.Sleep(10);
   if(!IsIconic(target))throw new Exception("Menu minimize failed");
   command("Restore");
   for(int i=0;i<60&&IsIconic(target);i++)Thread.Sleep(10);
   if(IsIconic(target))throw new Exception("Menu restore failed");
   Console.WriteLine("PASS window menu minimize and restore");
   OwnedApp.ignoreRestore=true;ShowWindowAsync(target,7);
   for(int i=0;i<60&&!IsIconic(target);i++)Thread.Sleep(10);
   if(!IsIconic(target))throw new Exception("Fixture failed to minimize again");
   int pending=0;
   bar.requestRestore=(w,cmd)=>{if(w==target&&cmd==9)pending++;return pending==1;};
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   if(pending!=2||!bar.Visible||bar.reveal>DateTime.UtcNow||denials!=5)throw new Exception("Async fallback changed visibility or focus");
   Console.WriteLine("PASS pending and refused async restore keep bar visible");
   command("Close window");
   if(!worker.Join(2000))throw new Exception("Window close failed");
   Console.WriteLine("PASS menu closed only the test window");
   bar.OnMouseDown(click);bar.OnMouseUp(click);
   if(!bar.Visible||bar.reveal>DateTime.UtcNow||denials!=5)throw new Exception("Stale button changed visibility or focus");
   Console.WriteLine("PASS closed target leaves bar visible");
   bar.ShowNative();
   if(bar.Visible||bar.reveal<=DateTime.UtcNow)throw new Exception("Manual native tray access failed");
   Console.WriteLine("PASS manual Windows tray access");
  }
  worker.Join(1500);
 }
}




