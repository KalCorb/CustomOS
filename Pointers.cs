using System;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Retro {
 static readonly uint[] roles={32512,32513,32514,32515,32516,32642,32643,32644,32645,32646,32648,32649,32650,32651,32671,32672};
 readonly Dictionary<uint,IntPtr> originals=new Dictionary<uint,IntPtr>();
 Func<IntPtr,uint,bool> installCursor=SetSystemCursor;
 void DesktopArrow(bool on){
  if(!on){
   foreach(var saved in originals)installCursor(saved.Value,saved.Key);
   originals.Clear();return;
  }
  foreach(uint role in roles){
   if(originals.ContainsKey(role))continue;
   IntPtr system=LoadCursor(IntPtr.Zero,new IntPtr((int)role));
   if(system==IntPtr.Zero)continue;
   IntPtr replacement=PointerHandle(role);
   if(replacement!=IntPtr.Zero){
    IntPtr original=CopyImage(system,2,0,0,0);
    if(original==IntPtr.Zero){DestroyCursor(replacement);continue;}
    if(installCursor(replacement,role))originals.Add(role,original);
    else DestroyCursor(original);
   }
  }
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr CreateIconFromResourceEx(byte[] data,int length,bool icon,uint version,int width,int height,uint flags);
 static Cursor MakePointer(uint role=32512){return new Cursor(PointerHandle(role));}
 static IntPtr PointerHandle(uint role){
  // Keep the Windows 32px canvas, with a smaller glyph and its own click point.
  char[,] pixels=new char[32,32];
  int hx=11,hy=11;
  Action<int,int,string[]> stamp=(x,y,rows)=>{
   for(int j=0;j<rows.Length;j++)for(int i=0;i<rows[j].Length;i++)
    if(rows[j][i]!=' ')pixels[x+i,y+j]=rows[j][i];
  };
  string[] pointer={"w","ww","www","wwww","wwwww","wwwwww","wwwwwww","wwwwwwww","wwwwwwwww","wwwwwwwwww","wwwwwwwwwww","wwwwbbwwwwww","www#bb","ww  #bb","w    bb","     #bb","      bb","      #b"};
  string[] glass={"bbbbbbbbbbb","wwwwwwwwwww"," #wwwwwww#","  #bbbbb#","   #bbb#","    #b#","     w","    #w#","   #www#","  #wwbww#"," #wbbbbbbw#","wwwwwwwwwww","bbbbbbbbbbb"};
  switch(role){
   case 32512:case 32650:case 32651:
    hx=hy=2;stamp(2,2,pointer);
    if(role==32650)stamp(13,2,glass);
    if(role==32651)stamp(14,2,new[]{" bbbbb ","bbwwwbb","ww   ww","     ww","    ww ","   ww  ","   b   ","       ","   b   "});
    break;
   case 32513:
    for(int j=3;j<=19;j++)pixels[11,j]='w';
    for(int j=-4;j<=4;j++){pixels[11+j,3+Math.Max(0,2-Math.Abs(j))]='b';pixels[11+j,19-Math.Max(0,2-Math.Abs(j))]='b';}
    break;
   case 32514:stamp(6,5,glass);break;
   case 32515:
    for(int j=-6;j<=6;j++)if(Math.Abs(j)>1)pixels[11+j,11]=pixels[11,11+j]='b';
    pixels[11,11]='w';break;
   case 32516:hy=2;
    for(int j=2;j<=19;j++)pixels[11,j]='w';
    for(int j=0;j<=5;j++)pixels[11-j,2+j]=pixels[11+j,2+j]='b';
    break;
   case 32642:case 32643:
    for(int sign=-1;sign<=1;sign+=2){
     int x=sign,y=role==32642?sign:-sign;
     for(int i=0;i<=6;i++)pixels[11+x*i,11+y*i]='w';
     for(int i=0;i<=5;i++)pixels[11+x*6,11+y*(6-i)]=pixels[11+x*(6-i),11+y*6]='b';
    }break;
   case 32644:case 32645:case 32646:
    for(int sign=-1;sign<=1;sign+=2){
     for(int i=0;i<=8;i++){
      if(role!=32645)pixels[11+sign*i,11]='w';
      if(role!=32644)pixels[11,11+sign*i]='w';
     }
     for(int i=-4;i<=4;i++){
      int edge=11+sign*(8-Math.Abs(i));
      if(role!=32645)pixels[edge,11+i]='b';
      if(role!=32644)pixels[11+i,edge]='b';
     }
    }break;
   case 32648:
    for(int y=-8;y<=8;y++)for(int x=-8;x<=8;x++){
     int r=x*x+y*y;if(r<=68&&(r>=42||Math.Abs(x+y)<=1))pixels[11+x,11+y]='r';
    }break;
   case 32649:
    hx=8;hy=2;
    stamp(2,2,new[]{"     ww","    wwww","    wwww","    wwww","    wwww","    wwww ww","    wwww#www ww","    wwww#www#www","    wwww#www#www ww","ww  wwww#www#www#www","www wwww#www#www#www"," wwwwwwwwwwwwwwwwwww","  wwwwwwwwwwwwwwwwww","   wwwwwwwwwwwwwwwww","    wwwwwwwwwwwwwww","     wwwwwwwwwwwwww","      wwwwwwwwwwww","      bbbbbbbbbbbb","      bbbbbbbbbbbb"});
    break;
   case 32671:
    hy=19;stamp(6,3,new[]{"   bbbbb","  bbbbbbb"," bbbwwwbbb","bbbwwwwwbbb","bbbwwwwwbbb","bbbwwwwwbbb"," bbbwwwbbb"," bbbbbbbbb","  bbbbbbb","  bbbbbbb","   bbbbb","   bbbbb","    bbb","    bbb","     b","     b","     b"});break;
   case 32672:
    stamp(4,3,new[]{"     wwwww","    wwwwwww","    wwwwwww","    wwwwwww","     wwwww","      www","       w","   bbbbbbbbb","  bbbbbbbbbbb"," bbbbbbbbbbbbb","bbbbbbbbbbbbbbb","bbbbbbbbbbbbbbb","bbbbbbbbbbbbbbb"});break;
  }
  using(var stream=new MemoryStream())
  using(var b=new BinaryWriter(stream)){
   b.Write((short)hx);b.Write((short)hy);
   b.Write(40);b.Write(32);b.Write(64);b.Write(0x00200001);
   b.Write(0);b.Write(4224);b.Write(new byte[16]);
   var mask=new byte[128];
   for(int y=31;y>=0;y--)for(int x=0;x<32;x++){
    char c=pixels[x,y];
    if(c==0&&x>0&&x<31&&y>0&&y<31)
     for(int a=-1;a<=1;a++)for(int d=-1;d<=1;d++)if(pixels[x+a,y+d]!=0)c='#';
    if(c==0)mask[(31-y)*4+x/8]|=(byte)(128>>(x%8));
    b.Write(c==0?0:C(c=='#'?0x14142e:c=='w'?0xffffff:c=='r'?0xff5670:0x5bddff).ToArgb());
   }
   b.Write(mask);byte[] data=stream.ToArray();
   return CreateIconFromResourceEx(data,data.Length,false,0x30000,32,32,0);
  }
 }
}
