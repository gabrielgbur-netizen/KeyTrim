using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KeyTrim;

[assembly: AssemblyTitle("Instalator KeyTrim")]
[assembly: AssemblyProduct("KeyTrim")]
[assembly: AssemblyDescription("Instalator studia makr KeyTrim")]
[assembly: AssemblyVersion("1.2.2.0")]

namespace Packaging
{
    static class Install
    {
        public const string Id="{6FFA83D2-37CE-42A4-8472-41802160ED85}";
        public const string Legacy="{74F7317D-3187-42EA-9DDC-586BE56737CC}";
        public const string Previous="{D4A1581F-758C-4802-9FBC-89D7D6898C09}";
        [DllImport("msi.dll",CharSet=CharSet.Unicode)] internal static extern uint MsiInstallProduct(string path,string command);
        [DllImport("msi.dll")]internal static extern int MsiSetInternalUI(int level,IntPtr owner);
        [DllImport("msi.dll",CharSet=CharSet.Unicode)]internal static extern int MsiQueryProductState(string product);
        [DllImport("msi.dll",CharSet=CharSet.Unicode)]internal static extern int MsiQueryFeatureState(string product,string feature);
        public static Stream Resource(string name)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        public static string Read(string name){using(var input=new StreamReader(Resource(name)))return input.ReadToEnd();}
        public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","KeyTrim");
        public static string Exe => Path.Combine(Root,"KeyTrim.exe");
        public static bool Installed => MsiQueryProductState(Id)==5;
        public static string PreviousId => MsiQueryProductState(Legacy)==5?Legacy:MsiQueryProductState(Previous)==5?Previous:null;
        public static bool Updating => !Installed && PreviousId!=null;
        public static string Options(bool desktop,bool repair) => "REBOOT=ReallySuppress "+
            (repair?"REINSTALLMODE=vamus REINSTALL=Core ":"")+
            (desktop?"ADDLOCAL=Core,Desktop":"ADDLOCAL=Core REMOVE=Desktop");
        public static void Run(bool desktop,string language)
        {
            if(Mutex.TryOpenExisting(@"Local\KeyTrim_01_Editor",out var active)) {
                active.Dispose();throw new InvalidOperationException(L.T("Zamknij okno KeyTrim, a potem ponów instalację."));
            }
            if(!Installed && !Updating && File.Exists(Exe))throw new IOException(L.T("Folder zawiera już plik KeyTrim.exe z innej instalacji. Sprawdź jego zawartość przed kontynuacją."));
            var folder=Path.Combine(Path.GetTempPath(),"KeyTrim-"+Guid.NewGuid().ToString("N"));
            var path=Path.Combine(folder,"KeyTrim.msi");
            Directory.CreateDirectory(folder);
            try {
                using(var data=Resource("KeyTrim.msi"))
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))data.CopyTo(file);
                int old=MsiSetInternalUI(2,IntPtr.Zero);
                uint code;
                // The original KeyTrim package did not declare an UpgradeCode.
                // Seed the upgrade list only for that known installed product.
                try{code=MsiInstallProduct(path,Options(desktop,Installed)+(!Installed&&PreviousId==Legacy?" KEYTRIM_PREVIOUS="+Legacy:""));}
                finally{MsiSetInternalUI(old,IntPtr.Zero);}
                if(code==1618)throw new IOException(L.T("Trwa inna instalacja. Zaczekaj na jej zakończenie."));
                if(code==1625)throw new IOException(L.T("Zasady tego komputera nie pozwalają na instalację tego pakietu."));
                if(code!=0&&code!=3010)throw new IOException(L.T("Instalator Windows zwrócił kod ")+code+L.T(". Sprawdź, czy folder jest dostępny i czy KeyTrim jest zamknięty."));
                if(!File.Exists(Exe))throw new IOException(L.T("Windows nie potwierdził obecności pliku aplikacji."));
                var preferences=Preferences.Load();
                preferences.Language=language;
                preferences.Save();
            }finally{
                try {if(File.Exists(path))File.Delete(path);Directory.Delete(folder,false);} catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        [STAThread] public static void Main()
        {
            try {
                using(var mutex=new Mutex(true,@"Local\KeyTrim_01_Setup",out var first)) {
                    if(!first){MessageBox.Show(L.T("Instalator KeyTrim jest już otwarty."),"KeyTrim");return;}
                    var app=new Application();
                    var wizard=new Wizard();
                    app.Run(wizard.View);
                }
            }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"KeyTrim",MessageBoxButton.OK,MessageBoxImage.Error);}
        }
    }

    sealed class Wizard
    {
        public Window View;
        public T Get<T>(string name) where T:class => (T)View.FindName(name);
        Button Next=>Get<Button>("Next");
        Button Back=>Get<Button>("Back");
        CheckBox Agreement=>Get<CheckBox>("Agreement");
        CheckBox Desktop=>Get<CheckBox>("DesktopLink");
        int page;
        public Wizard(string initialLanguage=null)
        {
            using(var src=Install.Resource("Install.xaml"))View=(Window)XamlReader.Load(src);
            using(var icon=Install.Resource("Icon.ico")) {
                var decoder=new IconBitmapDecoder(icon,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var img=decoder.Frames.OrderByDescending(f=>f.PixelWidth).First();
                img.Freeze();Get<Image>("Logo").Source=img;View.Icon=img;
            }
            View.MouseLeftButtonDown+=(s,e)=>{if(e.GetPosition(View).Y<56||e.GetPosition(View).X<284)View.DragMove();};
            View.Closing+=(s,e)=>{if(page==2)e.Cancel=true;};
            Get<Button>("Close").Click+=(s,e)=>View.Close();
            View.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&page!=2){Previous();e.Handled=true;}};
            Back.Click+=(s,e)=>Previous();
            Next.Click+=(s,e)=>Advance();
            Agreement.Checked+=(s,e)=>{if(page==1)Next.IsEnabled=true;};
            Agreement.Unchecked+=(s,e)=>{if(page==1)Next.IsEnabled=false;};
            L.Use(initialLanguage??Preferences.Load().Language);
            var translate=L.Bind(View);
            var language=Get<ComboBox>("InstallerLanguage");
            language.ItemsSource=L.Names;
            language.SelectedIndex=L.Index;
            Get<TextBlock>("Folder").Text=Install.Root;
            if(Install.Installed||Install.Updating) {
                Desktop.IsChecked=Install.MsiQueryFeatureState(Install.Updating?Install.PreviousId:Install.Id,"Desktop")==3;
            }else if(File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"KeyTrim.exe")))Desktop.IsChecked=false;
            void ShowLanguage(){
                if(language.SelectedIndex<0)return;
                L.Use(L.Codes[language.SelectedIndex]);
                translate();
                if(Install.Installed)Get<TextBlock>("Welcome").Text=L.T("Odśwież instalację");
                if(Install.Updating)Get<TextBlock>("Welcome").Text=L.T("Aktualizuj KeyTrim");
                Get<TextBlock>("Legal").Text=L.Rules()+"\n\n"+Install.Read("LICENSE.txt");
                Agreement.IsChecked=false;
                Page(0);
            }
            language.SelectionChanged+=(s,e)=>ShowLanguage();
            ShowLanguage();
        }
        void Previous(){if(page==1)Page(0);else if(page!=2)View.Close();}
        void Visible(string name,bool value)=>Get<UIElement>(name).Visibility=value?Visibility.Visible:Visibility.Collapsed;
        public void Page(int to,string msg=null)
        {
            page=to;
            Visible("Overview",page==0);Visible("Terms",page==1);Visible("Result",page>=2);
            Visible("Progress",page==2);
            Visible("Next",page!=2);Visible("Back",page!=2);
            Get<Button>("Close").IsEnabled=page!=2;
            Get<Border>("Progress2").Background=page==0?new SolidColorBrush(Color.FromRgb(54,57,67)):new SolidColorBrush(Color.FromRgb(215,250,40));
            Get<TextBlock>("Stage").Text=page==0?L.T("KROK 1 Z 2"):page==1?L.T("KROK 2 Z 2"):page==2?L.T("INSTALOWANIE"):page==3?L.T("ZAKOŃCZONO"):L.T("UWAGA");
            Next.IsEnabled=page!=1||Agreement.IsChecked==true;
            Next.Content=page==0?L.T("Dalej   →"):page==1?(Install.Updating?L.T("Aktualizuj"):L.T("Zainstaluj")):page==3?L.T("Uruchom KeyTrim"):L.T("Spróbuj ponownie");
            Back.Content=page==0?L.T("Anuluj"):page==1?L.T("←   Wstecz"):L.T("Zamknij");
            if(page==1)Get<ScrollViewer>("Scroll").ScrollToTop();
            if(page>=2) {
                Get<TextBlock>("ResultTitle").Text=page==2?L.T("Instalowanie…"):page==3?L.T("Wszystko gotowe!"):L.T("Nie udało się zainstalować");
                Get<System.Windows.Shapes.Path>("Mark").Data=Geometry.Parse(page==2?"M1 22 H26 M14 0 V16 M6 9 L14 17 L22 9":page==3?"M0 10 L9 19 L28 0":"M2 2 L22 22 M22 2 L2 22");
                Get<TextBlock>("ResultText").Text=msg??(page==2?L.T("Windows kopiuje aplikację i kod źródłowy oraz tworzy wybrane skróty."):L.T("KeyTrim znajdziesz w menu Start. Zacznij od przykładu „Powitanie” lub nagraj własną sekwencję klawiszy."));
            }
        }
        async void Advance()
        {
            if(page==0||page==4){Page(1);return;}
            if(page==3) {
                try{Process.Start(new ProcessStartInfo(Install.Exe){UseShellExecute=true,WorkingDirectory=Install.Root});View.Close();}
                catch(Exception e){MessageBox.Show(e.Message,"KeyTrim");}
                return;
            }
            if(page!=1||Agreement.IsChecked!=true)return;
            bool desktop=Desktop.IsChecked==true;
            Page(2);
            var language=L.Code;
            try {await Task.Run(()=>Install.Run(desktop,language));Page(3);}
            catch(Exception e){Page(4,e.GetBaseException().Message);}
        }
    }
}
