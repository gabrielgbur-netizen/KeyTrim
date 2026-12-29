using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace KeyTrim
{
    internal sealed class Preferences
    {
        public string Language="pl";
        public int RecordSeconds=2, PlaySeconds=2;
        public bool Motion=true,ReturnCursor,BeforePlay,HideSample,Snap=true;
        internal static readonly int[] Delays={1,2,3,4,5,10};
        static string Config=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeyTrim","preferences.ini");
        public static Preferences Load(string path=null)
        {
            var p=new Preferences();
            try {
                foreach(string line in File.ReadAllLines(path??Config)){
                    var pair=line.Split('=');
                    if(pair.Length!=2)continue;
                    if(pair[0]=="Language"&&L.Codes.Contains(pair[1]))p.Language=pair[1];
                    if(pair[0]=="Motion"&&bool.TryParse(pair[1],out var flag))p.Motion=flag;
                    if(pair[0]=="ReturnCursor"&&bool.TryParse(pair[1],out var restore))p.ReturnCursor=restore;
                    if(pair[0]=="BeforePlay"&&bool.TryParse(pair[1],out var before))p.BeforePlay=before;
                    if(pair[0]=="HideSample"&&bool.TryParse(pair[1],out var hide))p.HideSample=hide;
                    if(pair[0]=="Snap"&&bool.TryParse(pair[1],out var snap))p.Snap=snap;
                    if(int.TryParse(pair[1],out var n)&&Delays.Contains(n)) {
                        if(pair[0]=="RecordDelay")p.RecordSeconds=n;
                        if(pair[0]=="PlayDelay")p.PlaySeconds=n;
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            if(!p.Motion)p.ReturnCursor=false;
            return p;
        }
        public void Save(string path=null)
        {
            var file=path??Config;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
            var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllLines(temp,new[]{"Language="+Language,"Motion="+Motion,"RecordDelay="+RecordSeconds,"PlayDelay="+PlaySeconds,
                    "ReturnCursor="+ReturnCursor,"BeforePlay="+BeforePlay,"HideSample="+HideSample,"Snap="+Snap},Encoding.UTF8);
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }

    internal static class L
    {
        internal static readonly string[] Codes={"pl","en","de","es"};
        internal static readonly string[] Names={"Polski","English","Deutsch","Español"};
        static readonly string[] Cultures={"pl-PL","en-US","de-DE","es-ES"};
        static readonly Dictionary<string,string[]> words=new Dictionary<string,string[]>(StringComparer.Ordinal);
        internal static int Index{get;private set;}
        internal static string Code=>Codes[Index];
        internal static CultureInfo Culture=>CultureInfo.GetCultureInfo(Cultures[Index]);
        static L()
        {
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Words.tsv"))
            using(var reader=new StreamReader(src,Encoding.UTF8)){
                string line;
                while((line=reader.ReadLine())!=null){
                    if(string.IsNullOrWhiteSpace(line)||line.StartsWith("#"))continue;
                    var columns=line.Replace("\\n","\n").Split('\t');
                    if(columns.Length!=4)throw new FormatException("Invalid translation: "+line);
                    words.Add(columns[0],columns);
                }
            }
        }
        internal static void Use(string code) {
            Index=Math.Max(0,Array.IndexOf(Codes,code));
            Thread.CurrentThread.CurrentCulture=Culture;
            Thread.CurrentThread.CurrentUICulture=Culture;
        }
        internal static string T(string key,params object[] substitutions)
        {
            var text=words.TryGetValue(key,out var row)?row[Index]:key;
            return substitutions.Length>0?string.Format(Culture,text,substitutions):text;
        }
        // Remember only the original static labels. Re-applying a language does
        // not touch project names, time inputs or any text the user entered.
        internal static Action Bind(DependencyObject root)
        {
            var bindings=new List<Action>();
            void Walk(DependencyObject node) {
                if(node is FrameworkElement element && element.ToolTip is string tip && words.ContainsKey(tip))bindings.Add(()=>element.ToolTip=T(tip));
                if(node is Window window && words.ContainsKey(window.Title)){var title=window.Title;bindings.Add(()=>window.Title=T(title));}
                if(node is TextBlock block) {
                    var value=block.Text;
                    if(!string.IsNullOrEmpty(value)&&words.ContainsKey(value))bindings.Add(()=>block.Text=T(value));
                    return;
                }
                if(node is ContentControl control && control.Content is string title2 && words.ContainsKey(title2))bindings.Add(()=>control.Content=T(title2));
                foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())Walk(child);
            }
            Walk(root);
            Action render=()=>{foreach(var fn in bindings)fn();};
            render();return render;
        }
        internal static string Rules()
        {
            string resource=Index==0?"ZASADY.txt":"Notice."+Code+".txt";
            using(var s=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)))return s.ReadToEnd();
        }
    }
}
