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
 static bool Game(string p){
 string n=Path.GetFileNameWithoutExtension(p);
 if(Regex.IsMatch(n,"service|diagnostic|benchmarktool|launcher|crash|reporter|anticheat|updat|helper|unins|setup|wallpaper|webview|bootstrap|overlay|redist|server|editor|prereq|^steam|^epicgames|^eadesktop|^ubisoftconnect|^galaxyclient"))return false;
 if(Regex.IsMatch(n,@"-win(64|32)-shipping$"))return true;
 if(p.Contains(@"\wallpaper_engine\")||p.Contains(@"\steamworks shared\"))return false;
 if(Regex.IsMatch(p,@"\\(steamapps\\common|epic games|gog games|xboxgames|ea games|origin games|games|riot games|battle.net games)\\"))return true;
 string d=Path.GetDirectoryName(p);
 return Frostbite(d)||File.Exists(Path.Combine(d,n+"_Data","app.info"))&&File.Exists(Path.Combine(d,"UnityPlayer.dll"))||File.Exists(Path.Combine(d,"MicrosoftGame.config"))||File.Exists(Path.Combine(d,"steam_api64.dll"))||File.Exists(Path.Combine(d,"steam_api.dll"))||File.Exists(Path.Combine(d,"GameAssembly.dll"));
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

 bool borderless=!File.Exists(dir+"borderless.off");
 static readonly string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string UnrealMode(string text){
  return Regex.Replace(text,@"(?im)^([ \t]*(?:LastConfirmed)?FullscreenMode[ \t]*=[ \t]*)[02](?=[ \t]*\r?$)","${1}1");
 }
 static string FrostbiteMode(string text){
  if(!Regex.IsMatch(text,@"(?m)^GstRender\.Resolution \d+\r?$"))return text;
  return Regex.Replace(text,@"(?m)^GstRender\.FullscreenMode [01](?=[ \t]*\r?$)","GstRender.FullscreenMode 2");
 }
 static void Patch(string file,Func<string,string> rewrite){
  if(!File.Exists(file)||new FileInfo(file).Length>2000000)return;
  if((File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)return;
  // Latin-1 round trips every byte, including UTF-8 BOM and localized comments.
  var encoding=Encoding.GetEncoding(28591);
  byte[] bytes=File.ReadAllBytes(file);
  string original=encoding.GetString(bytes);
  string updated=rewrite(original);
  if(original==updated)return;
  string temp=file+"."+Guid.NewGuid()+".tmp";
  try{
   File.WriteAllBytes(temp,encoding.GetBytes(updated));
   if(!System.Linq.Enumerable.SequenceEqual(bytes,File.ReadAllBytes(file)))return;
   File.Replace(temp,file,File.Exists(file+".GameDisplay.bak")?null:file+".GameDisplay.bak");
   Log("Borderless saved in "+Path.GetFileName(file));
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void UnityMode(Microsoft.Win32.RegistryKey key){
  const string value="Screenmanager Fullscreen mode_h3630240806";
  if(key==null||!(key.GetValue(value) is int))return;
  int mode=(int)key.GetValue(value);
  if(mode!=0&&mode!=2&&mode!=3)return;
  if(key.GetValue("GameDisplayOriginalMode")==null)key.SetValue("GameDisplayOriginalMode",mode);
  key.SetValue(value,1);
  Log("Unity borderless saved");
 }
 void Configure(string path){
  try{
   if(!borderless||paused||no.Contains(path)||!File.Exists(path))return;
   string name=Path.GetFileNameWithoutExtension(path);
   var running=Process.GetProcessesByName(name);
   foreach(var p in running)p.Dispose();
   if(running.Length!=0)return;
   string folderPath=Path.GetDirectoryName(path);
   if(Frostbite(folderPath)){
    string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
     Path.GetFileName(folderPath),"settings");
    foreach(string sub in new[]{"","steam"})
     Patch(Path.Combine(settings,sub,"ProfileOptions_profile"),FrostbiteMode);
   }
   string info=Path.Combine(folderPath,name+"_Data","app.info");
   if(File.Exists(Path.Combine(folderPath,"UnityPlayer.dll"))&&File.Exists(info)){
    string[] parts=File.ReadAllLines(info);
    if(parts.Length>=2&&Regex.IsMatch(parts[0],@"^[\w .'-]+$")&&Regex.IsMatch(parts[1],@"^[\w .'-]+$"))
     using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\"+parts[0]+@"\"+parts[1],true))UnityMode(key);
   }
   var match=Regex.Match(name,@"^([\w-]+)-win(?:64|32)-shipping$");
   if(match.Success&&(folderPath.EndsWith(@"\binaries\win64")||folderPath.EndsWith(@"\binaries\win32"))){
    foreach(string platform in new[]{"Windows","WindowsNoEditor"})
     Patch(Path.Combine(local,match.Groups[1].Value,@"Saved\Config",platform,"GameUserSettings.ini"),UnrealMode);
   }
  }catch(Exception e){Log("Borderless settings: "+e.Message);}
 }
 void PrepareGames(){
  if(!borderless||paused)return;
  try{
   foreach(string path in yes)Configure(path);
   foreach(string path in methods.Keys)Configure(path);
   string steam=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
   if(String.IsNullOrEmpty(steam))return;
   string root=Path.GetFullPath(Path.Combine(steam,@"steamapps\common"));
   foreach(string folder in Directory.GetDirectories(root)){
    if(File.Exists(Path.Combine(folder,"UnityPlayer.dll"))||Frostbite(folder))
     foreach(string exe in Directory.GetFiles(folder,"*.exe"))Configure(exe.ToLowerInvariant());
    string bin=Path.Combine(folder,Path.GetFileName(folder),@"Binaries\Win64");
    if(Directory.Exists(bin))foreach(string exe in Directory.GetFiles(bin,"*-Shipping.exe"))Configure(exe.ToLowerInvariant());
   }
  }catch(Exception e){Log("Borderless scan: "+e.Message);}
 }
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll",SetLastError=true)] static extern int SetWindowLong(IntPtr h,int index,int value);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out WindowRect b);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 struct WindowRect {public int left,top,right,bottom;}
 class Frame {public int pid,style;public WindowRect rect;}
 Dictionary<IntPtr,Frame> frames=new Dictionary<IntPtr,Frame>();
 const int decorations=0x00cf0000,positionFlags=0x4034;
 void RestoreFrames(){
  foreach(var h in new List<IntPtr>(frames.Keys)){
   Frame f=frames[h];int pid;
   GetWindowThreadProcessId(h,out pid);
   if(pid==f.pid&&borderless&&!paused&&wide&&active.ContainsKey(pid))continue;
   frames.Remove(h);
   if(pid!=f.pid)continue;
   var b=f.rect;
   SetWindowLong(h,-16,(GetWindowLong(h,-16)&~decorations)|(f.style&decorations));
   SetWindowPos(h,IntPtr.Zero,b.left,b.top,b.right-b.left,b.bottom-b.top,positionFlags);
  }
 }
 bool Fit(IntPtr h,int pid){
  if(frames.ContainsKey(h)||IsIconic(h)||IsZoomed(h))return false;
  int style=GetWindowLong(h,-16);
  WindowRect b;
  if((style&0xc40000)!=0xc40000||(GetWindowLong(h,-20)&0x80)!=0||
     !GetWindowRect(h,out b)||b.right-b.left<640||b.bottom-b.top<360)return false;
  using(var p=Process.GetProcessById(pid))if(p.MainWindowHandle!=h)return false;
  if(GetForegroundWindow()!=h)return false;
  FitWindow(h,pid,style,b);return true;
 }
 void FitWindow(IntPtr h,int pid,int style,WindowRect b){
  if(Info(-1)!=width+"x"+gaming+"@"+hz)return;
  if(SetWindowLong(h,-16,style&~decorations)==0)return;
  if(!SetWindowPos(h,IntPtr.Zero,0,0,width,gaming,positionFlags)){SetWindowLong(h,-16,style);return;}
  frames[h]=new Frame{pid=pid,style=style,rect=b};
  Log("Applied borderless window");
 }

 static bool Frostbite(string folder){
  return File.Exists(Path.Combine(folder,"Engine.Render.Core2.PlatformPcDx12.dll"))||
   File.Exists(Path.Combine(folder,"Engine.Render.Core2.PlatformPcDx11.dll"));
 }
 // History is a hint, never a detection or exclusion rule.
 readonly Dictionary<string,string> methods=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 void LoadMethods(){
  try{
   if(!File.Exists(dir+"methods.txt"))return;
   foreach(string line in File.ReadAllLines(dir+"methods.txt")){
    string[] fields=line.Split('\t');
    if(fields.Length==2&&Regex.IsMatch(fields[0],"^(display|frame|retry)$"))methods[fields[1]]=fields[0];
   }
  }catch(Exception ex){Log("History: "+ex.Message);}
 }
 void Remember(string path,string method){
  string old;
  if(methods.TryGetValue(path,out old)&&old==method)return;
  methods[path]=method;
  try{
   var lines=new List<string>();
   foreach(var pair in methods)lines.Add(pair.Value+"\t"+pair.Key);
   File.WriteAllLines(dir+"methods.txt",lines);
   Log("Verified "+method+" for "+Path.GetFileName(path));
  }catch(Exception ex){Log("History: "+ex.Message);}
 }
 class Attempt {
  public string preferred;
  public IntPtr window;
  public long since,stable=-1,drift=-1,next;
  public int retries,fits;
  public bool warned;
  public bool Due(long now){
   if(drift<0)drift=now;
   return retries<3&&now>=next&&now-drift>=(preferred=="retry"?500:1500);
  }
  public void Tried(long now){
   retries++;
   next=now+2000L*retries;
   drift=-1;
  }
 }
 readonly Stopwatch clock=Stopwatch.StartNew();
 readonly Dictionary<int,Attempt> attempts=new Dictionary<int,Attempt>();
 HashSet<int> seen=new HashSet<int>();
 long restoreAt=-1;
 bool mismatch;
 void MonitorGame(int pid){
  long now=clock.ElapsedMilliseconds;
  IntPtr h=GetForegroundWindow();int owner;GetWindowThreadProcessId(h,out owner);
  if(owner!=pid||IsIconic(h)||Screen.AllScreens.Length!=1)return;
  Attempt a=attempts[pid];
  if(a.window!=h){a.window=h;a.since=now;a.stable=-1;a.drift=-1;}
  string current=Info(-1);
  mismatch=current!=width+"x"+gaming+"@"+hz;
  if(mismatch){
   a.stable=-1;
   if(a.Due(now)){
    a.Tried(now);
    Log("Display changed to "+current+"; retry "+a.retries+"/3");
    Set(gaming,0);
   }else if(a.retries>=3&&!a.warned&&now>=a.next){
    a.warned=true;
    Log("Retries exhausted for "+Path.GetFileName(active[pid]));
    tray.ShowBalloonTip(5000,"GameDisplay","Game overrode the display. Choose borderless in its video settings.",ToolTipIcon.Warning);
   }
   return;
  }
  a.drift=-1;
  if(!borderless)return;
  WindowRect b;
  if(!GetWindowRect(h,out b))return;
  bool fills=b.left==0&&b.top==0&&b.right==width&&b.bottom==gaming&&(GetWindowLong(h,-16)&0xc00000)==0;
  if(!fills){
   a.stable=-1;
   long delay=a.preferred=="frame"?750:a.preferred=="display"?5000:3000;
   if(a.fits<2&&now-a.since>=delay){
    if(frames.ContainsKey(h)){
     if(now-a.since<3000)return;
     int style=GetWindowLong(h,-16);
     if((style&decorations)!=0)SetWindowLong(h,-16,style&~decorations);
     SetWindowPos(h,IntPtr.Zero,0,0,width,gaming,positionFlags);
     a.since=now;a.fits++;
    }else if(Fit(h,pid)){a.since=now;a.fits++;}
   }
   return;
  }
  if(a.stable<0)a.stable=now;
  if(now-a.stable>=5000)Remember(active[pid],frames.ContainsKey(h)?"frame":a.retries>0?"retry":"display");
 }
 void Detect(int fg){
  var live=new HashSet<int>();
  foreach(var proc in Process.GetProcesses())using(proc){
   try{
    int id=proc.Id;
    live.Add(id);
    if(active.ContainsKey(id)||seen.Contains(id)&&fg!=id)continue;
    if(proc.SessionId!=session||id==self)continue;
    string path=PathOf(id);
    if(path==""||no.Contains(path))continue;
    if(!yes.Contains(path)&&!Game(path))continue;
    active[id]=path;
    string preferred;methods.TryGetValue(path,out preferred);
    attempts[id]=new Attempt{preferred=preferred};
    Log("Detected "+proc.ProcessName+"; preferred "+(preferred??"automatic"));
   }catch{}
  }
  seen=live;
 }
 int self=Process.GetCurrentProcess().Id;
 void Tick(){
 try{
 int fg;GetWindowThreadProcessId(GetForegroundWindow(),out fg);
 foreach(int id in new List<int>(active.Keys)){
  string path=active[id];
  if(PathOf(id)==path&&!no.Contains(path))continue;
  active.Remove(id);attempts.Remove(id);seen.Remove(id);Configure(path);
 }
 if(!paused)Detect(fg);
 bool target=!paused&&active.Count>0;
 if(target)restoreAt=-1;
 RestoreFrames();
 if(!target&&wide&&!paused){
  if(restoreAt<0)restoreAt=clock.ElapsedMilliseconds+2500;
  if(clock.ElapsedMilliseconds<restoreAt)return;
 }
 if(target!=wide){
 if(Set(target?gaming:desktop,0))wide=target;
 else if(target&&Screen.AllScreens.Length==1){
  wide=true;mismatch=true;Log("Initial switch missed; waiting for focused game to retry");
 }
 else{paused=true;tray.ShowBalloonTip(4000,"Game Display","Switch failed. Check display settings and resume from tray.",ToolTipIcon.Warning);wide=false;}
 }
 if(!wide)mismatch=false;
 foreach(var pair in attempts)if(pair.Key!=fg){pair.Value.stable=-1;pair.Value.drift=-1;}
 if(wide&&active.ContainsKey(fg))MonitorGame(fg);
 var icon=paused?pausedIcon:wide?gameIcon:normalIcon; if(tray.Icon!=icon)tray.Icon=icon;
 tray.Text="Game Display - "+(paused?"Paused":mismatch?"Game override":wide?"Ultrawide":"Automatic");
 }catch(Exception ex){Log(ex.Message);}
 }
 int session=Process.GetCurrentProcess().SessionId;
 void Toggle(){paused=!paused;active.Clear();attempts.Clear();seen.Clear();if(paused){Set(desktop,0);wide=false;}Tick();tray.ShowBalloonTip(2000,"Game Display",paused?"Paused at desktop resolution":"Automatic switching enabled",ToolTipIcon.Info);}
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
 DateTime nextCheck=DateTime.UtcNow.AddSeconds(10);
 bool checking,pending;
 static string Q(string path){return "\""+path+"\"";}
 static Process RunHidden(string file,string args){
  return Process.Start(new ProcessStartInfo(file,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir});
 }
 static string Clean(string text){return text.Replace("\r","").TrimEnd();}
 static bool PrepareUpdate(){
  string source;
  System.Net.ServicePointManager.SecurityProtocol=(System.Net.SecurityProtocolType)3072;
  using(var client=new System.Net.WebClient()){
   client.Headers["User-Agent"]="GameDisplay-Windows";
   client.Headers["Accept"]="application/vnd.github.raw+json";
   client.Encoding=Encoding.UTF8;
   source=client.DownloadString("https://api.github.com/repos/DanielCoffey1/GameDisplay/contents/GameDisplay.cs?ref=main");
  }
  using(var reader=new StreamReader(typeof(GameDisplay).Assembly.GetManifestResourceStream("AppSource"))){
   if(Clean(reader.ReadToEnd())==Clean(source))return false;
  }
  if(!source.Contains("class GameDisplay")||source.Length>2000000)throw new Exception("Unexpected source response");
  string cs=dir+"candidate.cs", exe=dir+"candidate.exe";
  File.WriteAllText(cs,source,Encoding.UTF8);
  try{
   string compiler=Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(),"csc.exe");
   using(var build=RunHidden(compiler,"/nologo /target:winexe /out:"+Q(exe)+" /resource:"+Q(cs)+",AppSource "+Q(cs))){
    if(!build.WaitForExit(60000)||build.ExitCode!=0)throw new Exception("Compilation failed");
   }
   using(var probe=RunHidden(exe,"probe")){
    if(!probe.WaitForExit(15000)||probe.ExitCode!=0)throw new Exception("Display test failed");
   }
   return true;
  }finally{File.Delete(cs);}
 }
 void CheckUpdates(bool manual){
  checking=true;
  nextCheck=DateTime.UtcNow.AddHours(4);
  Log("Checking GitHub for updates");
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   bool ready=false;
   string result;
   try{
    ready=PrepareUpdate();
    result=ready?"Update ready. Waiting for desktop mode.":"GameDisplay is up to date.";
   }catch(Exception e){result="Update check failed. "+e.Message;}
   Log(result);
   try{BeginInvoke((MethodInvoker)delegate{
    checking=false;pending=ready;
    if(manual)tray.ShowBalloonTip(4000,"GameDisplay",result,ToolTipIcon.Info);
   });}catch(InvalidOperationException){}
  });
 }
 void ServiceUpdates(){
  if(paused||wide||active.Count!=0||checking||File.Exists(dir+"updates.off"))return;
  if(!pending){if(DateTime.UtcNow>=nextCheck)CheckUpdates(false);return;}
  pending=false;
  try{
   File.Copy(Application.ExecutablePath,dir+"swap.exe",true);
   RunHidden(dir+"swap.exe","swap "+Process.GetCurrentProcess().Id);
   Application.Exit();
  }catch(Exception ex){Log("Could not start updater: "+ex.Message);}
 }
 static void Swap(int oldId){
  string app=dir+"GameDisplay.exe", backup=dir+"previous.exe";
  try{
   try{using(var old=Process.GetProcessById(oldId)){if(!old.WaitForExit(15000))return;}}catch(ArgumentException){}
   if(!File.Exists(app))return;
   File.Delete(backup);
   File.Replace(dir+"candidate.exe",app,backup);
   try{
    using(var next=RunHidden(app,"updated")){
     if(next.WaitForExit(5000))throw new Exception("New build exited during startup");
    }
   }catch{
    File.Replace(backup,app,null);
    throw;
   }
   Log("Update installed successfully");
   File.Delete(backup);
  }catch(Exception ex){
   Log("Update failed: "+ex.Message);
   if(File.Exists(app))RunHidden(app,"recovered");
  }
 }
 GameDisplay(){
 LoadMethods();
 if(File.Exists(dir+"include.txt"))yes.UnionWith(File.ReadAllLines(dir+"include.txt"));
 if(File.Exists(dir+"exclude.txt"))no.UnionWith(File.ReadAllLines(dir+"exclude.txt"));
 tray.Icon=normalIcon;tray.ContextMenu=new ContextMenu();
 tray.ContextMenu.MenuItems.Add("Pause at desktop resolution / Resume (Ctrl+Alt+F10)",delegate{Toggle();});
 var modeMenu=new MenuItem("Automatic borderless");
 modeMenu.Checked=borderless;
 modeMenu.Click+=delegate{
  try{
   if(borderless)File.WriteAllText(dir+"borderless.off","");else File.Delete(dir+"borderless.off");
   modeMenu.Checked=borderless=!borderless;
   RestoreFrames();PrepareGames();
  }catch(Exception e){Log(e.Message);}
 };
 tray.ContextMenu.MenuItems.Add(modeMenu);
 PrepareGames();
 var autoMenu=new MenuItem("Automatic updates");
 autoMenu.Checked=!File.Exists(dir+"updates.off");
 autoMenu.Click+=delegate{
  try{
   if(autoMenu.Checked)File.WriteAllText(dir+"updates.off","");else File.Delete(dir+"updates.off");
   autoMenu.Checked=!autoMenu.Checked;
  }catch(Exception ex){Log(ex.Message);}
 };
 tray.ContextMenu.MenuItems.Add(autoMenu);
 tray.ContextMenu.MenuItems.Add("Check for updates",delegate{
  if(!autoMenu.Checked||paused||wide||active.Count>0||checking||pending){
   tray.ShowBalloonTip(3000,"GameDisplay",checking?"Checking for updates...":pending?"Update pending.":"Enable automatic updates and return to desktop mode first.",ToolTipIcon.Info);
  }else CheckUpdates(true);
 });
 tray.ContextMenu.MenuItems.Add("Exit and restore desktop",delegate{Application.Exit();});
 tray.Visible=true;
 for(int i=1;i<=3;i++)Log("F"+(9+i)+" registered="+RegisterHotKey(Handle,i,16387,120+i));
 timer.Interval=300;timer.Tick+=delegate{if(File.Exists(dir+"stop.request"))Application.Exit();else {Tick();ServiceUpdates();}};timer.Start();
 Application.ApplicationExit+=delegate{timer.Stop();paused=true;RestoreFrames();if(wide)Set(desktop,0);tray.Visible=false;};
 Tick();Log("Running "+Info(-1));
 }
 [STAThread] static void Main(string[] args){
 if(args.Length==2&&args[0]=="swap"&&Path.GetFileName(Application.ExecutablePath)=="swap.exe"){Swap(int.Parse(args[1]));return;}
 if(File.Exists(dir+"modes.txt")){
 var a=File.ReadAllLines(dir+"modes.txt"); if(a.Length!=4)return;
 if(!int.TryParse(a[0],out width)||!int.TryParse(a[1],out desktop)||!int.TryParse(a[2],out gaming)||!int.TryParse(a[3],out hz))return;
 }
 if(args.Length>0&&args[0]=="probe"){Log("Initial "+Info(-1)+" saved="+Info(-2));if(!Set(gaming,2)||!Set(desktop,2))Environment.ExitCode=1;return;}
 
 bool first;using(var mutex=new System.Threading.Mutex(true,"Local\\GameDisplayAutoSwitch",out first)){
 if(!first)return; if(!Set(gaming,2)||!Set(desktop,2))return;
 if(args.Length>0&&args[0]=="install"&&!Set(desktop,1))return;
 SetProcessDPIAware();
 var app=new GameDisplay();if(args.Length>0&&args[0]=="recovered")app.nextCheck=DateTime.UtcNow.AddHours(4);Application.Run();GC.KeepAlive(app);
 }}
}
