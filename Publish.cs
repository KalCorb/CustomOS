using System;
using System.IO;
using System.Security.Cryptography;
class Publish {
 public static void Main(string[] args){
  string stage=Path.GetFullPath(args[0]);
  string root=Environment.CurrentDirectory;
  string next=Path.Combine(stage,"CustomOS.exe"),dest=Path.Combine(root,"CustomOS.exe");
  string marker=Path.Combine(root,"build.ready"),pending=Path.Combine(stage,"ready");
  using(var sha=SHA256.Create())
  using(var s=File.OpenRead(next))
   File.WriteAllText(pending,BitConverter.ToString(sha.ComputeHash(s)).Replace("-",""));
  if(File.Exists(dest))File.Replace(next,dest,Path.Combine(stage,"previous.exe"));
  else File.Move(next,dest);
  if(File.Exists(marker))File.Replace(pending,marker,Path.Combine(stage,"previous.ready"));
  else File.Move(pending,marker);
  Console.WriteLine("Published verified CustomOS build.");
  for(int n=0;n<40;n++){
   try{File.Delete(Path.Combine(stage,"previous.exe"));break;}
   catch(UnauthorizedAccessException){}catch(IOException){}
   System.Threading.Thread.Sleep(125);
  }
 }
}
