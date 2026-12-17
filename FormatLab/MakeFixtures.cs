using System;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;
class MakeFixtures {
 [DllImport("IDAPI32.DLL")] static extern ushort DbiInitFn(ushort v,IntPtr p);
 [DllImport("IDAPI32.DLL")] static extern ushort DbiOpenDatabase(string name,string drv,int mode,int share,string pw,ushort n,IntPtr desc,IntPtr par,out IntPtr db);
 [DllImport("IDAPI32.DLL")] static extern ushort DbiSetDirectory(IntPtr db,string directory);
 [DllImport("IDAPI32.DLL")] static extern ushort DbiQExecDirect(IntPtr db,int lang,string query,out IntPtr cursor);
 [DllImport("IDAPI32.DLL")] static extern ushort DbiGetErrorString(ushort code,StringBuilder text);
 [DllImport("IDAPI32.DLL")] static extern ushort DbiExit();
 static void Check(ushort code){ if(code!=0){var b=new StringBuilder(1024);DbiGetErrorString(code,b);throw new Exception(code.ToString("X4")+" "+b);}}

 static int Main(string[] args) {
    string dir = "trial" + Guid.NewGuid().ToString("N").Substring(0,10);
    Directory.CreateDirectory(dir);
    Console.WriteLine(dir);
    try {
        Check(DbiInitFn(500,IntPtr.Zero));
        IntPtr db,c;
        Check(DbiOpenDatabase(null,null,0,0,null,0,IntPtr.Zero,IntPtr.Zero,out db));
        Check(DbiSetDirectory(db,".\\"+dir));
        int lang = int.Parse(args[0]);
        Check(DbiQExecDirect(db,lang,"CREATE TABLE \"FreeMeasures.db\" (ID AUTOINC, DT TIMESTAMP, Element CHAR(2), Method CHAR(50), MethodicName CHAR(50), KalibrName CHAR(50), Conc FLOAT, Razm CHAR(10), Name CHAR(50), Peak SMALLINT, SKO FLOAT, BCorrect BOOLEAN, ProbopodID INTEGER, ProbaConc FLOAT, ProbaRazm CHAR(10), ProbaSKO FLOAT, IsBlank BOOLEAN, UseBlankSamples BOOLEAN, PRIMARY KEY (ID))",out c));
        const string insert = "INSERT INTO \"FreeMeasures.db\" (DT, Element, Conc, Name, SKO, Razm, ProbaConc, ProbaRazm) VALUES ";
        Check(DbiQExecDirect(db,lang,insert+"('12/11/2026 10:11:12','Cu',1.25,'Проба',0.125,'mg/l',-2.75,'g')",out c));
        File.Copy(Path.Combine(dir,"FreeMeasures.db"),Path.Combine(dir,"before.db"));
        string[] changes = { "Conc=3.625", "Name='Тест'", "Element='Fe'", "SKO=0", "DT='12/11/2026 10:11:13'", "Razm='ppm'", "ProbaConc=0.25", "ProbaRazm='mg'" };
        foreach(string change in changes) {
            Check(DbiQExecDirect(db,lang,"UPDATE \"FreeMeasures.db\" SET "+change+" WHERE ID=1",out c));
            File.Copy(Path.Combine(dir,"FreeMeasures.db"),Path.Combine(dir,change.Split('=')[0]+".db"));
        }
        for(int i=0;i<20;i++)
            Check(DbiQExecDirect(db,lang,insert+"('12/11/2026 10:11:14','Zn',-1.125,'Контроль',0.03125,'ppm',0,'mg')",out c));
        return 0;
    } catch(Exception ex) { Console.WriteLine(ex.Message); return 1; }
    finally { DbiExit(); }
 }
}
