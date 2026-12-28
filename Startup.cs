using System;
using System.IO;
using System.Drawing;
using System.Net;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]
partial class Retro{
 const string Feed="https://github.com/KalCorb/CustomOS/releases/latest/download/";
 static Version VersionNow{get{return typeof(Retro).Assembly.GetName().Version;}}
 static Stream Resource(string name){return typeof(Retro).Assembly.GetManifestResourceStream(name);}
 static Image Wallpaper(string folder){
  var path=Path.Combine(folder,"Galaxy.png");
  if(File.Exists(path))return Image.FromFile(path);
  using(var stream=Resource("Galaxy.png"))using(var image=Image.FromStream(stream))return new Bitmap(image);
 }
 void RevealWallpaper(){
  var path=Path.Combine(root,"Galaxy.png");
  if(!File.Exists(path)){
   path=Data("Galaxy.png");Directory.CreateDirectory(Path.GetDirectoryName(path));
   if(!File.Exists(path))using(var stream=Resource("Galaxy.png"))using(var file=File.Open(path,FileMode.CreateNew))stream.CopyTo(file);
  }
  Process.Start("explorer.exe","/select,\""+path+"\"");
 }
 static byte[] Fetch(string asset,int limit){
  var request=(HttpWebRequest)WebRequest.Create(Feed+asset);
  request.UserAgent="CustomOS/"+VersionNow;request.Timeout=5000;request.ReadWriteTimeout=5000;
  using(var response=request.GetResponse()){
   if(response.ResponseUri.Scheme!="https"||response.ContentLength>limit)throw new InvalidDataException();
   using(var stream=response.GetResponseStream())using(var bytes=new MemoryStream()){
    byte[] buf=new byte[32768];int n;
    while((n=stream.Read(buf,0,buf.Length))>0){
     if(bytes.Length+n>limit)throw new InvalidDataException();
     bytes.Write(buf,0,n);
    }
    return bytes.ToArray();
   }
  }
 }
 static Version VerifyManifest(string data,out string digest){
  var fields=data.Trim().Split(' ');
  if(fields.Length!=3||fields[1].Length!=64)throw new InvalidDataException();
  using(var reader=new StreamReader(Resource("Release.pub")))
  using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
   rsa.FromXmlString(reader.ReadToEnd());
   if(!rsa.VerifyData(Encoding.ASCII.GetBytes(fields[0]+" "+fields[1]),"SHA256",Convert.FromBase64String(fields[2])))throw new InvalidDataException();
  }
  digest=fields[1];return new Version(fields[0]);
 }
 static void Stage(string target,byte[] content,string digest,Version version){
  string folder=Path.GetDirectoryName(target);
  string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".download");
  string marker=Path.Combine(folder,"build.ready"),backup=target+".previous";
  try{
   File.WriteAllBytes(temp,content);
   if(Digest(temp)!=digest||new Version(FileVersionInfo.GetVersionInfo(temp).FileVersion)!=version)throw new InvalidDataException();
   File.Replace(temp,target,backup);
   try{File.WriteAllText(marker,digest);}
   catch{File.Replace(backup,target,null);throw;}
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 sealed class Boot:Form{
  public string status="Checking for updates";
  public int frame;
  public Boot(){
   FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
   ClientSize=new Size(448,208);DoubleBuffered=true;ShowInTaskbar=false;Text="CustomOS startup";
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Color.Silver);ControlPaint.DrawBorder3D(g,ClientRectangle,Border3DStyle.Raised);
   using(var bg=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(6,6,436,125),C(0x06183b),C(0x175eae),25f))g.FillRectangle(bg,6,6,436,125);
   for(int i=1;i<72;i++)g.FillRectangle(Brushes.LightCyan,9+(i*137+frame)%426,10+i*47%114,1+i%2,1);
   using(var font=new Font("Tahoma",29,FontStyle.Bold,GraphicsUnit.Pixel))
   using(var small=new Font("Consolas",14,FontStyle.Bold,GraphicsUnit.Pixel)){
    for(int i=0;i<4;i++)g.FillRectangle(new[]{Brushes.Cyan,Brushes.DeepSkyBlue,Brushes.Yellow,Brushes.White}[i],33+i%2*22,43+i/2*22,19,19);
    g.DrawString("CustomOS",font,Brushes.White,92,36);
    g.DrawString("2001   /   DESKTOP   v"+VersionNow.ToString(3),small,Brushes.LightCyan,96,79);
    g.DrawString(status,small,Brushes.Black,17,141);
    ControlPaint.DrawBorder3D(g,18,169,412,23,Border3DStyle.Sunken);
    for(int j=0;j<24;j++)g.FillRectangle((j+24-frame%24)%24<6?Brushes.DodgerBlue:Brushes.MidnightBlue,21+17*j,172,15,17);
   }
  }
 }
 static void CheckStartup(){
  using(var boot=new Boot())using(var timer=new Timer{Interval=55}){
   timer.Tick+=delegate{boot.frame++;boot.Invalidate();};
   boot.Shown+=async delegate{
    timer.Start();
    try{
     ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
     var info=Task.Run(()=>Fetch("release.txt",4096));
     await Task.Delay(750);
     if(await Task.WhenAny(info,Task.Delay(3200))!=info)throw new TimeoutException();
     string hash;
     var version=VerifyManifest(Encoding.ASCII.GetString(await info),out hash);
     if(version>VersionNow){
      boot.status="Downloading release "+version.ToString();
      var download=Task.Run(()=>Fetch("CustomOS.exe",33554432));
      if(await Task.WhenAny(download,Task.Delay(15000))!=download)throw new TimeoutException();
      if(boot.IsDisposed||!boot.Visible)return;
      Stage(Application.ExecutablePath,await download,hash,version);boot.status="Update ready";
     }else boot.status="Up to date";
    }catch(Exception){boot.status="Update unavailable   /   Starting locally";}
    if(!boot.IsDisposed&&boot.Visible){await Task.Delay(450);if(!boot.IsDisposed)boot.Close();}
   };
   boot.ShowDialog();
  }
 }
}
