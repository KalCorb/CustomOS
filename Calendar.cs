using System;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using System.Linq;

partial class Retro {
 MonthPanel calendar;
 void ToggleCalendar(){
  if(calendar!=null){calendar.Close();return;}
  if(toast!=null)toast.Close();
  if(popup!=null)popup.Close();
  var p=new MonthPanel(this);
  calendar=p;
  p.FormClosed+=delegate{calendar=null;Invalidate();};
  p.Show(this);Invalidate();
 }
 class MonthPanel:Form {
  readonly Retro bar;
  readonly float zoom;
  readonly Timer tick=new Timer();
  readonly CultureInfo culture=CultureInfo.InvariantCulture;
  internal DateTime selected=DateTime.Today;
  DateTime today=DateTime.Today;
  int hover=-1;
  static readonly Rectangle prev=new Rectangle(10,44,32,28),next=new Rectangle(270,44,32,28),
   home=new Rectangle(222,304,80,28),exit=new Rectangle(280,7,24,22);
  internal MonthPanel(Retro owner){
   bar=owner;Text="Calendar";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
   StartPosition=FormStartPosition.Manual;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
   TopMost=bar.TopMost;Cursor=bar.Cursor;
   zoom=Math.Min(bar.scale,Math.Min(bar.Width/654f,(Screen.PrimaryScreen.Bounds.Height-bar.Height-10)/342f));
   AutoScaleMode=AutoScaleMode.None;Font=new Font("Tahoma",9);
   ClientSize=new Size(644,342);
   Agenda();
   if(zoom!=1){Scale(new SizeF(zoom,zoom));Font=new Font("Tahoma",9*zoom);}
   Location=new Point(bar.Right-Width-4,bar.Top-Height-3);
   tick.Interval=1000;tick.Tick+=delegate{
    if(today!=DateTime.Today){if(selected==today)selected=DateTime.Today;today=DateTime.Today;SyncDate();}
    if(agendaDue!=bar.notes.Count(n=>n.Due<=DateTime.Now))ReloadAgenda();
    Invalidate();
   };tick.Start();
   Deactivate+=delegate{if(!bar.preview&&!IsDisposed)Close();};
  }
  ListBox agenda;
  TextBox subject;
  DateTimePicker time;
  ComboBox repeat;
  Label dateLabel,feedback;
  Button save;
  Reminder editing;
  int agendaDue;
  bool loading;
  void SyncDate(){
   dateLabel.Text=selected.ToString("ddd, d MMM yyyy",culture);
   feedback.Text=bar.loadError??"";
  }
  void ReloadAgenda(){
   loading=true;
   agendaDue=bar.notes.Count(n=>n.Due<=DateTime.Now);
   agenda.BeginUpdate();agenda.Items.Clear();
   foreach(var n in bar.notes.OrderBy(n=>n.Due))agenda.Items.Add(n);
   agenda.SelectedItem=editing;agenda.EndUpdate();loading=false;
   Invalidate();
  }
  void NewNote(){
   editing=null;agenda.ClearSelected();subject.Clear();repeat.SelectedIndex=0;
   time.Value=selected==DateTime.Today?DateTime.Now.AddMinutes(15):DateTime.Today.AddHours(9);
   if(selected==DateTime.Today&&time.Value.Date>selected)time.Value=DateTime.Today.AddHours(9);
   save.Text="Add";SyncDate();subject.Focus();
  }
  void SaveNote(){
   string title=subject.Text.Trim();
   DateTime at=selected.AddHours(time.Value.Hour).AddMinutes(time.Value.Minute);
   if(title.Length==0){feedback.Text="Enter a reminder title.";return;}
   if(at<=DateTime.Now||TimeZoneInfo.Local.IsInvalidTime(at)){feedback.Text="Pick a valid future date and time.";return;}
   bar.UpdateNote(editing,new Reminder{Title=title,At=at,Every=new[]{0,1,7}[repeat.SelectedIndex]});
   NewNote();ReloadAgenda();feedback.Text="Saved for "+at.ToString("dd MMM, HH:mm",culture);
  }
  void Act(int mode){
   if(editing==null){feedback.Text="Select a reminder first.";return;}
   if(mode==2)bar.UpdateNote(editing,null);
   else{
    if(editing.Due>DateTime.Now){feedback.Text="This reminder is not due yet.";return;}
    bar.Respond(editing,mode==1,DateTime.Now);
   }
   NewNote();ReloadAgenda();
  }
  void Agenda(){
   var header=Caption(this,"  Reminders",315,4,325,28);
   header.BackColor=C(dark);header.ForeColor=Color.White;header.Font=new Font("Tahoma",10,FontStyle.Bold);
   dateLabel=Caption(this,"",322,36,207,24);
   Key(this,"New",555,35,78,NewNote);
   subject=new TextBox{Bounds=new Rectangle(322,67,311,23),MaxLength=100,AccessibleName="Reminder title"};
   time=new DateTimePicker{Bounds=new Rectangle(322,96,87,26),ShowUpDown=true,Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",AccessibleName="Local time"};
   repeat=new ComboBox{Bounds=new Rectangle(416,96,118,26),DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Repeat"};
   repeat.Items.AddRange(new[]{"Once","Daily","Weekly"});
   save=Key(this,"Add",540,93,93,SaveNote);
   feedback=Caption(this,"",322,123,311,22);feedback.ForeColor=C(dark);
   agenda=new ListBox{Bounds=new Rectangle(322,149,311,147),IntegralHeight=false,HorizontalScrollbar=true,AccessibleName="All reminders"};
   Controls.AddRange(new Control[]{subject,time,repeat,agenda});
   Key(this,"Snooze 10m",322,304,112,()=>Act(1));
   Key(this,"Dismiss",440,304,95,()=>Act(0));
   Key(this,"Delete",541,304,92,()=>Act(2));
   agenda.SelectedIndexChanged+=delegate{
    if(loading||agenda.SelectedItem==null)return;
    editing=(Reminder)agenda.SelectedItem;selected=editing.Due.Date;subject.Text=editing.Title;
    time.Value=DateTime.Today.Add(editing.Due.TimeOfDay);repeat.SelectedIndex=editing.Every==0?0:editing.Every==1?1:2;
    save.Text="Save";SyncDate();Invalidate();
   };
   subject.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;save.PerformClick();}};
   NewNote();ReloadAgenda();
   if(bar.loadError==null)feedback.Text="Pick a date, enter a title, then press Add.";
  }
  protected override bool ShowWithoutActivation{get{return bar.preview;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=128;if(bar!=null&&bar.preview)p.ExStyle|=0x08000000;return p;}}
  protected override void Dispose(bool disposing){if(disposing)tick.Dispose();base.Dispose(disposing);}
  internal DateTime First(){
   var d=new DateTime(selected.Year,selected.Month,1);
   return d.AddDays(-(((int)d.DayOfWeek+6)%7));
  }
  static Rectangle Cell(int i){return new Rectangle(12+i%7*41,104+i/7*32,41,32);}
  int Target(Point pt){
   var p=new Point((int)(pt.X/zoom),(int)(pt.Y/zoom));
   if(prev.Contains(p))return 42;if(next.Contains(p))return 43;if(home.Contains(p))return 44;if(exit.Contains(p))return 45;
   for(int i=0;i<42;i++)if(Cell(i).Contains(p))return i;
   return -1;
  }
  internal void Choose(int n){
   if(n<0)return;
   if(n==45){Close();return;}
   if(n==44)selected=DateTime.Today;
   else if(n>=42)selected=selected.AddMonths(n==42?-1:1);
   else selected=First().AddDays(n);
   if(selected.Year<2||selected.Year>9998)selected=DateTime.Today;
   SyncDate();bar.Cue("tick");Invalidate();
  }
  protected override void OnMouseMove(MouseEventArgs e){int i=Target(e.Location);if(i!=hover){hover=i;Invalidate();}}
  protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
  protected override void OnMouseClick(MouseEventArgs e){if(e.Button==MouseButtons.Left)Choose(Target(e.Location));}
  protected override void OnMouseWheel(MouseEventArgs e){Choose(e.Delta>0?42:43);}
  protected override bool ProcessCmdKey(ref Message msg,Keys key){
   if(repeat.DroppedDown||(key!=Keys.Escape&&ActiveControl!=null&&ActiveControl.Focused&&!(ActiveControl is Button)))return base.ProcessCmdKey(ref msg,key);
   switch(key){
    case Keys.Escape:Close();return true;
    case Keys.Home:Choose(44);return true;
    case Keys.PageUp:Choose(42);return true;
    case Keys.PageDown:Choose(43);return true;
    case Keys.Left:case Keys.Right:case Keys.Up:case Keys.Down:
     selected=selected.AddDays(key==Keys.Left?-1:key==Keys.Right?1:key==Keys.Up?-7:7);
     if(selected.Year<2||selected.Year>9998)selected=DateTime.Today;
     SyncDate();Invalidate();return true;
   }
   return base.ProcessCmdKey(ref msg,key);
  }
  protected override void OnPaint(PaintEventArgs e){
   Graphics g=e.Graphics;g.ScaleTransform(zoom,zoom);
   g.Clear(C(0xd4d0c8));bar.Frame(g,new Rectangle(0,0,644,342),false);
   g.DrawLine(Pens.Gray,311,4,311,337);g.DrawLine(Pens.White,312,4,312,337);
   bar.Gradient(g,new Rectangle(4,4,304,28),dark,accent);
   bar.LabelText(g,"Calendar",new Rectangle(12,4,130,28),14,true,0xffffff,false);
   bar.LabelText(g,DateTime.Now.ToString("h:mm:ss tt",culture),new Rectangle(154,4,124,28),13,true,0xffffff,true);
   Action<Rectangle,string,int> button=(r,t,n)=>{
    bar.Gradient(g,r,0xfefefe,hover==n?light:0xb5b5b5);bar.Frame(g,r,false);
    bar.LabelText(g,t,r,13,true,0x151525,true);
   };
   button(exit,"X",45);button(prev,"<",42);button(next,">",43);button(home,"Today",44);
   bar.LabelText(g,selected.ToString("MMMM yyyy",culture),new Rectangle(43,42,226,32),17,true,0x171727,true);
   g.FillRectangle(Brushes.White,10,82,291,216);bar.Frame(g,new Rectangle(10,82,291,216),true);
   for(int i=0;i<7;i++)bar.LabelText(g,culture.DateTimeFormat.AbbreviatedDayNames[(i+1)%7],new Rectangle(12+i*41,84,41,20),11,true,i>=5?dark:0x575766,true);
   var first=First();
   for(int i=0;i<42;i++){
    var d=first.AddDays(i);var r=Cell(i);
    if(d==selected)bar.Gradient(g,r,accent,dark);
    else if(i==hover)g.FillRectangle(Brushes.LightCyan,r);
    else if(i%7>=5)g.FillRectangle(Brushes.AliceBlue,r);
    if(d==today)using(var pen=new Pen(d==selected?Color.White:C(dark),2))g.DrawRectangle(pen,r.X+2,r.Y+2,36,27);
    bar.LabelText(g,d.Day.ToString(),r,14,d==today||d==selected,d==selected?0xffffff:d.Month!=selected.Month?0x9696a0:0x161624,true);
    if(bar.notes.Any(n=>n.Due.Date==d))g.FillRectangle(d==selected?Brushes.Gold:Brushes.Crimson,r.X+17,r.Y+25,7,3);
   }
   bar.LabelText(g,selected.ToString("ddd, d MMM yyyy",culture),new Rectangle(12,304,206,28),13,true,0x171727,false);
  }
 }
}
