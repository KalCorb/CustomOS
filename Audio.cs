using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

// Truncated Core Audio COM interfaces. Unused methods retain the native slot order.
static class Audio {
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Devices { void Enum(int flow,int state,out Collection items);void Default(int flow,int role,out Device d); }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Collection {void Count(out int n);void Item(int i,out Device d);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Device {
  void Activate(ref Guid iid,int ctx,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object obj);
  void Open(int mode,out Props p);
  void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
 }
 [StructLayout(LayoutKind.Sequential)] struct Key {public Guid fmt;public uint id;}
 [StructLayout(LayoutKind.Explicit,Size=24)] struct Value {[FieldOffset(0)]public ushort type;[FieldOffset(8)]public IntPtr str;}
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref Value v);
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Props {void Count();void At();void Get(ref Key key,out Value v);}
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Master {
  void Register();void Unregister();void Channels();void SetDb();void Set(float level,IntPtr ctx);void GetDb();void Get(out float level);
  void SetCDb();void SetC();void GetCDb();void GetC();void Mute(int on,IntPtr ctx);void Muted(out int on);
 }
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Manager {void Control();void Volume();void List(out Sessions s);}
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Sessions {void Count(out int n);void Item(int i,[MarshalAs(UnmanagedType.IUnknown)]out object session);}
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Session {
  void State(out int state);void Name([MarshalAs(UnmanagedType.LPWStr)]out string name);
  void SetName();void Icon();void SetIcon();void Group();void SetGroup();void Register();void Unregister();void Identifier();
  void Instance([MarshalAs(UnmanagedType.LPWStr)]out string id);void PID(out uint pid);
  [PreserveSig]int SystemSounds();
 }
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Simple {void Set(float level,IntPtr ctx);void Get(out float level);void Mute(int on,IntPtr ctx);void Muted(out int on);}
 // Windows has no public Core Audio setter for default endpoints. Check each role after applying.
 [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Policy {
  void Mix();void Format();void Reset();void SetFormat();void Period();void SetPeriod();void Mode();void SetMode();void Property();void SetProperty();
  void SetDefault([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
 }
 static object Create(string id){return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id)));}
 static void Release(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
 static Devices Enumerator(){return (Devices)Create("BCDE0395-E52F-467C-8E3D-C4579291692E");}
 static string DefaultId(Devices ds,int flow,int role){
  Device d=null;
  try{ds.Default(flow,role,out d);string id;d.Id(out id);return id;}
  catch(COMException){return null;}finally{Release(d);}
 }
 public static void SetDefault(Port port){
  var ds=Enumerator();object obj=null;
  try{
   obj=Create("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
   var policy=(Policy)obj;
   foreach(int role in new[]{0,1}){
    if(DefaultId(ds,port.Flow,role)!=port.Id)policy.SetDefault(port.Id,role);
   }
   if(DefaultId(ds,port.Flow,0)!=port.Id||DefaultId(ds,port.Flow,1)!=port.Id)
    throw new Exception("Windows did not accept both device defaults.");
  }finally{Release(obj);Release(ds);}
 }
 public class Port {
  public string Id,Name;public int Flow;public bool Default;
  public override string ToString(){return Name+(Default?"  (default)":"");}
 }
 public class Row {
  public string Id,Name,Detail;public uint Pid;public Port Port;
  public uint[] Pids=new uint[0];
  public Func<float> Read;public Action<float> Set;public Func<bool> Muted;public Action<bool> Mute;
 }
 static T[] ReadAll<T>(Row[] sessions,Func<Row,T> get){
  var values=new List<T>();
  foreach(var row in sessions)try{values.Add(get(row));}catch(COMException){}
  if(values.Count==0)throw new InvalidOperationException("App stopped playing. Refresh the mixer.");
  return values.ToArray();
 }
 static void WriteAll(Row[] sessions,Action<Row> update){
  int failed=0;
  foreach(var row in sessions)try{update(row);}catch(COMException){failed++;}
  if(failed!=0)throw new InvalidOperationException("Some sessions changed. Refresh the mixer.");
 }
 public static List<Row> GroupApps(List<Row> rows){
  var result=rows.Where(r=>r.Port!=null).ToList();
  foreach(var group in rows.Where(r=>r.Port==null).GroupBy(r=>r.Name.Trim(),StringComparer.OrdinalIgnoreCase)){
   var members=group.ToArray();
   var outputs=members.Select(r=>r.Detail).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   result.Add(new Row{
    Name=group.Key,Id=members[0].Id,Pid=members[0].Pid,Pids=members.Select(r=>r.Pid).Distinct().ToArray(),
    Detail=outputs.Length==1?outputs[0]:outputs.Length+" outputs",
    Read=()=>ReadAll(members,r=>r.Read()).Max(),
    Muted=()=>ReadAll(members,r=>r.Muted()).All(m=>m),
    Set=v=>WriteAll(members,r=>r.Set(v)),
    Mute=v=>WriteAll(members,r=>r.Mute(v))
   });
  }
  return result;
 }
 public class Snapshot:IDisposable {
  public List<Port> Ports=new List<Port>();public List<Row> Rows=new List<Row>();
  public List<object> Handles=new List<object>();public int Errors;
  public void Dispose(){foreach(var o in Handles)Release(o);Handles.Clear();}
 }
 static string Label(Device d){
  Props p=null;
  try{
   d.Open(0,out p);Key k=new Key{fmt=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),id=14};
   Value v;p.Get(ref k,out v);
   try{return v.type==31?Marshal.PtrToStringUni(v.str):null;}finally{PropVariantClear(ref v);}
  }finally{Release(p);}
 }
 static object Activate(Device d,Type t){var g=t.GUID;object o;d.Activate(ref g,23,IntPtr.Zero,out o);return o;}
 static void Endpoint(Snapshot data,Device d,Port p){
  var m=(Master)Activate(d,typeof(Master));data.Handles.Add(m);
  data.Rows.Add(new Row{Id="master:"+p.Id,Name=p.Flow==0?"Output volume":"Microphone level",Detail=p.Name,Port=p,
   Read=()=>{float v;m.Get(out v);return v;},Set=v=>m.Set(v,IntPtr.Zero),
   Muted=()=>{int v;m.Muted(out v);return v!=0;},Mute=v=>m.Mute(v?1:0,IntPtr.Zero)});
 }
 static void App(Snapshot data,object obj,Port p){
  var s=(Session)obj;int state;s.State(out state);if(state==2)return;
  var m=(Simple)obj;uint pid;s.PID(out pid);string id;s.Instance(out id);
  string name=null;
  if(s.SystemSounds()==0)name="System sounds";
  else if(pid!=0)try{using(var proc=Process.GetProcessById((int)pid))name=proc.ProcessName;}catch(Exception){}
  if(String.IsNullOrEmpty(name)){s.Name(out name);if(String.IsNullOrWhiteSpace(name)||name.StartsWith("@"))name="Audio session "+pid;}
  data.Rows.Add(new Row{Id=p.Id+"|"+id,Name=name,Detail=p.Name,Pid=pid,
   Read=()=>{float v;m.Get(out v);return v;},Set=v=>m.Set(v,IntPtr.Zero),
   Muted=()=>{int v;m.Muted(out v);return v!=0;},Mute=v=>m.Mute(v?1:0,IntPtr.Zero)});
 }
 static void Apps(Snapshot data,Device d,Port p){
  var manager=(Manager)Activate(d,typeof(Manager));Sessions list=null;
  try{
   manager.List(out list);int count;list.Count(out count);
   for(int i=0;i<count;i++)try{object obj;list.Item(i,out obj);data.Handles.Add(obj);App(data,obj,p);}catch(Exception){data.Errors++;}
  }finally{Release(list);Release(manager);}
 }
 public static Snapshot Read(){
  var ds=Enumerator();var data=new Snapshot();
  try{
   for(int flow=0;flow<2;flow++){
    string current=DefaultId(ds,flow,0);Collection list=null;
    try{
     ds.Enum(flow,1,out list);int count;list.Count(out count);
     for(int i=0;i<count;i++){
      Device d=null;
      try{
       list.Item(i,out d);string id;d.Id(out id);
       var p=new Port{Id=id,Flow=flow,Name=Label(d)??("Device "+(i+1)),Default=id==current};
       data.Ports.Add(p);
       if(p.Default)try{Endpoint(data,d,p);}catch(Exception){data.Errors++;}
       if(flow==0)Apps(data,d,p);
      }catch(Exception){data.Errors++;}finally{Release(d);}
     }
    }finally{Release(list);}
   }
   data.Rows=data.Rows.OrderBy(r=>r.Port==null?2:r.Port.Flow).ThenBy(r=>r.Name).ThenBy(r=>r.Id).ToList();
   return data;
  }catch{data.Dispose();throw;}finally{Release(ds);}
 }
}
