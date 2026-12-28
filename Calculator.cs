using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
partial class Retro{
 sealed class Calc{
  public string text="0",op="";
  public decimal left;
  bool next;
  static string F(decimal x){return x.ToString("0.############################",CultureInfo.InvariantCulture);}
  public string Press(string k){
   if(k=="C"||text=="Error"){left=0;op="";text="0";next=false;if(k=="C")return text;}
   try{
    if(k.Length==1&&"0123456789.".Contains(k)){
     if(next){text="0";next=false;}
     if(k=="."){if(!text.Contains("."))text+=".";}
     else if(text.Length<20)text=text=="0"?k:text+k;
    }else if(k=="Back"){
     if(!next)text=text.Length<=1||text.Length==2&&text[0]=='-'?"0":text.Substring(0,text.Length-1);
    }else{
     decimal n=decimal.Parse(text,CultureInfo.InvariantCulture);
     if(k=="+/-"){text=F(-n);next=false;}
     else if(k=="%"){text=F((op=="+"||op=="-"?left:1)*(n/100));next=false;}
     else if("+-*/=".Contains(k)){
      if(!next&&op!="")n=op=="+"?left+n:op=="-"?left-n:op=="*"?left*n:left/n;
      left=n;text=F(n);next=true;op=k=="="?"":k;
     }
    }
   }catch(ArithmeticException){text="Error";}
   return text;
  }
 }
 void Calculator(){Present(BuildCalculator());}
 Form BuildCalculator(){
  var f=Window("Calculator",324,392);var calc=new Calc();
  var display=Caption(f,"0",13,47,298,66);
  display.TextAlign=ContentAlignment.MiddleRight;display.BorderStyle=BorderStyle.Fixed3D;
  display.BackColor=C(0xdce9c7);display.ForeColor=C(0x1d3529);
  Action<string> input=k=>{
   display.Text=calc.Press(k);
   var size=display.Text.Length>20?10:display.Text.Length>13?15:23;
   if(display.Font.Size!=size)display.Font=new Font("Consolas",size,FontStyle.Bold);
  };input("C");
  var keys="C Back % / 7 8 9 * 4 5 6 - 1 2 3 + +/- 0 . =".Split(' ');
  for(int i=0;i<keys.Length;i++){
   string key=keys[i];var b=Key(f,key,13+i%4*76,126+i/4*51,70,()=>input(key));
   b.Height=45;b.Font=new Font("Tahoma",11,FontStyle.Bold);
   b.ForeColor=i<2?Color.Maroon:i%4==3?Color.Navy:Color.Black;
   if(key=="=")b.BackColor=Color.LightSteelBlue;
   b.TabStop=false;
  }
  f.KeyPreview=true;
  f.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Escape||e.KeyCode==Keys.Back){
   e.SuppressKeyPress=true;input(e.KeyCode==Keys.Enter?"=":e.KeyCode==Keys.Back?"Back":"C");}};
  f.KeyPress+=(s,e)=>{if("0123456789.,+-*/=%".IndexOf(e.KeyChar)>=0){input(e.KeyChar==','?".":e.KeyChar.ToString());e.Handled=true;}};
  return f;
 }
}
