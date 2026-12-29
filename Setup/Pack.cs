using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using System.Linq;

namespace Packaging
{
    // Build-time only. The package uses the built-in Windows Installer actions.
    internal static class Pack
    {
        const string Msi="msi.dll";
        [DllImport(Msi,CharSet=CharSet.Unicode)]static extern uint MsiOpenDatabase(string name,IntPtr mode,out uint db);
        [DllImport(Msi,CharSet=CharSet.Unicode)]static extern uint MsiDatabaseImport(uint db,string folder,string file);
        [DllImport(Msi,CharSet=CharSet.Unicode)]static extern uint MsiDatabaseOpenView(uint db,string sql,out uint view);
        [DllImport(Msi)]static extern uint MsiViewExecute(uint view,uint record);
        [DllImport(Msi)]static extern uint MsiViewClose(uint view);
        [DllImport(Msi)]static extern uint MsiCreateRecord(uint fields);
        [DllImport(Msi,CharSet=CharSet.Unicode)]static extern uint MsiRecordSetStream(uint rec,uint idx,string path);
        [DllImport(Msi)]static extern uint MsiDatabaseCommit(uint db);
        [DllImport(Msi)]static extern uint MsiCloseHandle(uint handle);
        [DllImport(Msi,CharSet=CharSet.Unicode)]static extern uint MsiGetSummaryInformation(uint db,string name,uint slots,out uint summary);
        [DllImport(Msi,CharSet=CharSet.Unicode)]static extern uint MsiSummaryInfoSetProperty(uint summary,uint id,uint type,int value,IntPtr time,string text);
        [DllImport(Msi)]static extern uint MsiSummaryInfoPersist(uint summary);
        static void Ok(uint code,string action="MSI"){if(code!=0)throw new IOException(action+" failed with Windows Installer code "+code);}
        static uint handle,summary;
        static void Info(uint id,string s){Ok(MsiSummaryInfoSetProperty(summary,id,30,0,IntPtr.Zero,s),"summary "+id);}
        static void Info(uint id,int val){Ok(MsiSummaryInfoSetProperty(summary,id,id==1?2u:3u,val,IntPtr.Zero,null),"summary "+id);}
        static void Table(string table,string columns,string types,string keys,params string[] rows)
        {
            var name=table+".idt";var path=Path.GetFullPath("build/idt");
            var lines=new List<string>{columns,types,table+"~"+keys};lines.AddRange(rows);
            foreach(string row in rows)if(row.Split('~').Length!=columns.Split('~').Length)throw new Exception("Invalid columns in "+table+" / "+row);
            File.WriteAllText(Path.Combine(path,name),string.Join("\r\n",lines).Replace('~','\t')+"\r\n",Encoding.ASCII);
            Ok(MsiDatabaseImport(handle,path,name),table);
        }
        static void Insert(string sql,string path) {
            uint rec=MsiCreateRecord(1);
            Ok(MsiRecordSetStream(rec,1,Path.GetFullPath(path)),path);
            Ok(MsiDatabaseOpenView(handle,sql,out var view),sql);
            Ok(MsiViewExecute(view,rec),path);MsiViewClose(view);MsiCloseHandle(view);MsiCloseHandle(rec);
        }
        public static void Main(string[] args)
        {
            try{Build(args.Length>0&&args[0]=="test");}
            catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
        }
        static void Build(bool test)
        {
            Directory.CreateDirectory("build/idt");
            string target=Path.GetFullPath(test?"build/Fixture.msi":"build/KeyTrim.msi");
            string product=test?"{9C6FCC30-1776-4200-8169-ADE9FD59C017}":"{6FFA83D2-37CE-42A4-8472-41802160ED85}";
            string family=test?"{5B1423BC-C97C-419F-91BE-DB54340B19E2}":"{B434ADCD-057B-40B0-B819-4D9FED921B7E}";
            string name=test?"KeyTrimFixture":"KeyTrim";
            string cmp=test?"{04B424CC-20B7-4F26-8D16-194D9BC2F67C}":"{FB792376-9093-4503-A195-C9786BF9FE43}";
            string linkCmp=test?"{9947C729-9404-4250-97F2-89411906CCE1}":"{51285BB0-B1C9-4FAF-BF84-02553B9E00D4}";
            Ok(MsiOpenDatabase(target,(IntPtr)3,out handle),"create");
            try {
                Ok(MsiGetSummaryInformation(handle,null,15,out summary));
                Info(1,1252);Info(2,"Installation Database");Info(3,name);Info(4,"KeyTrim contributors");
                Info(7,"Intel;1045");Info(9,Guid.NewGuid().ToString("B").ToUpperInvariant());Info(14,500);
                Info(15,10);Info(18,"KeyTrim package builder");Info(19,2);
                Ok(MsiSummaryInfoPersist(summary));MsiCloseHandle(summary);
                Table("Property","Property~Value","s72~l0","Property",
                    "ProductCode~"+product,"ProductName~"+name,"Manufacturer~KeyTrim contributors","ProductVersion~1.2.2",
                    "UpgradeCode~"+family,"SecureCustomProperties~KEYTRIM_PREVIOUS",
                    "ProductLanguage~1045","ARPPRODUCTICON~AppIcon.ico","ARPNOMODIFY~1","INSTALLLEVEL~1",
                    "REBOOT~ReallySuppress","ARPNOREPAIR~1");
                Table("Upgrade","UpgradeCode~VersionMin~VersionMax~Language~Attributes~Remove~ActionProperty",
                    "s38~S20~S20~S255~i4~S255~s72","UpgradeCode~VersionMin~VersionMax~Language~Attributes",
                    family+"~~1.2.2~~0~~KEYTRIM_PREVIOUS");
                Table("Directory","Directory~Directory_Parent~DefaultDir","s72~S72~l255","Directory",
                    "TARGETDIR~~SourceDir","LocalAppDataFolder~TARGETDIR~.","ProgramsRoot~LocalAppDataFolder~Programs",
                    "INSTALLDIR~ProgramsRoot~KSAPP|"+name,test?"MockMenu~INSTALLDIR~Start":"ProgramMenuFolder~TARGETDIR~.",test?"MockDesk~INSTALLDIR~Desktop":"DesktopFolder~TARGETDIR~.");
                Table("Component","Component~ComponentId~Directory_~Attributes~Condition~KeyPath","s72~S38~s72~i2~S255~S72","Component",
                    "Studio~"+cmp+"~INSTALLDIR~0~~StudioExe","DesktopLink~"+linkCmp+(test?"~MockDesk":"~DesktopFolder")+"~4~~DesktopFlag");
                Table("Feature","Feature~Feature_Parent~Title~Description~Display~Level~Directory_~Attributes",
                    "s38~S38~L64~L255~I2~i2~S72~i2","Feature",
                    "Core~~Studio~~1~1~INSTALLDIR~0","Desktop~~Desktop shortcut~~2~2~~0");
                Table("FeatureComponents","Feature_~Component_","s38~s72","Feature_~Component_","Core~Studio","Desktop~DesktopLink");
                Table("Registry","Registry~Root~Key~Name~Value~Component_","s72~i2~l255~L255~L0~s72","Registry",
                      "DesktopFlag~1~Software\\"+name+"\\Installer~Shortcut~#1~DesktopLink");
                Func<string,long> size=path=>new FileInfo(path).Length;
                Table("File","File~Component_~FileName~FileSize~Version~Language~Attributes~Sequence","s72~s72~l255~i4~S72~S20~I2~i4","File",
                  "StudioExe~Studio~KSTUDIO.EXE|KeyTrim.exe~"+size("build/KeyTrim.exe")+"~1.2.2.0~~512~1",
                  "LicenseDoc~Studio~LICENSE.txt~"+size("LICENSE.txt")+"~~~512~2",
                  "UseInfo~Studio~ZASADY.txt~"+size("ZASADY.txt")+"~~~512~3",
                  "SourceArchive~Studio~SRC.ZIP|KeyTrim-Source.zip~"+size("build/KeyTrim-Source.zip")+"~~~512~4");
                Table("Media","DiskId~LastSequence~DiskPrompt~Cabinet~VolumeLabel~Source","i2~i4~L64~S255~S32~S72","DiskId","1~4~~#studio.cab~~");
                Table("Icon","Name~Data","s72~v0","Name");
                Table("Shortcut","Shortcut~Directory_~Name~Component_~Target~Arguments~Description~Hotkey~Icon_~IconIndex~ShowCmd~WkDir",
                     "s72~s72~l128~s72~s72~S255~L255~I2~S72~I2~I2~S72","Shortcut",
                     "StudioLink~"+(test?"MockMenu":"ProgramMenuFolder")+"~KSTUDIO|"+name+"~Studio~[#StudioExe]~~Studio makr~~AppIcon.ico~0~1~INSTALLDIR",
                     "DesktopShortcut~"+(test?"MockDesk":"DesktopFolder")+"~KSTUDIO|"+name+"~DesktopLink~[#StudioExe]~~Studio makr~~AppIcon.ico~0~1~INSTALLDIR");
                Table("InstallExecuteSequence","Action~Condition~Sequence","s72~S255~I2","Action",
                  "FindRelatedProducts~NOT Installed~25","ValidateProductID~~700","CostInitialize~~800","FileCost~~900","CostFinalize~~1000",
                  "InstallValidate~~1400","InstallInitialize~~1500","RemoveExistingProducts~NOT Installed AND KEYTRIM_PREVIOUS~1520","ProcessComponents~~1600","UnpublishFeatures~~1800",
                  "RemoveRegistryValues~~2600","RemoveShortcuts~~3200","RemoveFiles~~3500","RemoveFolders~~3600",
                  "CreateFolders~~3700","InstallFiles~~4000","CreateShortcuts~~4500","WriteRegistryValues~~5000",
                  "RegisterUser~~6000","RegisterProduct~~6100","PublishFeatures~~6300","PublishProduct~~6400","InstallFinalize~~6600");
                Insert("INSERT INTO \u0060_Streams\u0060 (\u0060Name\u0060,\u0060Data\u0060) VALUES ('studio.cab', ?)","build/studio.cab");
                Insert("INSERT INTO \u0060Icon\u0060 (\u0060Name\u0060,\u0060Data\u0060) VALUES ('AppIcon.ico', ?)","build/KeyTrim.ico");
                Ok(MsiDatabaseCommit(handle));
            }finally{MsiCloseHandle(handle);}
            Console.WriteLine("Built "+target);
        }
    }
}
