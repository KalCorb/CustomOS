using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Threading;

partial class Retro {
 const string Gate=@"Local\CustomOS_2001";
 DateTime nextUpdate,chipStamp,markerStamp;
 string initialHash;
 EventWaitHandle ready;
 DateTime deadline;
 static string Digest(string path){
  using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
  using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");
 }
 static bool LoadChip(string path){
  string[] parts=File.ReadAllText(path).Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
  int rate,level;
  if(parts.Length!=2||!int.TryParse(parts[0],out rate)||!int.TryParse(parts[1],out level)||
    (rate!=8000&&rate!=11025&&rate!=16000&&rate!=22050)||level<1||level>28)return false;
  chipRate=rate;chipLevel=level;
  foreach(var player in effects.Values)player.Dispose();
  effects.Clear();return true;
 }
 static bool Published(string folder,string current){
  string expected=File.ReadAllText(Path.Combine(folder,"build.ready")).Trim();
  return expected.Length==64&&expected!=current&&expected==Digest(Path.Combine(folder,"CustomOS.exe"));
 }
 bool IdleForUpdate(){
  return popup==null&&pressedHit==null&&Control.MouseButtons==MouseButtons.None&&
   Application.OpenForms.Cast<Form>().All(f=>f==this||f==lines||f==reticle||f==desk)&&Application.MessageLoop&&
   !Fullscreen(GetForegroundWindow(),FindWindow("Shell_TrayWnd",null));
 }
 bool LiveTick(){
  var now=DateTime.UtcNow;
  if(ready!=null){
   if(ready.WaitOne(0)){
    if(IdleForUpdate()){ready.Dispose();ready=null;Close();return true;}
   }
   if(now>deadline){ready.Dispose();ready=null;markerStamp=DateTime.MinValue;nextUpdate=now.AddSeconds(30);}
   return false;
  }
  if(now<nextUpdate)return false;
  nextUpdate=now.AddMilliseconds(800);
  try{
   var path=Path.Combine(root,"chip.ini");
   var stamp=File.GetLastWriteTimeUtc(path);
   if(stamp!=chipStamp&&File.Exists(path)&&LoadChip(path))chipStamp=stamp;
   var marker=Path.Combine(root,"build.ready");
   stamp=File.GetLastWriteTimeUtc(marker);
   if(stamp==markerStamp||!File.Exists(marker)||!IdleForUpdate())return false;
   if(Published(root,initialHash)){
    string token=Guid.NewGuid().ToString("N");
    ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\CustomOS_"+token);
    deadline=now.AddSeconds(12);
    using(var child=Process.Start(new ProcessStartInfo(Path.Combine(root,"CustomOS.exe"),"--handoff "+token){WorkingDirectory=root,UseShellExecute=false})){}
   }
   markerStamp=stamp;
  }catch(Exception ex){
   Debug.WriteLine(ex.Message);nextUpdate=now.AddSeconds(10);
  }
  return false;
 }
 static void RunBar(string[] args){
  Guid token;
  bool replacing=args.Length==2&&args[0]=="--handoff"&&Guid.TryParseExact(args[1],"N",out token);
  using(var mutex=new Mutex(false,Gate)){
   bool acquired=false;
   try{
    using(var bar=new Retro(null,false)){
     bar.initialHash=Digest(Application.ExecutablePath);
     if(replacing){
      using(var signal=EventWaitHandle.OpenExisting(@"Local\CustomOS_"+args[1]))signal.Set();
     }
     try{acquired=mutex.WaitOne(replacing?15000:0);}catch(AbandonedMutexException){acquired=true;}
     if(!acquired){
      if(!replacing)MessageBox.Show("CustomOS is already running.","CustomOS 2001");
      return;
     }
     if(!replacing)CheckStartup();
     bar.FormClosed+=delegate{if(bar.ready!=null)bar.ready.Dispose();};
     try{Application.Run(bar);}finally{bar.DesktopArrow(false);}
    }
   }finally{if(acquired)mutex.ReleaseMutex();}
  }
 }
}
