using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
class GameDisplay : Form {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev,int n,[In,Out] byte[] b);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettings(byte[] b,int flags);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w,out int id);
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,int mod,int key);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int rights,bool inherit,int id);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p,int flags,StringBuilder s,ref int len);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 static int width=3840, desktop=2160, gaming=1600, hz=240;
 static string dir=AppDomain.CurrentDomain.BaseDirectory;
 static void Log(string s){try{File.AppendAllText(dir+"status.log",DateTime.Now+" "+s+Environment.NewLine);}catch{}}
 static byte[] Mode(int n){
 byte[] b=new byte[220]; b[68]=220;
 return EnumDisplaySettings(null,n,b)?b:null;
 }
 static int V(byte[] b,int i){return BitConverter.ToInt32(b,i);}
 static string Info(int n){var b=Mode(n);return b==null?"unknown":V(b,172)+"x"+V(b,176)+"@"+V(b,184);}
 static bool Set(int y,int flags){
 if(Screen.AllScreens.Length!=1)return false;
 string goal=width+"x"+y+"@"+hz;
 if(flags==0 && Info(-1)==goal)return true;
 for(int i=0;;i++){
 var b=Mode(i);if(b==null)break;
 if(V(b,172)!=width||V(b,176)!=y||V(b,184)!=hz||V(b,168)!=32)continue;
 BitConverter.GetBytes(0x5c0000).CopyTo(b,72);
 int r=ChangeDisplaySettings(b,flags);
 Log(goal+" flags="+flags+" result="+r+" current="+Info(-1)+" saved="+Info(-2));
 return r==0 && (flags==2||Info(-1)==goal);
 }
 Log("Unavailable "+goal);return false;
 }
 static string PathOf(int id){
 IntPtr h=OpenProcess(4096,false,id);if(h==IntPtr.Zero)return "";
 try{int n=2048;var s=new StringBuilder(n);return QueryFullProcessImageName(h,0,s,ref n)?s.ToString().ToLowerInvariant():"";}finally{CloseHandle(h);}
 }
 static Regex known=new Regex(@"^(ffxiv(_dx11)?|cod|diablo iv|deadbydaylight(-win64-shipping)?|xenia.*|retroarch|snes9x.*|rpcs3|dolphin|pcsx2.*|cemu|ryujinx|yuzu|ppssppwindows64|duckstation.*|fable.*|fortniteclient-win64-shipping|minecraft.windows|valorant-win64-shipping|.*-win(64|32)-shipping)$");
 static bool Game(string p){
 string n=Path.GetFileNameWithoutExtension(p);
 if(Regex.IsMatch(n,"launcher|crash|reporter|anticheat|updat|helper|unins|setup|wallpaper|webview|bootstrap|overlay|redist|server|editor|prereq|^steam|^epicgames|^eadesktop|^ubisoftconnect|^galaxyclient"))return false;
 if(known.IsMatch(n))return true;
 if(Regex.IsMatch(p,@"\\(steamapps\\common|epic games|gog games|xboxgames|ea games|origin games|games|riot games|battle.net games|fable games)\\")&&!p.Contains(@"\wallpaper_engine\")&&!p.Contains(@"\steamworks shared\"))return true;
 string d=Path.GetDirectoryName(p);
 return File.Exists(Path.Combine(d,"UnityPlayer.dll"))||File.Exists(Path.Combine(d,"MicrosoftGame.config"))||File.Exists(Path.Combine(d,"steam_api64.dll"))||File.Exists(Path.Combine(d,"steam_api.dll"))||File.Exists(Path.Combine(d,"GameAssembly.dll"));
 }
 Dictionary<int,string> active=new Dictionary<int,string>();
 HashSet<string> yes=new HashSet<string>(),no=new HashSet<string>();
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
 static Icon MonitorIcon(Color accent) {
  using(var bitmap=new Bitmap(64,64))
  using(var g=Graphics.FromImage(bitmap))
  using(var ink=new SolidBrush(Color.FromArgb(14,23,46)))
  using(var glow=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,6,64,52),Color.White,accent,55f))
  using(var frame=new Pen(glow,6)){
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   frame.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
   g.FillRectangle(ink,4,10,56,36);
   g.DrawRectangle(frame,4,10,56,36);
   g.FillRectangle(glow,18,53,28,6);
   g.FillRectangle(glow,29,46,6,9);
   g.FillRectangle(glow,13,25,18,6);
   g.FillRectangle(glow,19,19,6,18);
   g.FillEllipse(glow,36,28,8,8);
   g.FillEllipse(glow,44,19,8,8);
   IntPtr h=bitmap.GetHicon();
   try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}
  }
 }
 readonly Icon normalIcon=MonitorIcon(Color.DeepSkyBlue), gameIcon=MonitorIcon(Color.SpringGreen), pausedIcon=MonitorIcon(Color.Orange);
 NotifyIcon tray=new NotifyIcon();
 Timer timer=new Timer();
 bool wide=false,paused=false;
 int empty=0;
 void Tick(){
 try{
 int fg;GetWindowThreadProcessId(GetForegroundWindow(),out fg);
 foreach(int id in new List<int>(active.Keys))if(PathOf(id)!=active[id]||no.Contains(active[id]))active.Remove(id);
 if(!paused)foreach(var proc in Process.GetProcesses())using(proc){
 try{
 int id=proc.Id;if(active.ContainsKey(id))continue;
 string name=proc.ProcessName.ToLowerInvariant();
 bool early=known.IsMatch(name);
 if(!early&&fg!=id&&!System.Linq.Enumerable.Any(yes,x=>Path.GetFileNameWithoutExtension(x)==name))continue;
 if(proc.SessionId!=session)continue;string p=PathOf(id);
 if(p!=""&&!no.Contains(p)&&(yes.Contains(p)||((early||fg==id)&&Game(p)))){active[id]=p;Log("Detected "+name);}
 }catch{}
 }
 bool target=!paused&&active.Count>0;
 if(target)empty=0;
 if(!target&&wide&&!paused&&++empty<3)return;
 if(target!=wide){
 if(Set(target?gaming:desktop,0))wide=target;
 else{paused=true;tray.ShowBalloonTip(4000,"Game Display","Switch failed. Check display settings and resume from tray.",ToolTipIcon.Warning);wide=false;}
 }
 var icon=paused?pausedIcon:wide?gameIcon:normalIcon; if(tray.Icon!=icon)tray.Icon=icon;
 tray.Text="Game Display - "+(paused?"Paused":wide?"Ultrawide":"Automatic");
 }catch(Exception ex){Log(ex.Message);}
 }
 int session=Process.GetCurrentProcess().SessionId;
 void Toggle(){paused=!paused;active.Clear();if(paused){Set(desktop,0);wide=false;}Tick();tray.ShowBalloonTip(2000,"Game Display",paused?"Paused at desktop resolution":"Automatic switching enabled",ToolTipIcon.Info);}
 protected override void WndProc(ref Message m){
 if(m.Msg==786){
 int k=m.WParam.ToInt32();if(k==1)Toggle();else{
 int id;GetWindowThreadProcessId(GetForegroundWindow(),out id);string p=PathOf(id);
 if(p!=""&&id!=Process.GetCurrentProcess().Id){
 yes.Remove(p);no.Remove(p);(k==2?yes:no).Add(p);
 try{File.WriteAllLines(dir+"include.txt",yes);File.WriteAllLines(dir+"exclude.txt",no);}catch{Log("Could not save rules");}
 paused=false;Tick();tray.ShowBalloonTip(2500,"Game Display",(k==2?"Included ":"Excluded ")+Path.GetFileName(p),ToolTipIcon.Info);
 }}
 }base.WndProc(ref m);
 }
 GameDisplay(){
 if(File.Exists(dir+"include.txt"))yes.UnionWith(File.ReadAllLines(dir+"include.txt"));
 if(File.Exists(dir+"exclude.txt"))no.UnionWith(File.ReadAllLines(dir+"exclude.txt"));
 tray.Icon=normalIcon;tray.ContextMenu=new ContextMenu();
 tray.ContextMenu.MenuItems.Add("Pause at desktop resolution / Resume (Ctrl+Alt+F10)",delegate{Toggle();});
 tray.ContextMenu.MenuItems.Add("Exit and restore desktop",delegate{Application.Exit();});
 tray.Visible=true;
 for(int i=1;i<=3;i++)Log("F"+(9+i)+" registered="+RegisterHotKey(Handle,i,16387,120+i));
 timer.Interval=1000;timer.Tick+=delegate{if(File.Exists(dir+"stop.request"))Application.Exit();else Tick();};timer.Start();
 Application.ApplicationExit+=delegate{timer.Stop();if(wide)Set(desktop,0);tray.Visible=false;};
 Tick();Log("Running "+Info(-1));
 }
 [STAThread] static void Main(string[] args){
 if(File.Exists(dir+"modes.txt")){
 var a=File.ReadAllLines(dir+"modes.txt"); if(a.Length!=4)return;
 if(!int.TryParse(a[0],out width)||!int.TryParse(a[1],out desktop)||!int.TryParse(a[2],out gaming)||!int.TryParse(a[3],out hz))return;
 }
 if(args.Length>0&&args[0]=="probe"){Log("Initial "+Info(-1)+" saved="+Info(-2));if(!Set(gaming,2)||!Set(desktop,2))Environment.ExitCode=1;return;}
 
 bool first;using(var mutex=new System.Threading.Mutex(true,"Local\\GameDisplayAutoSwitch",out first)){
 if(!first)return; if(!Set(gaming,2)||!Set(desktop,2))return;
 if(args.Length>0&&args[0]=="install"&&!Set(desktop,1))return;
 var app=new GameDisplay();Application.Run();GC.KeepAlive(app);
 }}
}


