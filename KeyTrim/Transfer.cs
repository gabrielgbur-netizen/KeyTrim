using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;
using static KeyTrim.L;

namespace KeyTrim
{
    // An exchange file is deliberately separate from a Windows user library.
    // It has no shortcut, IDs, options, linked sources, paths or executable code.
    [DataContract]
    sealed class SharedRecording
    {
        [DataMember(IsRequired=true)] public string Format;
        [DataMember(IsRequired=true)] public string Name;
        [DataMember(IsRequired=true)] public int Duration;
        [DataMember(IsRequired=true)] public List<Hit> Events;
        [DataMember(EmitDefaultValue=false)] public PointerOrigin Origin;
        public const int Limit=32*1024*1024;
        const string Version="KeyTrim/1";
        static DataContractJsonSerializer Serializer()=>new DataContractJsonSerializer(typeof(SharedRecording),
            new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=3000000,IgnoreExtensionDataObject=true});
        static InvalidDataException Bad()=>new InvalidDataException(T("Nieprawidłowy lub nieobsługiwany plik KeyTrim."));
        static bool Position(int x,int y)=>Math.Abs((long)x)<=1000000&&Math.Abs((long)y)<=1000000;
        internal void Validate()
        {
            if(Format!=Version||string.IsNullOrWhiteSpace(Name)||Name.Length>80||Name.Any(char.IsControl)||
                Events==null||Events.Count==0||Events.Count>SequencePlan.MaxEvents||Duration<0||Duration>Retiming.Limit)throw Bad();
            if(Origin!=null&&!Position(Origin.X,Origin.Y))throw Bad();
            int last=0;
            var held=new HashSet<int>();
            foreach(var h in Events){
                if(h==null||h.T<last||h.T>Duration||!Position(h.X,h.Y)||h.Scan<0||h.Scan>65535||
                    (h.Text!=null&&(h.Text.Length>16||h.Text.Any(char.IsControl))))throw Bad();
                last=h.T;
                switch(h.Kind){
                    case Kind.KeyDown:case Kind.KeyUp:
                        if(h.Code<8||h.Code>254)throw Bad();
                        break;
                    case Kind.MouseDown:case Kind.MouseUp:
                        if(h.Code<1||h.Code>5)throw Bad();
                        break;
                    case Kind.Move:break;
                    case Kind.Wheel:case Kind.Tilt:
                        if(h.Code<short.MinValue||h.Code>short.MaxValue)throw Bad();
                        break;
                    default:throw Bad();
                }
                if(h.Down&&!held.Add(h.Id)&&!h.IsKey)throw Bad();
                if(h.Up&&!held.Remove(h.Id))throw Bad();
            }
            if(held.Count!=0)throw Bad();
        }
        public static Macro Read(Stream input)
        {
            if(!input.CanSeek||input.Length<1||input.Length>Limit)throw Bad();
            try{
                var quotas=new XmlDictionaryReaderQuotas{MaxDepth=8,MaxArrayLength=SequencePlan.MaxEvents,MaxStringContentLength=256,MaxNameTableCharCount=4096,MaxBytesPerRead=8192};
                using(var reader=JsonReaderWriterFactory.CreateJsonReader(input,quotas)){
                    var data=(SharedRecording)Serializer().ReadObject(reader);
                    if(data==null)throw Bad();
                    data.Validate();
                    foreach(var h in data.Events) {
                        // Never let an imported label disguise a different key.
                        if(!h.IsKey||h.Text==null||h.Text.Length!=1||char.ToUpperInvariant(h.Text[0])!=h.Code)h.Text=null;
                    }
                    return new Macro{Name=data.Name.Trim(),Duration=data.Duration,Events=data.Events,Origin=data.Origin};
                }
            }catch(SerializationException){throw Bad();}catch(XmlException){throw Bad();}
        }
        public static void Write(Stream output,Macro source)
        {
            var data=new SharedRecording{Format=Version,Name=source.Name,Duration=source.Duration,Events=source.Events,Origin=source.Origin};
            data.Validate();
            Serializer().WriteObject(output,data);
        }
        public static void Export(string path,Macro source)
        {
            var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    Write(file,source);
                    if(file.Length>Limit)throw Bad();
                }
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }

    sealed partial class Editor
    {
        const string ExchangeFilter="KeyTrim (*.keytrim)|*.keytrim";
        void ExportRecording()
        {
            if(dialog||Router.Busy||Router.Waiting||Router.Recording!=null)return;
            EndName(true);
            var clip=combining?Compose():Current.Copy();
            if(clip==null||clip.Events.Count==0)return;
            if(string.IsNullOrWhiteSpace(clip.Name))clip.Name=NextSequenceName();
            Ask(T("Eksportuj makro"),T("Plik .keytrim zawiera czytelne klawisze, czasy i pozycje myszy. Sprawdź, czy nagranie nie zawiera haseł lub prywatnych danych. Skrót i ustawienia pozostaną na tym komputerze."),T("Eksportuj"),()=>{
                var filename=string.Concat(clip.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim().TrimEnd('.');
                var picker=new SaveFileDialog{Title=T("Eksportuj makro"),DefaultExt=".keytrim",AddExtension=true,OverwritePrompt=true,Filter=ExchangeFilter,FileName="KeyTrim - "+filename+".keytrim"};
                try {
                    Router.Dialog=true;
                    if(picker.ShowDialog(Window)!=true)return;
                    if(!string.Equals(Path.GetExtension(picker.FileName),".keytrim",StringComparison.OrdinalIgnoreCase)){
                        Notice(T("Wybierz rozszerzenie .keytrim."),true);return;
                    }
                    SharedRecording.Export(picker.FileName,clip);Notice(T("Makro wyeksportowane do pliku .keytrim."));
                }catch(Exception e){Notice(T("Błąd zapisu. ")+e.GetBaseException().Message,true);}
                finally{Router.Dialog=false;}
            });
        }
        void ImportRecording()
        {
            if(dialog||Router.Busy||Router.Waiting||Router.Recording!=null)return;
            StopPreview();
            var picker=new OpenFileDialog{Title=T("Importuj makro"),DefaultExt=".keytrim",Filter=ExchangeFilter,CheckFileExists=true,Multiselect=false};
            Macro loaded;
            try{
                Router.Dialog=true;
                if(picker.ShowDialog(Window)!=true)return;
                using(var input=File.OpenRead(picker.FileName))loaded=SharedRecording.Read(input);
            }catch(Exception ex){
                Notice(T("Nie udało się otworzyć pliku. ")+ex.GetBaseException().Message,true);return;
            }finally{Router.Dialog=false;}
            CheckUnsaved(()=>OpenImported(loaded));
        }
        void OpenImported(Macro clip)
        {
            SwitchTab(false);
            clip.Id=null;clip.Bind=null;clip.Plan=null;
            Open(clip,true);
            Ask(T("Importuj makro"),T("Otwarto szkic bez aktywnego skrótu. Przed odtworzeniem sprawdź wszystkie akcje. Obce makro może wysyłać prawdziwe polecenia. Zapisz je, aby dodać do biblioteki."),T("Rozumiem"),null,false);
        }
    }
}
