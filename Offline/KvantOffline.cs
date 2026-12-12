using System;
using System.IO;
using System.IO.Ports;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
class Offline {
 delegate bool Callback(IntPtr h,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr data);
 [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int n);
 static int State(int id) {
  int state=0;
  EnumWindows(delegate(IntPtr h,IntPtr data){
   int pid; GetWindowThreadProcessId(h,out pid);
   if(pid!=id || !IsWindowVisible(h)) return true;
   var name=new StringBuilder(128);
   GetClassName(h,name,128);
   switch(name.ToString()){
    case "TMainForm":state=3;return false;
    case "TSplashScreenForm":state=Math.Max(state,1);break;
    case "#32770":case "TMessageForm":state=2;break;
   }
   return true;
  },IntPtr.Zero);
  return state;
 }
 static void Run(){
  string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Quant2A-Run");
  string path=Path.Combine(dir,"kvant4.exe");
  Process app=null;
  foreach(Process p in Process.GetProcessesByName("kvant4")){
   if(!String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))
    throw new Exception("Уже запущена другая копия КВАНТ.");
   app=p;
  }
  if(app!=null && State(app.Id)==3){MessageBox.Show("Главное окно КВАНТ уже открыто.","КВАНТ · Без прибора");return;}
  var info=new ProcessStartInfo(@"C:\Program Files\FabulaTech\Virtual Serial Port Kit\amd64\VSPKCmd.exe","list pairs /info");
  info.UseShellExecute=false; info.RedirectStandardOutput=true; info.CreateNoWindow=true;
  using(var tool=Process.Start(info)){
   if(!tool.WaitForExit(5000) || tool.ExitCode!=0 ||
      !Array.Exists(tool.StandardOutput.ReadToEnd().Split('\n'),line=>line.Trim()=="COM2 <--> COM3"))
    throw new Exception("Виртуальная пара FabulaTech COM2–COM3 недоступна.");
  }
  if(app==null)app=Process.Start(new ProcessStartInfo(path){WorkingDirectory=dir});
  using(var port=new SerialPort("COM3",9600)){
   port.WriteTimeout=500;
   var timer=Stopwatch.StartNew();
   bool started=false;
   while(timer.ElapsedMilliseconds<45000){
    if(app.HasExited)throw new Exception("КВАНТ завершился при запуске.");
    int state=State(app.Id);
    if(state==3)return;
    if(state==1 && timer.ElapsedMilliseconds>=2000){
     if(!port.IsOpen)port.Open();
     started=true;
     port.Write("\r\n");
     if(port.BytesToRead>0)port.DiscardInBuffer();
    }else if(started && state==0)return;
    Thread.Sleep(80);
   }
   throw new Exception("Время ожидания истекло. Проверьте окно КВАНТ.");
  }
 }
 static void Main(){try{Run();}catch(Exception e){MessageBox.Show(e.Message,"КВАНТ · Без прибора");}}
}
