$ErrorActionPreference="Stop"
$src=Get-Content "$PSScriptRoot/GameDisplay.cs" -Raw
$test=@"
 [STAThread] static void Main(){try{RunTests();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}} static void RunTests(){
  SetProcessDPIAware();
  string cod="DisplayMode@0;22564;43096 = Fullscreen // one of Windowed, Fullscreen, Fullscreen borderless window\r\n";
  string file=dir+"settings.txt";
  File.WriteAllText(file,cod);
  Patch(file,true);
  if(File.ReadAllText(file)!=cod.Replace("Fullscreen //","Fullscreen borderless window //")||File.ReadAllText(file+".GameDisplay.bak")!=cod)throw new Exception("COD");
  string ds="GstRender.FullscreenMode 1\r\nGstRender.Resolution 23\r\n";
  string wide=ds.Replace("Mode 1","Mode 2");
  if(DeadSpaceMode(ds)!=wide||DeadSpaceMode(wide)!=wide||DeadSpaceMode(ds.Replace("Mode 1","Mode 0"))!=wide)throw new Exception("Dead Space");
  string ini="FullscreenMode=0\r\nLastConfirmedFullscreenMode=2\r\nPreferredFullscreenMode=0";
  if(Rewrite(ini,false)!="FullscreenMode=1\r\nLastConfirmedFullscreenMode=1\r\nPreferredFullscreenMode=0")throw new Exception("UE");
  string keyName=@"Software\GameDisplayTest"+Guid.NewGuid();
  try{
   using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(keyName)){
    string value="Screenmanager Fullscreen mode_h3630240806";
    key.SetValue(value,0);UnityMode(key);UnityMode(key);
    if((int)key.GetValue(value)!=1||(int)key.GetValue("GameDisplayOriginalMode")!=0)throw new Exception("Unity");
   }
  }finally{Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(keyName);}
  Console.WriteLine("Settings passed");
  using(var app=new GameDisplay())using(var f=new Form()){
   f.Size=new Size(800,600);f.Show();f.Activate();Application.DoEvents();
   Console.WriteLine("focus="+(GetForegroundWindow()==f.Handle)+" main="+(Process.GetCurrentProcess().MainWindowHandle==f.Handle));var before=f.Bounds;
   var mode=Mode(-1);width=V(mode,172);gaming=V(mode,176);hz=V(mode,184);
   WindowRect rect;GetWindowRect(f.Handle,out rect);
   app.FitWindow(f.Handle,Process.GetCurrentProcess().Id,GetWindowLong(f.Handle,-16),rect);Application.DoEvents();
   if(f.ClientSize!=new Size(width,gaming)||app.frames.Count!=1)throw new Exception("Fit "+f.ClientSize);
   app.RestoreFrames();Application.DoEvents();
   if(f.Bounds!=before)throw new Exception("Restore");
   Console.WriteLine("Fit and restore passed");
  }
 }
}
"@
$testDir=(New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()))).FullName
try{
 ($src.Substring(0,$src.IndexOf('[STAThread]'))+$test).Replace('GameDisplay(){','GameDisplay(){return;') | Set-Content "$testDir/test.cs"
 & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /nowarn:0162 "/out:$testDir\test.exe" "$testDir\test.cs"
 if($LASTEXITCODE){throw "compile"}
 & "$testDir/test.exe"
 if($LASTEXITCODE){throw "tests"}
}finally{Remove-Item -LiteralPath $testDir -Recurse -Force}
